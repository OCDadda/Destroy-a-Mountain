# Game Design Document — Destroy a Mountain

**Pitch:** Uma montanha. Um bilhão de blocos. Uma picareta.
**Gênero:** incremental / idle 3D com destruição voxel. **Plataforma:** PC (Windows 10/11), depois Linux/Steam Deck.
**Público:** jogadores de incrementais e criadores de conteúdo com lives interativas.
**Modelo:** compra única, Streamer Mode incluído, sem anúncios, sem microtransações obrigatórias, sem
conversão de moeda virtual em dinheiro real.

## Pilares
1. **Progresso sempre visível** — todo número que muda corresponde a algo que muda na montanha.
2. **Satisfação tátil** — impacto, partículas, tremor, som; cada golpe responde.
3. **Crescimento exponencial controlado** — de 1 unidade por golpe a lasers orbitais.
4. **Feito para lives** — legível em 16:9 e 9:16, roda sozinho por horas, espectadores interferem com segurança.

## Loop principal
Destruir → coletar recursos → ganhar Mountain Coins → comprar melhorias/ferramentas → destruir mais rápido →
automatizar → descobrir materiais raros → tecnologias avançadas → montanha concluída → Prestige (opcional).

## Modelo de unidades (decisão da Fase 1)
- A montanha é medida em **unidades** (o "bloco" do contador). A Billion Mountain tem 1e9 unidades distribuídas
  exatamente em ~2,6 milhões de voxels visuais (~381 por voxel).
- **Dano:** remover 1 unidade custa `Resistência` pontos de dano (terra 1, pedra 2, ... núcleo 250). Frações
  acumulam entre golpes. Dano excedente de um voxel destruído transborda para vizinhos (raio da ferramenta).
- Um voxel só some quando todas as suas unidades são removidas; até lá, o dano parcial é mostrado no alvo.

## Materiais
13 materiais (terra → núcleo energético) com raridade, resistência, valor, cor e profundidade mínima.
Raros (prata+) disparam notificação "Achado raro". Valores em BALANCING.md; editáveis via ScriptableObject.

## Ferramentas
Progressão de 17 níveis (picareta de madeira → buraco negro artificial). Fase 1 implementa o sistema e 7 definições
(5 picaretas + martelo industrial + britadeira contínua). Habilidades com cooldown (laser orbital, buraco negro) e
área são da Fase 2/5. Nenhuma ferramenta sozinha deve concluir o jogo (custos e cooldowns crescentes).

## Câmeras
Primeira pessoa; **Cinematográfica** (órbita lenta); **Auto Stream** (alterna planos a cada ~14 s e pode focar
eventos). Trocar de câmera nunca remove o controle permanentemente.

## Modos de jogo (planejados)
Classic · Streamer · Sandbox (não conta conquistas) · Challenge · Endless. Fase 1 roda Classic.

## Montanhas
Arquitetura por dados (`MountainDefinition`). MVP: Training Hill (100.000) e The Billion Mountain (1e9).
Expansões: Rocky Hill, Iron, Frozen, Volcano, Crystal, Alien, The Final Mountain (1e12).

## Streamer Mode (Fase 3)
Eventos de plataformas (gift, comentário/comando, like, follow) chegam por adaptadores externos/HTTP local,
passam por regras configuráveis pelo streamer (ajuda/atrapalha, intensidade, cooldown, prioridade, limites) e
executam ações de uma lista branca (DESTROY_BLOCKS, ADD_BLOCKS, TRIGGER_AVALANCHE, ACTIVATE_LASER...).
Presets: equilibrado, destruição, sabotagem, caos, cooperativo, automático, personalizado. Reconstrução total exige
confirmação explícita na configuração. Rankings de espectadores com opção de ocultar nomes e não persistir.
**Crescimento acima do tamanho original:** permitido, configurável pelo streamer (liga/desliga + teto, ex.: até 2×).
"Adicionar blocos" primeiro reconstrói o que foi destruído e, se permitido, faz a montanha crescer com voxels
novos sobre a superfície. Desligado no Classic.
Valores de moedas de presentes são presets de demonstração, nunca preços oficiais de plataforma.

## Experiência alvo de progressão
5 min: primeiro bloco, primeira melhoria · 30 min: ferramentas melhores, primeiros raros, automação ·
2 h: equipamentos industriais · 5–20 h: automação avançada · 20–100 h: lasers, perto do fim.
Duração configurável e validada por simulação de balanceamento (Fase 2).

## Acessibilidade
Desligar tremor de câmera, flashes e efeitos intensos (settings já existem: `cameraShake`, `flashes`,
`particleQuality`). Legendas/textos por chave de localização. Remapeamento de controles (Fase 4).
