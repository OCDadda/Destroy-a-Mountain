# Status do projeto

_Última atualização: 2026-12-02 — Fase 1 implementada; validação no Unity Editor pendente._

## Ambiente desta sessão
- **Unity não está instalado no ambiente do agente.** Nada foi executado no Editor; não há build gerada.
- Verificado aqui: `dotnet test tools/CoreTests` (46/46) e `dotnet build tools/UnityCompileCheck` (scripts runtime
  compilam contra UnityEngine 2021.3 + stubs dos pacotes). Scripts de Editor **não** foram compilados.
- Registry da Unity inacessível daqui: versões do `Packages/manifest.json` escolhidas para 6000.0 LTS sem verificação.

## Concluído (Fase 1)
- Núcleo puro: geração procedural determinística, contador exato de 1e9, destruição com resistência/transbordo,
  operações em massa retomáveis com orçamento, reconstrução (local, global, %, reset) limitada ao original,
  greedy meshing, raycast de voxel, snapshot delta comprimido, save atômico com checksum/backup/migração,
  localização en/pt-BR/es, medidor de taxa/ETA, catálogo de 13 materiais e 7 ferramentas.
- Camada Unity (escrita, compile-checked, **não testada no Editor**): bootstrapper, chunk manager com pool e colliders
  por proximidade, atlas de cores, ambiente estilizado, jogador FPS, câmeras (FP/cinematográfica/auto), ferramenta
  com modelo provisório e animação, partículas, contorno do alvo, HUD responsivo 16:9/9:16, save/autosave, painel dev,
  settings, wizard de setup e builds, interface de plataforma (Steam) offline.

## Em desenvolvimento
- Nada em andamento. Próximo passo é validar a Fase 1 no Editor.

## Próximas tarefas
1. **[Manual, Editor]** Abrir no Unity 6000.0, rodar o wizard, executar o checklist de TESTING.md, commitar `.meta`
   e `ProjectSettings/`. Corrigir erros de compilação de Editor/pacotes se houver.
2. Medir FPS/memória da Billion Mountain com o Profiler e registrar em TESTING.md.
3. Iniciar Fase 2: `InventoryService`, `EconomyService`, loja e desbloqueio de ferramentas.

## Bugs / riscos conhecidos
- Não verificado no Editor: wizard de URP (`UniversalRenderPipelineAsset.Create`), `activeInputHandler` via
  SerializedObject, materiais criados via `Shader.Find` em builds (usar os assets do wizard).
- `TextMeshPro` exige *Import TMP Essentials* na primeira abertura, senão a HUD fica sem fonte.
- Ilhas de voxels desconectadas ficam flutuando após destruição (sem física por design; avaliar "desmoronamento" visual na Fase 4).
- Raio de colliders: se o jogador correr muito rápido para longe da área com colliders, pode atravessar chunks distantes
  ainda sem collider (atualização a cada 0,25 s, raio 72) — baixo risco a 10 m/s.
- Pior rebuild de chunk ~4,7 ms (CPU de servidor) pode exceder o orçamento de 4 ms num frame isolado.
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
| Reconstrução nunca excede o original (por enquanto) | consistência visual; crescimento acima de 1e9 exige "camadas extras" — **decisão pendente** para a Fase 3 |
| Formato de save JSON + blobs deflate base64 | legível, versionável, compacto |

## Dependências
Unity 6000.0 LTS · URP 17.0.x · Input System 1.11 · uGUI 2.0 (TMP) · Newtonsoft JSON (com.unity.nuget.newtonsoft-json 3.2.1) ·
Unity Test Framework · Burst/Collections/Mathematics (reservados para a Fase 6). Testes fora da Unity: .NET 8, NUnit 3.14, Newtonsoft 13.0.3.

## Resultados de testes
Ver TESTING.md — 46/46 no núcleo; compile-check OK; benchmarks de CPU registrados.
