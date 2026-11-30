# Mapas 3D e mobs: progresso

Trabalho autônomo da madrugada de 29/11/2026 na branch `claude/mapas-3d` (criada a partir de `origin/claude/project-thread-rnyxj6`).
Direção de arte: [Direção de arte dos mapas](https://claude.ai/artifact/BnRpcMipZtRVSYUi8oQfaJ).
Quem retomar o trabalho: leia este arquivo primeiro. Nada aqui foi mesclado em outra branch.

## Como testar no PC

1. Abra o projeto no Unity 6000.0.30f1. Na primeira abertura o URP é ligado sozinho (menu **Arena > Configurar URP** faz o mesmo).
2. Abra `Assets/Scenes/Prototipo1x1.unity` (ou **Arena > Criar cena do protótipo**) e aperte Play.
3. No menu inicial, o botão **Gráficos: Leve/Alto** (canto inferior direito) troca o perfil. Alto liga a sombra do sol.
4. Capturas: **Arena > Gerar capturas dos mapas** grava JPGs em `docs/renderizacoes/` (ver o README de lá).

## Etapas

| Etapa | Situação |
| --- | --- |
| 1. URP com perfis Leve e Alto, shader do cenário em URP | feita (ver abaixo) |
| 2. Templo Gelado (antigo visual da Brasa Fria) | feita: primeira versão (ver capturas) |
| 3. Bosque do Véu | feita: primeira versão |
| 4. Cidadela Partida | feita: primeira versão |
| 5. Mobs dos 3 mapas (4 por mapa; boss como proposta) | feita (ver abaixo) |
| 6. Testes EditMode, partidas bot x bot, capturas finais | feita |

### 1. URP

- `Packages/manifest.json`: URP 17.0.3 (já vem com o editor, não baixa nada) e o módulo Image Conversion (para as capturas).
- `Assets/Scripts/Editor/UrpSetup.cs`: cria `Resources/Render/URP-Leve` e `URP-Alto` e liga o URP. Roda sozinho ao abrir o projeto se o URP estiver desligado (o `ProjectSettings` não é versionado).
  - Leve: sem sombra, sem MSAA, sem HDR. Padrão e também o do modo de 120 fps.
  - Alto: sombra do sol (1 cascata, 1024, 40 m), MSAA 2x.
- `Assets/Scripts/Game/Common/RenderProfiles.cs`: troca de perfil em jogo, salva no aparelho.
- `Arena/VertexLit` agora tem SubShader URP (cor por vértice, brilho que pulsa, névoa, sombra recebida e projetada, neve/musgo automático no topo, vento) e mantém o Built-in como reserva.
- `Arena/Sky`: céu em gradiente (cúpula), sem luz.
- Espaço de cor continua **Gamma**: as cores dos mapas foram escolhidas assim. Linear mudaria todas as cores.
- O pós-processo (LUT, bloom no Alto) ficou para depois: precisa de Volume na cena e referência ao URP no código de jogo.

## Problemas abertos

- Capturas em modo batch: trocar de perfil dentro de uma chamada não funciona; a ferramenta imita o Alto ligando sombra e MSAA no perfil ativo.

### 2 a 4. Mapas redesenhados (`ArenaMapBuilder.cs` + JSONs de `Conteudo/Mapas`)

Colisão, visão, arbustos e platôs continuam vindo do JSON (nenhuma posição mudou); só cores e arte.

- Comum: chão com sombra de contato "assada" nos vértices (obstáculos, arbustos, platôs, bordas), borda clara no topo dos platôs, escadarias nas rampas, céu em gradiente, nada acima de 2,5 m dentro da arena.
- Templo Gelado (`ruinas-brasa-fria.json`, id mantido `brasa_fria`): neve azulada média, lajes de pedra nas trilhas, blocos de templo escuros com neve no topo, paredes de gelo (obstáculos compridos), zimbros com neve, muro com estalactites, portão do templo ao norte, montanhas nevadas, 4 braseiros grandes no centro com chão alaranjado em volta, braseiros com fogo da cor do time atrás dos renascimentos. Sem magma.
- Bosque do Véu: grama clara, trilhas de terra, rochas cinza sem musgo no topo, troncos caídos e muros de ruína com musgo, moitas redondas azuladas, arco de ruína nos platôs, cristais ciano (cor do time) nos renascimentos, pinheiros e árvores só fora da arena, vento na vegetação.
- Cidadela Partida: lajotas claras grandes com canteiros de grama, casas brancas cortadas no térreo (obstáculos compridos), pilares de arco gótico (obstáculos quadrados), lanternas douradas, fenda com água azul, cascatas na borda, casas inteiras com telhado vermelho atrás da balaustrada, arcos góticos, ilhas flutuantes com cascatas, nuvens e céu rosado.
- Tamanho da malha do cenário: Templo ~82 mil vértices / 34 mil triângulos, Bosque ~123 mil / 48 mil, Cidadela ~102 mil / 41 mil (orçamento do doc: 100 mil triângulos de cenário).

### Acabamento dos mapas (pedido depois das primeiras capturas)

- Cidadela: a fenda virou um canal com meio-fio de pedra clara, um degrau escuro e água azul no fundo, cercado por margem de pedra clara; canteiros agora são lajotas inteiras de grama com borda.
- Bosque: o disco ciano do centro virou um círculo de pedrinhas e cristais pequenos.
- Templo Gelado: neve mais azul-acinzentada, montes de neve maiores, sulcos de pegadas, braseiros de 1,6 m com gaiola de ferro (a chama não passa de 2,5 m dentro da arena) e poças de luz laranja mais fortes.

### 5. Mobs (`Conteudo/Mobs/mobs.json`, `Core/Mobs/MobRules.cs`, `Game/Mobs/`)

- 4 mobs por mapa, modelos originais montados por peças (mesmo formato do `model` dos campeões), com animação simples: respiração, passo, golpe (preparo, golpe, volta) e golpe especial (ergue e bate). Peças com nome `brilho...` brilham.
  - Bosque: Lobo do Véu (combatente), Esporídeo (conjurador, esporos com lentidão), Guardião das Raízes (elite, raízes prendem 1 s), Sylvaron (chefe, dragão; raízes 1,2 s).
  - Templo Gelado: Cão de Obsidiana, Espectro da Brasa (fogo azulado, lentidão leve), Colosso da Forja (elite, lentidão 35%), Varkhûn (chefe, alterna golpe de gelo com lentidão e de fogo com +50% de dano).
  - Cidadela: Sentinela Fragmentada, Oráculo Arcano (feixe arcano, lentidão leve), Guardião Real (elite, atordoa 0,6 s), Aetherion (chefe, atordoa 0,8 s).
- Acampamentos: pequeno = 2 combatentes + 1 conjurador; médio = elite; grande = elite reforçado (visual do elite 20% maior). Guardas de loja usam o visual do combatente e o guardião avançado o do elite, com as regras de antes.
- Números por papel no JSON. Vida, gold e XP dos acampamentos continuam os de antes (pequeno 3 × 400 de vida / 45 de gold / 60 de XP no total; médio 900/50/60; grande 1800/120/150). Conjurador ataca a 6,5 m.
- Simetria: o lado vermelho é o azul girado 180°, inclusive a posição do conjurador no acampamento.
- **Chefe (PROPOSTA para o Caio validar)**: um por partida, nasce aos 5 min no acampamento grande do norte (o elite reforçado de lá some enquanto isso), renasce 3 min depois de morrer alternando norte e sul. Recompensa: 250 de gold (com o multiplicador de tempo) para cada campeão do time de quem deu o último golpe, sem bônus de dano (decisão do Caio, 29/11). 6000 de vida, golpe em área a cada 7 s com aviso de 1,2 s. Tudo em `mobs.json` (`boss` e papel `Chefe`).
- Testes: `MobRulesTests` (16 testes: composição dos acampamentos, 4 mobs com modelo por mapa, espécies diferentes, números de antes mantidos, efeitos válidos, agenda e recompensa do chefe). EditMode: 186/186.
- Capturas dos mobs: `docs/renderizacoes/mobs/<mapa>.jpg`.

### 6. Testes finais (29/11, madrugada)

- EditMode: 186/186 (`tools/rodar-testes.ps1`).
- PlayMode temporário (não versionado): uma partida bot contra bot de 10 min em cada mapa, com timeScale 5, sem `-nographics`. 3/3 sem erro nem exceção no log. Nos 3 mapas os mobs certos nasceram (combatente, conjurador, elite) e o chefe apareceu aos 300 s no acampamento norte (Sylvaron, Varkhûn, Aetherion). Na Cidadela um campeão morreu para mobs, então o dano dos mobs funciona.
- Não testado em partida: a morte do chefe e a recompensa (os bots não chegaram a matá-lo). Essa regra está coberta só pelos testes EditMode da agenda e da recompensa.
- Canal da Cidadela: nenhuma lajota toca mais o canal; o meio-fio é contínuo.

## Para o Caio decidir

1. Chefe (proposta): horário (5 min), renascimento (3 min, alterna norte/sul), vida (6000), recompensa (250 de gold por campeão do time; bônus de dano removido pelo Caio em 29/11).
2. Efeitos dos mobs: lentidão do Esporídeo (25%, 2 s), raízes do Guardião (1 s), atordoar do Guardião Real (0,6 s) e do Aetherion (0,8 s).
3. Nome do mapa: o id continua `brasa_fria` e o nome "Ruínas da Brasa Fria"; só a frase de apresentação mudou para o templo gelado. Trocar o nome?
4. Pós-processo (LUT/bloom no perfil Alto) e luz baked: ficaram para uma próxima etapa.
