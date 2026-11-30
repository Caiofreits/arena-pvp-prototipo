# Arena PvP: guia para o Claude

Protótipo 1x1 de uma arena PvP mobile em 3D, tela horizontal. O design está no [GDD](https://claude.ai/artifact/Ew18wrH3nDFvEPyPENEWXW); o `README.md` explica como abrir e jogar.

- **Idioma:** responda e escreva comentários, commits e documentação em português. Nomes de código (classes, métodos, variáveis) em inglês, como já está.
- **Motor:** Unity 6 (6000.0 LTS), Built-in Render Pipeline, Input System novo. **Rede:** Photon Fusion 2 a integrar (`docs/REDE.md`).
- **Alvo:** celular leve, 60fps por padrão com opção de 120fps. Desempenho é requisito, não detalhe.

## Organização

| Pasta | O que tem | Regra |
| --- | --- | --- |
| `Assets/Scripts/Core` | Regras puras do GDD (dano, níveis, gold, itens, lojas, partida) | **Sem `UnityEngine`** (`noEngineReferences: true`). Só `System`. Roda igual no cliente e no servidor. |
| `Assets/Scripts/Game` | Camada Unity: campeão, habilidades, mobs, lojas, HUD, bot | Pode usar Unity. Lógica de regra fica no Core; aqui só aplica. |
| `Assets/Scripts/Editor` | Menu **Arena** | Só editor. |
| `Assets/Tests/EditMode` | Testes NUnit das regras do Core | Todo número do GDD que entrar no Core ganha teste. |
| `Assets/Resources/Data` | `champions.json` e `items.json` | Balanceamento mora aqui, não em constantes espalhadas. |

## Regras de código

1. **Sem alocação por quadro.** Em `Update`, `FixedUpdate`, `LateUpdate` e (no futuro) `FixedUpdateNetwork`: nada de `new List`, LINQ, `foreach` sobre `Dictionary.Keys` copiado, concatenação ou `$"..."` de string, lambdas que capturam variáveis, `GetComponent`, `Find*`, `Camera.main` repetido. Guarde referências em `Awake` e reutilize listas e buffers (`Physics.OverlapSphereNonAlloc`).
2. **Unity não é .NET de servidor.** Não use `record`, `init`, `async/await` com `Task` em gameplay, injeção de dependência nem nullable reference types. Prefira campos `[SerializeField] private`, `struct` para dados pequenos e corrotinas ou timers simples.
3. **`== null` em objetos da Unity**, nunca `?.`, `??` ou `is null` (o operador da Unity detecta objeto destruído).
4. **Pronto para rede:** o `Champion` recebe só comandos (`SetMoveInput`, `SetAttackHeld`, `TryCast`, `UseConsumable`). Não leia input direto dentro de gameplay. Nada de `Random` sem semente nem `Time.time` em regra de jogo que precisará ser determinística no servidor.
5. **Números do GDD** (tetos de atributos, 85% das especiais, multiplicadores de gold, renascimento) ficam no Core, com nome, e têm teste. Se uma mudança contradiz o GDD, avise em vez de mudar em silêncio.
6. **Arquivos `.meta`:** ao criar ou mover arquivo em `Assets/`, a Unity gera o `.meta` ao abrir o projeto. Não invente GUIDs à mão; se mover um arquivo existente, mova o `.meta` junto.
7. Mudanças pequenas e focadas. Não reformate arquivos inteiros.

## Revisar e testar

- **`/revisar`** chama o agente `revisor-unity` sobre o que mudou (ou sobre um arquivo/pasta que você indicar).
- **`/testar`** chama o agente `testador-unity`: escreve ou atualiza testes EditMode e, se houver Unity instalado na máquina, roda com `tools/rodar-testes.ps1`.

### Rodar os testes

- **No editor:** Window > General > Test Runner > EditMode > Run All.
- **Pela linha de comando (Windows):** com o editor **fechado** para este projeto,
  ```powershell
  powershell -ExecutionPolicy Bypass -File tools/rodar-testes.ps1
  ```
  O script acha o Unity 6000.0.x instalado pelo Hub (ou use `-UnityExe` / variável `UNITY_EXE`), roda os testes EditMode e mostra o resumo e as falhas. Resultados em `Logs/testes-editmode.xml`.
- **Em sessão na nuvem** (sem Unity): os testes do Core rodam com `tools/testes-dotnet/rodar.sh` (.NET 8 + NUnit + shim mínimo da UnityEngine; instale com `apt-get install -y dotnet-sdk-8.0`). Testes que usem outra API da UnityEngine não compilam ali. A camada Game não é compilada; diga isso claramente.
