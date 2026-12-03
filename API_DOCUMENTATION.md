# API local de integração (Streamer Mode)

> **Status: implementada na Fase 3 (v1).** Testada fora da Unity (parser, token, limites, regras e ações).
> O servidor HTTP em si (`LocalApiServer`, `HttpListener`) ainda **não foi validado no Editor/Windows**.

## Princípios
- **Opcional e local.**
  - Vem desligada. Liga e desliga no painel do streamer (F2 ▸ Status).
  - Escuta só em `http://127.0.0.1:8787/` (a porta muda em F2 ▸ Segurança).
  - Recusa clientes que não sejam do próprio computador e cabeçalhos `Host` estranhos (proteção contra DNS rebinding).
- **Independente de plataforma.** O jogo não fala com TikTok, Twitch ou YouTube. Ferramentas externas autorizadas
  (bots, conectores oficiais, webhooks) traduzem os eventos para o formato abaixo.
- **Lista branca.**
  - Um evento é só **dado**: ele passa pelas regras do streamer e só pode disparar ações registradas no
    `ActionRegistry`.
  - Nada recebido é executado como código, comando ou script.
- **Moeda virtual.** O campo `value` é o valor virtual de um presente na plataforma. Ele serve só para dimensionar o
  efeito no jogo; o jogo nunca converte nada de ou para dinheiro real.
- **O jogo funciona sem a API.** O painel tem um simulador de eventos.

## Autenticação
- O token é aleatório (24 bytes de um gerador criptográfico) e é criado no primeiro uso.
- Ele fica salvo em `persistentDataPath/streamer.json`, nunca no repositório nem no save.
- Mostrar, copiar e gerar um novo: F2 ▸ Status.
- Como enviar:
  - **POST:** cabeçalho `Authorization: Bearer <token>` ou `X-DAM-Token: <token>`.
  - **GET** (overlay e estado): também aceita `?token=<token>`, porque a fonte de navegador do OBS não envia
    cabeçalhos.
- A comparação do token não depende de onde os valores diferem (tempo constante).

## Endpoints
| Método | Rota | Token | Descrição |
|---|---|---|---|
| GET | `/api/v1/health` | não | `{"ok":true}` |
| POST | `/api/v1/events` | sim | um evento (objeto) ou até **100** (array) |
| GET | `/api/v1/state` | sim | estado para overlays (JSON abaixo) |
| GET | `/overlay` | sim | página HTML para o OBS: fundo transparente, contador, barra, últimos eventos e top 5 |

Limites:
- 40 requisições/s sustentadas, com picos de até 120 (`429` quando passa);
- corpo de até 64 KB e JSON com profundidade máxima 8;
- fila de 10.000 eventos (`503` quando está cheia e nada entrou);
- deduplicação por `id` numa janela de 10 min (até 50.000 ids lembrados).

### Evento
```json
{
  "id": "evt-000001",
  "platform": "tiktok",
  "type": "gift",
  "userId": "123456",
  "user": "Viewer123",
  "gift": "rose",
  "value": 1,
  "count": 5,
  "text": null
}
```

**`type`** (obrigatório):

| Valor | Sinônimos aceitos |
|---|---|
| `gift` | — |
| `comment` | `chat`, `command` |
| `like` | `likes` |
| `follow` | — |
| `subscribe` | `sub`, `member` |
| `share` | — |
| `raid` | — |

Os demais campos são opcionais:
- **`count`** (1..100.000): combo de presentes, lote de curtidas ou tamanho da raid.
- **`value`**: valor de **um** presente, de 0 a 10.000.000.
- **`text`**: o comentário. Para comandos, a primeira palavra é comparada (`!boom`).
- **Saneamento de nomes e textos:** caracteres de controle e `<`/`>` são removidos (não dá para injetar rich text
  no HUD), espaços são normalizados e o tamanho é cortado (nome 32, texto 120).
- Aliases de nomes de campo: `eventId`, `userName`, `giftName`, `comment`.
- Eventos inválidos dentro de um array são ignorados e contados.

### Resposta de `POST /api/v1/events`
`202 {"accepted":5,"duplicates":0,"invalid":0,"dropped":0}`

| Código | Motivo |
|---|---|
| `400` | JSON inválido |
| `401` | token errado ou ausente |
| `403` | cliente não local ou `Host` inválido |
| `404` | rota inexistente |
| `413` | corpo grande demais |
| `429` | limite de taxa |
| `503` | fila cheia |

A resposta só confirma que o evento entrou na fila. A ação roda no próximo frame, segundo as regras do streamer.

### `GET /api/v1/state`
```json
{"Remaining":873450391,"Initial":1000000000,"Percent":12.65,"DestroyedByViewers":5000000,"AddedByViewers":120000,
 "Paused":false,"Mountain":"The Billion Mountain","Recent":["Ana jogou uma bomba: 5.000 blocos!"],
 "Top":[{"Name":"Ana","Destroyed":4000000}]}
```
Com "ocultar nomes" ligado, `Top` e `Recent` mostram apelidos (`#12`).

## Processamento
1. A thread de rede do `HttpListener` valida o pedido: cliente local, `Host`, rate limit, token, tamanho e JSON.
2. O evento passa pelo `EventDeduplicator` e entra na `StreamerEventQueue` (thread-safe e limitada).
3. Na **main thread**, até 250 eventos por frame vão para o `StreamerRuleEngine`.
4. O motor de regras:
   - percorre as regras por prioridade;
   - testa o tipo, o presente/comando e a faixa de valor; curtidas se acumulam ("a cada N");
   - aplica a recarga global e por espectador;
   - aplica o limite por minuto da regra e o global. O excesso é **agrupado** numa única execução maior, para que
     nenhum presente se perca. Turbos acima do limite são descartados em vez de empilhar.
5. A ação escolhida sai do `ActionRegistry` e executa com `IStreamerActionContext.Execute`, que usa o
   `MountainEditService` e o `VoxelOperationScheduler` (com orçamento por frame) e `MiningSource.External`.
6. Limites finais:
   - toda ação de blocos fica limitada a `MaxFractionPerAction` × montanha (5% por padrão);
   - turbos têm no máximo ×10 combinado e 600 s;
   - o reset total só roda se `AllowFullReset` estiver ligado, com confirmação explícita no painel.
7. Parada de emergência (F8 ou o botão no F2):
   - pausa as regras;
   - esvazia a fila e descarta as ações agrupadas;
   - remove os turbos;
   - desliga a API.

## Ações (identificadores estáveis)
| Id | Categoria | Quantidade |
|---|---|---|
| `DESTROY_BLOCKS` | ajuda | blocos, num ponto aleatório da superfície |
| `EXPLOSION` | ajuda | blocos, onde o streamer está mirando |
| `ACTIVATE_LASER` | ajuda | blocos, cratera de raio 40 |
| `TRIGGER_AVALANCHE` | ajuda | blocos, divididos em até 6 pontos |
| `DAMAGE_BOOST` | ajuda | multiplicador ×1,1–5 + duração |
| `AUTOMATION_BOOST` | ajuda | multiplicador ×1,1–5 + duração |
| `INCOME_BONUS` | ajuda | segundos da renda atual, em moedas do jogo (até 3600) |
| `ADD_BLOCKS` | sabotagem | blocos: reconstrói primeiro e depois cresce, se permitido |
| `RESTORE_PERCENT` | sabotagem | 0,1–25% da montanha original |
| `SLOW_TOOLS` | sabotagem | multiplicador ×0,25–0,9 + duração |
| `FREEZE_MINERS` | sabotagem | segundos (5–120) |
| `RESET_MOUNTAIN` | sabotagem | exige `AllowFullReset` |
| `SHAKE_CAMERA` | neutra | intensidade 0–1 |
| `SHOW_MESSAGE` | neutra | mostra o comentário (saneado) ou um agradecimento |

Adicionar uma ação = escrever uma classe `StreamerAction` e registrá-la em `ActionRegistry.CreateDefault()`, com as
chaves `action.<id>` nos três idiomas. Um teste exige essa paridade.

## Configuração (`streamer.json`)
- O arquivo é o `StreamerConfig` em JSON: regras, predefinição, limites, crescimento, privacidade e API.
- `TypeNameHandling.None`: tipos nunca são lidos do arquivo.
- Ao carregar, regras com ação desconhecida são removidas e todo número é limitado.
- Exportar e importar regras: F2 ▸ Segurança.
  - A exportação sai **sem** o token.
  - A importação nunca liga a API, nunca troca o token e nunca libera o reset total.

## Exemplo
```bash
curl -s -X POST http://127.0.0.1:8787/api/v1/events \
  -H "Authorization: Bearer $DAM_TOKEN" -H "Content-Type: application/json" \
  -d '[{"id":"evt-1","platform":"custom","type":"gift","user":"Tester","gift":"rose","value":1,"count":5},
       {"id":"evt-2","type":"comment","user":"Tester","text":"!boom"}]'
```
No PowerShell (Windows):
```powershell
Invoke-RestMethod -Method Post -Uri http://127.0.0.1:8787/api/v1/events -Headers @{Authorization="Bearer $env:DAM_TOKEN"} `
  -ContentType "application/json" -Body '{"id":"evt-3","type":"like","user":"Tester","count":500}'
```
