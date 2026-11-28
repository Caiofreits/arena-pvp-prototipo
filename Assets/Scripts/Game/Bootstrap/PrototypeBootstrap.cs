using System.Collections.Generic;
using Arena.Core;
using Arena.Core.Data;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>
    /// Monta o protótipo 1x1 inteiro por código: mapa pequeno (60 x 30 m), 6 lojas comuns, 1 loja mítica
    /// no centro, acampamentos de mobs, o jogador e um bot. Basta uma cena vazia com este componente
    /// (menu Arena > Criar cena do protótipo). O cenário de cada mapa vem de <see cref="ArenaMapBuilder"/>.
    /// </summary>
    public sealed class PrototypeBootstrap : MonoBehaviour
    {
        public const float MapLength = ArenaLayout.Length;
        public const float MapWidth = ArenaLayout.Width;

        [Tooltip("Taxa de quadros alvo. O GDD pede 60 por padrão e 120 como opção.")]
        public int TargetFrameRate = 60;

        private GameDatabase _db;
        private bool _started;
        private Transform _world;
        private int _mapIndex;

        private static Vector3 SpawnBlue => ArenaLayout.SpawnBlue;
        private static Vector3 SpawnRed => ArenaLayout.SpawnRed;

        private void Awake()
        {
            Application.targetFrameRate = TargetFrameRate;
            QualitySettings.vSyncCount = 0;
            Time.timeScale = 1f;
            _db = GameData.Load();
            BuildWorld();
        }

        private void OnGUI()
        {
            if (_started) return;
            float s = Screen.height / 720f;
            var style = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(20 * s), wordWrap = true };
            var title = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(30 * s), alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            title.normal.textColor = Color.white;
            GUI.Label(new Rect(0, 60 * s, Screen.width, 50 * s), "Arena PvP: protótipo 1x1", title);
            GUI.Label(new Rect(0, 110 * s, Screen.width, 40 * s), "Escolha seu personagem", new GUIStyle(title) { fontSize = Mathf.RoundToInt(20 * s) });

            float w = 260 * s, h = 150 * s, gap = 20 * s;
            float total = _db.ChampionOrder.Count * w + (_db.ChampionOrder.Count - 1) * gap;
            float x = Screen.width / 2f - total / 2f;
            foreach (var c in _db.ChampionOrder)
            {
                if (GUI.Button(new Rect(x, 180 * s, w, h), c.name + "\n" + c.championClass + "\n\n" + c.description, style))
                    StartMatch(c);
                x += w + gap;
            }
            GUI.Label(new Rect(0, 360 * s, Screen.width, 120 * s),
                "Toque/mouse: analógico à esquerda, botões à direita.\nTeclado: WASD move, J ataca, K e L habilidades, Espaço especial, Q frasco, E abre o baú.",
                new GUIStyle(title) { fontSize = Mathf.RoundToInt(16 * s), fontStyle = FontStyle.Normal });

            // Escolha do mapa: o cenário troca na hora, atrás do menu.
            var maps = MapThemes.All;
            float mw = 250 * s, mh = 64 * s;
            float mx = Screen.width / 2f - (maps.Length * mw + (maps.Length - 1) * gap) / 2f;
            var mapStyle = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(15 * s), wordWrap = true };
            for (int i = 0; i < maps.Length; i++)
            {
                string label = (i == _mapIndex ? "» " : "") + maps[i].Name + "\n" + maps[i].Tagline;
                if (GUI.Button(new Rect(mx, 490 * s, mw, mh), label, mapStyle) && i != _mapIndex)
                {
                    _mapIndex = i;
                    BuildWorld();
                }
                mx += mw + gap;
            }
        }

        private void StartMatch(ChampionData playerChoice)
        {
            _started = true;
            var manager = new GameObject("Partida").AddComponent<MatchManager>();
            manager.gameObject.AddComponent<VisionSystem>();
            MatchManager.LocalTeam = 0;
            foreach (var shop in FindObjectsByType<ShopStation>(FindObjectsSortMode.None)) manager.RegisterShop(shop);

            // O bot pega um personagem diferente do jogador.
            var options = new List<ChampionData>(_db.ChampionOrder);
            options.Remove(playerChoice);
            var botChoice = options[Random.Range(0, options.Count)];

            var player = SpawnChampion(playerChoice, 0, SpawnBlue, true);
            var bot = SpawnChampion(botChoice, 1, SpawnRed, false);
            bot.gameObject.AddComponent<SimpleBot>();
            manager.Register(player);
            manager.Register(bot);

            var controls = player.gameObject.AddComponent<PlayerControls>();
            controls.Target = player;
            var hud = new GameObject("HUD").AddComponent<Hud>();
            hud.Player = player;
            hud.Controls = controls;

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

            manager.Begin(MatchRules.Prototype1v1());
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

            // Chão, bordas, obstáculos, arbustos, luz e névoa do mapa escolhido.
            ArenaMapBuilder.Build(MapThemes.All[_mapIndex], _world);

            // Áreas de renascimento (sem loja e sem cura, como no GDD).
            Prims.Create(PrimitiveType.Cylinder, "Renascimento azul", SpawnBlue + Vector3.up * 0.02f, new Vector3(5f, 0.01f, 5f),
                new Color(0.2f, 0.4f, 0.8f), _world, false);
            Prims.Create(PrimitiveType.Cylinder, "Renascimento vermelho", SpawnRed + Vector3.up * 0.02f, new Vector3(5f, 0.01f, 5f),
                new Color(0.8f, 0.25f, 0.25f), _world, false);

            // Lojas: 6 comuns espelhadas e 1 mítica no centro.
            foreach (var p in ArenaLayout.CommonShops) ShopStation.Create(ShopKind.Comum, p, _world);
            ShopStation.Create(ShopKind.Mitica, ArenaLayout.MythicShop, _world);

            // Acampamentos de mobs.
            foreach (var camp in ArenaLayout.Camps) SpawnCamp(camp.Center, camp.Kind, camp.Count);
        }

        private void SpawnCamp(Vector3 center, MobKind kind, int count)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 offset = count == 1 ? Vector3.zero : Quaternion.Euler(0f, 360f / count * i, 0f) * Vector3.forward * 1.5f;
                Mob.Spawn(kind, center + offset, _world);
            }
        }
    }
}
