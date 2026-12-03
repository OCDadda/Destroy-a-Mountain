# Arquitetura técnica

## 1. Visão de camadas

```text
┌──────────────────────────────────────────────────────────────────────┐
│ DAM.Editor (Editor only)   ProjectSetupWizard, BuildTools              │
├──────────────────────────────────────────────────────────────────────┤
│ DAM.Runtime (Unity)                                                    │
│  Bootstrap: GameBootstrapper (composição), GameSession, SaveController │
│  World: VoxelChunkManager, VoxelChunkView, MaterialAtlas, Environment  │
│  Player: GameInput, PlayerController, CameraDirector                   │
│  Tools/Mining: ToolController, ToolViewModel, ImpactEffects, Highlight │
│  UI: HudController, ShopPanel, StreamerPanel (F2), DevPanel            │
│  Integrations: StreamerController, LocalApiServer, OverlayPage         │
│  Settings   Steam (IPlatformServices)                                  │
├──────────────────────────────────────────────────────────────────────┤
│ Assemblies puros (noEngineReferences) — testáveis com `dotnet test`    │
│  DAM.Streamer   StreamerEvent, Queue, Deduplicator, RateLimiter,        │
│                 RuleEngine, ActionRegistry/ações, BuffTracker,         │
│                 RulePresets, StreamerJson, WorldContext, Leaderboard   │
│  DAM.Gameplay   ToolDefinitionData, ToolCatalog, RateTracker           │
│  DAM.Save       GameSaveData, SaveSerializer, SaveMigrator, FileStore   │
│  DAM.Localization Localizer                                            │
│  DAM.Mountain   Generator, MountainBuilder, MountainWorld/State,       │
│                 DestructionService, VoxelOperations, EditService,      │
│                 MountainSnapshotCodec, MaterialCatalog                 │
│  DAM.Voxels     VoxelChunk, VoxelWorld, GreedyMesher, VoxelRaycast     │
│  DAM.Core       Int3, SafeMath, DeterministicRandom, Noise, EventBus,  │
│                 ServiceRegistry, NumberFormatter                       │
└──────────────────────────────────────────────────────────────────────┘
```

Regra: dependências só apontam para baixo. Nada abaixo de `DAM.Runtime` conhece Unity. As partes genéricas
(Core, Voxels, Save, Localization, RateTracker) não conhecem "montanha" e podem ser reaproveitadas em outros jogos.

## 2. Representação matemática da montanha

- A montanha tem **T unidades** (`MountainDefinitionData.TotalUnits`, `long`; 1e9 na Billion Mountain).
- A forma visual é uma grade de voxels gerada por seed (função pura `(seed, x, y, z) → material`).
- Com **N** voxels sólidos: cada voxel tem capacidade `base = T / N`; os primeiros `T mod N` voxels (ordem de
  chunk, depois índice) têm `base + 1`. Logo **Σ capacidades = T exatamente**, para qualquer T ≥ N.
  - Por chunk só se guarda `BaseCapacity` e `ExtraThreshold` (índice limite dos voxels com +1). O(1) por voxel.
- Billion Mountain: grade 320×192×320, **2.624.636 voxels**, ~**381 unidades/voxel**. Training Hill: 51.582 voxels,
  ~1,94 unidades/voxel (100.000 unidades).
- O dano parcial de um voxel é visível (contorno do alvo muda de cor + HUD "Pedra 120/381"), então todo
  decremento do contador corresponde a uma mudança real no estado do voxel.

### Estado de voxel (delta sobre o original)
`VoxelChunk` (32³):
- `Materials[32768]` — material **original**, imutável após gerar (0 = ar).
- `ulong[512]` bitset de voxels totalmente destruídos (alocado sob demanda).
- `Dictionary<int,int>` de dano parcial (unidades removidas) — só os voxels "mordidos".
- `RemainingUnits` agregado por chunk.

- `byte[]` de **crescimento** (alocado sob demanda): material de voxels adicionados em células que eram ar no
  original. Cada um tem `BaseCapacity` unidades; ao ser destruído, a célula volta a ser ar.
  `RemainingOriginalUnits` / `MissingOriginalUnits` separam o original do crescimento.

Consequências: reconstruir = limpar bits/dano; salvar = gravar só bitset + parciais dos chunks modificados;
regiões agregadas (chunk inteiro) podem ser restauradas em O(1).

### Invariante de consistência
`Remaining == Initial − TotalDestroyed + TotalRestored == Σ chunk.RemainingUnits == Σ voxel (cap − removido)`.
Garantido por construção (único caminho de mutação: `MountainWorld.RemoveAt/RestoreAt/RestoreWholeChunk`) e
verificado em `MountainWorld.ValidateConsistency(deep)` + testes. Contadores usam aritmética saturada (`SafeMath`).
Atribuição por origem: `MiningSource` = Player, Automation, External, Debug, Event.

## 3. Geração procedural
`ProceduralMountainGenerator`:
- Altura por coluna: perfil radial `(1−r)^k` com raio perturbado por fBm (contorno irregular), detalhe fBm + cristas.
- Camadas: 3 voxels de superfície = terra (areia abaixo do nível de areia); abaixo = pedra.
- Minérios: veios por ruído 3D com threshold calibrado por quantil (ver BALANCING.md), avaliados do mais raro ao
  mais comum, cada um com profundidade mínima.
- `MountainBuilder` gera chunks em paralelo (`Parallel.For`), é determinístico (teste compara paralelo × sequencial).
- Ruído e RNG próprios (`Noise`, `DeterministicRandom`) — `System.Random`/`Mathf.PerlinNoise` não garantem
  determinismo entre runtimes/threads.

## 4. Renderização
- **Greedy meshing** por chunk (faces coplanares do mesmo material viram um retângulo; faces ocultas são descartadas).
  Laje 32×32 → 6 quads. Billion Mountain inteira: ~79 mil quads (~11 MB de vertex+index).
- Vértice intercalado blittable (`VoxelVertex`: pos, normal, uv) enviado com `Mesh.SetVertexBufferData` sem conversão.
- Cor por **atlas 32×2** (linha 0 = laterais, linha 1 = topo → grama sobre terra). Um material URP/Lit para a montanha
  inteira → batching do SRP.
- `VoxelChunkManager`: build inicial em ordem de distância ao jogador, com **orçamento de ms por frame**; depois só
  chunks sujos (destruição marca o chunk e vizinhos de borda). Views em pool; chunk vazio volta ao pool.
- Colliders (MeshCollider) **só perto do jogador** (raio configurável). Mineração não usa física: usa
  `VoxelRaycast` (Amanatides & Woo) direto na grade.
- Frustum culling: nativo da Unity por renderer de chunk. Occlusion culling: não aplicável a meshes dinâmicas sem
  bake — avaliar na Fase 6 (GPU occlusion do URP 17 / Hi-Z). LOD de chunks distantes: Fase 6 (meshes de
  resolução 2×/4× por agregação de voxels).

## 5. Edições em massa (eventos, explosões, reconstrução)
`VoxelOperation` é **retomável**: guarda um cursor e processa no máximo `budget` voxels por `Step`.
- `RemoveUnitsOperation`: percorre offsets de uma esfera ordenados por distância (cache `SphereOffsets`); se a esfera
  esgota, relocaliza para outro ponto da superfície.
- `RestoreUnitsOperation`: local (esfera) ou global (chunks modificados de baixo para cima; chunk inteiro de uma
  vez quando cabe — caminho agregado).
- `GrowUnitsOperation`: cresce acima do original. Preenche células vazias e apoiadas perto de pontos da superfície
  e respeita `MaxBuildHeight` (altura original + `GrowthHeadroom`) e o teto `GrowthSettings.MaxRemainingUnits`.
- `AddUnitsOperation` ("adicionar blocos"): reconstrução global primeiro; o que sobra vira crescimento, se permitido.
  Medido na Billion Mountain: +250M (105M reconstruídos + 145M de crescimento) em 104 frames, pior tick 5,9 ms.
- `VoxelOperationScheduler`: FIFO com capacidade máxima e orçamento por tick (`GameSession.VoxelBudgetPerFrame`).
- Medido: remover 5M unidades = 2 frames com orçamento de 25k voxels (pior tick 4 ms em CPU de servidor 2,1 GHz).

## 5b. Progressão e economia (Fase 2, `DAM.Gameplay`, puro)
- `ProgressionService` guarda moedas, inventário, ferramentas, níveis da oficina, pesquisa e mineradores.
  - `Recompute()` reconstrói um `StatBlock` (`(base + Σadd) × Πmul`) a cada compra.
  - `Collect(material, unidades, fonte)` credita a mineração: inventário, ou moedas se a venda for automática.
  - `Export/Import` → `ProgressionSaveData`. Ids desconhecidos são ignorados e níveis são limitados.
- **Fluxo de recompensa:**
  - `MountainWorld.RemoveAt` publica `MountainChanged` com o **material** removido.
  - O `GameSession` encaminha para `Collect`.
  - As recompensas por `MiningSource` vêm de `GameModeRules`. Debug nunca paga.
  - Nenhum caminho de crédito altera a montanha. O contador continua só nos 3 pontos de mutação.
- **Nível por material:** `DestructionService.ToolTier` recusa o alvo (`HitResult.TooHard`), e o transbordo pula
  materiais duros demais. Operações em massa (eventos, automação) não têm nível.
- **Automação:** `AutomationDriver` acumula `dano/s ÷ resistência média`.
  - A resistência média vem de `MountainComposition`, calculada na thread de carregamento (~65 ms na Billion).
  - A cada 0,25 s ele enfileira um `RemoveUnitsOperation` num canteiro que se move ao esgotar.
  - Fila limitada: até ~1 s na fila e 10 s acumulados. O excesso é descartado e contado.
  - O progresso offline vira uma operação única (`AddLump`) processada pelo scheduler nos frames seguintes.
- **Simulador:** `ProgressionSimulator` + `MountainComposition` (camadas por profundidade).
  - Roda 100+ horas de jogo em < 1 s.
  - Os testes `Category=Balance` travam as metas de ritmo.
- **Unity:**
  - `ShopPanel` (uGUI construído em código, `EventSystem` criado por `UiEventSystem`).
  - HUD com carteira, `ToolController` usando os atributos da progressão.
  - A tecla N viaja para a próxima montanha, salvando antes; `SettingsData.startMountain` guarda a campanha.

## 6. Threading
- Geração + decodificação do save: worker thread (`Task.Run`) no bootstrap.
- Serialização + escrita do save: worker thread; captura do snapshot na main thread (estado consistente).
- Tudo que toca voxels após o bootstrap roda na main thread (o scheduler fatia o trabalho). A Fase 3 enfileira
  eventos da API (threads de rede) numa fila thread-safe drenada na main thread.
- Jobs/Burst: planejado para meshing e geração na Fase 6 se o profiler mostrar necessidade; o núcleo já está isolado
  em arrays planos (`byte[]`, `ulong[]`) para facilitar a migração para `NativeArray`.

## 7. Save
Arquivo `slot_N.json`:
```text
DAMSAVE <sha256 do JSON>
{ "FormatVersion": 2, "GameMode": "classic", "Mountain": { "MountainId", "Seed", contadores..., "Chunks": [{X,Y,Z,Data(base64 deflate)}] },
  "Player": {...}, "Progression": { "Coins", "OwnedTools", "Upgrades", "Tech", "Miners", "Inventory" }, "Stats": {...} }
```
- Formato v2 (Fase 2): bloco `Progression`. O passo v1→v2 do `SaveMigrator` cria a progressão vazia e mantém a
  ferramenta equipada.
- A progressão pertence ao **slot**. Um save de outra montanha ainda carrega moedas e equipamento, e a montanha
  nova começa intacta. O modo Streamer usa os slots 100+.
- Payload de chunk v2 = bitset + parciais + voxels de crescimento (a v1 continua legível). Chunks acima da
  montanha original são criados ao aplicar o snapshot.
- Escrita atômica: `.tmp` + flush → `File.Replace` mantendo `.bak`. Leitura cai para `.bak` se o checksum falhar.
- `SaveMigrator`: passos JSON v→v+1. Saves de versão futura são recusados.
- Snapshot é validado ao aplicar (montanha/seed/unidades iniciais e soma dos voxels == contador gravado).
- Diretório injetável (`IPlatformServices.SaveDirectory`) → Steam Auto-Cloud na Fase 6.
- Medido: após 105M unidades destruídas, 81 chunks modificados → arquivo de 42 KB.

## 8. Localização
`Localizer` com tabelas JSON planas por chave (`Resources/Localization/{en,pt-BR,es}.json`), fallback para inglês,
formatação numérica por idioma (`873.450.291` em pt-BR). Teste exige mesmas chaves em todos os idiomas.
Migração futura para o pacote Unity Localization é mecânica (mesmas chaves).

## 9. Streamer Mode (Fase 3, `DAM.Streamer` puro + `Integrations` na Unity)
Contrato HTTP em `API_DOCUMENTATION.md`.

```text
Adaptador externo ─HTTP→ LocalApiServer (thread de rede: loopback, Host, rate limit, token, tamanho, JSON)
   → EventDeduplicator → StreamerEventQueue (lock, capacidade 10k)
   → main thread, StreamerController.Update: até 250 eventos/frame → StreamerRuleEngine.Process
   → ActionRegistry (lista branca) → StreamerAction.Execute(IStreamerActionContext)
   → StreamerWorldContext → MountainEditService → VoxelOperationScheduler (orçamento por frame)
```

- **`IStreamerActionContext`** é a única superfície que uma ação enxerga:
  - destruir, explodir, avalanche, adicionar, reconstruir %, reset;
  - turbo, renda, câmera e anúncio.
  - Nada além disso: sem reflexão, sem comandos.
- **`StreamerWorldContext`** (puro) implementa o contexto sobre o mundo e a progressão. Os efeitos de Unity (tremor,
  HUD, ponto mirado) chegam por callbacks. Por isso a integração inteira é testável com uma montanha real.
- **Turbos de espectadores** (`BuffTracker`):
  - aplicados como `ProgressionService.ToolDamageBoost` e `AutomationBoost`;
  - não são salvos;
  - limitados a ×10 combinado e 600 s, com no máximo 32 ativos.
- **Agrupamento:** quando o limite por minuto estoura, ações escaláveis somam as quantidades numa execução pendente,
  limitada ao teto por ação e com crédito proporcional para cada espectador no ranking. Assim uma enxurrada vira
  poucas operações grandes.
- **Ranking:** só em memória, no máximo 2.000 espectadores (os mais antigos saem), com apelidos quando os nomes
  estão ocultos.
- **Config:** `persistentDataPath/streamer.json`, gravada de forma atômica (`.tmp` + move) e saneada ao carregar.
- **Escopo:** o Streamer Mode só existe no modo de jogo Streamer. No Classic, F2 avisa.

Adicionar ação = nova classe registrada; o núcleo não muda.

## 10. Riscos de performance e mitigação
| Risco | Mitigação atual | Próximo passo |
|---|---|---|
| Rebuild de chunk (≤5 ms) + cook de collider | orçamento por frame, colliders só perto | meshing em worker/Burst; `Physics.BakeMesh` em job |
| Muitos chunks sujos num evento gigante | scheduler com orçamento; dirty dedup por flag | priorizar chunks visíveis |
| Partículas em eventos massivos | 2 ParticleSystems com `maxParticles` fixo | qualidade por settings já existe |
| Enxurrada de eventos de live | fila limitada, 250 eventos/frame, agrupamento por regra, teto por ação; 10k eventos: pior frame 6 ms (benchmark) | — |
| Memória em lives de 24h | bitsets/dicts por chunk, sem alocação por hit no núcleo, RateTracker O(1) | teste de soak na Fase 6 |
| GC na HUD | atualização de stats a 5 Hz | cache de strings por valor |
| Montanhas ≥ 10B unidades | capacidade int por voxel (≤ 2^31) validada | aumentar grade ou `long` por voxel |
