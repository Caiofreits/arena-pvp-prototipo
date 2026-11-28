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

        public ObstacleSpec[] Obstacles;
        public BushSpec[] Bushes;
        public PlateauSpec[] Plateaus;
    }

    public static class MapThemes
    {
        public static readonly MapTheme BrasaFria = new MapTheme
        {
            Id = "brasa_fria",
            Name = "Ruínas da Brasa Fria",
            Tagline = "Templo arruinado num vale vulcânico já frio",
            Style = MapStyle.BrasaFria,
            Seed = 1301,
            Fog = new Color(0.12f, 0.07f, 0.06f),
            FogStart = 28f,
            FogEnd = 70f,
            AmbientSky = new Color(0.36f, 0.31f, 0.36f),
            AmbientEquator = new Color(0.32f, 0.24f, 0.2f),
            AmbientGround = new Color(0.3f, 0.14f, 0.07f),
            Sun = new Color(1f, 0.84f, 0.68f),
            SunIntensity = 0.95f,
            SunEuler = new Vector3(52f, -35f, 0f),
            GroundA = new Color(0.2f, 0.18f, 0.17f),
            GroundB = new Color(0.29f, 0.25f, 0.22f),
            Path = new Color(0.44f, 0.4f, 0.36f),
            Ledge = new Color(0.14f, 0.12f, 0.12f),
            Cliff = new Color(0.12f, 0.1f, 0.1f),
            Abyss = new Color(0.55f, 0.16f, 0.04f, 0.55f),
            Accent = new Color(1f, 0.45f, 0.1f, 1f),
            Rock = new Color(0.27f, 0.24f, 0.23f),
            RockAlt = new Color(0.46f, 0.41f, 0.36f),
            Bush = new Color(0.55f, 0.22f, 0.12f),
            BushAlt = new Color(0.68f, 0.38f, 0.16f),
            Trim = new Color(0.36f, 0.33f, 0.34f),
            EmissionBoost = 1.8f,
            PulseSpeed = 1.3f,
            PulseAmount = 0.35f,
            Obstacles = new[]
            {
                new ObstacleSpec(-13f, -4.4f, 3f, 1.4f),
                new ObstacleSpec(-4f, 4f, 3f, 2f),
                new ObstacleSpec(-21.5f, 3f, 2.5f, 2f),
                new ObstacleSpec(-24f, -8f, 2f, 3f),
                new ObstacleSpec(-11f, 11f, 2.5f, 2f),
                new ObstacleSpec(-23f, 8f, 1f, 2.6f),
            },
            Bushes = new[]
            {
                new BushSpec(-12.5f, -8.5f, 1.6f),
                new BushSpec(-7f, -2.5f, 1.5f),
                new BushSpec(-20.5f, -3.5f, 1.6f),
                new BushSpec(-4f, 13f, 1.6f),
                new BushSpec(-13.5f, 6.5f, 1.2f),
                // Capim em cima do mirante: emboscada do alto.
                new BushSpec(-12.5f, 0.6f, 1f),
            },
            Plateaus = new[]
            {
                // Mirante do templo, com rampa para o centro e para a base.
                new PlateauSpec(-13f, 0f, 4.5f, 3f, 0.9f, new RampSpec(RampSide.Leste), new RampSpec(RampSide.Oeste)),
            },
        };

        public static readonly MapTheme BosqueDoVeu = new MapTheme
        {
            Id = "bosque_do_veu",
            Name = "Bosque do Véu",
            Tagline = "Floresta antiga sob neblina, com cogumelos que brilham",
            Style = MapStyle.BosqueDoVeu,
            Seed = 2203,
            Fog = new Color(0.14f, 0.21f, 0.2f),
            FogStart = 24f,
            FogEnd = 60f,
            AmbientSky = new Color(0.38f, 0.48f, 0.5f),
            AmbientEquator = new Color(0.26f, 0.34f, 0.3f),
            AmbientGround = new Color(0.12f, 0.16f, 0.12f),
            Sun = new Color(0.86f, 0.95f, 0.88f),
            SunIntensity = 0.85f,
            SunEuler = new Vector3(58f, 25f, 0f),
            GroundA = new Color(0.17f, 0.3f, 0.24f),
            GroundB = new Color(0.25f, 0.38f, 0.26f),
            Path = new Color(0.36f, 0.29f, 0.2f),
            Ledge = new Color(0.12f, 0.2f, 0.16f),
            Cliff = new Color(0.16f, 0.14f, 0.12f),
            Abyss = new Color(0.12f, 0.3f, 0.28f, 0.2f),
            Accent = new Color(0.35f, 0.95f, 0.9f, 0.9f),
            Rock = new Color(0.36f, 0.38f, 0.36f),
            RockAlt = new Color(0.26f, 0.46f, 0.24f),
            Bush = new Color(0.18f, 0.45f, 0.25f),
            BushAlt = new Color(0.28f, 0.55f, 0.3f),
            Trim = new Color(0.36f, 0.25f, 0.16f),
            EmissionBoost = 1.6f,
            PulseSpeed = 0.9f,
            PulseAmount = 0.4f,
            Obstacles = new[]
            {
                new ObstacleSpec(-8f, -3.5f, 4f, 1.2f, 25f),
                new ObstacleSpec(-24f, 6f, 2.2f, 2.2f),
                new ObstacleSpec(-12f, 10f, 3f, 1.2f, -30f),
                new ObstacleSpec(-20f, -2f, 3.5f, 1.2f, 80f),
                new ObstacleSpec(-6f, 5f, 2f, 1.8f),
            },
            Bushes = new[]
            {
                new BushSpec(-17.5f, 3f, 1.5f),
                new BushSpec(-8.5f, -6.8f, 1.3f),
                new BushSpec(-25f, 10f, 2f),
                new BushSpec(-14f, -12.5f, 1.4f),
                new BushSpec(-10.5f, 1.5f, 1.3f),
                new BushSpec(-14f, -1f, 1f),
                new BushSpec(-3.5f, -13f, 1.1f),
            },
            Plateaus = new[]
            {
                // Colina de raízes, subindo pelo norte ou pelo sul.
                new PlateauSpec(-14f, -1f, 3.5f, 4f, 0.8f, new RampSpec(RampSide.Norte, 2f, 2.4f), new RampSpec(RampSide.Sul, 2f, 2.4f)),
            },
        };

        public static readonly MapTheme CidadelaPartida = new MapTheme
        {
            Id = "cidadela_partida",
            Name = "Cidadela Partida",
            Tagline = "Cidade flutuante de pedra clara, rachada ao meio",
            Style = MapStyle.CidadelaPartida,
            Seed = 3307,
            Fog = new Color(0.72f, 0.82f, 0.92f),
            FogStart = 32f,
            FogEnd = 85f,
            AmbientSky = new Color(0.62f, 0.7f, 0.82f),
            AmbientEquator = new Color(0.55f, 0.55f, 0.52f),
            AmbientGround = new Color(0.36f, 0.34f, 0.3f),
            Sun = new Color(1f, 0.97f, 0.9f),
            SunIntensity = 1.05f,
            SunEuler = new Vector3(55f, -40f, 0f),
            GroundA = new Color(0.72f, 0.69f, 0.62f),
            GroundB = new Color(0.62f, 0.58f, 0.52f),
            Path = new Color(0.42f, 0.56f, 0.3f),
            Ledge = new Color(0.58f, 0.55f, 0.5f),
            Cliff = new Color(0.5f, 0.47f, 0.43f),
            Abyss = new Color(0.86f, 0.92f, 1f, 0.45f),
            Accent = new Color(0.95f, 0.75f, 0.3f, 0.35f),
            Rock = new Color(0.78f, 0.75f, 0.68f),
            RockAlt = new Color(0.6f, 0.57f, 0.52f),
            Bush = new Color(0.28f, 0.5f, 0.26f),
            BushAlt = new Color(0.36f, 0.6f, 0.3f),
            Trim = new Color(0.85f, 0.66f, 0.28f),
            EmissionBoost = 1.2f,
            PulseSpeed = 0.6f,
            PulseAmount = 0.15f,
            Obstacles = new[]
            {
                new ObstacleSpec(-12f, -4.5f, 4f, 1f),
                new ObstacleSpec(-5f, 4f, 1f, 3.5f),
                new ObstacleSpec(-22.5f, 5f, 2.5f, 1f),
                new ObstacleSpec(-25f, -6f, 1.2f, 1.2f),
                new ObstacleSpec(-12f, 12f, 3f, 1f),
                new ObstacleSpec(-6f, -3f, 1.2f, 1.2f),
            },
            Bushes = new[]
            {
                new BushSpec(-8f, -7f, 1.4f),
                new BushSpec(-21f, -3f, 1.5f),
                new BushSpec(-13.5f, 7.5f, 1.3f),
                new BushSpec(-14f, 1.8f, 1f),
            },
            Plateaus = new[]
            {
                // Terraço com escadarias para o sul e para a base.
                new PlateauSpec(-15f, 1.5f, 4.5f, 3f, 1f, new RampSpec(RampSide.Sul, 2f, 2.6f), new RampSpec(RampSide.Oeste, 2f, 2.6f)),
            },
        };

        public static readonly MapTheme[] All = { BrasaFria, BosqueDoVeu, CidadelaPartida };
    }
}
