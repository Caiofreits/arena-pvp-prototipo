# Arena PvP: protótipo (1x1 a 5x5)

Base do protótipo da arena PvP mobile descrita no [GDD (v0.2)](https://claude.ai/artifact/Ew18wrH3nDFvEPyPENEWXW). Tudo é original: personagens e mobs ainda são blocos, e o cenário é gerado por código (sem arquivos de arte).

**Motor:** Unity 6 (6000.0 LTS). **Rede:** Photon Fusion, a integrar (ver [docs/REDE.md](docs/REDE.md)).

## O que já tem

- **Modos 1x1, 2x2, 3x3 e personalizada (até 5x5)**, escolhidos no menu. As vagas sem jogador ficam com bots aliados e inimigos, cada um com um personagem diferente, nascendo em volta da base do time. Vence o time que chega primeiro à meta de abates (15 no 1x1 e 25 nos modos em times: 2x2, 3x3 e personalizada) ou que tiver mais abates ao fim dos 10 min; empate vai para a morte súbita de até 2 min. Na personalizada o líder da sala escolhe de 1x1 a 5x5, de 5 a 20 min e a meta de abates (de 5 a 30). Renascimento de 5 a 9 s pelo tempo de partida e 3 s de proteção ao renascer.
- **Bots** ocupam as vagas sem jogador: farmam (escolhem o acampamento pelo nível e farmam junto com aliados), usam as habilidades nos mobs, compram itens da lista da classe e saem de perto do baú depois de comprar, procuram o time inimigo, ajudam aliados em luta e só entram numa luta quando os números ou a vida estão a favor.
- **Quem cai e não volta é trocado por um bot:** o personagem para e, se o jogador não voltar em 20 s, sai da partida e um bot novo entra na base do time. O bot entra no nível médio dos jogadores; no início da partida (até 2 min) com 1 item, e do meio ao fim com a média de itens dos jogadores e 200 de gold. Se o jogador voltar depois, assume o personagem do bot. Os abates já feitos continuam no placar do time. No PC, **F9** simula cair e voltar.
- **30 personagens** (Berserker, Assassino, Mago e classes mistas) com ataque básico, 2 habilidades, especial e passivas próprias (3 para Torvak, Nyra e Art, 2 para os outros; lista em `docs/ELENCO.md`), e modelo 3D próprio feito de peças (descrito no JSON).
- **Animação própria de cada golpe:** pose do corpo, rastro, corte em meia-lua, ondas, colunas, lâminas e tremor de câmera, tudo configurável no JSON do personagem.
- **Telas fora da partida** (plano aprovado pelo Caio em 29/11, [proposta](https://claude.ai/artifact/HnFgkqMF6ZxyQQxsYVz4a9)), feitas em Canvas (uGUI) e com capturas em [docs/renderizacoes/telas](docs/renderizacoes/telas):
  - **Boas-vindas** na primeira vez: apelido e um **treino** curto com Torvak (mover, atacar, habilidades, baú e luta contra um bot que só entra no fim), com opção de pular. Não dá Essência nem entra no histórico.
  - **Tela inicial:** perfil e nível no topo, divisão, Essência, Amigos e Configurações; Campeões, Loja, Perfil e Ranking à esquerda; o campeão favorito em 3D no meio (gira com o dedo) com as vagas do grupo; modo e **Jogar** embaixo à direita.
  - **Escolher modo:** Casual (1x1, 2x2, 3x3), Ranqueada (trancada até o nível de conta 10 com 3 campeões; 1x1 tem ranking próprio e 2x2/3x3 dividem o de equipe) e Personalizada.
  - **Grupo e fila:** vagas do grupo, chat do grupo, Buscar partida (busca simulada enquanto não há servidor) e o aviso de **Partida encontrada** com 10 s para aceitar.
  - **Sala personalizada:** times dos lados, mapa escolhido pelo dono, tamanho de 1x1 a 5x5, tempo e meta; vagas vazias com bots.
  - **Voto do mapa** (10 s; empate sorteia entre os mais votados) e **seleção de campeões** (30 s, todos ao mesmo tempo, aliados visíveis e adversários escondidos; nunca dois iguais no mesmo time; na casual e na personalizada o mesmo campeão pode estar nos dois times, na ranqueada não).
  - **Carregamento** com um cartão por jogador e o mapa votado; **fim de partida** com placar dos times, MVP, Essência parte por parte, experiência da conta e pontos da ranqueada; **Voltar ao grupo** mantém o grupo.
  - **Campeões e loja** na mesma tela (filtros por classe, Meus e À venda) e a **apresentação de cada campeão**: modelo 3D grande, ataque básico, habilidades, especial e passivas; tocar numa habilidade mostra o golpe. Comprar usa Essência (60 por partida, mais 40 na vitória e 20 para o MVP; um campeão vem liberado, os outros custam 450, a conta começa com 500).
  - **Perfil** (apelido, nível, divisões, estatísticas, mais jogados e as últimas 20 partidas), **Ranking** (Bronze a Diamante com III, II e I de 100 pontos, depois Mestre; 5 partidas de classificação; vitória +20, derrota −20, MVP +3) e **Amigos** (lista de exemplo até ter servidor).
  - **Configurações:** 60 ou 120 fps, gráficos Leve ou Alto, Editar HUD, volumes, apelido, refazer o treino e a aba **Teste** (+500 Essência, +1.000 de experiência, liberar todos, zerar conta).
  - Por enquanto a conta inteira (Essência, campeões, nível, histórico e rankings) fica salva no aparelho; contas, amigos, fila de verdade e ranking online chegam com o servidor.
- **Uma especial por classe** a partir do nível 4: Onda Sísmica, Chuva de Adagas e Queda Estelar. Têm queda de dano do centro para a borda e teto de 85% da vida máxima do alvo.
- **Economia:** acampamentos pequenos, médios e grandes, grupos soltos de mobs que patrulham os caminhos, um chefe (proposta) no meio da partida, gold passivo e gold que cresce com o tempo (1,0x, 1,3x e 1,6x), além de experiência e níveis até o 12, com crescimento gradual.
- **Lojas em baús:** na arena pequena, 8 baús comuns e 1 mítico; na grande, 12 comuns e 2 míticos, todos guardados por mobs. Os guardas atacam quem compra e quem bate neles. A loja só abre quando você chega perto e toca no baú (ou no botão **Abrir baú**, ou **E** no teclado), e fecha ao sair do alcance. Só a mítica tem o guardião avançado, com golpe em área de 35% e aviso no chão. A compra é com risco: quem morre durante a entrega deixa o item na loja por 20 s para qualquer um resgatar.
- **Itens:** inventário de 7 espaços (3 normais, 1 de movimentação, 1 de equipamento e 2 de raro/mítico, com no máximo 1 mítico), recompra até o nível 3, tetos de atributos, 15 itens (3 míticos, 1 por classe) e o Frasco de Seiva.
- **3 mapas ambientados**, escolhidos no menu: **Ruínas da Brasa Fria** (templo em ruínas num vale vulcânico frio, com rachaduras de brasa, colunas quebradas, capim seco e altar com braseiros), **Bosque do Véu** (floresta com neblina, troncos caídos, samambaias, cogumelos que brilham e cristal flutuante) e **Cidadela Partida** (lajotas claras, muralhas, estátuas, canteiros e torre do relógio com orbe dourado). Lojas, acampamentos e renascimentos ficam no mesmo lugar nos três; obstáculos, arbustos e relevo mudam. Cada mapa tem platôs com rampas (escadarias na Cidadela), capim em cima dos platôs para emboscar do alto, marcos gigantes fora da arena para se orientar (colosso, árvore anciã, arco quebrado e outros) e colunas com a cor do time atrás de cada base.
- **Névoa de guerra:** cada herói enxerga 12 m; rochas e muros cortam a visão; quem está embaixo de um platô só vê quem está em cima a até 3 m; arbustos escondem quem tem o item **Manto de Cinzas** (furtividade), a não ser a até 2,5 m ou para quem está no mesmo arbusto. O time divide a visão. A mira automática e o bot respeitam a névoa; golpes em área acertam quem está escondido.
- **Minimapa** com a névoa e a visão do time.
- **Câmera** isométrica, que olha um pouco à frente do movimento, sempre na distância mais afastada (sem troca de zoom).
- **Ícones e detalhes dos itens:** cada item tem um ícone próprio, gerado por código. Na loja e no inventário, tocar num item mostra ao lado todos os atributos, o efeito, o ganho ao melhorar e o preço. Para usar arte de verdade, basta colocar `Assets/Resources/Conteudo/Itens/Icones/<id do item>.png`.
- **Pontuação de destaque** no fim da partida: 3×abates + 1,5×assistências + dano/1000 − mortes.

## Como abrir

1. Instale o **Unity Hub** e o **Unity 6000.0 LTS**, com os módulos **Android Build Support** e/ou **iOS Build Support**.
2. No Unity Hub, clique em **Add > Add project from disk** e escolha esta pasta. Se o Hub oferecer outra versão 6000.0.x, pode aceitar.
3. Quando aparecer o aviso do **Input System** perguntando se quer ativar o novo sistema de entrada, responda **Yes**. O editor vai reiniciar.
4. No menu **Arena > Criar cena do protótipo**, a cena `Assets/Scenes/Prototipo1x1.unity` é criada e colocada no build.
5. Aperte **Play**. Na primeira vez aparece a tela de boas-vindas (treino ou pular). Na tela inicial, toque no modo para trocar (Casual, Ranqueada ou Personalizada) e em **Jogar**. Em **Config. > Teste** há atalhos para ganhar Essência e experiência, liberar todos os campeões e zerar a conta.
6. **Arena > Capturar telas fora da partida** refaz as imagens de docs/renderizacoes/telas com uma conta de exemplo (nada do seu PC é alterado).

**Controles no editor:** WASD move, **J** (segurar) ataca, **K** e **L** usam as habilidades, **Espaço** usa a especial, **Q** usa o frasco, **E** abre o baú por perto, **T** troca o alvo travado e **Enter** abre o chat. O mouse funciona como um dedo, então dá para testar o analógico e os botões da tela.

**Mira:** toque rápido no botão da habilidade usa a mira automática. Arrastar o botão mira em qualquer direção, com um indicador no chão, e soltar lança; arrastar de volta para o botão cancela. No teclado, segure **K**, **L** ou **Espaço** e aponte com o mouse; soltar lança.

**Placar completo:** toque no placar no alto da tela (ou **Tab** no teclado) para ver cada time com o total de abates e a meta e, de cada jogador, rosto do campeão, apelido, nível, A/M/A (abates, mortes, assistências), dano em heróis, itens e os atributos que os itens dão. O apelido se escolhe no menu.

**HUD da partida** (esboço do Caio): no topo, os avisos de mortes e abates (cada um aparece por 4 s e some) e a barra com seu A/M/A, o tempo e os abates dos times (o seu em azul). No canto superior direito, o minimapa e, ao lado, **Visão livre**, **MIC**, **Áudio de equipe** e **Chat**. Na esquerda, os retratos dos aliados com o tempo para renascer; embaixo, o analógico fixo, o retrato do seu campeão, a barra de vida com os atributos e, logo acima, os itens e o gold. À direita, Hab 1, Hab 2 e Especial em arco, o ataque básico embaixo delas e o botão pequeno **Trocar alvo** ao lado do ataque.

- **Visão livre:** ligada, arrastar a tela (fora dos botões) move a vista pelo mapa até 45 m do campeão; desligar volta a câmera para ele.
- **MIC e Áudio de equipe:** por enquanto só guardam o estado; a voz chega com a rede.
- **Chat:** texto livre para a **Equipe** ou para **Todos** (os dois times) e mensagens rápidas. Enter envia, Esc fecha, e o teclado não move o campeão enquanto o chat está aberto. Por enquanto a mensagem só aparece nos seus avisos; com a rede ela vai para os outros.
- **Trava de mira:** tocar num campeão inimigo trava nele (anel vermelho embaixo); tocar de novo solta. O ataque básico e o toque rápido das habilidades vão nele enquanto estiver no alcance. A trava solta quando ele morre, some na névoa ou passa de 10 m. Arrastar o botão continua mirando à mão. **Trocar alvo** passa para o próximo inimigo a até 10 m, do mais perto para o mais longe. Sem trava, a mira automática prefere campeão a mob, o mais perto.
- **Editar HUD** (Config. > Controles, fora da partida): arraste qualquer peça para mover; toque nela para mudar tamanho (60% a 160%) e opacidade; sem peça escolhida, a barra muda a opacidade de todos os controles. **Salvar** guarda no aparelho, **Cancelar** descarta e **Voltar ao padrão** volta ao esboço.

**No celular:** em **File > Build Profiles**, escolha Android, confira que a cena está na lista e clique em **Build And Run** com o aparelho conectado no modo de desenvolvedor.

## Testes das regras

As fórmulas do GDD estão em `Assets/Scripts/Core`, sem dependência da Unity, e têm testes. Para rodar, abra **Window > General > Test Runner**, vá na aba **EditMode** e clique em **Run All**.

## Trabalhando com o Claude

O arquivo `CLAUDE.md` guarda as regras do projeto para o Claude Code (Unity 6, mobile, pronto para Photon Fusion). Dentro do Claude Code:

- **`/revisar`** revisa o que mudou (ou um arquivo/pasta: `/revisar Assets/Scripts/Game/Shops`) procurando bugs, regras do GDD quebradas, alocação por quadro e problemas para a rede. Só aponta; não altera nada sem você pedir.
- **`/testar`** escreve ou atualiza os testes EditMode das regras e roda pelo `tools/rodar-testes.ps1` quando há Unity instalado.

Para rodar os testes sem abrir o editor (feche o projeto na Unity antes):

```powershell
powershell -ExecutionPolicy Bypass -File tools/rodar-testes.ps1
```

O kit não instala hooks, servidores MCP nem nada fora desta pasta.

## Onde mexer para balancear

| O que | Onde |
| --- | --- |
| Personagens, habilidades e especiais (um arquivo por personagem) | `Assets/Resources/Conteudo/Personagens/` |
| Itens, preços e atributos | `Assets/Resources/Conteudo/Itens/itens.json` |
| Arte dos ícones dos itens (opcional) | `Assets/Resources/Conteudo/Itens/Icones/<id>.png` |
| Crescimento por nível, curva de experiência | `Assets/Scripts/Core/Progression/Progression.cs` |
| Gold, multiplicadores, recompensa de abate | `Assets/Scripts/Core/Economy/Economy.cs` |
| Tetos de atributos | `Assets/Scripts/Core/Stats/StatBlock.cs` (`StatCaps`) |
| Teto e queda de dano das especiais, crítico, armadura | `Assets/Scripts/Core/Combat/Damage.cs` |
| Tempo de partida, meta de abates, renascimento | `Assets/Scripts/Core/Match/Match.cs` |
| Queda de jogador: prazo para voltar e itens/gold do bot substituto | `Assets/Scripts/Core/Match/PlayerSeat.cs` |
| Comportamento e lista de compras dos bots | `Assets/Scripts/Game/Bot/SimpleBot.cs` |
| Mobs e guardiões | `Assets/Scripts/Game/Mobs/Mob.cs` |
| Modos de partida (jogadores por time, tempo, meta de abates) e vagas de nascimento | `Assets/Scripts/Core/Match/MatchSetup.cs` |
| Tamanho da arena por modo (120 x 60 no 1x1/2x2, 160 x 80 no 3x3 a 5x5), quantidades e posições de lojas, acampamentos, grupos soltos e renascimentos, gold por mob por tamanho | `Assets/Scripts/Core/Match/ArenaSizeRules.cs` (usado por `ArenaLayout` em `Assets/Scripts/Game/Map/MapTheme.cs`) |
| Cores, luz, névoa, obstáculos, arbustos e platôs de cada mapa (um arquivo por mapa) | `Assets/Resources/Conteudo/Mapas/` |
| Alcance da visão, arbusto e terreno alto | `Assets/Scripts/Core/Vision/VisionRules.cs` |
| Como o cenário é montado (formas de rochas, muros, marcos) | `Assets/Scripts/Game/Map/ArenaMapBuilder.cs` |

## Organização

```
Assets/
  Resources/Conteudo/  Conteúdo do jogo, separado do código (ver o LEIA-ME da pasta)
    Personagens/       um JSON por personagem, com as habilidades dele
    Itens/             itens.json e Icones/ (arte opcional)
    Mapas/             um JSON por mapa
  Scripts/Core/        Regras puras do GDD (C#, sem Unity) — servem para cliente e servidor
  Scripts/Game/        Camada Unity: campeão, habilidades, mobs, lojas, partida, controles, HUD, bot
  Scripts/Game/Map/    Gerador de cenário dos 3 mapas (malha única, cor por vértice)
  Resources/Conteudo/Mobs/  mobs.json: atributos e modelos dos mobs de cada mapa
  Resources/Shaders/   Shader leve do cenário (cor por vértice + brilho que pulsa)
  Scripts/Editor/      Menu "Arena" para criar a cena
  Tests/EditMode/      Testes das regras
docs/REDE.md           Plano de integração com o Photon Fusion
docs/CRIAR-PERSONAGENS.md  Como criar personagens e habilidades novos
docs/renderizacoes/    Capturas de personagens, mapas, mobs, itens, partidas em time, vídeo de espectador e HUD na visão do jogador (Arena > Gravar apresentação do HUD)
```

## Cenário e desempenho

O cenário inteiro de cada mapa é **uma malha só, com um material só** (1 chamada de desenho, mais 1 para o cristal/orbe do centro). Não há texturas, sombras em tempo real nem partículas: as cores vêm dos vértices, o brilho das brasas e cristais é feito no próprio shader, e a névoa é linear (a mais barata). Os colisores são caixas invisíveis, então o visual pode mudar sem mexer na jogabilidade. Tudo usa semente fixa, ou seja, o mapa sai idêntico em todos os aparelhos.

Na borda sul nada passa de 1,9 m de altura, para não tampar o personagem visto pela câmera.

As regras de visão estão em `Assets/Scripts/Core/Vision/VisionRules.cs` (alcance, distâncias de revelação), com teste. A névoa é recalculada 10 vezes por segundo, com poucos raios, e esconde os heróis inimigos e os mobs que o time não enxerga (Caio, 30/11); o minimapa só mostra o acampamento quando ele está à vista.

**HUD e efeitos (30/11):** o HUD da partida, o minimapa e os números de dano são Canvas (uGUI) montados uma vez, sem OnGUI na partida. O layout só é refeito quando a resolução ou o Editar HUD mudam, os textos são remontados no máximo 4 vezes por segundo e só trocam quando o valor muda, e o que mexe a cada quadro (vida, botões, analógico, avisos, minimapa) fica em Canvas próprio. Os efeitos dos golpes (`Game/Vfx/Vfx.cs`) usam pool: cada peça (faísca, clarão, coluna, corte, anel, estocada e as cópias do rastro) é criada uma vez, com o próprio material, e reaproveitada; `Vfx.Prewarm()` cria as mais usadas antes da luta. `VfxPool.Created` mostra quantas peças existem (deve parar de subir depois das primeiras lutas).

**Se você criou a cena antes desta versão**, rode **Arena > Criar cena do protótipo** de novo. A cena nova deixa a névoa ligada, o que faz a Unity incluir a névoa no build do celular.

## Limitações conhecidas

- Ainda é **local contra bots** (um jogador por aparelho; os outros são bots). O online com vários jogadores entra com o Photon Fusion (próximo passo).
- A arte da interface é provisória (caixas e círculos translúcidos); a posição de cada peça segue o esboço e pode ser mudada em Editar HUD. A tela Editar HUD ainda é OnGUI (só existe fora da partida).
- O pipeline é o URP, com dois perfis de gráficos (**Leve**, o padrão, e **Alto**, com sombra do sol e MSAA), trocados no menu. A opção de 120 fps (`TargetFrameRate` no `PrototypeBootstrap`) será ajustada quando medirmos num aparelho real.
- Os bots ainda morrem bastante para mobs e guardas; o equilíbrio deles segue sendo ajustado nas simulações.
