# Balanceamento

Todos os valores são **pontos de partida** editáveis:
- materiais e ferramentas: ScriptableObjects gerados pelo wizard, ou `MaterialCatalog` / `ToolCatalog`;
- oficina, pesquisa e mineradores: `ProgressionCatalog`.

O ritmo é validado pelo simulador headless (seção "Ritmo").

## Fórmulas
- **Unidades removidas por golpe** = `⌊(dano + resto) / resistência⌋`; o resto fracionário fica para o próximo golpe.
- **Transbordo:** dano que sobra após destruir o voxel alvo segue para vizinhos (ordem de distância) até `SpillRadius`.
- **Taxa de mineração exibida** = média móvel de 5 s das unidades removidas pelo jogador.
- **ETA** = `restante / (taxa de destruição − taxa de reconstrução)` (janela de 10 s), exibido como *estimativa*;
  `--` quando o saldo é ≤ 0.

## Materiais
Distribuição medida na Billion Mountain (seed 1.000.000.007, 2.624.636 voxels). Thresholds calibrados pelos quantis
do ruído de valor 3D (P(n > t)).

| Id | Material | Raridade | Resist. | Moedas/unid. | Prof. mín. | Threshold | % voxels |
|---:|---|---|---:|---:|---:|---:|---:|
| 1 | Terra (topo = grama) | Comum | 1 | 1 | — | camada | 5,82 |
| 2 | Areia | Comum | 1 | 1 | — | camada | 1,97 |
| 3 | Pedra | Comum | 2 | 2 | — | base | 73,75 |
| 4 | Carvão | Incomum | 3 | 5 | 2 | 0,58 | 7,13 |
| 5 | Ferro | Incomum | 5 | 10 | 4 | 0,66 | 4,26 |
| 6 | Cobre | Incomum | 6 | 14 | 5 | 0,69 | 3,00 |
| 7 | Prata | Raro | 8 | 30 | 8 | 0,78 | 1,61 |
| 8 | Ouro | Raro | 12 | 60 | 10 | 0,82 | 0,98 |
| 9 | Cristal | Muito raro | 20 | 150 | 14 | 0,87 | 0,43 |
| 10 | Diamante | Épico | 35 | 400 | 18 | 0,915 | 0,16 |
| 11 | Obsidiana | Épico | 50 | 300 | 24 | 0,80 (escala 0,09) | 0,86 |
| 12 | Material extraterrestre | Lendário | 100 | 2.000 | 30 | 0,95 | 0,035 |
| 13 | Núcleo energético | Mítico | 250 | 10.000 | 36 | 0,975 | 0,011 |

Resistência média ponderada da Billion Mountain: **3,04**.

## Nível de ferramenta por material (Fase 2)
Uma ferramenta só danifica materiais com `RequiredToolTier ≤ Tier` dela. O alvo fica com contorno cinza e o HUD
mostra "precisa de X". O transbordo pula materiais duros demais. Os mineradores automáticos ignoram o nível.

| Nível mínimo | Materiais |
|---:|---|
| 0–1 | Terra, Areia, Pedra, Carvão |
| 2 | Ferro, Cobre |
| 3 | Prata, Ouro |
| 4 | Cristal |
| 5 | Diamante, Obsidiana |
| 6 | Material extraterrestre |
| 7 | Núcleo energético |

## Ferramentas (Fase 2)
As ferramentas são compradas **em ordem**: o nível N exige o N−1.

| Tier | Ferramenta | Dano | Golpes/s | Área | Preço |
|---:|---|---:|---:|---:|---:|
| 1 | Picareta de madeira | 1 | 2,75 | 1 | 0 |
| 2 | Picareta de pedra | 4 | 3,00 | 1 | 400 |
| 3 | Picareta de ferro | 15 | 3,25 | 2 | 6.000 |
| 4 | Picareta de aço | 60 | 3,50 | 2 | 90.000 |
| 5 | Picareta de diamante | 250 | 3,75 | 3 | 10.000.000 |
| 6 | Martelo industrial | 800 | 1,2 | 4 | 150.000.000 |
| 7 | Britadeira (contínua) | 2.000/s | — | 3 | 3.000.000.000 |

## Economia
- **Recursos por unidade** = `Yield × (RareYield se o material é Incomum+) × recompensa da fonte`.
  - A recompensa da fonte vem do modo: Player, Automação e, no Streamer, Espectadores/Eventos. Debug nunca paga.
- **Moedas** = recursos × `CoinValuePerUnit` × `CoinValue`.
  - Sem venda automática, os recursos ficam no inventário até serem vendidos na loja.
  - A pesquisa *Esteira Automática* (600 moedas) liga a venda automática.
- **Dano efetivo** = dano da ferramenta × `Damage`; golpes/s × `SwingSpeed`.
  - Crítico: chance `CritChance`, multiplicador `CritMultiplier` (base 2×).
  - Ferramentas contínuas usam o fator médio de crítico.
- **Área** = área da ferramenta + `Area`, limitada a 8.
- **Fórmula dos atributos** = `(base + Σ somas) × Π multiplicadores`. É recalculada do zero a cada compra, então
  carregar um save reproduz os mesmos números.

### Oficina (melhorias globais, valem para todas as ferramentas)
| Melhoria | Efeito por nível | Custo base | Crescimento | Máx. | Requisito |
|---|---|---:|---:|---:|---|
| Afiação | +10% dano | 30 | ×1,6 | 50 | — |
| Pegada Firme | +5% golpes/s | 120 | ×1,9 | 15 | — |
| Pechincha | +5% valor de venda | 200 | ×1,6 | 40 | — |
| Golpes Precisos | +2% chance de crítico | 1.500 | ×1,7 | 25 | ferramenta nível 2 |
| Sorte de Garimpeiro | +5% recursos raros | 2.500 | ×1,65 | 40 | ferramenta nível 2 |
| Onda de Choque | +1 área | 25.000 | ×14 | 4 | ferramenta nível 3 |
| Overclock | +5% automação | 3.000 | ×1,6 | 60 | 1 minerador |

### Pesquisa (5 categorias, compra única, com pré-requisitos)
| Categoria | Nós (custo → efeito) |
|---|---|
| Mineração | Técnica 1,5K → ×1,5 dano · Ligas 2M → ×1,5 · Pontos Fracos 50M → +100% crítico · Metalurgia 5B → ×1,5 · Fio Molecular 500B → ×2 |
| Economia | Esteira 600 → venda automática · Contratos 60K → ×1,25 venda · Bolsa 500M → ×1,5 · Mercado Global 200B → ×2 |
| Automação | Logística 30K → ×1,5 · Turno da Noite 150K → 50% offline até 8 h · Linha de Montagem 100M → −25% preço · Brocas 3B → ×2 · Frota 300B → ×2 |
| Exploração | Faro 15K → +50% raros · Geologia 15M → ×1,25 recursos · Scanner 10B → +100% raros |
| Engenharia | Cabo 4K → ×1,15 golpes/s · Desconto 500K → −20% ferramentas · Cargas Sísmicas 200M → +1 área · Hidráulica 20B → ×1,25 golpes/s |

### Mineradores automáticos (agregados; preço × 1,15 a cada unidade)
O dano por segundo vira unidades/s dividindo pela **resistência média da montanha**: Billion 3,04, Training Hill ~1,9.

| Minerador | Dano/s | Preço base | Requisito |
|---|---:|---:|---|
| Drone Escavador | 0,5 | 250 | nível 1 |
| Equipe de Vagonetes | 3 | 10.000 | nível 2 |
| Plataforma de Perfuração | 18 | 400.000 | nível 3 |
| Escavadeira | 110 | 16M | nível 4 |
| Tatuzão | 650 | 640M | nível 5 |
| Mecha Minerador | 4.000 | 12B | nível 6 |
| Broca Orbital | 24.000 | 1T | nível 7 |
| Enxame de Nanitas | 150.000 | 40T | nível 7 |

## Modos de jogo
| Regra | Classic | Streamer |
|---|---:|---:|
| Multiplicador de moedas | ×1 | ×3 |
| Multiplicador de automação | ×1 | ×2 |
| Venda automática desde o início | não | sim |
| Moedas iniciais | 0 | 500 |
| Destruição por espectadores/eventos paga | não | sim (100%) |
| Crescimento acima do inicial | nunca | ligado (painel na Fase 3) |
| Conta conquistas | sim | não |

No Streamer, quando o chat **adiciona** blocos, a montanha tem mais o que minerar, e isso vira mais moedas.

## Ritmo (simulador headless)
`ProgressionSimulator` modela um jogador que:
- minera 75% do tempo, da superfície para dentro (camadas medidas da montanha real);
- vende tudo;
- sempre compra o item com melhor relação "tempo para juntar + retorno".

O simulador joga **melhor que um humano**: tempos reais devem ser ~1,5–2× maiores. As metas são verificadas por
`BalanceSimulationTests` (`dotnet test tools/CoreTests --filter Category=Balance`).

**Classic — Training Hill (tutorial):**

| Momento | Simulado | Meta (teste) |
|---|---:|---:|
| 1ª compra (Afiação) | 16 s | 10 s – 1m30 |
| Picareta de pedra | 3m12 | 1m30 – 6 min |
| Picareta de ferro | 10m54 | 5 – 20 min |
| 1º drone | 12m56 | 3 – 20 min |
| Picareta de aço | 20m18 | — |
| Montanha concluída | **25m28** | 15 – 45 min |

**Classic — The Billion Mountain, com o equipamento trazido da colina:**

| Momento | Simulado |
|---|---:|
| Picareta de diamante | 1h00 |
| 10% | 2h44 |
| Martelo industrial | 5h04 |
| 25% | 6h09 |
| Britadeira | 7h36 |
| 50% | 9h48 |
| 75% | 11h57 |
| Concluída | **13h45** |

- Meta do teste: 8–40 h simuladas, o que dá ~20–30 h para um jogador real.
- No fim: ~133K dano/s do jogador, ~69K dano/s de automação, ~98 bilhões de moedas ganhas no total.

**Streamer — The Billion Mountain do zero (sem ajuda do chat):**

| Momento | Simulado |
|---|---:|
| 1º drone | 20 s |
| Picareta de aço | 5m20 |
| Picareta de diamante | 26m30 |
| 25% | 3h49 |
| Concluída | **7h01** |

- Meta do teste: 3–15 h, ou seja, algumas lives.
- Os espectadores aceleram isso, e cada bloco que eles destroem também paga.

### Como ajustar
1. Edite os valores em `ProgressionCatalog` / `ToolCatalog` / `MaterialCatalog`, ou nos ScriptableObjects.
2. Rode `dotnet test tools/CoreTests --filter Category=Balance --logger "console;verbosity=detailed"` e leia a linha do
   tempo impressa.
3. Ajuste até as metas passarem.
4. Mudou ferramentas ou materiais padrão? Incremente `MaterialDatabase.CurrentDefaultsVersion`, para o wizard
   regenerar os assets.

## Pendências de balanceamento
- Validar os tempos com jogadores reais (telemetria local opcional na Fase 5).
- Ferramentas 8–17 e habilidades com recarga (laser orbital, buraco negro) — Fase 5.
- Prestige (Fase 5): moeda de prestígio pelo total de moedas ganhas.
- Montanhas maiores (Frozen 2,5B+): ajustar a grade para ~300–1.000 unid./voxel e estender os preços.
