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

        [Tooltip("Taxa de quadros alvo. O GDD pede 60 por padrão e 120 como opção.")]
        public int TargetFrameRate = 60;

        private GameDatabase _db;
        private bool _started;
        private Transform _world;
        private int _mapIndex;
        // Com 30 personagens a loja mostra uma página de cartões por vez.
        private const int CardsPerPage = 4;
        private int _page;

        private static Vector3 SpawnBlue => ArenaLayout.SpawnBlue;
        private static Vector3 SpawnRed => ArenaLayout.SpawnRed;

        private void Awake()
        {
            Application.targetFrameRate = TargetFrameRate;
            QualitySettings.vSyncCount = 0;
            RenderProfiles.ApplySaved();
            Time.timeScale = 1f;
            // Vídeo de espectador pedido pelo editor (Arena > Gravar vídeo de espectador 3x3): partida 3x3 só com bots.
            bool spectator = SpectatorDirector.Requested(out string videoFolder);
            // Apresentação do HUD na visão do jogador (Arena > Gravar apresentação do HUD): também em 3x3.
            string showcaseFolder = null;
            bool showcase = !spectator && HudShowcase.Requested(out showcaseFolder);
            if (spectator || showcase) Setup = MatchSetup.For(MatchMode.Trio3x3);
            _db = GameData.Load();
            ArenaLayout.Configure(ArenaSizeRules.ForPlayersPerTeam(PlayersPerTeam));
            BuildWorld();
            BuildPreviews();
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
        }

        private void OnGUI()
        {
            if (_started) return;
            // Configurações: Editar HUD fica só aqui, fora da partida (Caio, 29/11).
            if (HudEditor.IsOpen)
            {
                HudEditor.Draw();
                return;
            }
            float s = Screen.height / 720f;
            var title = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(30 * s), alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            title.normal.textColor = Color.white;
            var small = new GUIStyle(title) { fontSize = Mathf.RoundToInt(15 * s), fontStyle = FontStyle.Normal, wordWrap = true };
            var button = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(18 * s), fontStyle = FontStyle.Bold };
            var profile = ProfileStore.Current;

            GUI.Label(new Rect(0, 20 * s, Screen.width, 44 * s), "Arena PvP: protótipo " + Setup.Label, title);
            string shopTitle = PageCount > 1 ? "Loja de personagens  ·  página " + (_page + 1) + " de " + PageCount : "Loja de personagens";
            GUI.Label(new Rect(0, 62 * s, Screen.width, 30 * s), shopTitle, new GUIStyle(title) { fontSize = Mathf.RoundToInt(20 * s) });
            var money = new GUIStyle(title) { fontSize = Mathf.RoundToInt(20 * s), alignment = TextAnchor.MiddleRight };
            money.normal.textColor = new Color(1f, 0.85f, 0.4f);
            GUI.Label(new Rect(0, 20 * s, Screen.width - 24 * s, 34 * s), ProfileRules.CurrencyName + ": " + profile.Currency, money);
            // Apelido do jogador (aparece no placar da partida).
            GUI.Label(new Rect(24 * s, 20 * s, 90 * s, 30 * s), "Apelido", new GUIStyle(small) { alignment = TextAnchor.MiddleLeft });
            ProfileStore.Nickname = GUI.TextField(new Rect(100 * s, 22 * s, 180 * s, 28 * s), ProfileStore.Nickname, ProfileStore.NicknameMaxLength,
                new GUIStyle(GUI.skin.textField) { fontSize = Mathf.RoundToInt(16 * s) });

            // Cartões: modelo 3D girando, nome, classe e o botão de jogar ou comprar.
            float w = 250 * s, h = 360 * s, gap = 18 * s, top = 100 * s;
            var champions = _db.ChampionOrder;
            int pages = PageCount;
            _page = Mathf.Clamp(_page, 0, pages - 1);
            int first = _page * CardsPerPage;
            int last = Mathf.Min(champions.Count, first + CardsPerPage);
            int shown = last - first;
            float total = shown * w + (shown - 1) * gap;
            float x = Screen.width / 2f - total / 2f;
            if (pages > 1)
            {
                var arrow = new GUIStyle(button) { fontSize = Mathf.RoundToInt(26 * s) };
                GUI.enabled = _page > 0;
                if (GUI.Button(new Rect(x - 64 * s, top + h / 2f - 30 * s, 48 * s, 60 * s), "<", arrow)) _page--;
                GUI.enabled = _page < pages - 1;
                if (GUI.Button(new Rect(x + total + 16 * s, top + h / 2f - 30 * s, 48 * s, 60 * s), ">", arrow)) _page++;
                GUI.enabled = true;
            }
            for (int i = first; i < last; i++)
            {
                var c = champions[i];
                var card = new Rect(x, top, w, h);
                GUI.Box(card, GUIContent.none);
                if (_previews != null && i < _previews.Count && _previews[i].Texture != null)
                    GUI.DrawTexture(new Rect(x + 8 * s, top + 8 * s, w - 16 * s, 190 * s), _previews[i].Texture, ScaleMode.ScaleAndCrop);
                GUI.Label(new Rect(x, top + 202 * s, w, 28 * s), c.name, new GUIStyle(title) { fontSize = Mathf.RoundToInt(17 * s) });
                string classes = string.IsNullOrEmpty(c.secondaryClass) ? c.championClass : c.championClass + " / " + c.secondaryClass;
                GUI.Label(new Rect(x + 8 * s, top + 228 * s, w - 16 * s, 64 * s), classes + "\n" + c.description, small);

                var buttonRect = new Rect(x + 16 * s, top + h - 58 * s, w - 32 * s, 46 * s);
                if (ProfileStore.UnlockAllForTesting || profile.Owns(c.id, c.price))
                {
                    if (GUI.Button(buttonRect, "Jogar", button)) StartMatch(c);
                }
                else if (profile.Currency >= c.price)
                {
                    if (GUI.Button(buttonRect, "Comprar  " + c.price + " " + ProfileRules.CurrencyName, button)) ProfileStore.Buy(c.id, c.price);
                }
                else
                {
                    GUI.enabled = false;
                    GUI.Button(buttonRect, c.price + " " + ProfileRules.CurrencyName + "  (faltam " + (c.price - profile.Currency) + ")", button);
                    GUI.enabled = true;
                }
                x += w + gap;
            }

            GUI.Label(new Rect(0, 470 * s, Screen.width, 50 * s),
                "Cada partida terminada dá " + ProfileRules.CurrencyName + " (mais na vitória e para o MVP).\n" +
                "Teclado: WASD move, J ataca, K e L habilidades, Espaço especial (segure e use o mouse para mirar), Q frasco, E abre o baú.",
                small);

            // Escolha do mapa: o cenário troca na hora, atrás do menu.
            var maps = MapThemes.All;
            float mw = 250 * s, mh = 60 * s;
            float mx = Screen.width / 2f - (maps.Length * mw + (maps.Length - 1) * gap) / 2f;
            var mapStyle = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(15 * s), wordWrap = true };
            for (int i = 0; i < maps.Length; i++)
            {
                string label = (i == _mapIndex ? "» " : "") + maps[i].Name + "\n" + maps[i].Tagline;
                if (GUI.Button(new Rect(mx, 530 * s, mw, mh), label, mapStyle) && i != _mapIndex)
                {
                    _mapIndex = i;
                    BuildWorld();
                }
                mx += mw + gap;
            }

            // Atalhos de teste do protótipo (somem quando houver servidor).
            var testStyle = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(12 * s) };
            if (GUI.Button(new Rect(12 * s, Screen.height - 40 * s, 150 * s, 30 * s), "Teste: +500 " + ProfileRules.CurrencyName, testStyle))
                ProfileStore.GiveForTesting(500);
            if (GUI.Button(new Rect(170 * s, Screen.height - 40 * s, 150 * s, 30 * s), "Teste: zerar conta", testStyle))
                ProfileStore.ResetForTesting();
            // Libera os 30 para testar sem gastar Essência (não compra nada; desligar volta ao que a conta tem).
            if (GUI.Button(new Rect(546 * s, Screen.height - 40 * s, 190 * s, 30 * s),
                    "Teste: todos liberados: " + (ProfileStore.UnlockAllForTesting ? "Sim" : "Não"), testStyle))
                ProfileStore.ToggleUnlockAllForTesting();
            DrawModePicker(s, gap);

            // Perfil de gráficos do URP (Leve: sem sombra; Alto: sombra do sol e MSAA). Fica salvo no aparelho.
            if (GUI.Button(new Rect(Screen.width - 182 * s, Screen.height - 40 * s, 170 * s, 30 * s),
                    "Gráficos: " + (RenderProfiles.High ? "Alto" : "Leve"), testStyle))
                RenderProfiles.Toggle();
            // Posição, tamanho e opacidade de cada peça do HUD da partida, salvos no aparelho.
            if (GUI.Button(new Rect(Screen.width - 340 * s, Screen.height - 40 * s, 150 * s, 30 * s), "Editar HUD", testStyle))
                HudEditor.Open();
        }

        // ---------- escolha do modo: 1x1, 2x2, 3x3 ou personalizada (1 a 5 por time, tempo e meta) ----------

        private void DrawModePicker(float s, float gap)
        {
            var style = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(15 * s), fontStyle = FontStyle.Bold };
            var label = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(14 * s), alignment = TextAnchor.MiddleCenter };
            label.normal.textColor = Color.white;
            var modes = (MatchMode[])System.Enum.GetValues(typeof(MatchMode));
            float bw = 120 * s, bh = 34 * s, y = 598 * s;
            bool custom = Setup.Mode == MatchMode.Personalizada;
            float customWidth = custom ? 3 * (150 * s + gap) : 0f;
            float x = Screen.width / 2f - (modes.Length * (bw + gap) + customWidth) / 2f;
            foreach (var mode in modes)
            {
                string name = mode == MatchMode.Personalizada ? "Personalizada" : MatchSetup.PlayersFor(mode) + "x" + MatchSetup.PlayersFor(mode);
                if (GUI.Button(new Rect(x, y, bw, bh), (Setup.Mode == mode ? "» " : "") + name, style) && Setup.Mode != mode)
                    ChangeSetup(mode == MatchMode.Personalizada
                        ? MatchSetup.Custom(Setup.PlayersPerTeam, Setup.Minutes, Setup.KillTarget)
                        : MatchSetup.For(mode));
                x += bw + gap;
            }
            if (custom)
            {
                int players = Stepper(ref x, y, s, gap, Setup.PlayersPerTeam + "x" + Setup.PlayersPerTeam, label, style);
                int minutes = Stepper(ref x, y, s, gap, Setup.Minutes + " min", label, style);
                int target = Stepper(ref x, y, s, gap, "meta " + Setup.KillTarget, label, style);
                if (players != 0 || minutes != 0 || target != 0)
                {
                    int newPlayers = Setup.PlayersPerTeam + players;
                    // Ao mudar o tamanho do time, a meta vai junto para o padrão do novo tamanho.
                    int newTarget = players != 0 ? MatchSetup.DefaultKillTarget(newPlayers) : Setup.KillTarget + target * MatchSetup.KillTargetStep;
                    ChangeSetup(MatchSetup.Custom(newPlayers, Setup.Minutes + minutes, newTarget));
                }
            }
            GUI.Label(new Rect(0, y + bh, Screen.width, 22 * s),
                Setup.Label + ": " + Setup.Minutes + " min ou " + Setup.KillTarget + " abates do time  ·  vagas sem jogador ficam com bots", label);
        }

        /// <returns>−1, 0 ou +1 conforme o botão apertado.</returns>
        private static int Stepper(ref float x, float y, float s, float gap, string text, GUIStyle label, GUIStyle button)
        {
            float b = 30 * s, h = 34 * s;
            int delta = 0;
            if (GUI.Button(new Rect(x, y, b, h), "-", button)) delta = -1;
            GUI.Label(new Rect(x + b, y, 90 * s, h), text, label);
            if (GUI.Button(new Rect(x + b + 90 * s, y, b, h), "+", button)) delta = 1;
            x += 150 * s + gap;
            return delta;
        }

        private void ChangeSetup(MatchSetup setup)
        {
            bool resize = setup.ArenaSize != Setup.ArenaSize;
            Setup = setup;
            if (!resize) return;
            ArenaLayout.Configure(setup.ArenaSize);
            BuildWorld();
        }

        // ---------- vitrine da loja: cada personagem num pedestal, longe do mapa, filmado numa textura ----------

        private sealed class Preview
        {
            public Transform Stage;
            public ChampionRig Rig;
            public Camera Camera;
            public RenderTexture Texture;
            public string[] Poses;
            public float NextPose;
            public int PoseIndex;
        }

        private List<Preview> _previews;
        private int PageCount => Mathf.Max(1, (_db.ChampionOrder.Count + CardsPerPage - 1) / CardsPerPage);
        private static readonly Vector3 ShowcaseOrigin = new Vector3(3000f, 0f, 3000f);

        private void BuildPreviews()
        {
            _previews = new List<Preview>();
            for (int i = 0; i < _db.ChampionOrder.Count; i++)
            {
                var data = _db.ChampionOrder[i];
                var p = new Preview();
                p.Stage = new GameObject("Vitrine " + data.id).transform;
                p.Stage.position = ShowcaseOrigin + new Vector3(i * 30f, 0f, 0f);
                Prims.Create(PrimitiveType.Cylinder, "Pedestal", p.Stage.position + Vector3.down * 0.1f,
                    new Vector3(1.8f, 0.1f, 1.8f), new Color(0.22f, 0.2f, 0.26f), p.Stage, false);
                p.Rig = ChampionModel.Build(data, p.Stage);
                p.Rig.Showcase = true;
                float height = p.Rig.Height;

                p.Texture = new RenderTexture(320, 256, 16) { name = "Vitrine " + data.id };
                p.Camera = new GameObject("Câmera da vitrine").AddComponent<Camera>();
                p.Camera.transform.SetParent(p.Stage, false);
                p.Camera.transform.position = p.Stage.position + new Vector3(0f, height * 0.62f, height * 1.75f);
                p.Camera.transform.LookAt(p.Stage.position + Vector3.up * height * 0.48f);
                p.Camera.clearFlags = CameraClearFlags.SolidColor;
                p.Camera.backgroundColor = new Color(0.1f, 0.09f, 0.13f);
                p.Camera.fieldOfView = 40f;
                p.Camera.nearClipPlane = 0.1f;
                p.Camera.farClipPlane = 12f;
                p.Camera.targetTexture = p.Texture;

                // Na vitrine o personagem mostra os movimentos dos próprios golpes, um de cada vez.
                var poses = new List<string>();
                AddPose(poses, data.basicAttack?.vfx?.pose);
                if (data.abilities != null) foreach (var id in data.abilities) AddPose(poses, _db.Ability(id)?.vfx?.pose);
                AddPose(poses, _db.Ability(data.special)?.vfx?.pose);
                p.Poses = poses.ToArray();
                p.NextPose = 1.5f + (i % CardsPerPage) * 0.6f;
                _previews.Add(p);
            }
        }

        private static void AddPose(List<string> poses, string pose)
        {
            if (!string.IsNullOrEmpty(pose) && pose != "none") poses.Add(pose);
        }

        private void Update()
        {
            if (_started || _previews == null) return;
            // Só a página aberta é filmada e animada: 30 câmeras ligadas pesariam no celular.
            int first = _page * CardsPerPage;
            for (int i = 0; i < _previews.Count; i++)
            {
                var p = _previews[i];
                bool visible = i >= first && i < first + CardsPerPage;
                if (p.Camera.enabled != visible) p.Camera.enabled = visible;
                if (!visible) continue;
                p.Rig.transform.Rotate(0f, 35f * Time.deltaTime, 0f);
                p.NextPose -= Time.deltaTime;
                if (p.NextPose <= 0f && p.Poses.Length > 0)
                {
                    p.Rig.Play(p.Poses[p.PoseIndex % p.Poses.Length], 0.6f);
                    p.PoseIndex++;
                    p.NextPose = 2.2f;
                }
            }
        }

        private void DestroyPreviews()
        {
            if (_previews == null) return;
            foreach (var p in _previews)
            {
                if (p.Camera != null) p.Camera.targetTexture = null;
                if (p.Texture != null) p.Texture.Release();
                Destroy(p.Texture);
                if (p.Stage != null) Destroy(p.Stage.gameObject);
            }
            _previews = null;
        }

        /// <summary>
        /// Começa a partida no modo de <see cref="Setup"/>: o jogador na primeira vaga do time azul e bots nas outras
        /// vagas (aliados no azul, inimigos no vermelho), todos com personagens diferentes. Público para a simulação
        /// de teste, que também põe um bot no lugar do jogador.
        /// </summary>
        public Champion StartMatch(ChampionData playerChoice)
        {
            _started = true;
            DestroyPreviews();
            var manager = new GameObject("Partida").AddComponent<MatchManager>();
            manager.gameObject.AddComponent<VisionSystem>();
            MatchManager.LocalTeam = 0;
            foreach (var shop in FindObjectsByType<ShopStation>(FindObjectsSortMode.None)) manager.RegisterShop(shop);

            // Os bots pegam personagens diferentes do jogador e entre si (30 personagens dão para 10 vagas).
            var options = new List<ChampionData>(_db.ChampionOrder);
            options.Remove(playerChoice);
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
                    else
                    {
                        data = TakeUnusedChampion();
                    }
                    var c = SpawnChampion(data, team, new Vector3(slots[i].X, 0f, slots[i].Z), local);
                    if (local)
                    {
                        player = c;
                        c.Nickname = ProfileStore.Nickname;
                    }
                    else
                    {
                        // "Bot" no 1x1 (como antes); nos times, aliado ou inimigo com número.
                        c.Nickname = PlayersPerTeam == 1 ? "Bot" : (team == 0 ? "Bot aliado " : "Bot inimigo ") + (team == 0 ? i : i + 1);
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

            manager.MobGoldMultiplier = MobGoldMultiplier(ArenaLayout.Size, PlayersPerTeam);
            manager.Begin(Setup.ToRules(), Setup.Label);
            // Névoa de guerra na tela: o que o time do jogador não enxerga fica escuro (Caio, 29/11).
            FogOfWar.Create(_world, player.Team);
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
