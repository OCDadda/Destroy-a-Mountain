# API local de integração (Streamer Mode)

> **Status: contrato de design (Fase 3). Ainda não implementado.** Este documento fixa o contrato para que
> adaptadores externos e o núcleo do jogo possam ser desenvolvidos em paralelo. Mudanças exigem versionar `/api/v1`.

## Princípios
- **Opcional e local:** desligado por padrão; quando ligado, escuta apenas `127.0.0.1` (porta padrão **8765**, configurável).
- **Independente de plataforma:** o jogo não fala diretamente com TikTok/Twitch/YouTube. Ferramentas externas
  autorizadas ou adaptadores (webhooks, conectores oficiais) traduzem eventos para este formato.
- **Lista branca:** eventos só disparam **ações pré-registradas** via regras configuradas pelo streamer. Nenhum
  payload executa código, comandos de sistema ou scripts. Espectadores não acessam comandos administrativos.
- **O jogo funciona sem a API.**

## Autenticação
Header `Authorization: Bearer <token>`. O token é gerado aleatoriamente na primeira ativação, mostrado no painel do
streamer (com botão "regenerar") e salvo **fora do repositório** em `persistentDataPath`. `GET /api/health` é o único
endpoint sem token.

## Endpoints (`/api/v1`, aliases sem versão)
| Método | Rota | Descrição |
|---|---|---|
| GET | `/api/health` | `{"ok":true,"version":"0.3.0"}` |
| GET | `/api/status` | modo, montanha, API pausada?, tamanho da fila |
| GET | `/api/stats` | contadores da montanha e da sessão |
| GET | `/api/events?limit=50` | últimos eventos processados (log rotativo) |
| POST | `/api/events/trigger` | envia um evento de plataforma (passa pelas regras) |
| POST | `/api/events/test` | igual ao trigger, marcado como teste (não conta em rankings/conquistas) |
| GET | `/api/config` | regras ativas (somente leitura; sem segredos) |
| WS | `/ws` | stream em tempo real: `stats` (≤4 Hz), `event`, `notification` |

### Evento recebido
```json
{
  "eventId": "evt-000001",
  "platform": "tiktok",
  "eventType": "gift",
  "username": "Viewer123",
  "giftName": "Rose",
  "giftId": "example-gift-id",
  "coins": 1,
  "quantity": 1,
  "comment": null,
  "likes": null,
  "timestamp": "2026-12-02T15:00:00Z"
}
```
Validação: `eventId` 1–128 chars `[A-Za-z0-9._:-]`; `platform` ∈ {tiktok, twitch, youtube, custom};
`eventType` ∈ {gift, comment, like, follow, subscribe, share, custom}; `coins`, `quantity`, `likes` inteiros 0..1.000.000;
`username` sanitizado (controle/markup removidos, máx. 32 chars exibidos); corpo ≤ 8 KB; JSON estrito.

### Resposta
```json
{ "success": true, "eventId": "evt-000001", "action": "ADD_BLOCKS", "amount": 100, "remainingBlocks": 873450391, "queued": true }
```
Erros: `400` payload inválido · `401` token · `409` `eventId` duplicado (resposta idempotente com o resultado original) ·
`423` eventos pausados pelo streamer · `429` rate limit (com `Retry-After`) · `503` fila cheia.

## Processamento
`HttpListener` (thread de rede) → validação → token → rate limit (token bucket por IP e global) → deduplicação
(`eventId`, janela de 24 h, LRU limitado) → `StreamerEventQueue` (capacidade fixa) → **main thread**:
`StreamerRuleEngine` escolhe regras (plataforma, tipo, gift/moedas min–max, comando, curtidas, prioridade, cooldown,
limite de execuções, acumulável) → `ActionRegistry` → `IStreamerAction.Execute` → `VoxelOperationScheduler`.
Intensidade final é limitada por `StreamerLimits` (máx. por evento, por minuto e reconstrução máxima).

## Ações (identificadores estáveis)
`DESTROY_BLOCKS, ADD_BLOCKS, RESTORE_REGION, RESET_MOUNTAIN, SPAWN_MINER, SPAWN_ROBOT, SPAWN_EXCAVATOR, ACTIVATE_LASER,
ACTIVATE_PLASMA_CANNON, TRIGGER_AVALANCHE, TRIGGER_EXPLOSION, TRIGGER_EARTHQUAKE, INCREASE_MINING_SPEED,
DECREASE_MINING_SPEED, DISABLE_TOOL, ENABLE_AUTO_MINING, ADD_CURRENCY, MULTIPLY_REWARDS, SPAWN_RARE_ORE, CHANGE_WEATHER,
CHANGE_GRAVITY, CHANGE_CAMERA, ACTIVATE_BLACK_HOLE`.
**Semântica de `ADD_BLOCKS`:** reconstrói primeiro o material destruído. O restante faz a montanha crescer acima do
tamanho original **somente** se o streamer habilitou o crescimento (`allowGrowthAboveInitial`), até
`maxGrowthFactor` × inicial. A resposta informa o `amount` efetivamente aplicado (pode ser menor que o pedido).

Já existem no núcleo as primitivas que `DESTROY_BLOCKS`, `ADD_BLOCKS`, `RESTORE_REGION` e `RESET_MOUNTAIN` usarão:
`MountainEditService.RemoveAnywhere / RemoveAround / AddUnits / RestoreAnywhere / RestoreAround / RestoreFraction / ResetMountain`
(com `MiningSource.External`).

## Exemplo de integração (quando implementado)
```bash
curl -s -X POST http://127.0.0.1:8765/api/events/test \
  -H "Authorization: Bearer $DAM_TOKEN" -H "Content-Type: application/json" \
  -d '{"eventId":"evt-1","platform":"custom","eventType":"gift","username":"Tester","giftName":"Rose","coins":1,"quantity":1,"timestamp":"2026-12-02T15:00:00Z"}'
```
