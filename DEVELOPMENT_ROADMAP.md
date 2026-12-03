# Roadmap

Legenda: ✅ feito (código + testes) · 🟡 feito, validação no Editor pendente · ⬜ não iniciado

## Fase 1 — Fundação e protótipo
- ✅ Estrutura de pastas, assembly definitions, harness de testes fora da Unity
- 🟡 Unity 6 + URP (manifest, wizard que cria URP Asset/materiais/cena)
- 🟡 Cena principal (gerada pelo wizard; bootstrapper monta tudo em código)
- 🟡 Movimentação em 1ª pessoa (andar, correr, pular, auto-step de voxel), Input System + fallback legado
- 🟡 Câmeras: 1ª pessoa, cinematográfica, automática de live
- ✅ Montanha procedural por seed, chunks 32³, materiais por camada e veios
- ✅ Contador exato (1e9 unidades) com invariante verificada
- ✅ Destruição (golpe, resistência, transbordo) · 🟡 visual
- ✅ Reconstrução local/global/% /reset com orçamento por frame · 🟡 visual
- ✅ Greedy meshing · 🟡 upload de mesh/colliders sob demanda
- 🟡 Picareta básica (+ 6 ferramentas de teste), modelo provisório com animação de golpe, partículas
- 🟡 HUD (contador animado, %, barra, stats, ETA, último evento, notificações, layout horizontal/vertical)
- ✅ Crescimento acima do inicial (configurável, teto, save v2) · 🟡 visual/painel F1
- ✅ Save versionado (checksum, atômico, backup, migração) · 🟡 autosave/F5/F9 no jogo
- ✅ Localização en/pt-BR/es
- 🟡 Painel de desenvolvimento (F1)

## Fase 2 — Economia e progressão
- ✅ Inventário de recursos por material e venda (manual ou automática) · 🟡 aba Inventário da loja
- ✅ Mountain Coins (`ProgressionService`), compra de ferramentas em ordem de nível · 🟡 loja (Tab)
- ✅ Melhorias da oficina (dano, velocidade, área, crítico, sorte, venda, automação), globais para todas as ferramentas
- ✅ Árvore de pesquisa (5 categorias, 21 nós, pré-requisitos) · 🟡 aba Pesquisa
- ✅ Mineração automática (8 mineradores agregados → `AutomationDriver` com orçamento) · 🟡 visual na montanha
- ✅ Progresso offline (pesquisa "Turno da Noite") · 🟡 aviso no carregamento
- ✅ Simulador headless de balanceamento + metas de ritmo travadas em testes
- ✅ Requisito de nível de ferramenta por material · 🟡 aviso "precisa de X" no HUD
- ✅ Modos Classic e Streamer (regras de economia próprias, saves separados)
- ✅ Campanha: Training Hill → The Billion Mountain com progressão levada junto (tecla N) · 🟡
- ✅ Save formato v2 com bloco de progressão e migração v1→v2

## Fase 3 — Streamer Mode
- ✅ `StreamerEventQueue` thread-safe e limitada + `EventDeduplicator` (janela por id, memória limitada)
- ✅ `StreamerRuleEngine` + `ActionRegistry` (Command Pattern, 14 ações), recargas, limite por minuto com agrupamento
- ✅ Turbos/sabotagens temporários (`BuffTracker`) ligados à progressão
- ✅ 5 predefinições (equilibrado, destruição, sabotagem, caos, cooperativo) + personalizado
- ✅ Config JSON saneada, import/export sem segredo, confirmação explícita para reset total
- ✅ Simulador de eventos (1, 100, 10.000, duplicado, curtidas, raid, comandos)
- ✅ Ranking de espectadores (só em memória, ocultar nomes, limpar)
- ✅ `LocalApiServer` (127.0.0.1, token, rate limit, Host, limites) · 🟡 validação no Windows
- 🟡 Painel do streamer F2 (status, regras com CRUD, segurança, teste, espectadores) — IMGUI funcional
- 🟡 Parada de emergência (F8): pausa, limpa fila, remove turbos, desliga API
- 🟡 Overlay HTML para OBS (`/overlay`, polling de `/api/v1/state`)
- ✅ Crescimento acima do inicial configurável no painel (liga/desliga, teto)
- ⬜ WebSocket de estado (o overlay usa polling de 0,7 s por enquanto)
- ⬜ Adaptadores prontos por plataforma (fora do jogo; dependem de APIs oficiais e termos de cada plataforma)

## Fase 4 — Polimento visual
- ⬜ Modelos 3D das ferramentas, animações, sons (SFX por material), música
- ⬜ VFX especiais (laser orbital, avalanche, reconstrução, buraco negro), cinemáticas opcionais
- ⬜ Interface comercial, configuração de layout de live (posição, fonte, transparência, cores)
- ⬜ Menu principal com montanha animada, menu de configurações completo, remapeamento

## Fase 5 — Conteúdo e retenção
- ⬜ Ferramentas 8–17, máquinas, conquistas, missões, prestígio, modos Challenge/Endless/Sandbox, novas montanhas

## Fase 6 — Otimização e publicação
- ⬜ LOD de chunks distantes, meshing em Jobs/Burst, profiling, soak de 24 h
- ⬜ Steamworks.NET (achievements, cloud, rich presence), builds, localização completa, lançamento
