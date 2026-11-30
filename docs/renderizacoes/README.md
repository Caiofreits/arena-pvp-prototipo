# Renderizações

Todos os protótipos de renderização do jogo ficam aqui, cada tipo na sua subpasta.

| Pasta | O que tem |
| --- | --- |
| `mapas/<mapa>/` | Capturas de cada mapa na arena pequena (120 x 60, 1x1 e 2x2): `geral` (vista de cima em ângulo), `planta` (vista de cima com marcas: lojas comuns em branco, míticas em dourado, acampamentos pequenos em verde, médios em laranja, grandes em vermelho, grupos soltos em ciano, renascimentos azul e vermelho), `jogo` (câmera isométrica de jogo, perfil Alto), `jogo-nevoa` (a mesma cena com a névoa de guerra: só os 12 m em volta do boneco azul ficam claros), `jogo-leve` (perfil Leve) e `centro` (loja mítica). Na arena grande (160 x 80, 3x3 a 5x5): `geral-grande`, `planta-grande`, `jogo-grande` e `centro-grande` (loja mítica do norte). `antes-60x30/` guarda as vistas do mapa antigo de 60 x 30 m e `antes/` as da versão em blocos, anterior à arte 3D. |
| `mobs/<mapa>.jpg` | Os 4 mobs de cada mapa lado a lado (combatente, conjurador, elite e chefe). |
| `itens/` | Prévia dos ícones dos itens. |
| `personagens/<classe>/<id>.jpg` | Modelo 3D de cada personagem, de frente e de três quartos. Classes: `berserker`, `assassino`, `mago` e `mistos` (classe dupla). |
| `personagens/elenco.jpg` | Os 30 personagens de frente, na ordem da tela de escolha. `antes/elenco.jpg` guarda a versão anterior, com o corpo-base sem detalhes. |
| `videos/espectador-3x3.mp4` | Vídeo de espectador de uma partida 3x3 só com bots (101 s): visão de cima sem névoa, alternada com a visão de cada campeão no farm e nas lutas, com legenda. `espectador-3x3-legendas.txt` traz o quadro em que cada legenda começa. Gerado por **Arena > Gravar vídeo de espectador 3x3** (ou `-executeMethod Arena.EditorTools.SpectatorVideo.Record`, sem `-batchmode`). |
| `hud/` | O HUD na visão do jogador numa partida 3x3 (1920 x 1080), com um bot jogando no lugar do jogador: `01-editar-hud` (tela Editar HUD, fora da partida), `02-partida-inicio`, `03-placar`, `04-chat`, `05-trava-de-mira` (anel vermelho no inimigo), `06-atributos`, `07-item-aberto`, `08-visao-livre` e `09-aliado-renascendo` (só sai se um aliado morrer durante a gravação). `hud-jogador.mp4` mostra as habilidades no farm de mobs e nas lutas, com legenda. Gerado por **Arena > Gravar apresentação do HUD** (ou `-executeMethod Arena.EditorTools.HudShowcaseVideo.Record`, sem `-batchmode`). |

Mapas: `brasa_fria` (Ruínas da Brasa Fria), `bosque_do_veu` (Bosque do Véu), `cidadela_partida` (Cidadela Partida).

As capturas de mapas e mobs são geradas pelo menu **Arena > Gerar capturas dos mapas** e as de personagens por **Arena > Gerar capturas dos personagens**, no Unity, que gravam direto nestas pastas (em modo batch: `-executeMethod Arena.EditorTools.ChampionCaptures.CaptureAll`, sem `-nographics`). Novas renderizações de outro tipo ganham subpasta própria aqui.
