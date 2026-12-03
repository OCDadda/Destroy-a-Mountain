# Testes

## Como rodar
| O quê | Comando | Precisa de Unity? |
|---|---|---|
| Testes do núcleo (106) | `dotnet test tools/CoreTests` | Não (.NET 8 SDK) |
| Só rápidos | `dotnet test tools/CoreTests --filter "Category!=Slow&Category!=Performance"` | Não |
| Benchmarks de CPU | `dotnet test tools/CoreTests --filter Category=Performance --logger "console;verbosity=detailed"` | Não |
| Check de compilação dos scripts Unity | `dotnet build tools/UnityCompileCheck` | Não (não substitui o Editor) |
| Mesmos testes no Editor | Window ▸ General ▸ Test Runner ▸ EditMode ▸ Run All | Sim |

## Cobertura atual (EditMode/NUnit)
| Área | Testes |
|---|---|
| Matemática segura / RNG | saturação de add/sub/mul, `MulFactor` com NaN, RNG reproduzível |
| Contagem exata de unidades | 100k, 123.457, 999.999, 7,7 bilhões; Billion Mountain soma exatamente 1e9; rejeita T < N |
| Determinismo | geração paralela == sequencial, chunk a chunk |
| Chunk | distribuição do resto, dano parcial, destruir/restaurar, não restaura ar, DestroyAll/RestoreAll |
| Destruição | golpe reduz contador; resistência com resto fracionário; transbordo; acertar ar não faz nada |
| Operações em massa | remoção exata fatiada em ticks; remover além do total para em 0; reconstrução nunca excede o original; restauração parcial exata; 10% e reset; cratera local reconstruída; fila cheia rejeita |
| Consistência contador × voxels | `ValidateConsistency(deep)` ao fim de todos os testes acima |
| Meshing | voxel isolado = 6 faces; laje 32×32 = 6 quads (greedy); materiais diferentes não mesclam; buraco abre faces; winding correto em toda a montanha |
| Raycast de voxel | acerto, normal da face, distância, alcance |
| Save | snapshot ida-e-volta exato; snapshot de outra montanha rejeitado; contador adulterado rejeitado; checksum detecta corrupção e truncamento; `.bak` recupera; ambos corrompidos → Corrupted; migração v1→v2; versão futura rejeitada; cada modo tem seu banco de slots (Classic 0–9, Streamer 100–109) |
| Crescimento | desligado não passa do inicial; reconstrói buracos antes de crescer; teto respeitado; chunks acima da grade criados sob demanda; voxel de crescimento destruído some e não volta no reset; RestoreAll mantém o crescimento; mesh em chunk sem sólidos originais; voxel parcial exato; snapshot ida-e-volta com crescimento; payload v1 ainda carrega |
| Localização | mesmas chaves em en/pt-BR/es; todo material/ferramenta/montanha traduzido; fallback; formatação pt-BR |
| Gameplay | média móvel e reset após pausa; ETA com estagnação; progressão monotônica das ferramentas; formatação numérica |
| Progressão (Fase 2) | jogo novo; inventário e venda; fontes que pagam por modo (Classic × Streamer, Debug nunca); ferramentas em ordem; preço e efeito das melhorias; nível máximo e requisitos; pré-requisitos de pesquisa; Esteira → venda automática; mineradores e preço crescente; sorte só em raros; crítico; offline com teto; export/import; import ignora dados inválidos |
| Nível por material / automação | destruição recusa material acima do nível; `MountainChanged` traz o material; `AutomationDriver` remove ~o esperado e credita; composição soma as unidades da montanha |
| Save v2 | v1 → v2 com progressão vazia; progressão sobrevive ao round-trip do save |
| Streamer: entrada | saneamento (markup/controle/limites), deduplicação com janela e memória limitada, fila limitada e thread-safe, rate limiter, parser da API (objeto/array/lixo/profundidade/limite), token |
| Streamer: config | todas as predefinições só usam ações da lista branca e passam na validação; JSON ida-e-volta; ação desconhecida, `$type` e números absurdos neutralizados |
| Streamer: regras | faixas de presente e escala por valor; teto por ação; curtidas acumulam; comando sem diferenciar maiúsculas + recarga por espectador; agrupamento sem perder presente e com crédito no ranking; turbos descartados no limite; reset exige permissão; pausa/pânico; turbos limitados e expiram; nomes ocultos |
| Streamer: montanha real | presente destrói exatamente N e paga só no modo Streamer; turbos chegam à progressão e somem; 10.000 eventos + duplicado mantêm a consistência |
| Balanceamento (`Category=Balance`) | metas de ritmo da Training Hill, Billion (Classic) e Billion (Streamer) — ver BALANCING.md |

## Resultados registrados
**2026-12-02 — container Linux, Intel Xeon 2,1 GHz, 4 vCPU, .NET 8 (não é o hardware de referência):**
- `dotnet test tools/CoreTests`: **46 passed, 0 failed** (~4 s).
- `dotnet build tools/UnityCompileCheck` com `ENABLE_INPUT_SYSTEM;UNITY_EDITOR`, `DEVELOPMENT_BUILD` e sem defines: **sucesso**.
- Benchmarks (CPU, sem render):

| Medida | Resultado |
|---|---|
| Gerar Billion Mountain (paralelo) | ~1,07 s, 2.624.636 voxels, 171 chunks não vazios |
| Greedy meshing de todos os chunks | 404 ms total, 2,36 ms média, 4,69 ms pior chunk, 79.266 quads (~11 MB vertex+index) |
| Remover 5M unidades (orçamento 25k voxels/frame) | 2 frames, pior tick 4,05 ms |
| Snapshot após ~105M destruídos | 81 chunks, captura 12 ms, serialização 18 ms, arquivo 42 KB |

**2026-12-03 — mesmo container:** 57 passed; compile-check OK. Novo benchmark: adicionar 250M na Billion Mountain
(105M reconstruídos + 145M de crescimento) = 104 frames com orçamento de 25k voxels, pior tick 5,9 ms, total ~240 ms.
O cache das esferas agora é pré-aquecido no carregamento (antes o primeiro evento pagava ~16–24 ms).

**2026-12-03 — Fase 2, mesmo container:**
- 81 testes passando (75 de unidade + 2 de balanceamento + 5 de desempenho). Compile-check OK com os 3 conjuntos de defines.
- Benchmark novo: composição da Billion Mountain em 65 ms (resistência média 3,04).
- Remover 2M com crédito de progressão por `RemoveAt`: pior tick 7,5 ms, num único tick de 25k voxels.
- Benchmarks antigos inalterados.

**2026-12-03 — Fase 3, mesmo container:**
- 105 testes passando. Compile-check OK com os 3 conjuntos de defines.
- Benchmark novo: 10.000 eventos de live na Billion Mountain (preset Equilibrado, 250 eventos/frame).
  - 3.640 frames simulados (60 s, por causa do agrupamento por minuto).
  - Primeiro frame 23 ms, com JIT a frio. Pior frame depois disso: **6 ms**. Total de CPU: 290 ms.
  - 247 ações executadas e 5.978 agrupadas.
- `LocalApiServer` exercitado com requisições HTTP reais (curl). Atenção: foi no **.NET 8/Linux** (harness de
  console), **não** no Mono da Unity.

  | Caso | Resultado |
  |---|---|
  | `GET /api/v1/health` | ok |
  | `POST` com 2 válidos + 1 inválido | `{"accepted":2,"invalid":1}` |
  | `id` repetido | duplicado |
  | token errado | 401 |
  | token na query de um POST | 401 (POST exige cabeçalho) |
  | `Host` estranho | recusado (o próprio `HttpListener` responde 404) |
  | `/overlay` | 200 HTML |
  | JSON inválido | 400 |
  | corpo de 200 KB | 413 (depois do ajuste; antes 400) |
  | rota desconhecida | 404 |
  | 200 GETs seguidos | 164 × 200 e 36 × 429 (rate limit) |

**Não medido ainda (exige Unity):** FPS em 1080p, tempo de cook de MeshCollider, custo de upload de mesh, GC por frame,
memória em sessão longa. Procedimento na seção abaixo.

## Checklist manual no Editor (Fase 1)
1. Setup wizard roda sem erros; cena `Main` abre; Play mostra "Gerando montanha… N%" e depois a Training Hill.
2. Andar, correr, pular, subir degraus de 1 voxel; cair do mundo → respawn.
3. Mirar: contorno no voxel e "Terra 1/2" no HUD. Minerar: contador cai, % sobe, partículas, voxel some.
4. Trocar ferramenta (F1 ▸ *Unlock all tools*, depois 1–7): dano maior, transbordo cria crateras.
5. F1 ▸ Destroy 1M / 5M laser: cratera aparece em poucos frames, sem travadas visíveis; contador anima suave.
6. F1 ▸ +100K / +10% / Reset: blocos reaparecem de baixo para cima; contador volta exatamente ao inicial.
6b. F1 ▸ marcar *Allow growth > initial* ▸ Add 10M/100M: blocos de grama surgem sobre a montanha, o contador passa
    do inicial e o HUD mostra "Acima do tamanho original: +N". F5/F9 preserva o crescimento.
7. F1 ▸ *Check consistency* → "consistentes".
8. F5, mover-se, minerar, F9 → estado volta (montanha, posição, ferramenta).
9. Fechar Play e abrir de novo → save carrega automaticamente.
10. Corromper `slot_0.json` (Destroy a Mountain ▸ Open Save Folder) → aviso "restaurado do backup".
11. C alterna 1ª pessoa → cinematográfica → automática → 1ª pessoa; controle volta.
12. Redimensionar Game view para 1080×1920 → layout vertical.
13. F1 ▸ *Cycle language* → HUD em pt-BR/es com separador de milhar correto.
14. Billion Mountain: tempo de carregamento, FPS com Profiler (CPU/GPU/GC Alloc), memória.

## Checklist manual no Editor (Fase 2)
1. Abrir o projeto atualizado e rodar **Destroy a Mountain ▸ Setup Project**.
   - Console: "[Setup] Data assets are from balance v1; refreshing...".
2. Play na Training Hill.
   - HUD no canto superior esquerdo mostra "0 moedas".
   - Minerar terra: aparece "Mochila: N moedas em recursos".
3. **Tab**: a loja abre e o cursor é liberado.
   - Aba Inventário ▸ Vender tudo: as moedas sobem.
   - Aba Oficina ▸ comprar Afiação. Tab/Esc fecha e o clique volta a minerar.
4. Comprar a Picareta de Pedra: notificação "Nova ferramenta", equipada automaticamente.
5. Mirar ferro com a picareta de pedra (nível 2): ok. Com a de madeira (tecla 1): contorno cinza, "precisa de Picareta
   de Pedra" e nenhum bloco removido.
6. Pesquisa ▸ Esteira Automática: a partir daí a mineração vira moedas direto; "+N moedas/s" aparece.
7. Automação ▸ comprar Drone: o HUD mostra "Automação: N blocos/s" e surge um buraco que cresce sozinho na montanha.
8. F5, fechar Play, abrir de novo: moedas, ferramentas, níveis e mineradores voltam.
9. F1 ▸ +1M $ e comprar várias coisas: a loja atualiza preços e botões. Rolar a lista com a roda do mouse.
10. F1 ▸ Destroy 1M até concluir a colina: aparece "Aperte N para viajar". Apertar **N** carrega a Billion Mountain
    com as mesmas moedas e ferramentas.
11. GameBootstrapper ▸ Game Mode = Streamer: título com "MODO STREAMER", 500 moedas iniciais, venda automática.
    - F1 ▸ *Viewer destroys 10K*: as moedas sobem.
    - O save do Streamer é separado do Classic.
12. Janela vertical (1080×1920): a loja se ajusta e a carteira fica abaixo do contador.

## Checklist manual no Editor (Fase 3)
1. GameBootstrapper ▸ Game Mode = Streamer ▸ Play.
   - F2 abre o painel; o cursor fica livre e clicar no painel não volta a minerar.
   - No modo Classic, F2 mostra um aviso.
2. Aba Testar:
   - "1 presente pequeno": cratera aleatória, mensagem no feed, moedas sobem;
   - "Presente grande": laser com tremor de câmera;
   - "Presente mega": avalanche em vários pontos;
   - mirar na montanha + `!boom`: explosão onde você mira;
   - "Seguir": "Ferramentas ×2", e o dano dobrado aparece no status;
   - "!freeze" (predefinição Sabotagem): mineradores param.
3. "10.000 eventos de uma vez": o jogo não trava; o status mostra eventos processados e ações agrupadas; o contador
   cai em ondas por 1 minuto.
4. **F8**: "Eventos pausados", a fila zera e os testes param de fazer efeito. F8 de novo retoma.
5. Aba Regras: trocar de predefinição; editar a quantidade de uma regra, Aplicar e testar; duplicar, apagar, mover e
   adicionar regra; fechar e reabrir o jogo e conferir que as regras ficaram (`streamer.json`).
6. Aba Segurança: ligar o reset total pede confirmação; exportar, editar o arquivo e importar.
7. Aba Status ▸ Ligar API. Testar no PowerShell:
   - `Invoke-RestMethod http://127.0.0.1:8787/api/v1/health` responde ok;
   - o exemplo de POST do API_DOCUMENTATION.md com o token copiado gera um efeito no jogo;
   - o mesmo POST com token errado dá 401;
   - repetir o mesmo `id` conta como duplicado.
8. Copiar o link do overlay e colar no navegador (ou no OBS como Fonte de navegador, 480×600): contador, barra,
   últimos eventos e top 5 atualizam; com "Ocultar nomes", aparecem os #apelidos.
9. O firewall do Windows não deve perguntar nada (só 127.0.0.1). Se perguntar, registrar aqui.

## Performance — procedimento de medição (Fase 1 → 6)
Unity Profiler + Memory Profiler na build Development Windows (`Destroy a Mountain ▸ Build`), Billion Mountain,
1080p, VSync off: registrar FPS médio/1% low parado, minerando e durante "5M laser"; GC Alloc/frame; memória após
1 h e 8 h no Auto Stream Mode. Hardware de referência: Ryzen 7 5700X, RTX 4060, 32 GB.
