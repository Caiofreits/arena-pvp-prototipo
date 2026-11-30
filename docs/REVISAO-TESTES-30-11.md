# Revisão e testes de 30/11

Revisão de todo o código (Core, Game e Editor) a partir da `main` em 3f1c403.

## Testes

- 79 testes novos: `Assets/Tests/EditMode/CoberturaGeralTests.cs` (70, limites e casos de erro de todas as pastas do Core) e `CoberturaDadosTests.cs` (9, consistência de `itens.json` e `Personagens/*.json`).
- Executados fora da Unity com `tools/testes-dotnet/rodar.sh` (.NET 8 + NUnit + shim mínimo da UnityEngine): **358 de 358 passaram** depois das correções abaixo. Ainda vale rodar no Test Runner da Unity no PC.

## Bugs do Core corrigidos neste PR (cada um tem teste)

| Onde | Problema | Correção |
| --- | --- | --- |
| `Economy.cs` (`Wallet`) | Soma em float perdia 1 de gold por minuto de renda passiva a 60 fps (287 em vez de 288). | Soma em `double`. |
| `Shops.cs` (`PurchaseOrder.Deliver`) | Um segundo `Deliver` da mesma compra subia o item de nível de graça. | A compra só entra uma vez no inventário. |
| `MobRules.cs` (`ParseRole`/`ParseEffect`) | "2" ou "99" no JSON viravam papel/efeito por número, inclusive inexistente. | Só aceita nomes do enum. |
| `PlayerSeat.cs` (`ReplacementBotRules.ItemCount`) | Com limite 0 devolvia 1 item. | O limite sempre vence. |
| `Items.cs` (`Inventory`) | Mítico com `"slot"` diferente de Raro no JSON escapava dos 2 espaços especiais. | Mítico sempre ocupa espaço Raro (`InventorySlot`). |
| `GameDataModels.cs` (`GameDatabase.Build`) | Id de item repetido aparecia duas vezes na loja. | Fica o primeiro. |
| `PassiveRules.cs` | Comentário dizia 4º golpe do Metal Rubro; o número é 5. | Comentário. |

## Bugs na camada Game (não corrigidos, para decidir)

### Confirmados
1. **Queda de dano em habilidades normais** (`AbilityRunner.cs` `Explode` e `GroundRain`). A queda até 40% na borda devia ser só das especiais, mas vale para todo círculo no chão, projétil que explode e chuva normais (Círculo Rúnico, Pancada Tectônica, Bruma Cortante…). Cone e SelfPulse já fazem certo. Média.
2. **Crítico e golpe em área dos guardiões com `UnityEngine.Random` sem semente** (`Combat.cs:29`, `Mob.cs`). O servidor não reproduz. Alta para a rede.
3. **`Time.time` em regra** (abate/assistência em `Champion.cs`, Pele de Ferro em `PassiveSet.cs`). Deve usar o tempo da partida. Média para a rede.
4. **Recargas param enquanto o campeão está morto** (`Champion.cs` `Update`). Morrer com a especial em 80 s devolve os mesmos 80 s ao renascer. O GDD não diz; decidir.
5. **Volta da Machadinha conta os bônus de dano duas vezes** (`PassiveSet.Proprias.cs`). Baixa.
6. **Velocidade de ataque de efeitos pega o maior em vez de somar** (`StatusEffects.cs`): Sem Descanso (+20%) com aceleração do Suporte (+30%) dá +30%. Decidir se é intencional.
7. **Eco Arcano é gasto por golpes de passiva** (`PassiveSet.cs`). Hoje não acontece com o Art; armadilha para passivas futuras. Baixa.
8. **`TakeUnusedChampion` quebra com lista vazia** (`PrototypeBootstrap.cs`), em muitas trocas por bot seguidas. Baixa.

### Suspeitas
- Gold passivo para enquanto o campeão está morto (`MatchManager.cs`). O GDD não diz.
- `VisionSystem._spottedUntil` nunca remove campeões destruídos (vazamento pequeno).
- Se o comprador some durante a entrega (troca por bot), gold e item somem.

## Melhorias sugeridas
1. Rede: sorteio semeado e tempo da partida no lugar de `Random.value`/`Time.time` (itens 2 e 3).
2. Desempenho: cachear o `Damageable` por collider em `Combat.NearestEnemy`; converter os tipos de dano (`GameDatabase.Parse<DamageType>`) uma vez só; trocar a versão de `EnemiesInRadius` que aloca lista e lambda nos golpes em área. HUD em OnGUI e Vfx sem pool já estão no PR 24.
3. Documentação: `CLAUDE.md` ainda diz Built-in Render Pipeline (o projeto usa URP).

## Diferenças com o GDD
- Meta de abates padrão ainda 10/15/20/25/30; a decisão nova (15 no 1x1, 25 em times) está no PR 24.
- Vida no nível 12: 3.168 / 2.304 / 2.016 contra 3.170 / 2.300 / 2.020 do GDD (arredondamento).
- Manto de Cinzas continua só no `itens.json`.
- Em `docs/BUGS-ENCONTRADOS.md`, a linha "renascimento varia por nível" está desatualizada: já varia pelo tempo da partida.
