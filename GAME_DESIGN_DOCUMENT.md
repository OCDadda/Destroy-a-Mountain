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

## Progressão (Fase 2)
- **Campanha:** Training Hill (tutorial, ~25–45 min) → The Billion Mountain.
  - Ao concluir a colina, a tecla N viaja para a próxima montanha.
  - Moedas, ferramentas, oficina, pesquisa e mineradores vão junto: a progressão pertence ao save, não à montanha.
- **Começo lento, recompensas frequentes** (pedido do usuário em 2026-12-03):
  - primeiro upgrade em segundos;
  - picareta de pedra em ~3 min, ferro em ~11 min, primeiro drone em ~13 min, aço em ~20 min.
  - Depois disso sempre há algo para comprar: oficina, pesquisa ou mineradores.
- **Ferramentas** são compradas em ordem. Cada nível libera materiais mais duros e valiosos (ferro exige nível 2,
  diamante nível 5...). Acertar algo duro demais mostra "precisa de X".
- **Oficina:** melhorias globais por nível (dano, velocidade, valor de venda, crítico, sorte, área, automação).
- **Pesquisa:** 5 categorias (Mineração, Economia, Automação, Exploração, Engenharia) com pré-requisitos.
  - A Esteira Automática liga a venda automática.
  - O Turno da Noite liga o progresso offline: 50% da automação por até 8 h.
- **Automação:** 8 mineradores (drone → enxame de nanitas) cavam sozinhos num canteiro que passeia pela montanha.
  São números agregados, sem objeto por unidade.
- **Inventário:** os recursos minerados ficam na mochila até serem vendidos na loja (Tab), ou vão direto para moedas
  com a venda automática.

## Modos de jogo
- **Classic:** balanceamento de referência; a montanha nunca passa do tamanho inicial.
- **Streamer** (Fase 2: regras de economia; Fase 3: eventos reais da live). Feito para farmar com a live:
  - tudo que os espectadores destroem paga o streamer;
  - venda automática desde o início, ×3 moedas, ×2 automação, 500 moedas iniciais;
  - crescimento acima do inicial ligado (quanto mais o chat sabota, mais há para minerar);
  - saves separados do Classic e não conta conquistas.
- **Planejados:** Sandbox (não conta conquistas), Challenge, Endless.

## Montanhas
Arquitetura por dados (`MountainDefinition`). MVP: Training Hill (100.000) e The Billion Mountain (1e9).
Expansões: Rocky Hill, Iron, Frozen, Volcano, Crystal, Alien, The Final Mountain (1e12).

## Streamer Mode (Fase 3 — implementado, validação no Editor pendente)
- **Painel F2:** status, regras, segurança, teste e espectadores. **F8:** parada de emergência.
- **Faixas de presente** pelo valor virtual de UM presente: pequeno < 10, médio < 100, grande < 1.000,
  enorme < 10.000, mega ≥ 10.000.
- **Predefinição Equilibrado:**
  - presentes destroem 1.000 blocos por moeda da plataforma, com ação cada vez maior por faixa: destruir →
    explosão → laser → avalanche;
  - cada 100 curtidas destroem 1.000 blocos;
  - seguir dá ferramentas ×2 por 30 s; inscrição dá mineradores ×2 por 2 min;
  - compartilhar dá 15 s de renda; raid gera uma avalanche;
  - comandos: `!boom`, `!build`, `!hi`.
- **Limites:**
  - nenhuma ação passa de 5% da montanha;
  - no máximo 240 ações/min, e o excesso é agrupado numa só;
  - turbos chegam no máximo a ×10.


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
| Tempo | Marco |
|---|---|
| 5 min | primeiro bloco, primeiras melhorias, picareta de pedra |
| 30 min | colina concluída, ferro/aço, primeiros raros, automação |
| 2 h | picareta de diamante, mineradores médios |
| 5–20 h | martelo industrial, britadeira, automação avançada |
| 20–100 h | perto do fim da montanha de 1 bilhão (lasers e habilidades na Fase 5) |

Validado pelo simulador de balanceamento: tempos simulados em BALANCING.md, travados por testes.

## Acessibilidade
Desligar tremor de câmera, flashes e efeitos intensos (settings já existem: `cameraShake`, `flashes`,
`particleQuality`). Legendas/textos por chave de localização. Remapeamento de controles (Fase 4).
