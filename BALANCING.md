# Balanceamento

Todos os valores são **pontos de partida** editáveis (ScriptableObjects gerados pelo wizard ou
`MaterialCatalog.CreateDefault` / `ToolCatalog.CreateDefault`). Validação real via simulação na Fase 2.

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

## Ferramentas (Fase 1)
| Tier | Ferramenta | Dano | Golpes/s | Dano/s | Unid./s (Billion, res. 3,04) | Preço (Fase 2) |
|---:|---|---:|---:|---:|---:|---:|
| 1 | Picareta de madeira | 1 | 2,75 | 2,75 | 0,9 | 0 |
| 2 | Picareta de pedra | 5 | 3,00 | 15 | 4,9 | 150 |
| 3 | Picareta de ferro | 25 | 3,25 | 81 | 26,7 | 2.500 |
| 4 | Picareta de aço | 100 | 3,50 | 350 | 115 | 40.000 |
| 5 | Picareta de diamante | 500 | 3,75 | 1.875 | 617 | 750.000 |
| 6 | Martelo industrial | 2.500 | 1,2 | 3.000 | 987 | 12.000.000 |
| 7 | Britadeira (contínua) | 5.000/s | — | 5.000 | 1.644 | 60.000.000 |

### Leitura
- Só com ferramentas manuais, a Billion Mountain levaria ~7 dias contínuos com a britadeira e ~19 dias com a
  picareta de diamante → **automação, multiplicadores e habilidades são obrigatórios** (intencional, alinhado à meta
  de 20–100 h).
- Training Hill (100k unidades, ~1,94 unid./voxel): ~1 h com picareta de ferro, ~15 min com aço. Com madeira seriam
  ~30 h — a economia da Fase 2 precisa liberar a picareta de pedra nos primeiros minutos (150 moedas ≈ 75 voxels de terra).

## Pendências de balanceamento
- Preços e multiplicadores de melhorias (Fase 2) — simulador headless em `DAM.Gameplay` para estimar tempo por fase.
- Curva de mineradores automáticos e custo de energia.
- Requisito de tier por material (`RequiredToolTier`, ainda não aplicado).
- Capacidade de "bloco" por voxel em montanhas maiores (Frozen 2,5B+): ajustar grade para manter ~300–1.000 unid./voxel.
