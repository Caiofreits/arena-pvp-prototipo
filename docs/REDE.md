# Plano de rede: Photon Fusion

O GDD pede servidor autoritativo (anti-trapaça), simulação em taxa fixa e 60/120fps jogando igual.
O Photon Fusion 2 em **modo Server/Host** cobre isso com previsão no cliente e correção de atraso.

## Por que o código já está separado

- `Assets/Scripts/Core` não depende da Unity: as mesmas regras rodam no servidor e no cliente.
- O `Champion` só recebe **comandos** (`SetMoveInput`, `SetAttackHeld`, `TryCast`, `UseConsumable`).
  Hoje quem manda é o `PlayerControls` (jogador) ou o `SimpleBot`. Na rede, quem manda é o input do Fusion.

## Passos

1. Baixar o **Photon Fusion 2** (Asset Store ou dashboard da Photon) e importar no projeto. A pasta `Assets/Photon/` fica fora do Git (ver `.gitignore`).
2. Criar um App ID de Fusion no dashboard da Photon e colar em `Fusion > Network Project Config`.
3. Criar uma `struct ArenaInput : INetworkInput` com: direção do analógico (`Vector2`), ataque segurado (`NetworkBool`) e botões apertados (`NetworkButtons`: habilidade 1, habilidade 2, especial, frasco).
4. `PlayerControls` passa a preencher o `ArenaInput` em `OnInput` em vez de chamar o `Champion` direto.
5. Transformar o `Champion` em `NetworkBehaviour`. O movimento e as ações vão para `FixedUpdateNetwork`, e vida, gold, nível, recargas e itens viram `[Networked]`.
6. `MatchManager`, `ShopStation` e `Mob` rodam só com `HasStateAuthority` (servidor). Os clientes só mostram o estado.
7. Taxa de simulação de 30 ticks/s, com interpolação no cliente, para 60 e 120fps jogarem igual (GDD, Requisitos técnicos).
8. Matchmaking por região: no começo, uma sala por partida (`StartGame` com `SessionName`). A busca por MMR vem com a ranqueada.

## Ordem sugerida

1. Duas instâncias no mesmo computador, em modo Host (o Multiplayer Play Mode da Unity 6).
2. Servidor dedicado headless, com build Linux Server.
3. Teste em dois celulares, com medição de ping e de quadros.
