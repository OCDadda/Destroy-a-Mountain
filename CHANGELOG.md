# Changelog

Formato baseado em [Keep a Changelog](https://keepachangelog.com/). Versionamento semântico a partir da 0.1.0.

## [Unreleased]
### Adicionado — Fase 3 (Streamer Mode)
- Assembly puro `DAM.Streamer`:
  - `StreamerEvent` (saneado), `StreamerEventQueue`, `EventDeduplicator`, `RateLimiter`;
  - `StreamerRuleEngine` (prioridade, faixas de valor, comandos, "a cada N curtidas", recargas, limite por minuto
    com agrupamento, teto por ação);
  - `ActionRegistry` com 14 ações, `BuffTracker`, `RulePresets` (5), `StreamerJson`, `EventSimulator`,
    `ViewerLeaderboard`, `StreamerWorldContext`.
- `LocalApiServer` em 127.0.0.1:8787 (`/api/v1/events`, `/api/v1/state`, `/overlay`, `/api/v1/health`) com token,
  rate limit, checagem de Host e limites de tamanho.
- Overlay HTML para OBS.
- Painel do streamer (F2): status, regras com CRUD, predefinições, segurança, import/export, simulador, ranking.
- Parada de emergência (F8).
- `ProgressionService.ToolDamageBoost` / `AutomationBoost` (temporários, não salvos).
  - `AddCoins(..., countsAsIncome)` impede que o bônus de renda se retroalimente.
- 24 testes de Streamer, um teste de localização das ações e o benchmark de 10.000 eventos.
### Corrigido
- O modo Streamer não carregava ("Specified argument was out of the range... Parameter name: slot").
  - Causa: os saves do Streamer usam os slots 100+, e o `SaveFileStore` só aceitava 0–9.
  - Correção: agora cada modo tem seu próprio banco de 10 slots (`ModeSlotOffset`) e há um teste para isso.
  - Encontrado pelo usuário no Editor.
### Alterado — Fase 3
- No modo Streamer, o crescimento acima do inicial e o teto agora vêm do `streamer.json` (painel F2 ▸ Segurança).
### Adicionado — Fase 2 (economia e progressão)
- `ProgressionService`: moedas, inventário, venda manual/automática, ferramentas em ordem de nível, 7 melhorias de
  oficina, 21 pesquisas em 5 categorias, 8 mineradores agregados, progresso offline e export/import.
- Nível mínimo de ferramenta por material (`RequiredToolTier`), aplicado na destruição e com aviso no HUD.
- `GameModeRules` Classic e Streamer. No Streamer a destruição dos espectadores paga, a venda é automática,
  rende ×3 moedas e ×2 automação.
- `AutomationDriver` (canteiro de escavação com orçamento), `MountainComposition` e `ProgressionSimulator` com metas
  de ritmo em testes (`Category=Balance`).
- Loja (Tab/B), carteira no HUD, viagem para a próxima montanha (N) e botões de moedas/espectador no painel F1.
- Textos novos em en/pt-BR/es.
### Alterado — Fase 2
- Save formato **v2** (bloco `Progression`) com migração v1→v2. Saves do modo Streamer ficam nos slots 100+.
- `MountainChanged` traz o material. `HitResult.TooHard`.
- Preços e danos das ferramentas rebalanceados (BALANCING.md). `MaterialDatabase.defaultsVersion` = 2.
- Campo `GameBootstrapper.gameMode` agora é enum (`Classic`/`Streamer`). `-mode streamer` na linha de comando.
### Verificado
- Primeira execução no Unity 6000.0.85f2 LTS (Windows): wizard + cena Main + mineração, save/load, painel F1 e câmeras na Training Hill, sem erros de script, 550–600 FPS.
- Billion Mountain no Editor: carrega em < 10 s, 400–500 FPS minerando, remoção em massa sem engasgo.
### Adicionado
- A montanha pode crescer acima do tamanho inicial (`MountainEditService.AddUnits` + `GrowthSettings`), desligado por
  padrão e configurável (liga/desliga e teto como múltiplo do inicial). Voxels de crescimento ficam numa camada
  separada do chunk.
- `MountainDefinitionData.GrowthHeadroom` (32 camadas livres acima da grade original).
- Painel F1: toggle de crescimento, teto e botões "Add"; HUD mostra quanto passou do original (en/pt-BR/es).
- 11 testes novos (crescimento, compatibilidade do payload v1) e benchmark de +250M.
### Alterado
- Payload de chunk do snapshot v2 (inclui crescimento); v1 continua legível. Formato JSON do save inalterado.
- Cache de esferas pré-aquecido ao criar o `MountainEditService` (remove pico no primeiro evento grande).
- Material do alvo e resistência agora usam o material **atual** do voxel (necessário para voxels de crescimento).

## [0.1.0] — 2026-12-02 — Fase 1 (protótipo, não validado no Editor)
### Adicionado
- Assemblies puros `DAM.Core`, `DAM.Voxels`, `DAM.Mountain`, `DAM.Save`, `DAM.Gameplay`, `DAM.Localization`.
- Geração procedural determinística (seed) da Training Hill (100.000 unidades) e da Billion Mountain (1.000.000.000).
- Contador exato por distribuição de capacidade por voxel; invariante de consistência validada.
- 13 materiais com veios calibrados por quantil; atlas de cores com topo de grama.
- Destruição por golpe (resistência, resto fracionário, transbordo) e operações em massa retomáveis.
- Reconstrução local, global, percentual e reset, limitada à montanha original.
- Greedy meshing por chunk, raycast de voxel.
- Save versionado: checksum SHA-256, escrita atômica com backup, recuperação, migração, snapshot delta comprimido.
- Localização en / pt-BR / es com formatação numérica por idioma.
- Camada Unity: bootstrapper, chunks com pool, colliders por proximidade, jogador FPS, câmeras FP/cinematográfica/auto,
  ferramenta provisória com animação, partículas, HUD 16:9/9:16, autosave, painel dev (F1), settings, wizard de setup,
  build tools, interface de plataforma offline.
- 46 testes NUnit (rodam no Unity Test Runner e via `dotnet test`), benchmarks de CPU, harness de compile-check.
- Documentação inicial (README, GDD, arquitetura, roadmap, status, API, balanceamento, testes, checklist Steam, AGENTS).
