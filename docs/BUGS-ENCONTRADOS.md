# Bugs encontrados na revisão de 28/11

Revisão de todo o código até o PR 5, feita numa sessão na nuvem (sem Unity). Nada aqui foi visto rodando: são leituras do código. Confira no PC antes de corrigir.

## Animações e efeitos (camada Game)

| # | Onde | O que acontece | Sugestão |
| --- | --- | --- | --- |
| 1 | `ChampionModel.cs` `ChampionRig.Play` | Um golpe novo sempre recomeça da pose parada. Se um ataque básico interrompe uma habilidade (ou o Giro Brutal), o corpo "estala" de volta para a posição parada num quadro. | Guardar a pose atual e usar como ponto de partida do preparo. |
| 2 | `Champion.cs` `Move` + `TryBasicAttack` | Atacando enquanto anda para longe do alvo, o personagem vira para o alvo no quadro do ataque e no quadro seguinte volta a olhar para onde anda. O corte sai de costas para o inimigo. | Travar o giro para o alvo durante a animação do golpe (~0,3 s), ou girar suave. |
| 3 | `ChampionModel.cs` poses `crouch`, `slam`, `lunge` | `Lift` negativo desce a raiz inteira, inclusive pernas e botas, que ficam enterradas no chão (até 35 cm no Passo Sombrio da Nyra). | Pernas num osso próprio que não desce, ou só inclinar o tronco. |
| 4 | `Champion.cs` `Die` / `Respawn` | Morrer no meio de um golpe desliga o modelo com a animação pela metade; ao renascer, ela continua de onde parou. Também não há animação de morte: o modelo some. | Zerar a animação em `Respawn` (ex.: `Rig.Stop()`); animação curta de queda antes de esconder. |
| 5 | `ChampionModel.cs` (geral) | Não há animação de andar: o personagem desliza parado. Também não há reação a dano nem a lentidão. | Balanço simples de pernas e braços pela velocidade. |
| 6 | `Champion.cs` `Face` | Toda virada é instantânea, inclusive 180° na mira automática. | Girar com velocidade máxima por segundo. |
| 7 | Básico × velocidade de ataque | A animação do básico dura sempre 0,45 s. Com +50% de vel. ataque, a Nyra ataca a cada 0,53 s e quase não volta à pose parada; com bônus temporários passa a ser cortada (ver item 1). | Passar `min(0,45, AttackInterval × 0,9)` como duração. |
| 8 | Pose `spin` | A volta inteira acontece em 20% de 0,45 s (9 centésimos): uns 5 quadros a 60fps, 66° por quadro. Pode parecer um tremor e não um giro. | Fase de golpe mais longa só para o giro. |
| 9 | `AbilityRunner.cs` `TeleportBehind` | O comentário diz que o rastro liga os dois pontos, mas só a primeira cópia fica na origem; as outras 3 nascem já no destino, empilhadas sobre a Nyra. | Gerar as cópias interpolando origem e destino. |
| 10 | `AbilityRunner.cs` `TeleportBehind` linha do segundo `Vfx.Impact` | O impacto no destino não confere se a Nyra está visível. Saindo da névoa ou invisível, as lâminas e o anel mostram onde ela apareceu. | Mesma checagem `VisibleToLocal` do primeiro impacto. O impacto do básico no alvo (`Champion.cs`) tem o mesmo problema quando o alvo é um mob na névoa. |
| 11 | `AbilityRunner.cs` `GroundRain` | O efeito cai num ponto sorteado (sem semente), mas o dano é no centro. A adaga aparece num lugar e o dano é em outro. | Usar o mesmo ponto nos dois, com sorteio semeado. |
| 12 | `Vfx.cs` `Thrust` | A estocada cresce para os dois lados (inclusive para trás do personagem) e a posição não acompanha `scale`. | Ancorar na mão e crescer só para frente. |
| 13 | `art.json` | `height` é 1,95, mas as peças vão até ~2,08 m (orbe do cajado). Pode cortar o topo na loja de personagens. | Ajustar `height` para 2,1. |
| 14 | `Vfx.cs:81`, `AbilityRunner.cs:138` | `caster.Rig?.Play(...)` em objeto da Unity (regra 3 do CLAUDE.md). | `if (caster.Rig != null)`. |

## Movimento e terreno

- **`Champion.Teleport` coloca o personagem em y = 0.** Se o alvo do Passo Sombrio estiver num platô (0,8 a 1 m), a Nyra aparece dentro da caixa do platô e pode ficar presa. O ponto atrás do alvo também não é checado contra rochas e bordas da arena. Usar `ArenaGround.HeightAt` e recuar o ponto se houver colisor.

## Desempenho (alvo 60fps no celular)

- Cada faísca, lâmina, anel e clarão cria um `GameObject` com `CreatePrimitive` e um `Material` novo. Uma especial do Art gera dezenas de objetos e materiais em um quadro, sem batching. Vale um pool de efeitos e materiais compartilhados com cor por `MaterialPropertyBlock`.
- `Combat.EnemiesInRadius` cria uma lista e uma lambda a cada chamada, e é chamado todo quadro no `Dash` e no `Projectile` (regra 1 do CLAUDE.md).

## Regras (Core)

Ver o resumo do PR: `Parse` de enum corrigido; ids duplicados no `Build`; gold em `float`; `DamageRequest` sem `Create` com `Falloff = 0`; resgate de item já possuído melhora de graça; mítico com `slot` errado no JSON escapa da regra dos espaços.

## Diferenças com o GDD

- Especiais: o GDD dá o dano no nível 4, mas o código multiplica o `baseDamage` por 1,09 no nível 4 (9% acima).
- Renascimento: GDD varia por sequência de abates e placar; código varia por nível (5 a 9 s).
- Manto de Cinzas (furtividade, 750) existe só no `itens.json`; no GDD a furtividade é das Sapatilhas do Silêncio.
