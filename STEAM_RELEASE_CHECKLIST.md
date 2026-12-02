# Checklist de lançamento na Steam

> Nada aqui está configurado. Nenhum AppID, credencial ou depot existe no repositório — eles pertencem à conta
> Steamworks do desenvolvedor e devem ficar fora do Git.

## Conta e loja
- [ ] Conta Steamworks (taxa Steam Direct), dados fiscais/bancários
- [ ] App criado → AppID real (guardar só em config local/CI secreta; `steam_appid.txt` apenas em builds de teste, no `.gitignore`)
- [ ] Página da loja: cápsulas, screenshots 16:9, trailer (incluir trecho do Streamer Mode), descrição en/pt-BR/es
- [ ] Classificação etária / questionário de conteúdo; declarar uso de IA se aplicável
- [ ] Preço sugerido (hipótese): US$ 4,99–7,99 / R$ 19,99–29,99 — decisão final pendente
- [ ] Página "Coming Soon" ≥ 2 semanas antes; Next Fest opcional

## Integração técnica (Fase 6)
- [ ] Adicionar Steamworks.NET (ou Facepunch.Steamworks) em `Assets/Plugins/`
- [ ] Implementar `SteamPlatformServices : IPlatformServices` (achievements, stats, rich presence, nome do jogador)
- [ ] Mapear `AchievementManager` → Steam Achievements (Sandbox não desbloqueia)
- [ ] Steam Cloud via **Auto-Cloud** apontando para `%USERPROFILE%/AppData/LocalLow/<company>/<product>/saves/*.json`
- [ ] Rich Presence: montanha atual, % concluída, modo
- [ ] Overlay: pausar input quando aberto (`GameOverlayActivated_t`)
- [ ] Steam Input / suporte a controle; testar Steam Deck (verificado: texto legível, sem teclado obrigatório)
- [ ] O jogo continua funcionando sem Steam (build DRM-free/dev usa `OfflinePlatformServices`)

## Build e distribuição
- [ ] Build Release Windows x64 (`Destroy a Mountain ▸ Build ▸ Windows (Release)`) sem `DEVELOPMENT_BUILD` (painel dev removido)
- [ ] Depots + SteamPipe (`steamcmd` + `app_build.vdf`), branches `default` e `beta`
- [ ] Linux build + testes de Proton/Deck
- [ ] Teste de instalação limpa, primeira execução, saves em pasta nova, desinstalação
- [ ] Soak test 24 h no Auto Stream Mode (memória estável, sem crash)
- [ ] Licenças de terceiros (pacotes Unity, fontes, sons) documentadas em Créditos
- [ ] Política de privacidade (Streamer Mode: dados mínimos, opção de não persistir nomes)
