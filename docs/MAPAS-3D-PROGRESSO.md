# Mapas 3D e mobs: progresso

Trabalho autônomo da madrugada de 29/11/2026 na branch `claude/mapas-3d` (criada a partir de `origin/claude/project-thread-rnyxj6`).
Direção de arte: [Direção de arte dos mapas](https://claude.ai/artifact/BnRpcMipZtRVSYUi8oQfaJ).
Quem retomar o trabalho: leia este arquivo primeiro. Nada aqui foi mesclado em outra branch.

## Como testar no PC

1. Abra o projeto no Unity 6000.0.30f1. Na primeira abertura o URP é ligado sozinho (menu **Arena > Configurar URP** faz o mesmo).
2. Abra `Assets/Scenes/Prototipo1x1.unity` (ou **Arena > Criar cena do protótipo**) e aperte Play.
3. No menu inicial, o botão **Gráficos: Leve/Alto** (canto inferior direito) troca o perfil. Alto liga a sombra do sol.
4. Capturas: **Arena > Gerar capturas dos mapas** grava JPGs em `docs/capturas/`.

## Etapas

| Etapa | Situação |
| --- | --- |
| 1. URP com perfis Leve e Alto, shader do cenário em URP | feita (ver abaixo) |
| 2. Templo Gelado (antigo visual da Brasa Fria) | feita: primeira versão (ver capturas) |
| 3. Bosque do Véu | feita: primeira versão |
| 4. Cidadela Partida | feita: primeira versão |
| 5. Mobs dos 3 mapas (4 por mapa; boss como proposta) | a fazer |
| 6. Testes EditMode, partidas bot x bot, capturas finais | a fazer |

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
