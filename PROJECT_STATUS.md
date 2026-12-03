# Status do projeto

_Última atualização: 2026-12-03 — Fases 1–2 validadas no Editor; **Fase 3 (Streamer Mode: regras, ações, API local, overlay, painel F2) implementada e testada fora da Unity**, validação no Editor pendente._

## Validação manual no Editor (usuário, Windows, Unity 6000.0.85f2 LTS, 2026-12-03)
- Projeto aberto via "Add project from disk"; pacotes resolveram; TMP Essentials já presente ("Nothing to import").
- Wizard `Setup Project` rodou; cena `Main` em Play: Training Hill gerada (51.582 voxels, 9 chunk views), mineração
  funciona, HUD em pt-BR (contador, %, ferramenta, ETA, último evento).
- Console: **0 erros de scripts**. Únicos erros são `TraceRenderingLayerMask.urshader ... AssetDatabase cannot load now`,
  ruído conhecido do pacote URP na importação (não é do projeto).
- Usuário confirmou: mineração, save/load (F5/F9), painel F1 (incluindo crescimento), troca de câmera; **550–600 FPS**
  na Training Hill (Game view, Stats).
- **Billion Mountain** no Editor: carrega em < 10 s, ~500 FPS parado, 400–500 FPS minerando; remoção em massa pelo F1
  sem engasgo perceptível.
- Ainda não verificado: Profiler (memória/GC), build standalone.

## Ambiente do agente
- **Unity não está instalado no ambiente do agente.** Validação no Editor depende do usuário.
- Verificado aqui: `dotnet test tools/CoreTests` (57/57) e `dotnet build tools/UnityCompileCheck` (scripts runtime
  compilam contra UnityEngine 2021.3 + stubs dos pacotes). Scripts de Editor **não** foram compilados.
- Registry da Unity inacessível daqui: versões do `Packages/manifest.json` escolhidas para 6000.0 LTS sem verificação.

## Concluído (Fase 1)
- Núcleo puro: geração procedural determinística, contador exato de 1e9, destruição com resistência/transbordo,
  operações em massa retomáveis com orçamento, reconstrução (local, global, %, reset) limitada ao original,
  greedy meshing, raycast de voxel, snapshot delta comprimido, save atômico com checksum/backup/migração,
  localização en/pt-BR/es, medidor de taxa/ETA, catálogo de 13 materiais e 7 ferramentas.
- **Crescimento acima de 1 bilhão** (decisão do usuário em 2026-12-02): `AddUnits` reconstrói buracos primeiro e
  depois faz a montanha crescer, se o streamer permitir, até `MaxTotalFactor` × inicial. Há 32 camadas livres acima
  da grade original e os chunks são criados sob demanda. O payload do save foi para a v2, que ainda lê a v1.
  Configuração provisória em `settings.json` (`allowGrowthAboveInitial`, `maxGrowthFactor`) e no painel F1. Na Fase 3
  ela vai para o painel do Streamer Mode, com confirmação explícita.
- Camada Unity (escrita, compile-checked, **não testada no Editor**): bootstrapper, chunk manager com pool e colliders
  por proximidade, atlas de cores, ambiente estilizado, jogador FPS, câmeras (FP/cinematográfica/auto), ferramenta
  com modelo provisório e animação, partículas, contorno do alvo, HUD responsivo 16:9/9:16, save/autosave, painel dev,
  settings, wizard de setup e builds, interface de plataforma (Steam) offline.

## Concluído (Fase 3 — código + testes, **validação no Editor pendente**)
- `DAM.Streamer` (puro):
  - eventos saneados, fila limitada thread-safe, deduplicação, rate limiter;
  - motor de regras com prioridade, recargas, "a cada N curtidas", limite por minuto com agrupamento e teto por ação;
  - 14 ações na lista branca, turbos/sabotagens temporários e 5 predefinições;
  - config JSON segura, simulador de eventos e ranking só em memória.
- Unity:
  - `StreamerController` (drena 250 eventos/frame, grava `streamer.json` de forma atômica);
  - `LocalApiServer` (127.0.0.1:8787, token, Host, limites);
  - overlay HTML para o OBS;
  - painel F2 (IMGUI) e parada de emergência F8.
- 24 testes novos, mais um benchmark de 10k eventos (pior frame 6 ms depois do aquecimento).

## Concluído (Fase 2 — validada pelo usuário no Editor em 2026-12-03)
- Economia: moedas, inventário, venda manual/automática, ferramentas compradas em ordem, nível por material.
- Oficina (7 melhorias), pesquisa (21 nós em 5 categorias), 8 mineradores automáticos agregados, progresso offline.
- Modos Classic e Streamer (`GameModeRules`):
  - o Streamer paga pela destruição dos espectadores, vende sozinho e rende mais;
  - saves separados por modo.
- Campanha: Training Hill → Billion Mountain (tecla N), com a progressão levada junto.
- Simulador de balanceamento com metas travadas em testes:
  - colina ~25 min;
  - Billion ~14 h simuladas no Classic, ~7 h no Streamer.
- Save formato v2 com migração v1→v2.
- Loja uGUI (Tab), HUD de moedas/renda/mochila e aviso de "precisa de ferramenta X".
- Assets de dados desatualizados são detectados (`MaterialDatabase.defaultsVersion`): o wizard atualiza e o jogo
  usa os padrões do código até lá.

## Em desenvolvimento
- Validação manual da Fase 3 no Editor (checklist em TESTING.md).

## Próximas tarefas
1. **[Manual, Editor]** Checklist da Fase 3 (TESTING.md):
   - painel F2, simulador, F8, regras e persistência;
   - API via PowerShell e overlay no navegador/OBS.
2. Escolher a primeira plataforma de live para um adaptador.
   - É uma ferramenta externa que traduz os eventos para a API. Verificar a API oficial e os termos da plataforma
     antes de escrever qualquer coisa.
3. WebSocket de estado (substituir o polling do overlay) e overlay configurável (posição, cores).
4. Fase 4: polimento visual (VFX do laser/avalanche/explosão, sons) e UI comercial do painel.
5. Medir FPS/memória com o Profiler e commitar `.meta`/`ProjectSettings/`.

## Bugs / riscos conhecidos
- Corrigido em 2026-12-03: o modo Streamer não carregava (slot 100 fora do intervalo do `SaveFileStore`).
  - Nunca tinha sido testado no Editor na Fase 2.
- **Fase 3 não validada no Editor:**
  - `HttpListener` no Mono da Unity/Windows (prefixo `http://127.0.0.1:8787/`);
  - painel IMGUI (layout, rolagem, campos numéricos);
  - overlay no OBS;
  - prompt do firewall (não deveria haver, por ser loopback);
  - IL2CPP não testado: usar o backend Mono enquanto isso.
- O painel do streamer é IMGUI (funcional, visual simples). A UI comercial fica para a Fase 4.
- Os efeitos de laser, avalanche e explosão por enquanto são só a cratera + tremor de câmera (sem VFX dedicado).
- **Fase 2 (validada pelo usuário):**
  - loja uGUI criada em código (`EventSystem` + `InputSystemUIInputModule.AssignDefaultActions` em runtime);
  - layout dos `LayoutGroup`;
  - fonte TMP em rich text (`<size>`, `<color>`);
  - recarregar a cena ao viajar (N).
- O simulador joga melhor que um humano (compra ótima, 75% do tempo minerando): tempos reais estimados em
  1,5–2× os simulados.
- Viajar para outra montanha substitui o progresso da montanha anterior no mesmo slot. A progressão é mantida, mas
  voltar à colina a recomeça intacta. Guardar várias montanhas por slot fica para depois.
- O campo `gameMode` do `GameBootstrapper` mudou de string para enum: cenas antigas voltam para *Classic* (esperado).
- Não verificado: materiais criados via `Shader.Find` em builds standalone (usar os assets do wizard).
- `TextMeshPro` exige *Import TMP Essentials* na primeira abertura, senão a HUD fica sem fonte.
- Ilhas de voxels desconectadas ficam flutuando após destruição (sem física por design; avaliar "desmoronamento" visual na Fase 4).
- Raio de colliders: se o jogador correr muito rápido para longe da área com colliders, pode atravessar chunks distantes
  ainda sem collider (atualização a cada 0,25 s, raio 72) — baixo risco a 10 m/s.
- Pior rebuild de chunk ~4,7 ms (CPU de servidor) pode exceder o orçamento de 4 ms num frame isolado.
- O crescimento é limitado pelo espaço físico: a pegada da grade original mais 32 camadas acima. Na Billion
  Mountain isso cabe centenas de milhões de unidades extras. Fatores muito altos (ex.: 10×) param quando o espaço
  acaba, e `AddUnitsOperation.ProcessedUnits` informa quanto realmente entrou.
- Alterar parâmetros de geração invalida saves existentes da mesma montanha (detectado e avisado, não corrompe).

## Decisões arquiteturais
| Decisão | Motivo |
|---|---|
| Núcleo em assemblies sem `UnityEngine` | testável/CI sem Unity, reaproveitável, thread-safe por construção |
| Capacidade exata por voxel (`base` + resto nos primeiros) | contador de 1e9 exato com ~2,6M voxels visuais |
| Material original imutável + delta (bitset + parciais) | reconstrução trivial, save pequeno (42 KB após 105M) |
| Operações retomáveis com orçamento | eventos gigantes sem travar frames |
| Raycast de voxel em vez de física para minerar | precisão e independência de colliders |
| Colliders só perto do jogador | cook de MeshCollider é o custo dominante de rebuild |
| Atlas 32×2 + um material | um único material para a montanha, cores estilizadas, grama no topo sem textura |
| Localização própria por chaves (JSON) | testável fora da Unity; migração para Unity Localization é mecânica |
| Crescimento acima do inicial: permitido, configurável pelo streamer (padrão desligado) | decisão do usuário; camada `added` separada do material original mantém a reconstrução e o save simples |
| Formato de save JSON + blobs deflate base64 | legível, versionável, compacto |
| Melhorias globais (oficina) em vez de por ferramenta | trocar de ferramenta não "zera" o investimento; ritmo mais previsível |
| Progressão pertence ao slot do save | permite a campanha colina → bilhão levando o equipamento |
| Modo Streamer com regras próprias e saves separados | pedido do usuário: farmar bem em lives sem desequilibrar o Classic |
| Streamer Mode só existe no modo de jogo Streamer | Classic fica limpo; regras e API não afetam quem não faz live |
| Eventos de live são dados; ações só da lista branca via `IStreamerActionContext` | requisito de segurança: nada externo executa código |
| Limite por minuto agrupa em vez de descartar (ações escaláveis) | presentes são pagos pelos espectadores e não podem sumir; uma enxurrada vira poucas operações grandes |
| Config do streamer fora do save (`streamer.json`) | as regras valem para todos os saves e montanhas; o token nunca vai junto num save compartilhado |
| Moedas em `double` | valores chegam a centenas de bilhões; exatidão unitária não importa para economia (o contador da montanha continua `long` exato) |

## Dependências
Unity 6000.0 LTS · URP 17.0.x · Input System 1.11 · uGUI 2.0 (TMP) · Newtonsoft JSON (com.unity.nuget.newtonsoft-json 3.2.1) ·
Unity Test Framework · Burst/Collections/Mathematics (reservados para a Fase 6). Testes fora da Unity: .NET 8, NUnit 3.14, Newtonsoft 13.0.3.

## Resultados de testes
Ver TESTING.md — 106/106 (unidade + balanceamento + desempenho); compile-check OK; benchmarks de CPU registrados.
