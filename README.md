# Destroy a Mountain

> **Uma montanha. Um bilhão de blocos. Uma picareta.**

Jogo incremental 3D (Unity 6 + URP) sobre destruir uma montanha de **1.000.000.000** de unidades de material,
com um **Streamer Mode** em que espectadores de lives ajudam ou atrapalham o progresso.

Estado atual: **Fase 3 — Streamer Mode** (Fases 1–2 validadas no Editor) (veja [PROJECT_STATUS.md](PROJECT_STATUS.md)).

## Requisitos

| Item | Versão |
|---|---|
| Unity | **6000.0 LTS** (projeto marcado com `6000.0.85f2`, o patch LTS atual no Unity Hub) |
| Render pipeline | URP 17.0.x |
| Pacotes | Input System, uGUI/TextMeshPro, Newtonsoft JSON, Test Framework (ver `Packages/manifest.json`) |
| Opcional | .NET 8 SDK — roda os testes do núcleo sem Unity |

> As versões em `Packages/manifest.json` não puderam ser verificadas contra o registry da Unity no ambiente onde foram
> escritas. Se o Package Manager reclamar, aceite a versão sugerida pelo Editor para o seu patch 6000.0.x.

## Primeira execução (Unity Editor)

1. Abra a pasta do repositório no **Unity Hub** → *Add project from disk* → abra com Unity 6000.0.x.
2. Quando o TextMeshPro pedir, clique em **Import TMP Essentials**.
3. Menu **Destroy a Mountain ▸ Setup Project (URP + Main Scene)**. Ele cria/atribui o URP Asset, materiais,
   assets de dados (materiais, montanhas, ferramentas) e a cena `Assets/_Project/Scenes/Main.unity`.
4. Se aparecer o aviso de *Active Input Handling*, **reinicie o Editor**.
5. Abra `Main.unity` e aperte **Play**.
6. Faça commit dos arquivos `.meta` e `ProjectSettings/` gerados (GUIDs estáveis para todos).

Campanha: o jogo começa na Training Hill. Ao concluí-la, a tecla **N** leva à The Billion Mountain com moedas,
ferramentas, melhorias e mineradores. Para forçar uma montanha: no objeto `GameBootstrapper`, mude **Start Mountain**
para *Billion Mountain* (ou rode a build com `-mountain billion_mountain`).

Modo de jogo: no mesmo objeto, **Game Mode** = *Classic* ou *Streamer* (ou `-mode streamer`). Cada modo tem saves
separados. O Streamer é ajustado para lives: tudo que os espectadores destroem paga o streamer, a venda é automática
e a renda é maior (detalhes em BALANCING.md).

Modo Streamer: **F2** abre o painel do streamer.
- Escolha uma predefinição de regras (Equilibrado, Destruição, Sabotagem, Caos ou Cooperativo) e ajuste as regras.
- Teste com espectadores de mentira na aba *Testar*.
- Para a live de verdade, ligue a API local e cole o link do overlay no OBS como *Fonte de navegador*.
- Bots e conectores enviam os eventos para a API ([API_DOCUMENTATION.md](API_DOCUMENTATION.md)).
- **F8** é a parada de emergência.

Atualizou o projeto e o balanceamento mudou? Rode **Destroy a Mountain ▸ Setup Project** de novo: ele atualiza os
assets de materiais/ferramentas (até lá o jogo usa os valores padrão do código e avisa no Console).

## Controles

| Ação | Teclado/Mouse | Controle |
|---|---|---|
| Mover / correr / pular | WASD / Shift / Espaço | Analógico esq. / L3 / A |
| Minerar | Botão esquerdo (clique também captura o cursor) | RT |
| Trocar ferramenta | 1–9, Q/E | LB/RB |
| Loja (ferramentas, oficina, automação, pesquisa, inventário) | Tab ou B | Y |
| Viajar para a próxima montanha (após concluir a atual) | N | — |
| Painel do streamer (modo Streamer) | F2 | — |
| Parada de emergência dos eventos de live / retomar | F8 | — |
| Alternar câmera (1ª pessoa → cinematográfica → automática) | C | Select |
| Salvar / carregar | F5 / F9 | — |
| Liberar cursor | Esc | Start |
| Painel de desenvolvimento (só Editor/Development Build) | F1 | — |

## Testes sem Unity

O núcleo do jogo (voxels, montanha, contador, destruição/reconstrução, saves, localização) é C# puro e roda fora da Unity:

```bash
dotnet test tools/CoreTests
```

Os mesmos arquivos de teste rodam no **Unity Test Runner** (EditMode). Há também um check de compilação dos
scripts Unity contra os assemblies do UnityEngine (não substitui o Editor):

```bash
dotnet build tools/UnityCompileCheck
```

## Estrutura

```text
Assets/_Project/
  Scripts/
    Core/          DAM.Core         (puro)  matemática segura, RNG determinístico, ruído, EventBus, formatação
    Voxels/        DAM.Voxels       (puro)  chunks, mundo, greedy meshing, raycast de voxel
    Mountain/      DAM.Mountain     (puro)  geração procedural, contador exato, destruição, reconstrução, snapshot
    Save/          DAM.Save         (puro)  formato versionado, checksum, escrita atômica, backup, migração
    Gameplay/      DAM.Gameplay     (puro)  ferramentas, medidor de taxa/ETA
    Localization/  DAM.Localization (puro)  tabelas por chave (en, pt-BR, es)
    Streamer/      DAM.Streamer     (puro)  eventos de live, regras, ações (lista branca), limites, presets
    Integrations/  (DAM.Runtime)    API local, StreamerController, overlay OBS
    Bootstrap/ World/ Player/ Tools/ Mining/ UI/ Settings/ Steam/   DAM.Runtime (Unity)
    Editor/        DAM.Editor       wizard de setup, builds
  Resources/Localization/  en.json, pt-BR.json, es.json
  Tests/EditMode/          testes NUnit
tools/CoreTests            harness dotnet dos testes
tools/UnityCompileCheck    check de compilação sem Editor
```

## Documentação

[GDD](GAME_DESIGN_DOCUMENT.md) · [Arquitetura](TECHNICAL_ARCHITECTURE.md) · [Roadmap](DEVELOPMENT_ROADMAP.md) ·
[Status](PROJECT_STATUS.md) · [Changelog](CHANGELOG.md) · [API](API_DOCUMENTATION.md) · [Balanceamento](BALANCING.md) ·
[Testes](TESTING.md) · [Checklist Steam](STEAM_RELEASE_CHECKLIST.md) · [Regras para agentes](AGENTS.md)
