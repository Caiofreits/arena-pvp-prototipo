# Conteúdo do jogo

Tudo o que é conteúdo (personagens, itens e mapas) fica aqui, separado do código. Para criar algo novo,
na maioria dos casos basta adicionar ou copiar um arquivo, sem mexer em C#.

| Pasta | O que tem | Como adicionar |
| --- | --- | --- |
| `Personagens/` | Um JSON por personagem: dados, ataque básico, passivas e as habilidades dele (incluindo a especial) | Copie um arquivo, troque o `id`, os nomes e os números. `order` define a posição na tela de escolha. Habilidades novas usam as formas já existentes: Dash, SelfPulse, TeleportBehind, Cone, Projectile, GroundCircle, GroundRain. Passivas novas precisam de código em `PassiveSet.cs` |
| `Itens/itens.json` | Todos os itens: espaço, raridade, preço, atributos (o primeiro é o principal) e efeito | Adicione uma linha. O ícone é gerado sozinho |
| `Itens/Icones/` | Arte dos ícones (opcional) | Coloque `<id do item>.png`, de preferência 256x256 com fundo transparente. Ela substitui o ícone gerado |
| `Mapas/` | Um JSON por mapa: cores, luz, névoa, obstáculos, arbustos e platôs | Copie um mapa, troque o `id` e o `order`. As posições são só da metade azul; a outra metade é espelhada. `style` escolhe os enfeites: BrasaFria, BosqueDoVeu ou CidadelaPartida |

Guia completo de personagens e habilidades, com exemplo: `docs/CRIAR-PERSONAGENS.md`.

Lojas, acampamentos e renascimentos ficam no mesmo lugar em todos os mapas, para o jogo ser justo.
Eles estão em `Scripts/Game/Map/MapTheme.cs` (`ArenaLayout`).

Quando houver modelos, texturas e sons, cada personagem e mapa ganha uma subpasta própria com a arte, e o
carregamento passa para Addressables, para o app não carregar tudo de uma vez.
