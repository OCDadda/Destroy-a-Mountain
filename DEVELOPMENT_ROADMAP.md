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
- ⬜ Inventário de recursos por material e venda
- ⬜ Mountain Coins (`EconomyService`), loja, compra/desbloqueio de ferramentas
- ⬜ Melhorias por ferramenta (poder, velocidade, área, crítico, sorte, multiplicador)
- ⬜ Árvore de tecnologias (5 categorias) — dados + UI básica
- ⬜ Mineração automática básica (mineradores agregados, sem um GameObject por unidade)
- ⬜ Simulador headless de balanceamento (tempo até cada marco)
- ⬜ Requisito de tier por material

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
