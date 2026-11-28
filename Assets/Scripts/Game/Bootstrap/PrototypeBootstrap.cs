using System.Collections.Generic;
using Arena.Core;
using Arena.Core.Data;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>
    /// Monta o protótipo 1x1 inteiro por código: mapa pequeno (60 x 30 m), 6 lojas comuns, 1 loja mítica
    /// no centro, 4 acampamentos de mobs, o jogador e um bot. Basta uma cena vazia com este componente
    /// (menu Arena > Criar cena do protótipo).
    /// </summary>
    public sealed class PrototypeBootstrap : MonoBehaviour
    {
        public const float MapLength = 60f;
        public const float MapWidth = 30f;

        [Tooltip("Taxa de quadros alvo. O GDD pede 60 por padrão e 120 como opção.")]
        public int TargetFrameRate = 60;

        private GameDatabase _db;
        private bool _started;
        private Transform _world;

        private static readonly Vector3 SpawnBlue = new Vector3(-26f, 0f, 0f);
        private static readonly Vector3 SpawnRed = new Vector3(26f, 0f, 0f);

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
        }

        private void StartMatch(ChampionData playerChoice)
        {
            _started = true;
            var manager = new GameObject("Partida").AddComponent<MatchManager>();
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
            _world = new GameObject("Mundo").transform;

            if (FindFirstObjectByType<Light>() == null)
            {
                var light = new GameObject("Sol").AddComponent<Light>();
                light.type = LightType.Directional;
                light.shadows = LightShadows.None;
                light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            }
            if (Camera.main == null)
            {
                var cam = new GameObject("Main Camera").AddComponent<Camera>();
                cam.tag = "MainCamera";
                cam.transform.position = new Vector3(0f, 30f, -20f);
                cam.transform.LookAt(Vector3.zero);
            }
            Camera.main.backgroundColor = new Color(0.12f, 0.14f, 0.18f);
            Camera.main.clearFlags = CameraClearFlags.SolidColor;

            // Chão e bordas.
            Prims.Create(PrimitiveType.Cube, "Chão", new Vector3(0f, -0.5f, 0f), new Vector3(MapLength, 1f, MapWidth),
                new Color(0.32f, 0.36f, 0.3f), _world);
            var wall = new Color(0.25f, 0.25f, 0.28f);
            Prims.Create(PrimitiveType.Cube, "Borda N", new Vector3(0f, 1f, MapWidth / 2f + 0.5f), new Vector3(MapLength + 2f, 2f, 1f), wall, _world);
            Prims.Create(PrimitiveType.Cube, "Borda S", new Vector3(0f, 1f, -MapWidth / 2f - 0.5f), new Vector3(MapLength + 2f, 2f, 1f), wall, _world);
            Prims.Create(PrimitiveType.Cube, "Borda L", new Vector3(MapLength / 2f + 0.5f, 1f, 0f), new Vector3(1f, 2f, MapWidth), wall, _world);
            Prims.Create(PrimitiveType.Cube, "Borda O", new Vector3(-MapLength / 2f - 0.5f, 1f, 0f), new Vector3(1f, 2f, MapWidth), wall, _world);

            // Obstáculos espelhados (simetria central) para quebrar linha de visão e criar rotas.
            var rock = new Color(0.4f, 0.38f, 0.35f);
            foreach (var p in new[] { new Vector3(-13f, 0f, -3f), new Vector3(-4f, 0f, 4f), new Vector3(-20f, 0f, 2f) })
            {
                Prims.Create(PrimitiveType.Cube, "Rocha", p + Vector3.up, new Vector3(3f, 2f, 2f), rock, _world);
                Prims.Create(PrimitiveType.Cube, "Rocha", -p + Vector3.up, new Vector3(3f, 2f, 2f), rock, _world);
            }

            // Áreas de renascimento (sem loja e sem cura, como no GDD).
            Prims.Create(PrimitiveType.Cylinder, "Renascimento azul", SpawnBlue + Vector3.up * 0.02f, new Vector3(5f, 0.01f, 5f),
                new Color(0.2f, 0.4f, 0.8f), _world, false);
            Prims.Create(PrimitiveType.Cylinder, "Renascimento vermelho", SpawnRed + Vector3.up * 0.02f, new Vector3(5f, 0.01f, 5f),
                new Color(0.8f, 0.25f, 0.25f), _world, false);

            // Lojas: 6 comuns espelhadas e 1 mítica no centro.
            var shops = new[]
            {
                new Vector3(-18f, 0f, 9f), new Vector3(-18f, 0f, -9f), new Vector3(-8f, 0f, -11f),
                new Vector3(18f, 0f, -9f), new Vector3(18f, 0f, 9f), new Vector3(8f, 0f, 11f),
            };
            foreach (var p in shops) ShopStation.Create(ShopKind.Comum, p, _world);
            ShopStation.Create(ShopKind.Mitica, Vector3.zero, _world);

            // Acampamentos de mobs.
            SpawnCamp(new Vector3(-10f, 0f, 5f), MobKind.Pequeno, 3);
            SpawnCamp(new Vector3(10f, 0f, -5f), MobKind.Pequeno, 3);
            SpawnCamp(new Vector3(-4f, 0f, -8f), MobKind.Medio, 1);
            SpawnCamp(new Vector3(4f, 0f, 8f), MobKind.Medio, 1);
            SpawnCamp(new Vector3(0f, 0f, -12f), MobKind.Grande, 1);
            SpawnCamp(new Vector3(0f, 0f, 12f), MobKind.Grande, 1);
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
