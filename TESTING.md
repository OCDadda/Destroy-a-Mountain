# Testes

## Como rodar
| O quê | Comando | Precisa de Unity? |
|---|---|---|
| Testes do núcleo (57) | `dotnet test tools/CoreTests` | Não (.NET 8 SDK) |
| Só rápidos | `dotnet test tools/CoreTests --filter "Category!=Slow&Category!=Performance"` | Não |
| Benchmarks de CPU | `dotnet test tools/CoreTests --filter Category=Performance --logger "console;verbosity=detailed"` | Não |
| Check de compilação dos scripts Unity | `dotnet build tools/UnityCompileCheck` | Não (não substitui o Editor) |
| Mesmos testes no Editor | Window ▸ General ▸ Test Runner ▸ EditMode ▸ Run All | Sim |

## Cobertura atual (EditMode/NUnit)
| Área | Testes |
|---|---|
| Matemática segura / RNG | saturação de add/sub/mul, `MulFactor` com NaN, RNG reproduzível |
| Contagem exata de unidades | 100k, 123.457, 999.999, 7,7 bilhões; Billion Mountain soma exatamente 1e9; rejeita T < N |
| Determinismo | geração paralela == sequencial, chunk a chunk |
| Chunk | distribuição do resto, dano parcial, destruir/restaurar, não restaura ar, DestroyAll/RestoreAll |
| Destruição | golpe reduz contador; resistência com resto fracionário; transbordo; acertar ar não faz nada |
| Operações em massa | remoção exata fatiada em ticks; remover além do total para em 0; reconstrução nunca excede o original; restauração parcial exata; 10% e reset; cratera local reconstruída; fila cheia rejeita |
| Consistência contador × voxels | `ValidateConsistency(deep)` ao fim de todos os testes acima |
| Meshing | voxel isolado = 6 faces; laje 32×32 = 6 quads (greedy); materiais diferentes não mesclam; buraco abre faces; winding correto em toda a montanha |
| Raycast de voxel | acerto, normal da face, distância, alcance |
| Save | snapshot ida-e-volta exato; snapshot de outra montanha rejeitado; contador adulterado rejeitado; checksum detecta corrupção e truncamento; `.bak` recupera; ambos corrompidos → Corrupted; migração v1→v2; versão futura rejeitada |
| Crescimento | desligado não passa do inicial; reconstrói buracos antes de crescer; teto respeitado; chunks acima da grade criados sob demanda; voxel de crescimento destruído some e não volta no reset; RestoreAll mantém o crescimento; mesh em chunk sem sólidos originais; voxel parcial exato; snapshot ida-e-volta com crescimento; payload v1 ainda carrega |
| Localização | mesmas chaves em en/pt-BR/es; todo material/ferramenta/montanha traduzido; fallback; formatação pt-BR |
| Gameplay | média móvel e reset após pausa; ETA com estagnação; progressão monotônica das ferramentas; formatação numérica |

## Resultados registrados
**2026-12-02 — container Linux, Intel Xeon 2,1 GHz, 4 vCPU, .NET 8 (não é o hardware de referência):**
- `dotnet test tools/CoreTests`: **46 passed, 0 failed** (~4 s).
- `dotnet build tools/UnityCompileCheck` com `ENABLE_INPUT_SYSTEM;UNITY_EDITOR`, `DEVELOPMENT_BUILD` e sem defines: **sucesso**.
- Benchmarks (CPU, sem render):

| Medida | Resultado |
|---|---|
| Gerar Billion Mountain (paralelo) | ~1,07 s, 2.624.636 voxels, 171 chunks não vazios |
| Greedy meshing de todos os chunks | 404 ms total, 2,36 ms média, 4,69 ms pior chunk, 79.266 quads (~11 MB vertex+index) |
| Remover 5M unidades (orçamento 25k voxels/frame) | 2 frames, pior tick 4,05 ms |
| Snapshot após ~105M destruídos | 81 chunks, captura 12 ms, serialização 18 ms, arquivo 42 KB |

**2026-12-03 — mesmo container:** 57 passed; compile-check OK. Novo benchmark: adicionar 250M na Billion Mountain
(105M reconstruídos + 145M de crescimento) = 104 frames com orçamento de 25k voxels, pior tick 5,9 ms, total ~240 ms.
O cache das esferas agora é pré-aquecido no carregamento (antes o primeiro evento pagava ~16–24 ms).

**Não medido ainda (exige Unity):** FPS em 1080p, tempo de cook de MeshCollider, custo de upload de mesh, GC por frame,
memória em sessão longa. Procedimento na seção abaixo.

## Checklist manual no Editor (Fase 1)
1. Setup wizard roda sem erros; cena `Main` abre; Play mostra "Gerando montanha… N%" e depois a Training Hill.
2. Andar, correr, pular, subir degraus de 1 voxel; cair do mundo → respawn.
3. Mirar: contorno no voxel e "Terra 1/2" no HUD. Minerar: contador cai, % sobe, partículas, voxel some.
4. Trocar ferramenta (F1 ▸ *Unlock all tools*, depois 1–7): dano maior, transbordo cria crateras.
5. F1 ▸ Destroy 1M / 5M laser: cratera aparece em poucos frames, sem travadas visíveis; contador anima suave.
6. F1 ▸ +100K / +10% / Reset: blocos reaparecem de baixo para cima; contador volta exatamente ao inicial.
6b. F1 ▸ marcar *Allow growth > initial* ▸ Add 10M/100M: blocos de grama surgem sobre a montanha, o contador passa
    do inicial e o HUD mostra "Acima do tamanho original: +N". F5/F9 preserva o crescimento.
7. F1 ▸ *Check consistency* → "consistentes".
8. F5, mover-se, minerar, F9 → estado volta (montanha, posição, ferramenta).
9. Fechar Play e abrir de novo → save carrega automaticamente.
10. Corromper `slot_0.json` (Destroy a Mountain ▸ Open Save Folder) → aviso "restaurado do backup".
11. C alterna 1ª pessoa → cinematográfica → automática → 1ª pessoa; controle volta.
12. Redimensionar Game view para 1080×1920 → layout vertical.
13. F1 ▸ *Cycle language* → HUD em pt-BR/es com separador de milhar correto.
14. Billion Mountain: tempo de carregamento, FPS com Profiler (CPU/GPU/GC Alloc), memória.

## Performance — procedimento de medição (Fase 1 → 6)
Unity Profiler + Memory Profiler na build Development Windows (`Destroy a Mountain ▸ Build`), Billion Mountain,
1080p, VSync off: registrar FPS médio/1% low parado, minerando e durante "5M laser"; GC Alloc/frame; memória após
1 h e 8 h no Auto Stream Mode. Hardware de referência: Ryzen 7 5700X, RTX 4060, 32 GB.
