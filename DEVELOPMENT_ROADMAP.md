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
- ⬜ `LocalApiServer` (HttpListener em 127.0.0.1, token, rate limit, validação), WebSocket de estado
- ⬜ `StreamerEventQueue` thread-safe + `EventDeduplicationService` (janela por eventId)
- ⬜ `StreamerRuleEngine` + `ActionRegistry` (Command Pattern, ≥10 ações)
- ⬜ Configuração de crescimento acima do inicial no painel do streamer (liga/desliga, teto, material)
- ⬜ Painel de regras (CRUD, duplicar, ativar), presets, import/export JSON, confirmação de reset total
- ⬜ Simulador de eventos (1 rosa, 100 rosas, 10.000 eventos, duplicado, desconexão)
- ⬜ Rankings de espectadores (com ocultar nomes/limpar/não persistir), notificações
- ⬜ Botão de emergência (pausar eventos, limpar fila, desligar API)
- ⬜ Overlay HTML local para OBS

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
