# Como criar personagens e habilidades

Um personagem é **um arquivo JSON** em `Assets/Resources/Conteudo/Personagens/`. O jogo lê a pasta inteira,
então um arquivo novo já aparece na tela de escolha, sem mexer em C#.

## Passo a passo

1. Copie um personagem parecido (por exemplo, `nyra.json`) e dê um nome novo ao arquivo (`kaela.json`).
2. Troque o `id` (sem espaços nem acentos), o `name`, a `championClass` e a `color`.
3. Ajuste os números: vida, velocidade e ataque básico.
4. Crie as habilidades na lista `abilities`, cada uma com um `id` único, e aponte para elas em
   `champion.abilities` (as duas normais) e em `champion.special` (a especial do nível 4).
5. Escolha as passivas em `champion.passives`. Cada campeão tem as suas (nenhuma é emprestada); para um campeão novo, crie passivas novas (veja "Passivas" abaixo).
6. Ajuste o `order`, que define a posição na tela de escolha, e aperte Play.

## O arquivo do personagem

| Campo | O que é |
| --- | --- |
| `order` | Posição na tela de escolha |
| `champion.id` | Identificador único (ex.: `kaela`) |
| `champion.name` | Nome que aparece no jogo |
| `champion.championClass` | `Berserker`, `Assassino` ou `Mago`: a classe principal (define as especiais e os míticos) |
| `champion.secondaryClass` | Só nos campeões mistos: a segunda classe (`Berserker`, `Assassino` ou `Mago`). Libera os míticos dela também, mas continua 1 mítico por vez. Vazio = classe única |
| `champion.healthLevel1` | Vida no nível 1 (cresce 4% por nível) |
| `champion.moveSpeed` | Velocidade em metros por segundo (5 é a média) |
| `champion.color` | Cor principal do personagem, em hexadecimal (também é a cor padrão dos efeitos) |
| `champion.basicAttack` | `name`, `damage` (cresce 3% por nível), `interval` (segundos entre golpes), `range` (alcance em m; acima de 4 m vira ataque à distância), `damageType` (`Physical` ou `Magic`) e `vfx` (animação, ver abaixo) |
| `champion.abilities` | Os `id` das 2 habilidades normais |
| `champion.special` | O `id` da especial (liberada no nível 4) |
| `champion.passives` | Os `id` das 2 ou 3 passivas |
| `champion.description` | Frase da loja de personagens |
| `champion.price` | Preço na loja de personagens, em Essência (moeda ganha ao fim das partidas). `0` = já vem liberado |
| `champion.model` | Modelo 3D, peça por peça (ver "Modelo 3D") |

## As habilidades

O formato (`shape`) decide como a habilidade funciona. Os números decidem o quanto ela é forte.

| Campo | O que é |
| --- | --- |
| `id`, `name`, `description` | Identificador, nome e texto |
| `shape` | Formato (tabela abaixo) |
| `baseDamage` | Dano base (cresce 3% por nível) |
| `ratio` + `scalesWith` | Parte do `Damage` (dano dos itens), do `MagicPower` ou dos dois (`Hybrid`) somada ao dano. `0.6` = 60%. Em `Hybrid` cada atributo vale metade: `0.6` = 30% do Dano + 30% do PM |
| `damageType` | `Physical`, `Magic` ou `True` (ignora armadura) |
| `cooldown` | Recarga em segundos (as normais caem 10% nos níveis 3, 6 e 9) |
| `range` | Distância de alcance |
| `radius` | Raio da área ou largura do golpe |
| `angle` | Abertura do cone, em graus |
| `delay` | Espera antes de explodir (dá tempo de fugir do aviso no chão) |
| `duration` + `tickInterval` | Duração de efeitos contínuos e intervalo entre os golpes |
| `hits` | Quantos golpes (cortes do cone ou adagas da chuva) |
| `slow` + `slowDuration` | Lentidão (0.25 = 25%) e por quanto tempo |
| `bleed` | Sangramento extra do golpe (0.2 = 20% do dano, ao longo de 3 s) |
| `knockback` | Empurrão (negativo puxa) |
| `root` / `stun` | Segundos preso (não anda nem usa investidas e saltos) / atordoado (não anda, não ataca, não usa habilidades) |
| `isSpecial` | `true` na especial: usa o teto de 85% da vida do alvo e a queda de dano do centro para a borda |
| `specialKind` | Tipo da especial: `Damage`, `Control` ou `Support` (ver "Especiais" abaixo) |
| `allyHeal`, `allyDamageReduction`, `allyAttackSpeed`, `allyCooldownRate` | Efeitos do Suporte para si e aliados a até 6 m: cura (fração da vida máxima, em 3 s), redução de dano (4 s), velocidade de ataque acima do teto e recargas das habilidades 1 e 2 mais rápidas (5 s) |
| `innerRadius` | Suporte: raio em que os inimigos sofrem o efeito (padrão 3 m) |
| `revealDuration` | Revela invisíveis na área, que não conseguem sumir de novo por estes segundos |
| `selfHealthCost` | Custo em fração da vida máxima de quem usa (nunca mata) |
| `explodeRadius` | Projétil que explode nesta área ao acertar ou no fim do alcance |
| `pierce` | Investida que atravessa e acerta todos no caminho |

### Formatos que já existem (só configurar)

| `shape` | Como funciona | Exemplo atual | Campos que usa |
| --- | --- | --- | --- |
| `Dash` | Avança e golpeia o primeiro inimigo no caminho | Investida Rasgante | `range`, `radius`, `bleed` |
| `SelfPulse` | Área em volta de si, golpeando várias vezes | Giro do Machado | `radius`, `duration`, `tickInterval`, `slow` |
| `TeleportBehind` | Aparece atrás do inimigo mais próximo; o próximo golpe causa +40% | Passo Sombrio | `range` |
| `Cone` | Golpe em cone à frente, com 1 ou mais cortes | Lâminas Cruzadas, Onda Sísmica | `range`, `angle`, `hits`, `knockback` |
| `Projectile` | Projétil em linha que para no primeiro inimigo | Lança de Gelo | `range`, `radius`, `slow` |
| `GroundCircle` | Círculo no chão que explode depois de um aviso | Círculo Rúnico, Queda Estelar | `range`, `radius`, `delay` |
| `GroundRain` | Vários impactos numa área durante um tempo | Chuva de Adagas | `range`, `radius`, `duration`, `hits` |
| `SupportPulse` | Especial de Suporte: em volta de si, vale para si e aliados; inimigos perto podem ficar presos | Juramento do Escudo, Luz do Farol | `radius`, `innerRadius`, `ally*`, `root`, `revealDuration` |
| `LeapStrike` | Salta (ou surge, com `delay` 0) no ponto mirado e explode na chegada | Badalada Final, Colapso Estelar | `range`, `radius`, `delay`, `stun` |
| `LineBursts` | Explosões em sequência numa linha à frente | Tempestade de Faíscas | `range`, `radius`, `hits`, `tickInterval` |

`Dash` com `pierce` atravessa todos no caminho (Estouro da Manada). `Projectile` com `delay` carrega antes de disparar
e, com `explodeRadius`, explode em área (Tiro Silencioso). `SelfPulse` com `selfHealthCost` custa vida (Maré Rubra).

Mira: com um toque rápido, a habilidade vai na direção do inimigo mais próximo, ou para a frente se não houver ninguém.
Arrastando o botão, o jogador mira em qualquer direção (com indicador no chão) e solta para lançar; arrastar de volta
para o botão cancela. No teclado, segurar a tecla mira com o mouse. Miram `Dash`, `Cone`, `Projectile`, `LineBursts`
(só a direção) e `GroundCircle`, `GroundRain`, `LeapStrike` (direção e distância). `SelfPulse`, `SupportPulse` e
`TeleportBehind` saem na hora.

### Passivas

Cada campeão tem passivas próprias: Torvak, Nyra e Art ficam com 3 (os primeiros do GDD) e os outros com 2, uma de
luta (classe principal) e uma de identidade (tema e kit; nos mistos puxa da classe secundária). Toda passiva tem
recarga ou diz quando zera. A lista completa, campeão por campeão, está em `docs/ELENCO.md` (seção "Passivas").
Os números ficam em `PassiveRules` (Core, com teste), os textos em `PassiveCatalog` e a aplicação em
`PassiveSet.cs` (primeiros e Borun) e `PassiveSet.Proprias.cs` (os outros).

`tools/simular_passivas.py` estima quanto cada passiva vale numa troca 1x1 de 10 s; a meta é de 3% a 7% por passiva.

Passivas dos primeiros personagens e do Borun:

| `id` | Efeito |
| --- | --- |
| `furia` | Abaixo de 40% de vida, +15% de dano por 5 s (recarga de 20 s) |
| `pele_de_ferro` | Ao levar 3 golpes em 2 s, recebe 10% menos dano por 3 s (15 s) |
| `sede_de_batalha` | Ao abater, recupera 12% da vida máxima (25 s) |
| `avanco` | +20% de velocidade por 2 s após abate ou assistência (10 s) |
| `sombra_imovel` | Invisível depois de 3 s parado; o primeiro ataque saindo dela é crítico (10 s) |
| `instinto_de_caca` | Contra alvo abaixo de 50% de vida, +10% de dano por 4 s (10 s) |
| `eco_arcano` | Depois de acertar 2 habilidades seguidas, a próxima causa +20% (8 s) |
| `escudo_de_mana` | Abaixo de 30% de vida, escudo de 10% da vida máxima por 3 s (50 s) |
| `fluxo` | Acertar uma habilidade tira 1 s da recarga da outra (3 s) |
| `casca_milenar` | Abaixo de 50% de vida, recebe 15% menos dano por 4 s e o modelo engrossa (25 s) |
| `memoria_das_eras` | Cada golpe recebido dá +1% de redução de dano, até 6%; zera após 3 s sem apanhar. O modelo engrossa junto |

A redução de dano temporária de passivas e especiais soma, com teto de 35% no total (`DamageReductionRules` no Core).

## Especiais

Cada personagem tem a própria especial, no arquivo dele (decidido com Caio em 29/11). Libera no nível 4. São 3 tipos,
com os limites no Core (`Core/Combat/SpecialRules.cs`) e conferidos pelo teste `EspeciaisTests`:

| Tipo (`specialKind`) | Regra |
| --- | --- |
| `Damage` | Área com dano máximo no centro e queda até 40% na borda; 380 a 500 de base no total; recarga de 60 a 90 s |
| `Control` | Cerca de metade do dano; prende ou atordoa até 1,5 s, empurra ou puxa, ou até 50% de lentidão por 2 s; recarga de 70 a 90 s |
| `Support` | `SupportPulse` de 6 m que pega o próprio campeão e os aliados; 1 efeito com força total ou 2 com 60% cada; recarga de 80 a 90 s |

Força total do Suporte: cura de 15% da vida máxima em 3 s, redução de dano de 20% por 4 s, inimigos presos por 0,8 s a
até 3 m, ou aceleração (+30% de velocidade de ataque acima do teto dos itens e recargas das habilidades 1 e 2 40% mais
rápidas) por 5 s. O teto de 85% da vida do alvo por especial vale para todas. A lista dos 30 está em `docs/ELENCO.md`.

## Equilíbrio: orçamento de 12 pontos

Cada personagem tem 12 pontos divididos entre vida, dano, alcance, mobilidade, controle e área (0 a 4 cada). Quem tem 4
numa qualidade paga com 0 ou 1 em outra. A vida pode variar até 10% da base da classe (Berserker 2.200, Assassino 1.600,
Mago 1.400); nos mistos a base é 70% da principal e 30% da secundária. O elenco completo está em `docs/ELENCO.md`.

## Modelo 3D

O modelo é montado com formas simples, uma peça por linha, e aparece na partida e girando na loja de personagens.
Quando chegar a arte de verdade, ela entra no lugar das peças sem mudar o resto.

```json
"model": {
  "height": 2.1,
  "parts": [
    {"name": "tronco", "shape": "cube", "pos": [0, 1.2, 0], "scale": [0.95, 0.78, 0.55], "color": "#C8553D", "bone": "tronco"},
    {"name": "cabo do machado", "shape": "cylinder", "pos": [0.6, 0.88, 0.45], "scale": [0.08, 0.5, 0.08], "rot": [90, 0, 0], "color": "#5A3E2B", "bone": "arma"}
  ]
}
```

| Campo da peça | O que é |
| --- | --- |
| `shape` | `cube`, `sphere`, `cylinder` ou `capsule` (o cilindro e a cápsula têm 2 de altura na escala 1) |
| `pos` | Centro da peça em metros, a partir dos pés: x = direita do personagem, y = altura, z = frente |
| `scale` | Tamanho em metros (x, y, z) |
| `rot` | Rotação em graus (opcional) |
| `color` | Cor da peça; vazio usa `champion.color` |
| `bone` | Parte do corpo que move a peça nas animações: `raiz` (pernas, manto), `tronco`, `cabeca`, `bracoD`, `bracoE` ou `arma` (o que vai na mão direita) |

`height` é a altura total e define onde ficam os ombros e a mão. Sem `model`, o personagem aparece como o boneco simples de antes.

## Animação dos golpes

Cada golpe (ataque básico, habilidades e especial) pode ter um bloco `vfx`. Tudo é opcional: cada formato já tem
uma animação padrão, e o bloco só muda o que for diferente.

```json
"vfx": {"pose": "lunge", "trail": true, "impact": "burst", "color": "#C8553D", "accent": "#FFD08A", "shake": 0.35}
```

| Campo | Valores |
| --- | --- |
| `pose` | Movimento do corpo: `lunge` (avanço), `slash` (corte), `thrust` (estocada), `spin` (giro), `raise` (ergue os braços), `throw` (arremesso), `crouch` (agacha e salta), `slam` (pancada no chão), `none` |
| `swing` | Desenho do golpe na frente do personagem: `arc` (meia-lua do corte), `thrust` (traço da estocada), `none` |
| `trail` | `true` deixa um rastro de cópias do personagem (bom para avanços e teleportes) |
| `impact` | Efeito no acerto ou na explosão: `burst` (clarão e faíscas), `ring` (onda no chão), `pillar` (coluna de energia), `shards` (lâminas caindo), `none` |
| `color` / `accent` | Cor principal e cor de destaque do efeito |
| `particles` | Quantidade de faíscas (até 20) |
| `shake` | Tremor da câmera de 0 a 1, só para quem está perto |
| `scale` | Tamanho do efeito (1 = normal) |

Padrão de cada formato: `Dash` avança com rastro, `SelfPulse` gira com onda, `TeleportBehind` some e reaparece com
lâminas, `Cone` corta em meia-lua, `Projectile` arremessa, `GroundCircle` ergue os braços e levanta uma coluna,
`GroundRain` faz chover lâminas. Especiais tremem a câmera mais forte. Um movimento de corpo novo (por exemplo,
um mortal para trás) é uma pose nova em `ChampionRig` (`Assets/Scripts/Game/Champions/ChampionModel.cs`).

## Quando precisa de código

Só configurar no JSON basta para um personagem novo que use formatos e passivas que já existem, mesmo com
números, nomes e combinações totalmente diferentes. Precisa de código C# quando:

| Você quer | Onde mexer |
| --- | --- |
| Um formato novo de habilidade (puxão, barreira, invocação, golpe em corrente...) | `Scripts/Game/Abilities/AbilityRunner.cs`: um novo `case` com o nome do formato |
| Uma passiva nova | Números em `Scripts/Core/Combat/PassiveRules.cs`, texto em `Scripts/Core/Data/PassiveCatalog.cs` e a regra em `Scripts/Game/Champions/PassiveSet.Proprias.cs` |
| Um efeito único de item mítico | `Champion.cs` ou `AbilityRunner.cs`, procurando pelo `effect` do item |
| Uma classe nova (ex.: Guardião) | `ChampionClass` em `Scripts/Core/Progression/Progression.cs` |

Nesses casos, peça para o Claude: descreva a habilidade como no GDD, e ele cria o formato e o deixa disponível
para qualquer personagem usar pelo JSON.

## Exemplo: um personagem novo só com configuração

`Conteudo/Personagens/kaela.json`, uma assassina de longo alcance que usa só formatos que já existem:

```json
{
  "order": 4,
  "champion": {
    "id": "kaela",
    "name": "Kaela, a Flecha Cinzenta",
    "championClass": "Assassino",
    "healthLevel1": 1500,
    "moveSpeed": 5.3,
    "color": "#7FA650",
    "basicAttack": { "name": "Disparo", "damage": 65, "interval": 0.9, "range": 6.5, "damageType": "Physical" },
    "abilities": ["kaela_flecha_perfurante", "kaela_salto_para_tras"],
    "passives": ["olho_de_falcao", "alvo_parado"],
    "special": "kaela_chuva_de_flechas",
    "description": "Arqueira que pune quem fica parado e foge antes do troco."
  },
  "abilities": [
    { "id": "kaela_flecha_perfurante", "name": "Flecha Perfurante", "shape": "Projectile", "baseDamage": 130, "ratio": 0.7, "scalesWith": "Damage", "damageType": "Physical", "cooldown": 7, "range": 10, "radius": 0.5, "bleed": 0.15, "description": "Flecha em linha que faz sangrar." },
    { "id": "kaela_salto_para_tras", "name": "Investida Leve", "shape": "Dash", "baseDamage": 60, "ratio": 0.3, "scalesWith": "Damage", "damageType": "Physical", "cooldown": 10, "range": 4, "radius": 1, "description": "Avança 4 m golpeando quem estiver no caminho." },
    { "id": "kaela_chuva_de_flechas", "name": "Chuva de Flechas", "shape": "GroundRain", "baseDamage": 65, "ratio": 0.2, "scalesWith": "Damage", "damageType": "Physical", "cooldown": 75, "range": 8, "radius": 3.5, "duration": 2, "hits": 8, "isSpecial": true, "description": "Oito flechas caem numa área de 3,5 m." }
  ]
}
```

Se a Kaela precisasse de um "salto para trás" de verdade, que afasta do inimigo, aí seria um formato novo
(`DashBack`) em `AbilityRunner.cs`.

## Dicas de balanceamento

- Compare com os valores do GDD: especiais de 380 a 500 de base, normais de 60 a 200.
- Mais alcance ou mobilidade pede menos vida ou dano.
- Teste contra o bot: ele usa as habilidades sozinho quando o inimigo está no alcance.
