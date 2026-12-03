# AGENTS.md — regras permanentes de desenvolvimento

Leia este arquivo e o `PROJECT_STATUS.md` no início de toda sessão. Atualize ambos ao final.

## Verdade e verificação
- **Nunca afirme que algo compilou ou rodou no Unity se o Editor não foi executado.** O ambiente de agente
  normalmente não tem Unity. O que pode ser verificado sem Unity:
  - `dotnet test tools/CoreTests` — testes do núcleo puro (obrigatório passar antes de commitar).
  - `dotnet build tools/UnityCompileCheck` — compilação dos scripts runtime contra UnityEngine 2021.3 + stubs.
    Se usar uma API nova de pacote (TMP/uGUI/Input System), adicione-a em `tools/UnityCompileCheck/PackageStubs.cs`
    com a assinatura real do pacote. Scripts de `Editor/` não são checados — escreva com cuidado.
- Registre em `PROJECT_STATUS.md` tudo que depende de validação manual no Editor.

## Arquitetura (não quebrar)
- Lógica de jogo vai em assemblies **puros** (`noEngineReferences: true`): Core, Voxels, Mountain, Save, Gameplay,
  Localization, Streamer. Eles não podem referenciar `UnityEngine`. Unity só em `DAM.Runtime`/`DAM.Editor`.
- C# **9.0** (compilador do Unity 6). O `CoreTests.csproj` fixa `LangVersion 9.0` — não suba.
- Sem singletons globais novos: o `GameBootstrapper` é a raiz de composição; dependências são passadas explicitamente.
- **O contador da montanha só muda via `MountainWorld.RemoveAt/RestoreAt/RestoreWholeChunk`** (chamados por
  `DestructionService` e `VoxelOperation`s). Nunca altere `MountainState` diretamente. Invariante:
  `Remaining == Initial − TotalDestroyed + TotalRestored == Σ chunk.RemainingUnits`.
- Edições em massa passam pelo `VoxelOperationScheduler` com orçamento por frame. Nada de milhões de operações num frame.
- Nunca um GameObject por voxel. Nunca física por unidade destruída.
- Reconstrução (`RestoreUnitsOperation`) restaura apenas material original. **Crescimento acima do inicial**
  (decidido em 2026-12-02: permitido, configurável pelo streamer) só acontece via `MountainEditService.AddUnits`
  quando `GrowthSettings.AllowAboveInitial` está ligado, limitado por `MaxTotalFactor`. Voxels de crescimento
  ocupam só células que eram ar no original, ficam numa camada separada do chunk e somem ao serem destruídos
  (nunca são "reconstruídos"). Desligado por padrão (Classic nunca passa do inicial).
- Saves guardam seed + deltas por chunk, nunca a grade inteira. Mudou o formato? Incremente
  `GameSaveData.CurrentFormatVersion` e registre um passo no `SaveMigrator` + teste.
- Mudou a geração procedural (ruído, thresholds, formato)? Isso **invalida saves** da mesma montanha (o snapshot
  valida unidades). Trate como mudança de formato.
- Textos visíveis sempre por chave de localização; adicione a chave em **en, pt-BR e es** (há teste que exige paridade).
- Eventos externos (Fase 3) só executam ações de uma lista branca registrada; nunca código/comandos arbitrários.
- Ferramentas administrativas só em `UNITY_EDITOR || DEVELOPMENT_BUILD`.
- Sem credenciais, tokens, AppIDs reais no repositório.

## Processo
- Implementar por fases (ver `DEVELOPMENT_ROADMAP.md`); protótipo funcional antes de complexidade.
- Toda mudança: rodar testes, atualizar docs afetados, `CHANGELOG.md` e `PROJECT_STATUS.md`.
- Commits pequenos e descritivos; mensagens em inglês.
