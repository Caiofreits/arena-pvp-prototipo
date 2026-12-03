using System.Collections.Generic;
using Arena.Core;
using Arena.Core.Data;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>
    /// Monta o protótipo inteiro por código: arena do tamanho do modo (120 x 60 m no 1x1 e 2x2, 160 x 80 m do 3x3 ao 5x5),
    /// lojas, acampamentos, grupos soltos de mobs, o jogador e bots nas outras vagas dos dois times. Basta uma cena vazia com este componente
    /// (menu Arena > Criar cena do protótipo). O cenário de cada mapa vem de <see cref="ArenaMapBuilder"/>.
    /// </summary>
    public sealed class PrototypeBootstrap : MonoBehaviour
    {
        /// <summary>
        /// Modo escolhido no menu (1x1, 2x2, 3x3 ou personalizada até 5x5). Estático para continuar escolhido ao voltar
        /// ao menu depois da partida. Decide o tamanho da arena, o gold por mob, a meta de abates e quantos bots entram.
        /// </summary>
        public static MatchSetup Setup = MatchSetup.For(MatchMode.Duelo1x1);
        private static int PlayersPerTeam => Setup.PlayersPerTeam;

        private GameDatabase _db;
        private bool _started;
        private Transform _world;
        private int _mapIndex;

        private static Vector3 SpawnBlue => ArenaLayout.SpawnBlue;
        private static Vector3 SpawnRed => ArenaLayout.SpawnRed;

        private void Awake()
        {
            // 60 fps por padrão, 120 como opção nas Configurações (GDD).
            GameSettings.ApplySaved();
            RenderProfiles.ApplySaved();
            Time.timeScale = 1f;
            // Vídeo de espectador pedido pelo editor (Arena > Gravar vídeo de espectador 3x3): partida 3x3 só com bots.
            bool spectator = SpectatorDirector.Requested(out string videoFolder);
            // Apresentação do HUD na visão do jogador (Arena > Gravar apresentação do HUD): também em 3x3.
            string showcaseFolder = null;
            bool showcase = !spectator && HudShowcase.Requested(out showcaseFolder);
            if (spectator || showcase) Setup = MatchSetup.For(MatchMode.Trio3x3);
            _db = GameData.Load();
            _mapIndex = Mathf.Clamp(MenuSession.MapIndex, 0, MapThemes.All.Length - 1);
            ArenaLayout.Configure(ArenaSizeRules.ForPlayersPerTeam(PlayersPerTeam));
            BuildWorld();
            if (spectator)
            {
                var order = _db.ChampionOrder;
                gameObject.AddComponent<SpectatorDirector>().Begin(this, order[Random.Range(0, order.Count)], videoFolder);
            }
            else if (showcase)
            {
                var order = _db.ChampionOrder;
                gameObject.AddComponent<HudShowcase>().Begin(this, order[Random.Range(0, order.Count)], showcaseFolder);
            }
            else
            {
                // Tela inicial, loja, perfil, grupo, seleção... (Caio, 29/11). Capturas do editor pedem uma tela específica.
                var menu = MenuController.Create(this, _db);
                if (!MenuCaptures.Requested(menu)) menu.ShowStart();
            }
        }

        // ---------- usado pelas telas fora da partida ----------

        public GameDatabase Database => _db;
        public int MapIndex => _mapIndex;

        /// <summary>Troca o mapa (voto ou sala personalizada): o cenário é refeito atrás das telas.</summary>
        public void SetMap(int index)
        {
            index = Mathf.Clamp(index, 0, MapThemes.All.Length - 1);
            MenuSession.MapIndex = index;
            if (index == _mapIndex && _world != null) return;
            _mapIndex = index;
            BuildWorld();
        }

        /// <summary>Muda o modo (tamanho do time, tempo, meta); a arena muda de tamanho se precisar.</summary>
        public void ApplySetup(MatchSetup setup) => ChangeSetup(setup);

        private void ChangeSetup(MatchSetup setup)
        {
            bool resize = setup.ArenaSize != Setup.ArenaSize;
            Setup = setup;
            if (!resize) return;
            ArenaLayout.Configure(setup.ArenaSize);
            BuildWorld();
        }

        /// <summary>
        /// Começa a partida no modo de <see cref="Setup"/>: o jogador na primeira vaga do time azul e bots nas outras
        /// vagas (aliados no azul, inimigos no vermelho), todos com personagens diferentes. Público para a simulação
        /// de teste, que também põe um bot no lugar do jogador.
        /// </summary>
        public Champion StartMatch(ChampionData playerChoice) => StartMatch(playerChoice, null);

        /// <summary>
        /// Começa com a escalação montada na seleção de campeões (cada vaga com o campeão e o apelido escolhidos).
        /// </summary>
        public Champion StartMatch(MatchLineup lineup) => StartMatch(lineup.Blue[0], lineup);

        private Champion StartMatch(ChampionData playerChoice, MatchLineup lineup)
        {
            _started = true;
            if (MenuController.Instance != null) MenuController.Instance.EnterMatch();
            var manager = new GameObject("Partida").AddComponent<MatchManager>();
            manager.gameObject.AddComponent<VisionSystem>();
            MatchManager.LocalTeam = 0;
            foreach (var shop in FindObjectsByType<ShopStation>(FindObjectsSortMode.None)) manager.RegisterShop(shop);

            // Os bots pegam personagens diferentes do jogador e entre si (30 personagens dão para 10 vagas).
            var options = new List<ChampionData>(_db.ChampionOrder);
            options.Remove(playerChoice);
            if (lineup != null)
            {
                foreach (var c in lineup.Blue) options.Remove(c);
                foreach (var c in lineup.Red) options.Remove(c);
                // Com 10 vagas e espelhos permitidos sobra campeão para substitutos; se não sobrar, volta a lista toda.
                if (options.Count == 0) options.AddRange(_db.ChampionOrder);
            }
            _unusedChampions = options;

            Champion player = null;
            for (int team = 0; team < MatchSetup.TeamCount; team++)
            {
                var slots = MatchSetup.SpawnSlots(team == 0 ? ArenaLayout.Data.SpawnBlue : ArenaLayout.Data.SpawnRed, PlayersPerTeam);
                for (int i = 0; i < slots.Length; i++)
                {
                    bool local = team == 0 && i == 0;
                    ChampionData data;
                    if (local) data = playerChoice;
                    else if (lineup != null) data = team == 0 ? lineup.Blue[i] : lineup.Red[i];
                    else data = TakeUnusedChampion();
                    var c = SpawnChampion(data, team, new Vector3(slots[i].X, 0f, slots[i].Z), local);
                    if (local)
                    {
                        player = c;
                        c.Nickname = ProfileStore.Nickname;
                    }
                    else
                    {
                        // "Bot" no 1x1 (como antes); nos times, aliado ou inimigo com número.
                        c.Nickname = lineup != null ? (team == 0 ? lineup.BlueNames[i] : lineup.RedNames[i])
                            : PlayersPerTeam == 1 ? "Bot" : (team == 0 ? "Bot aliado " : "Bot inimigo ") + (team == 0 ? i : i + 1);
                        c.gameObject.AddComponent<SimpleBot>();
                    }
                    manager.Register(c);
                }
            }

            var controls = player.gameObject.AddComponent<PlayerControls>();
            controls.Target = player;
            var hud = new GameObject("HUD").AddComponent<Hud>();
            hud.Player = player;
            hud.Controls = controls;
            _hud = hud;
            // Minimapa abaixo do inventário, com a névoa e a visão compartilhada do time (Caio, 29/11).
            _minimap = hud.gameObject.AddComponent<Minimap>();
            _minimap.Player = player;

            // Quem cai e não volta é trocado por um bot (Caio, 29/11). Por enquanto só a vaga deste aparelho; no
            // online cada jogador terá a sua (o servidor chama Disconnect/Reconnect).
            manager.AddSeat(player, true);
            manager.SpawnReplacementBot = SpawnReplacementBot;
            manager.SeatChanged += OnSeatChanged;

            var cam = Camera.main;
            if (cam == null)
            {
                cam = new GameObject("Main Camera").AddComponent<Camera>();
                cam.tag = "MainCamera";
            }
            var follow = cam.GetComponent<FollowCamera>();
            if (follow == null) follow = cam.gameObject.AddComponent<FollowCamera>();
            follow.Target = player.transform;
            cam.transform.position = player.transform.position + follow.Offset;

            // Peças dos efeitos criadas antes da luta: o primeiro golpe não engasga (pool, sem criar nada na partida).
            Vfx.Prewarm();
            manager.MobGoldMultiplier = MobGoldMultiplier(ArenaLayout.Size, PlayersPerTeam);
            manager.Begin(Setup.ToRules(), Setup.Label);
            // Névoa de guerra na tela: o que o time do jogador não enxerga fica escuro (Caio, 29/11).
            FogOfWar.Create(_world, player.Team);
            // Treino da primeira vez (Caio, 29/11): passos na tela e o bot inimigo só entra no fim.
            if (MenuSession.Tutorial) gameObject.AddComponent<TutorialDirector>().Begin(player, manager);
            return player;
        }

        private List<ChampionData> _unusedChampions;
        private Hud _hud;
        private Minimap _minimap;
        private int _replacements;

        private ChampionData TakeUnusedChampion()
        {
            int pick = Random.Range(0, _unusedChampions.Count);
            var data = _unusedChampions[pick];
            _unusedChampions.RemoveAt(pick);
            return data;
        }

        private Champion SpawnReplacementBot(int team, Vector3 spawn)
        {
            var bot = SpawnChampion(TakeUnusedChampion(), team, spawn, false);
            bot.Nickname = "Bot substituto " + (++_replacements);
            bot.gameObject.AddComponent<SimpleBot>();
            return bot;
        }

        /// <summary>
        /// A vaga deste aparelho mudou de personagem (o bot entrou no lugar) ou o jogador voltou: a tela passa a seguir
        /// o personagem da vaga, e os controles vão para ele quando o jogador está de volta.
        /// </summary>
        private void OnSeatChanged(MatchManager.Seat seat, Champion old, Champion current)
        {
            if (!seat.Local || current == null) return;
            bool playing = seat.Rule.Control == SeatControl.Jogador;
            if (old != null) old.SetLocalPlayer(false);
            current.SetLocalPlayer(playing);
            var controls = current.GetComponent<PlayerControls>();
            if (playing && controls == null) controls = current.gameObject.AddComponent<PlayerControls>();
            if (controls != null)
            {
                controls.Target = current;
                controls.enabled = playing;
            }
            if (_hud != null)
            {
                _hud.Player = current;
                _hud.Controls = controls;
            }
            if (_minimap != null) _minimap.Player = current;
            var follow = Camera.main != null ? Camera.main.GetComponent<FollowCamera>() : null;
            if (follow != null) follow.Target = current.transform;
            FollowCamera.SnapToTarget();
        }

        /// <summary>Gold por mob ajustado ao tamanho e ao modo (regra no Core), com os números de mobs.json.</summary>
        public static float MobGoldMultiplier(ArenaSize size, int playersPerTeam)
        {
            var fighter = MobCatalog.Stats(Arena.Core.Mobs.MobRole.Combatente);
            var caster = MobCatalog.Stats(Arena.Core.Mobs.MobRole.Conjurador);
            var elite = MobCatalog.Stats(Arena.Core.Mobs.MobRole.Elite);
            var reinforced = MobCatalog.Stats(Arena.Core.Mobs.MobRole.EliteReforcado);
            if (fighter == null || caster == null || elite == null || reinforced == null) return 1f;
            var rates = CampGoldRates.From(fighter.gold, caster.gold, fighter.respawn, elite.gold, elite.respawn, reinforced.gold, reinforced.respawn);
            return ArenaSizeRules.MobGoldMultiplier(size, playersPerTeam, rates);
        }

        private Champion SpawnChampion(ChampionData data, int team, Vector3 spawn, bool local)
        {
            var go = new GameObject(data.name);
            go.AddComponent<CharacterController>();
            var champion = go.AddComponent<Champion>();
            champion.Init(data, _db, team, spawn, local);
            return champion;
        }

        private void BuildWorld()
        {
            if (_world != null) Destroy(_world.gameObject);
            _world = new GameObject("Mundo").transform;

            if (Camera.main == null)
            {
                var cam = new GameObject("Main Camera").AddComponent<Camera>();
                cam.tag = "MainCamera";
                cam.transform.position = new Vector3(0f, 30f, -20f);
                cam.transform.LookAt(Vector3.zero);
            }

            // Chão, bordas, obstáculos, arbustos, luz e névoa do mapa escolhido; os mobs seguem o mesmo mapa.
            ArenaMapBuilder.Build(MapThemes.All[_mapIndex], _world);
            MobCatalog.CurrentMap = MapThemes.All[_mapIndex].Id;

            // Áreas de renascimento (sem loja e sem cura, como no GDD).
            Prims.Create(PrimitiveType.Cylinder, "Renascimento azul", SpawnBlue + Vector3.up * 0.02f, new Vector3(5f, 0.01f, 5f),
                new Color(0.2f, 0.4f, 0.8f), _world, false);
            Prims.Create(PrimitiveType.Cylinder, "Renascimento vermelho", SpawnRed + Vector3.up * 0.02f, new Vector3(5f, 0.01f, 5f),
                new Color(0.8f, 0.25f, 0.25f), _world, false);

            // Lojas comuns espelhadas (com guardas) e míticas (com guardião avançado): no centro na arena pequena,
            // no eixo central norte e sul na grande.
            foreach (var p in ArenaLayout.CommonShops) ShopStation.Create(ShopKind.Comum, p, _world);
            foreach (var p in ArenaLayout.MythicShops) ShopStation.Create(ShopKind.Mitica, p, _world);

            // Acampamentos de mobs (pequeno: 2 combatentes + 1 conjurador; médio: elite; grande: elite reforçado).
            Mob northElite = null, southElite = null;
            Vector3 northCamp = Vector3.zero, southCamp = Vector3.zero;
            foreach (var camp in ArenaLayout.Camps)
            {
                Mob first = SpawnCamp(camp.Center, camp.Kind, camp.Count);
                if (!camp.BossCamp) continue;
                if (camp.Center.z >= 0f) { northElite = first; northCamp = camp.Center; }
                else { southElite = first; southCamp = camp.Center; }
            }
            // Grupos soltos pelos caminhos: 1 combatente + 1 conjurador (mesma coleira e renascimento do pequeno).
            // Patrulham uma área em volta do ponto e atacam quem entrar nela (Caio, 29/11).
            for (int i = 0; i < ArenaLayout.RoamingGroups.Length; i++) SpawnRoamingGroup(ArenaLayout.RoamingGroups[i], i + 1);
            // Chefe (PROPOSTA): nasce num acampamento grande durante a partida.
            BossDirector.Create(_world, northElite, northCamp, southElite, southCamp);
        }

        private void SpawnRoamingGroup(Vector3 center, int seed)
        {
            var group = MobGroup.Create("Grupo solto " + seed, _world, center, true, seed);
            // Mesmo giro do resto do mapa: o lado vermelho é o azul girado 180°.
            float side = center.x > 0f || (center.x == 0f && center.z < 0f) ? -1f : 1f;
            var offset = new Vector3(0.9f * side, 0f, 0.5f * side);
            // Vaga 0 = combatente, vaga 2 = conjurador (regra do acampamento pequeno).
            group.Add(Mob.Spawn(MobKind.Pequeno, center + offset, _world, null, 0));
            group.Add(Mob.Spawn(MobKind.Pequeno, center - offset, _world, null, MobCampRulesSmallCaster));
        }

        private const int MobCampRulesSmallCaster = Arena.Core.Mobs.MobCampRules.SmallCampSize - 1;

        private Mob SpawnCamp(Vector3 center, MobKind kind, int count)
        {
            Mob first = null;
            // O acampamento agra junto: bater em um traz os outros, e chegar perto (4,5 m) também (Caio, 29/11).
            var group = MobGroup.Create("Acampamento", _world, center, false, 0, Arena.Core.Mobs.MobPatrolRules.CampAggroRadius);
            for (int i = 0; i < count; i++)
            {
                // O lado vermelho é o azul girado 180° (mesma simetria do mapa): o conjurador fica no mesmo lugar relativo.
                float baseAngle = center.x > 0f || (center.x == 0f && center.z < 0f) ? 180f : 0f;
                Vector3 offset = count == 1 ? Vector3.zero : Quaternion.Euler(0f, baseAngle + 360f / count * i, 0f) * Vector3.forward * 1.5f;
                var mob = Mob.Spawn(kind, center + offset, _world, null, i);
                group.Add(mob);
                if (first == null) first = mob;
            }
            return first;
        }
    }
}
