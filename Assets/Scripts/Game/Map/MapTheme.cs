using System;
using System.Collections.Generic;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>
    /// Posições que valem para todos os mapas (jogabilidade igual): renascimentos, lojas e acampamentos.
    /// Cada mapa muda o visual e a posição de obstáculos e arbustos.
    /// </summary>
    public static class ArenaLayout
    {
        public const float Length = 60f;
        public const float Width = 30f;

        public static readonly Vector3 SpawnBlue = new Vector3(-26f, 0f, 0f);
        public static readonly Vector3 SpawnRed = new Vector3(26f, 0f, 0f);

        public static readonly Vector3 MythicShop = Vector3.zero;

        public static readonly Vector3[] CommonShops =
        {
            new Vector3(-18f, 0f, 9f), new Vector3(-18f, 0f, -9f), new Vector3(-8f, 0f, -11f),
            new Vector3(18f, 0f, -9f), new Vector3(18f, 0f, 9f), new Vector3(8f, 0f, 11f),
        };

        public struct Camp
        {
            public Vector3 Center;
            public MobKind Kind;
            public int Count;

            public Camp(float x, float z, MobKind kind, int count)
            {
                Center = new Vector3(x, 0f, z);
                Kind = kind;
                Count = count;
            }
        }

        public static readonly Camp[] Camps =
        {
            new Camp(-10f, 5f, MobKind.Pequeno, 3),
            new Camp(10f, -5f, MobKind.Pequeno, 3),
            new Camp(-4f, -8f, MobKind.Medio, 1),
            new Camp(4f, 8f, MobKind.Medio, 1),
            new Camp(0f, -12f, MobKind.Grande, 1),
            new Camp(0f, 12f, MobKind.Grande, 1),
        };
    }

    public enum MapStyle
    {
        BrasaFria,
        BosqueDoVeu,
        CidadelaPartida,
    }

    /// <summary>Obstáculo que bloqueia passagem (e, no futuro, visão). Só metade do mapa: o resto é espelhado.</summary>
    public struct ObstacleSpec
    {
        public Vector2 Center;
        public Vector2 Size;
        public float Yaw;

        public ObstacleSpec(float x, float z, float sizeX, float sizeZ, float yaw = 0f)
        {
            Center = new Vector2(x, z);
            Size = new Vector2(sizeX, sizeZ);
            Yaw = yaw;
        }
    }

    /// <summary>Arbusto (área circular). Só metade do mapa: o resto é espelhado.</summary>
    public struct BushSpec
    {
        public Vector2 Center;
        public float Radius;

        public BushSpec(float x, float z, float radius)
        {
            Center = new Vector2(x, z);
            Radius = radius;
        }
    }

    public enum RampSide
    {
        Leste,
        Oeste,
        Norte,
        Sul,
    }

    /// <summary>Rampa encostada num lado do platô. Comprimento é a distância horizontal até o chão.</summary>
    public struct RampSpec
    {
        public RampSide Side;
        public float Width;
        public float Length;

        public RampSpec(RampSide side, float width = 2f, float length = 2.5f)
        {
            Side = side;
            Width = width;
            Length = length;
        }
    }

    /// <summary>
    /// Platô (terreno elevado) com rampas. Quem está embaixo não enxerga quem está em cima, a não ser bem de perto
    /// (ver VisionRules); quem está em cima enxerga normalmente. Só metade do mapa: o resto é espelhado.
    /// </summary>
    public struct PlateauSpec
    {
        public Vector2 Center;
        public Vector2 Size;
        public float Height;
        public RampSpec[] Ramps;

        public PlateauSpec(float x, float z, float sizeX, float sizeZ, float height, params RampSpec[] ramps)
        {
            Center = new Vector2(x, z);
            Size = new Vector2(sizeX, sizeZ);
            Height = height;
            Ramps = ramps;
        }

        /// <summary>Direção (no plano) do lado onde a rampa encosta, para fora do platô.</summary>
        public static Vector3 Outward(RampSide side)
        {
            switch (side)
            {
                case RampSide.Leste: return Vector3.right;
                case RampSide.Oeste: return Vector3.left;
                case RampSide.Norte: return Vector3.forward;
                default: return Vector3.back;
            }
        }

        public static RampSide Opposite(RampSide side)
        {
            switch (side)
            {
                case RampSide.Leste: return RampSide.Oeste;
                case RampSide.Oeste: return RampSide.Leste;
                case RampSide.Norte: return RampSide.Sul;
                default: return RampSide.Norte;
            }
        }

        /// <summary>O mesmo platô girado 180° em volta do centro do mapa (lado vermelho).</summary>
        public PlateauSpec Mirrored()
        {
            var ramps = new RampSpec[Ramps.Length];
            for (int i = 0; i < Ramps.Length; i++) ramps[i] = new RampSpec(Opposite(Ramps[i].Side), Ramps[i].Width, Ramps[i].Length);
            return new PlateauSpec(-Center.x, -Center.y, Size.x, Size.y, Height, ramps);
        }
    }

    /// <summary>
    /// Tema visual de um mapa: cores, luz, névoa e onde ficam obstáculos e arbustos.
    /// Tudo é cor por vértice num único material, então trocar de tema não custa nada em desempenho.
    /// </summary>
    public sealed class MapTheme
    {
        public string Id;
        public string Name;
        public string Tagline;
        public MapStyle Style;
        public int Seed;

        // Névoa (também é a cor do fundo da câmera) e luz.
        public Color Fog;
        public float FogStart;
        public float FogEnd;
        public Color AmbientSky;
        public Color AmbientEquator;
        public Color AmbientGround;
        public Color Sun;
        public float SunIntensity;
        public Vector3 SunEuler;

        // Chão.
        public Color GroundA;
        public Color GroundB;
        public Color Path;
        public Color Ledge;
        public Color Cliff;
        /// <summary>Fundo do abismo fora do mapa; alfa = brilho.</summary>
        public Color Abyss;

        // Detalhes.
        /// <summary>Cor de destaque que brilha (brasas, cogumelos, frisos dourados); alfa = brilho.</summary>
        public Color Accent;
        public Color Rock;
        public Color RockAlt;
        public Color Bush;
        public Color BushAlt;
        public Color Trim;

        // Material.
        public float EmissionBoost = 2f;
        public float PulseSpeed = 1.5f;
        public float PulseAmount = 0.3f;
        /// <summary>Cor que cobre o topo das peças marcadas (neve no Templo, musgo no Bosque).</summary>
        public Color TopColor = Color.white;
        public float TopAmount;
        public float WindStrength = 0.06f;

        // Céu de fundo em gradiente (opcional; sem ele o fundo é a cor da névoa).
        public bool HasSky;
        public Color SkyTop;
        public Color SkyHorizon;

        public ObstacleSpec[] Obstacles;
        public BushSpec[] Bushes;
        public PlateauSpec[] Plateaus;
    }

    /// <summary>
    /// Mapas carregados de Assets/Resources/Conteudo/Mapas (um JSON por mapa, ordenados por "order").
    /// Para criar um mapa novo, copie um JSON, troque o id, as cores e as posições, e escolha um "style"
    /// (BrasaFria, BosqueDoVeu ou CidadelaPartida) para os enfeites.
    /// </summary>
    public static class MapThemes
    {
        private static MapTheme[] _all;

        public static MapTheme[] All
        {
            get
            {
                if (_all == null) _all = Load();
                return _all;
            }
        }

        private static MapTheme[] Load()
        {
            var list = new List<KeyValuePair<int, MapTheme>>();
            foreach (var asset in Resources.LoadAll<TextAsset>(GameData.MapsFolder))
            {
                var data = JsonUtility.FromJson<MapData>(asset.text);
                if (data == null || string.IsNullOrEmpty(data.id))
                {
                    Debug.LogWarning("Arquivo de mapa ignorado (sem id): " + asset.name);
                    continue;
                }
                list.Add(new KeyValuePair<int, MapTheme>(data.order, data.ToTheme()));
            }
            list.Sort((a, b) => a.Key != b.Key ? a.Key.CompareTo(b.Key) : string.CompareOrdinal(a.Value.Id, b.Value.Id));
            if (list.Count == 0) throw new System.IO.FileNotFoundException("Nenhum mapa em Resources/" + GameData.MapsFolder);
            var result = new MapTheme[list.Count];
            for (int i = 0; i < list.Count; i++) result[i] = list[i].Value;
            return result;
        }
    }

    // ---------- Formato dos arquivos de mapa (JsonUtility) ----------

    [Serializable]
    public sealed class ObstacleData
    {
        public float x, z, sizeX, sizeZ, yaw;
    }

    [Serializable]
    public sealed class BushData
    {
        public float x, z, radius;
    }

    [Serializable]
    public sealed class RampData
    {
        public string side;
        public float width;
        public float length;
    }

    [Serializable]
    public sealed class PlateauData
    {
        public float x, z, sizeX, sizeZ, height;
        public RampData[] ramps;
    }

    /// <summary>Um mapa em JSON. Cores em hexadecimal (#RRGGBB ou #RRGGBBAA); posições só da metade azul (o resto é espelhado).</summary>
    [Serializable]
    public sealed class MapData
    {
        public int order;
        public string id;
        public string name;
        public string tagline;
        public string style;
        public int seed;
        public string fog;
        public float fogStart;
        public float fogEnd;
        public string ambientSky;
        public string ambientEquator;
        public string ambientGround;
        public string sun;
        public float sunIntensity;
        public float[] sunEuler;
        public string groundA;
        public string groundB;
        public string path;
        public string ledge;
        public string cliff;
        public string abyss;
        public string accent;
        public string rock;
        public string rockAlt;
        public string bush;
        public string bushAlt;
        public string trim;
        public float emissionBoost = 2f;
        public float pulseSpeed = 1.5f;
        public float pulseAmount = 0.3f;
        public string topColor;
        public float topAmount;
        public float windStrength = 0.06f;
        public string skyTop;
        public string skyHorizon;
        public ObstacleData[] obstacles;
        public BushData[] bushes;
        public PlateauData[] plateaus;

        public MapTheme ToTheme()
        {
            var theme = new MapTheme
            {
                Id = id,
                Name = name,
                Tagline = tagline,
                Style = Enum.TryParse(style, true, out MapStyle s) ? s : MapStyle.BrasaFria,
                Seed = seed,
                Fog = C(fog),
                FogStart = fogStart,
                FogEnd = fogEnd,
                AmbientSky = C(ambientSky),
                AmbientEquator = C(ambientEquator),
                AmbientGround = C(ambientGround),
                Sun = C(sun),
                SunIntensity = sunIntensity,
                SunEuler = sunEuler != null && sunEuler.Length >= 3 ? new Vector3(sunEuler[0], sunEuler[1], sunEuler[2]) : new Vector3(50f, -30f, 0f),
                GroundA = C(groundA),
                GroundB = C(groundB),
                Path = C(path),
                Ledge = C(ledge),
                Cliff = C(cliff),
                Abyss = C(abyss),
                Accent = C(accent),
                Rock = C(rock),
                RockAlt = C(rockAlt),
                Bush = C(bush),
                BushAlt = C(bushAlt),
                Trim = C(trim),
                EmissionBoost = emissionBoost,
                PulseSpeed = pulseSpeed,
                PulseAmount = pulseAmount,
                TopColor = string.IsNullOrEmpty(topColor) ? Color.white : C(topColor),
                TopAmount = topAmount,
                WindStrength = windStrength,
                HasSky = !string.IsNullOrEmpty(skyTop) && !string.IsNullOrEmpty(skyHorizon),
                SkyTop = string.IsNullOrEmpty(skyTop) ? Color.black : C(skyTop),
                SkyHorizon = string.IsNullOrEmpty(skyHorizon) ? Color.black : C(skyHorizon),
            };

            var obs = new List<ObstacleSpec>();
            if (obstacles != null) foreach (var o in obstacles) obs.Add(new ObstacleSpec(o.x, o.z, o.sizeX, o.sizeZ, o.yaw));
            theme.Obstacles = obs.ToArray();

            var bs = new List<BushSpec>();
            if (bushes != null) foreach (var b in bushes) bs.Add(new BushSpec(b.x, b.z, b.radius));
            theme.Bushes = bs.ToArray();

            var ps = new List<PlateauSpec>();
            if (plateaus != null)
            {
                foreach (var p in plateaus)
                {
                    var ramps = new List<RampSpec>();
                    if (p.ramps != null)
                    {
                        foreach (var r in p.ramps)
                        {
                            var side = Enum.TryParse(r.side, true, out RampSide rs) ? rs : RampSide.Leste;
                            ramps.Add(new RampSpec(side, r.width > 0f ? r.width : 2f, r.length > 0f ? r.length : 2.5f));
                        }
                    }
                    ps.Add(new PlateauSpec(p.x, p.z, p.sizeX, p.sizeZ, p.height, ramps.ToArray()));
                }
            }
            theme.Plateaus = ps.ToArray();
            return theme;
        }

        private static Color C(string hex)
        {
            return !string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;
        }
    }
}
