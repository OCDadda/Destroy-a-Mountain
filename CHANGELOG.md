# Changelog

Formato baseado em [Keep a Changelog](https://keepachangelog.com/). Versionamento semântico a partir da 0.1.0.

## [Unreleased]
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
