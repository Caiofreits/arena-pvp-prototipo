using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Arena.Game
{
    /// <summary>Libera a malha e o material gerados quando o cenário é destruído (ao trocar de mapa no menu).</summary>
    public sealed class GeneratedMesh : MonoBehaviour
    {
        public Mesh Mesh;
        public Material Material;

        private void OnDestroy()
        {
            if (Mesh != null) Destroy(Mesh);
            if (Material != null) Destroy(Material);
        }
    }

    /// <summary>
    /// Monta o cenário de um mapa por código, sem nenhum arquivo de arte:
    /// chão, bordas, obstáculos, arbustos, bases das lojas, marco da loja mítica, detalhes soltos, luz e névoa.
    ///
    /// Desempenho (celular): quase tudo vira UMA malha com UM material de cor por vértice, ou seja,
    /// 1 chamada de desenho para o cenário inteiro (mais 1 para o objeto flutuante do centro).
    /// Sem texturas, sem sombras em tempo real, sem partículas. Os colisores são caixas invisíveis
    /// nas mesmas posições de jogo, então trocar o visual não muda a jogabilidade.
    ///
    /// Tudo é gerado com semente fixa, então o mapa sai idêntico em todos os aparelhos (importante para o online).
    /// </summary>
    public static class ArenaMapBuilder
    {
        public static void Build(MapTheme theme, Transform parent)
        {
            new Context(theme, parent).Run();
        }

        private struct ClearPoint
        {
            public Vector3 Position;
            public float Radius;

            public ClearPoint(Vector3 position, float radius)
            {
                Position = position;
                Radius = radius;
            }
        }

        private struct Edge
        {
            public Vector3 Start;
            public Vector3 Dir;
            public float Length;
            public Vector3 Inward;
            public bool North;
            public bool South;
        }

        private sealed class Context
        {
            /// <summary>Camada "Ignore Raycast": colide com personagens, mas não atrapalha o toque nos baús.</summary>
            private const int IgnoreRaycastLayer = 2;
            private const float HalfLength = ArenaLayout.Length / 2f;
            private const float HalfWidth = ArenaLayout.Width / 2f;
            private const float LedgeSize = 4f;
            private const float AbyssDepth = 12f;
            /// <summary>Altura máxima de algo na borda sul, para não tampar o jogador visto pela câmera.</summary>
            private const float SouthMaxHeight = 1.9f;

            private readonly MapTheme _t;
            private readonly Transform _parent;
            private readonly System.Random _rng;
            private readonly MeshBuilder _mesh = new MeshBuilder();
            private readonly List<ClearPoint> _clear = new List<ClearPoint>();
            private readonly List<ObstacleSpec> _obstacles = new List<ObstacleSpec>();
            private readonly List<BushSpec> _bushes = new List<BushSpec>();
            private readonly List<PlateauSpec> _plateaus = new List<PlateauSpec>();
            private readonly float _noiseOffset;
            private Material _material;
            private int _seedCounter;

            public Context(MapTheme theme, Transform parent)
            {
                _t = theme;
                _parent = parent;
                _rng = new System.Random(theme.Seed);
                _noiseOffset = (theme.Seed % 1000) * 0.137f;
            }

            public void Run()
            {
                ApplyLighting();
                _material = CreateMaterial();
                CollectLayout();
                BuildColliders();
                BuildGround();
                BuildOutside();
                BuildGroundDetails();
                BuildBorders();
                foreach (var o in _obstacles) BuildObstacle(o);
                foreach (var pl in _plateaus) BuildPlateau(pl);
                foreach (var b in _bushes) BuildBush(b);
                BuildShopBases();
                BuildLandmark();
                BuildScatter();
                BuildOuterLandmarks();
                BuildTeamBeacons();

                CreateMeshObject("Cenário (" + _t.Name + ")", _mesh, Vector3.zero);
                Debug.Log("Mapa " + _t.Name + ": " + _mesh.VertexCount + " vértices em 1 malha.");
            }

            // ------------------------------------------------------------------ utilidades

            private float Range(float min, float max) => min + (float)_rng.NextDouble() * (max - min);
            private bool Chance(float p) => _rng.NextDouble() < p;
            private int NextSeed() => _t.Seed * 31 + (++_seedCounter);
            private static Quaternion Yaw(float degrees) => Quaternion.Euler(0f, degrees, 0f);
            private Color Vary(Color c, float amount) => MeshBuilder.Shade(c, 1f + Range(-amount, amount));
            private static Color Glow(Color c, float alpha) => new Color(c.r, c.g, c.b, alpha);
            private static Color Solid(Color c) => new Color(c.r, c.g, c.b, 0f);

            private Vector3 RandomInDisc(Vector3 center, float radius)
            {
                float a = Range(0f, Mathf.PI * 2f);
                float r = Mathf.Sqrt(Range(0f, 1f)) * radius;
                return center + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            }

            private GameObject CreateMeshObject(string name, MeshBuilder builder, Vector3 position)
            {
                var go = new GameObject(name);
                go.transform.SetParent(_parent, false);
                go.transform.position = position;
                var mesh = builder.ToMesh(name);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var owner = go.AddComponent<GeneratedMesh>();
                owner.Mesh = mesh;
                owner.Material = _material;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = _material;
                // Sombra do sol só existe no perfil Alto do URP; no Leve isto não custa nada.
                renderer.shadowCastingMode = ShadowCastingMode.On;
                renderer.receiveShadows = true;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                return go;
            }

            private GameObject CreateCollider(string name, Vector3 center, Vector3 size, float yaw, int layer = 0)
            {
                var go = new GameObject(name);
                go.transform.SetParent(_parent, false);
                go.transform.position = center;
                go.transform.rotation = Yaw(yaw);
                go.layer = layer;
                go.AddComponent<BoxCollider>().size = size;
                return go;
            }

            // ------------------------------------------------------------------ luz e material

            private void ApplyLighting()
            {
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = _t.AmbientSky;
                RenderSettings.ambientEquatorColor = _t.AmbientEquator;
                RenderSettings.ambientGroundColor = _t.AmbientGround;
                // No URP os personagens leem a luz ambiente da sonda; recalcula com as cores do mapa.
                DynamicGI.UpdateEnvironment();
                // Névoa linear é a mais barata e esconde o fim do abismo.
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = _t.Fog;
                RenderSettings.fogStartDistance = _t.FogStart;
                RenderSettings.fogEndDistance = _t.FogEnd;

                Light sun = RenderSettings.sun;
                if (sun == null)
                {
                    foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                        if (l.type == LightType.Directional) { sun = l; break; }
                }
                if (sun == null)
                {
                    sun = new GameObject("Sol").AddComponent<Light>();
                    sun.type = LightType.Directional;
                }
                sun.color = _t.Sun;
                sun.intensity = _t.SunIntensity;
                // Sombra dura e barata; o perfil Leve do URP desliga sombras de vez.
                sun.shadows = LightShadows.Hard;
                sun.shadowStrength = 0.7f;
                sun.transform.rotation = Quaternion.Euler(_t.SunEuler);

                var cam = Camera.main;
                if (cam != null)
                {
                    cam.clearFlags = CameraClearFlags.SolidColor;
                    cam.backgroundColor = _t.Fog;
                }
            }

            private Material CreateMaterial()
            {
                Shader shader = Resources.Load<Shader>("Shaders/ArenaVertexLit");
                if (shader == null) shader = Shader.Find("Arena/VertexLit");
                // Reserva: sem luz, mas ainda mostra as cores por vértice.
                if (shader == null || !shader.isSupported) shader = Shader.Find("Sprites/Default");
                var m = new Material(shader) { name = "Cenário " + _t.Name };
                m.SetFloat("_EmissionBoost", _t.EmissionBoost);
                m.SetFloat("_PulseSpeed", _t.PulseSpeed);
                m.SetFloat("_PulseAmount", _t.PulseAmount);
                m.SetColor("_TopColor", _t.TopColor);
                m.SetFloat("_TopAmount", _t.TopAmount);
                m.SetFloat("_WindStrength", _t.WindStrength);
                m.SetColor("_AmbSky", _t.AmbientSky);
                m.SetColor("_AmbEquator", _t.AmbientEquator);
                m.SetColor("_AmbGround", _t.AmbientGround);
                return m;
            }

            // ------------------------------------------------------------------ layout e colisores

            private void CollectLayout()
            {
                foreach (var p in ArenaLayout.CommonShops)
                {
                    _clear.Add(new ClearPoint(p, 3.2f));
                    // Guardas nascem em (±2, +1.5) da loja.
                    _clear.Add(new ClearPoint(p + new Vector3(2f, 0f, 1.5f), 1.5f));
                    _clear.Add(new ClearPoint(p + new Vector3(-2f, 0f, 1.5f), 1.5f));
                }
                _clear.Add(new ClearPoint(ArenaLayout.MythicShop, 6f));
                foreach (var c in ArenaLayout.Camps) _clear.Add(new ClearPoint(c.Center, 3f));
                _clear.Add(new ClearPoint(ArenaLayout.SpawnBlue, 4.5f));
                _clear.Add(new ClearPoint(ArenaLayout.SpawnRed, 4.5f));

                // Simetria central: o lado vermelho é o azul girado 180°.
                if (_t.Plateaus != null)
                {
                    foreach (var pl in _t.Plateaus)
                    {
                        _plateaus.Add(pl);
                        _plateaus.Add(pl.Mirrored());
                    }
                }
                foreach (var o in _t.Obstacles)
                {
                    _obstacles.Add(o);
                    _obstacles.Add(new ObstacleSpec(-o.Center.x, -o.Center.y, o.Size.x, o.Size.y, o.Yaw));
                }
                foreach (var b in _t.Bushes)
                {
                    _bushes.Add(b);
                    _bushes.Add(new BushSpec(-b.Center.x, -b.Center.y, b.Radius));
                }
            }

            private void BuildColliders()
            {
                CreateCollider("Chão", new Vector3(0f, -0.5f, 0f), new Vector3(ArenaLayout.Length, 1f, ArenaLayout.Width), 0f)
                    .AddComponent<Walkable>();
                CreateCollider("Borda N", new Vector3(0f, 1f, HalfWidth + 0.5f), new Vector3(ArenaLayout.Length + 2f, 2f, 1f), 0f).AddComponent<VisionBlocker>();
                CreateCollider("Borda S", new Vector3(0f, 1f, -HalfWidth - 0.5f), new Vector3(ArenaLayout.Length + 2f, 2f, 1f), 0f).AddComponent<VisionBlocker>();
                CreateCollider("Borda L", new Vector3(HalfLength + 0.5f, 1f, 0f), new Vector3(1f, 2f, ArenaLayout.Width), 0f).AddComponent<VisionBlocker>();
                CreateCollider("Borda O", new Vector3(-HalfLength - 0.5f, 1f, 0f), new Vector3(1f, 2f, ArenaLayout.Width), 0f).AddComponent<VisionBlocker>();

                // Todo obstáculo (rocha, tronco caído, muro) e as bordas cortam a visão, como pede o GDD.
                foreach (var o in _obstacles)
                    CreateCollider("Obstáculo", new Vector3(o.Center.x, 1.25f, o.Center.y), new Vector3(o.Size.x, 2.5f, o.Size.y), o.Yaw)
                        .AddComponent<VisionBlocker>();

                foreach (var pl in _plateaus)
                {
                    float h = pl.Height;
                    CreateCollider("Platô", new Vector3(pl.Center.x, (h - 0.5f) / 2f, pl.Center.y), new Vector3(pl.Size.x, h + 0.5f, pl.Size.y), 0f)
                        .AddComponent<Walkable>();
                    if (pl.Ramps == null) continue;
                    foreach (var r in pl.Ramps)
                    {
                        var g = RampGeometry(pl, r);
                        // Caixa inclinada cujo topo coincide com a rampa; passa um pouco para dentro do platô.
                        float slopeLength = Mathf.Sqrt(r.Length * r.Length + h * h);
                        float pitch = Mathf.Atan2(h, r.Length) * Mathf.Rad2Deg;
                        Quaternion rot = Quaternion.LookRotation(g.Uphill) * Quaternion.Euler(-pitch, 0f, 0f);
                        const float thickness = 0.4f;
                        Vector3 mid = g.LowEdge + g.Uphill * (r.Length / 2f) + Vector3.up * (h / 2f);
                        Vector3 center = mid - rot * Vector3.up * (thickness / 2f) + rot * Vector3.forward * 0.2f;
                        var go = new GameObject("Rampa");
                        go.transform.SetParent(_parent, false);
                        go.transform.position = center;
                        go.transform.rotation = rot;
                        go.AddComponent<BoxCollider>().size = new Vector3(r.Width, thickness, slopeLength + 0.4f);
                        go.AddComponent<Walkable>();
                    }
                }

                foreach (var b in _bushes)
                {
                    var go = new GameObject("Arbusto");
                    go.transform.SetParent(_parent, false);
                    go.transform.position = new Vector3(b.Center.x, PlateauHeightAt(new Vector3(b.Center.x, 0f, b.Center.y)), b.Center.y);
                    go.AddComponent<Bush>().Radius = b.Radius;
                }
            }

            private static bool InsideObstacle(Vector3 p, ObstacleSpec o, float margin)
            {
                Vector3 local = Quaternion.Inverse(Yaw(o.Yaw)) * (p - new Vector3(o.Center.x, 0f, o.Center.y));
                return Mathf.Abs(local.x) <= o.Size.x * 0.5f + margin && Mathf.Abs(local.z) <= o.Size.y * 0.5f + margin;
            }

            private bool IsFree(Vector3 p, float margin)
            {
                if (Mathf.Abs(p.x) > HalfLength - 1.2f || Mathf.Abs(p.z) > HalfWidth - 1.2f) return false;
                foreach (var c in _clear)
                    if (Combat.FlatDistance(p, c.Position) < c.Radius + margin) return false;
                foreach (var o in _obstacles)
                    if (InsideObstacle(p, o, 0.8f + margin)) return false;
                foreach (var pl in _plateaus)
                {
                    if (InsidePlateau(p, pl, 1f + margin)) return false;
                    if (pl.Ramps == null) continue;
                    foreach (var r in pl.Ramps)
                    {
                        var g = RampGeometry(pl, r);
                        Vector3 rampCenter = g.LowEdge + g.Uphill * (r.Length / 2f);
                        if (Combat.FlatDistance(p, rampCenter) < Mathf.Max(r.Width, r.Length) * 0.5f + 1f + margin) return false;
                    }
                }
                foreach (var b in _bushes)
                    if (Combat.FlatDistance(p, new Vector3(b.Center.x, 0f, b.Center.y)) < b.Radius + 0.4f + margin) return false;
                return true;
            }

            // ------------------------------------------------------------------ chão

            private float Noise(float x, float z, float scale, float offset)
            {
                return Mathf.PerlinNoise(x * scale + _noiseOffset + offset, z * scale + _noiseOffset * 0.7f + offset * 0.3f);
            }

            /// <summary>Trilha gasta entre os renascimentos e a praça central (só nos mapas de chão orgânico).</summary>
            private float PathMask(float x, float z)
            {
                float wobble = (Noise(x, 0f, 0.08f, 7f) - 0.5f) * 4f;
                float width = 2f + Noise(x, 0f, 0.2f, 3f) * 1.4f;
                float lane = 1f - Mathf.SmoothStep(0f, 1f, (Mathf.Abs(z - wobble) - width + 1f) / 1.6f);
                float plaza = 1f - Mathf.SmoothStep(0f, 1f, (new Vector2(x, z).magnitude - 4.5f) / 2f);
                float blue = 1f - Mathf.SmoothStep(0f, 1f, (Vector2.Distance(new Vector2(x, z), new Vector2(-26f, 0f)) - 3.5f) / 2f);
                float red = 1f - Mathf.SmoothStep(0f, 1f, (Vector2.Distance(new Vector2(x, z), new Vector2(26f, 0f)) - 3.5f) / 2f);
                float m = Mathf.Max(Mathf.Max(lane, plaza), Mathf.Max(blue, red));
                return Mathf.Clamp01(m * (0.7f + 0.3f * Noise(x, z, 0.6f, 19f)));
            }

            private Color GroundColor(float x, float z)
            {
                float n1 = Noise(x, z, 0.11f, 0f);
                float n2 = Noise(x, z, 0.45f, 31.7f);
                float outside = Mathf.Max(Mathf.Abs(x) - HalfLength, Mathf.Abs(z) - HalfWidth);
                Color c;
                if (_t.Style == MapStyle.CidadelaPartida)
                {
                    // Grama entre as lajotas.
                    c = Color.Lerp(MeshBuilder.Shade(_t.Path, 0.8f), MeshBuilder.Shade(_t.Path, 1.1f), n1 * 0.7f + n2 * 0.3f);
                }
                else
                {
                    c = Color.Lerp(_t.GroundA, _t.GroundB, Mathf.Clamp01(n1 * 0.8f + n2 * 0.35f - 0.1f));
                    if (outside <= 0f) c = Color.Lerp(c, _t.Path, PathMask(x, z) * 0.85f);
                }
                if (outside > 0f) c = Color.Lerp(c, _t.Ledge, Mathf.Clamp01(outside / 1.5f));
                return Solid(c);
            }

            private void BuildGround()
            {
                float y = _t.Style == MapStyle.CidadelaPartida ? -0.02f : 0f;
                int x0 = -Mathf.RoundToInt(HalfLength + LedgeSize), x1 = -x0;
                int z0 = -Mathf.RoundToInt(HalfWidth + LedgeSize), z1 = -z0;
                for (int x = x0; x < x1; x++)
                for (int z = z0; z < z1; z++)
                {
                    _mesh.GroundQuad(x, z, x + 1, z + 1, y,
                        GroundColor(x, z), GroundColor(x, z + 1), GroundColor(x + 1, z + 1), GroundColor(x + 1, z));
                }

                if (_t.Style == MapStyle.CidadelaPartida) BuildSlabs();
            }

            /// <summary>Lajotas de 2 m da Cidadela, com algumas faltando e uma rachada atravessando o mapa.</summary>
            private void BuildSlabs()
            {
                const float cell = 2f;
                for (float x = -HalfLength; x < HalfLength; x += cell)
                for (float z = -HalfWidth; z < HalfWidth; z += cell)
                {
                    var key = new Vector3(x, 0f, z);
                    Vector3 center = new Vector3(x + cell / 2f, -0.01f, z + cell / 2f);
                    float crackX = Mathf.Sin(center.z * 0.35f) * 2.5f;
                    bool onCrack = Mathf.Abs(center.x - crackX) < 1.1f && Mathf.Abs(center.z) > 5f;
                    if (onCrack || MeshBuilder.Hash01(key, _t.Seed) < 0.08f) continue;
                    Color c = Solid(Color.Lerp(_t.GroundA, _t.GroundB, MeshBuilder.Hash01(key, _t.Seed + 1)));
                    float size = cell - Range(0.08f, 0.16f);
                    _mesh.Box(center, new Vector3(size, 0.06f, size), Yaw(Range(-1.5f, 1.5f)), MeshBuilder.Shade(c, 0.85f), c);
                }
            }

            /// <summary>Penhasco ao redor do mapa e abismo lá embaixo (a névoa esconde o fim).</summary>
            private void BuildOutside()
            {
                float ex = HalfLength + LedgeSize, ez = HalfWidth + LedgeSize, d = -AbyssDepth;
                var inside = new Vector3(0f, d * 0.5f, 0f);
                Color cliff = Solid(_t.Cliff);
                _mesh.Quad(new Vector3(-ex, 0f, ez), new Vector3(ex, 0f, ez), new Vector3(ex, d, ez), new Vector3(-ex, d, ez), cliff, inside);
                _mesh.Quad(new Vector3(-ex, 0f, -ez), new Vector3(ex, 0f, -ez), new Vector3(ex, d, -ez), new Vector3(-ex, d, -ez), cliff, inside);
                _mesh.Quad(new Vector3(ex, 0f, -ez), new Vector3(ex, 0f, ez), new Vector3(ex, d, ez), new Vector3(ex, d, -ez), cliff, inside);
                _mesh.Quad(new Vector3(-ex, 0f, -ez), new Vector3(-ex, 0f, ez), new Vector3(-ex, d, ez), new Vector3(-ex, d, -ez), cliff, inside);

                // Rochas na beira do penhasco quebram a linha reta.
                for (float x = -ex; x <= ex; x += Range(2.2f, 3.4f))
                {
                    CliffRock(new Vector3(x, 0f, ez), false);
                    CliffRock(new Vector3(x, 0f, -ez), true);
                }
                for (float z = -ez; z <= ez; z += Range(2.2f, 3.4f))
                {
                    CliffRock(new Vector3(ex, 0f, z), false);
                    CliffRock(new Vector3(-ex, 0f, z), false);
                }

                float big = 220f;
                _mesh.Quad(new Vector3(-big, d, -big), new Vector3(-big, d, big), new Vector3(big, d, big), new Vector3(big, d, -big),
                    _t.Abyss, new Vector3(0f, d - 1f, 0f));

                if (_t.Style == MapStyle.BrasaFria)
                {
                    // Rios de magma bem lá embaixo: só faixas brilhantes no fundo do abismo.
                    for (int i = 0; i < 7; i++)
                    {
                        var pts = new List<Vector3>();
                        float side = i % 2 == 0 ? 1f : -1f;
                        var p = new Vector3(Range(-60f, 60f), d + 0.05f, side * Range(ez + 4f, ez + 20f));
                        float heading = Range(-0.4f, 0.4f);
                        for (int k = 0; k < 14; k++)
                        {
                            pts.Add(p);
                            heading += Range(-0.35f, 0.35f);
                            p += new Vector3(Mathf.Cos(heading), 0f, Mathf.Sin(heading)) * Range(3f, 6f);
                        }
                        _mesh.Strip(pts, Range(1.2f, 2.6f), Glow(_t.Accent, 1f));
                    }
                }
            }

            private void CliffRock(Vector3 edgePoint, bool south)
            {
                float h = south ? Range(1.5f, 3.2f) : Range(2.5f, 5f);
                float sink = Range(2f, 3.5f);
                var size = new Vector3(Range(2.4f, 3.8f), h + sink, Range(2f, 3.2f));
                _mesh.Rock(edgePoint + Vector3.down * sink, size, Yaw(Range(0f, 360f)), Vary(_t.Cliff, 0.15f), NextSeed(), 1, 0.35f);
            }

            // ------------------------------------------------------------------ detalhes no chão

            private void BuildGroundDetails()
            {
                switch (_t.Style)
                {
                    case MapStyle.BrasaFria:
                        // Rachaduras de brasa: faixas finas que brilham e pulsam devagar.
                        for (int i = 0; i < 55; i++)
                        {
                            var start = new Vector3(Range(-HalfLength + 1f, HalfLength - 1f), 0.008f, Range(-HalfWidth + 1f, HalfWidth - 1f));
                            EmberCrack(start, Range(0f, Mathf.PI * 2f), _rng.Next(5, 12), Range(0.06f, 0.13f), true);
                        }
                        break;
                    case MapStyle.BosqueDoVeu:
                        for (int i = 0; i < 40; i++)
                        {
                            var p = new Vector3(Range(-HalfLength + 1f, HalfLength - 1f), 0.006f, Range(-HalfWidth + 1f, HalfWidth - 1f));
                            Color leaf = Solid(Color.Lerp(_t.Trim, _t.GroundA, Range(0.2f, 0.7f)));
                            _mesh.Disc(p, Range(0.5f, 1.1f), 7, leaf);
                        }
                        break;
                    case MapStyle.CidadelaPartida:
                        // Frisos dourados: anel da praça central e linha até cada renascimento.
                        Color gold = _t.Accent;
                        _mesh.Ring(new Vector3(0f, 0.04f, 0f), 5.7f, 5.95f, 32, gold);
                        for (int i = 0; i < 8; i++)
                        {
                            float a = i * Mathf.PI / 4f + Mathf.PI / 8f;
                            var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                            _mesh.Strip(new[] { dir * 3.2f + Vector3.up * 0.04f, dir * 5.7f + Vector3.up * 0.04f }, 0.12f, gold);
                        }
                        _mesh.Strip(new[] { new Vector3(6.2f, 0.04f, 0f), new Vector3(11.5f, 0.04f, 0f) }, 0.14f, gold);
                        _mesh.Strip(new[] { new Vector3(-6.2f, 0.04f, 0f), new Vector3(-11.5f, 0.04f, 0f) }, 0.14f, gold);
                        break;
                }
            }

            private void EmberCrack(Vector3 start, float heading, int segments, float width, bool canBranch)
            {
                var pts = new List<Vector3> { start };
                Vector3 p = start;
                for (int i = 0; i < segments; i++)
                {
                    heading += Range(-0.6f, 0.6f);
                    p += new Vector3(Mathf.Cos(heading), 0f, Mathf.Sin(heading)) * Range(0.5f, 1.1f);
                    if (Mathf.Abs(p.x) > HalfLength - 0.5f || Mathf.Abs(p.z) > HalfWidth - 0.5f) break;
                    pts.Add(p);
                    if (canBranch && i == segments / 2 && Chance(0.3f))
                        EmberCrack(p, heading + Range(0.6f, 1.2f) * (Chance(0.5f) ? 1f : -1f), segments / 2, width * 0.7f, false);
                }
                _mesh.Strip(pts, width, Glow(Color.Lerp(_t.Accent, new Color(1f, 0.75f, 0.3f), Range(0f, 0.35f)), 1f));
            }

            // ------------------------------------------------------------------ bordas

            private IEnumerable<Edge> Edges()
            {
                yield return new Edge { Start = new Vector3(-HalfLength - 1f, 0f, HalfWidth + 0.5f), Dir = Vector3.right, Length = ArenaLayout.Length + 2f, Inward = Vector3.back, North = true };
                yield return new Edge { Start = new Vector3(-HalfLength - 1f, 0f, -HalfWidth - 0.5f), Dir = Vector3.right, Length = ArenaLayout.Length + 2f, Inward = Vector3.forward, South = true };
                yield return new Edge { Start = new Vector3(HalfLength + 0.5f, 0f, -HalfWidth), Dir = Vector3.forward, Length = ArenaLayout.Width, Inward = Vector3.left };
                yield return new Edge { Start = new Vector3(-HalfLength - 0.5f, 0f, -HalfWidth), Dir = Vector3.forward, Length = ArenaLayout.Width, Inward = Vector3.right };
            }

            private void BuildBorders()
            {
                foreach (var e in Edges())
                {
                    switch (_t.Style)
                    {
                        case MapStyle.BrasaFria: RuinedWall(e); break;
                        case MapStyle.BosqueDoVeu: TreeLine(e); break;
                        case MapStyle.CidadelaPartida: Balustrade(e); break;
                    }
                }
            }

            /// <summary>Muro de templo em ruínas: blocos de alturas variadas e colunas quebradas.</summary>
            private void RuinedWall(Edge e)
            {
                var look = Quaternion.LookRotation(e.Dir);
                float nextColumn = Range(4f, 7f);
                for (float t = 0f; t < e.Length;)
                {
                    float seg = Mathf.Min(Range(1.3f, 2.3f), e.Length - t);
                    float h = e.South ? Range(1.1f, 1.7f) : Range(1.4f, 2.5f);
                    Vector3 c = e.Start + e.Dir * (t + seg / 2f) + Vector3.up * (h / 2f);
                    _mesh.Box(c, new Vector3(Range(1f, 1.3f), h, seg * 0.98f), look * Yaw(Range(-3f, 3f)),
                        Vary(_t.Rock, 0.12f), Vary(MeshBuilder.Shade(_t.RockAlt, 0.8f), 0.1f));
                    if (Chance(0.35f))
                        _mesh.Rock(c - Vector3.up * (h / 2f) + e.Inward * Range(0.7f, 1f), new Vector3(Range(0.4f, 0.8f), Range(0.25f, 0.5f), Range(0.4f, 0.8f)),
                            Yaw(Range(0f, 360f)), Vary(_t.Rock, 0.15f), NextSeed(), 1);

                    if (t >= nextColumn)
                    {
                        float ch = e.South ? SouthMaxHeight : e.North ? Range(2.8f, 3.6f) : Range(2.4f, 3.2f);
                        Vector3 b = e.Start + e.Dir * t + e.Inward * 0.15f;
                        _mesh.Prism(b, 0.6f, 0.52f, ch, 8, Quaternion.identity, Vary(_t.Trim, 0.08f), MeshBuilder.Shade(_t.Trim, 1.1f));
                        if (Chance(0.6f))
                            _mesh.Box(b + Vector3.up * (ch + 0.12f), new Vector3(1.35f, 0.25f, 1.35f), Yaw(Range(0f, 90f)), _t.Trim, MeshBuilder.Shade(_t.Trim, 1.15f));
                        else
                            _mesh.Rock(b + Vector3.up * (ch - 0.1f), new Vector3(1f, 0.5f, 1f), Yaw(Range(0f, 360f)), _t.Trim, NextSeed(), 1, 0.4f);
                        nextColumn = t + Range(7f, 10f);
                    }
                    t += seg;
                }
            }

            /// <summary>Árvores grossas com copa e uma mureta de pedras com musgo entre elas. Ao sul, só pedras baixas.</summary>
            private void TreeLine(Edge e)
            {
                for (float t = 0.5f; t < e.Length; t += Range(1.6f, 2.2f))
                {
                    Vector3 p = e.Start + e.Dir * t;
                    float h = e.South ? Range(1.2f, SouthMaxHeight) : Range(1.4f, 2f);
                    _mesh.Rock(p, new Vector3(Range(1.8f, 2.4f), h, Range(1.3f, 1.7f)), Quaternion.LookRotation(e.Dir) * Yaw(90f + Range(-15f, 15f)),
                        Vary(_t.Rock, 0.12f), NextSeed(), 1, 0.25f);
                    _mesh.Rock(p + Vector3.up * (h * 0.7f), new Vector3(1.4f, 0.45f, 1.1f), Yaw(Range(0f, 360f)), Vary(_t.RockAlt, 0.12f), NextSeed(), 1, 0.2f);
                }
                if (e.South) return;
                for (float t = Range(0.5f, 2f); t < e.Length; t += Range(2.6f, 3.6f))
                {
                    Vector3 p = e.Start + e.Dir * t - e.Inward * Range(0.3f, 0.9f);
                    float r = Range(0.55f, 0.9f);
                    float h = e.North ? Range(5f, 7f) : Range(4f, 6f);
                    _mesh.Prism(p, r, r * 0.7f, h, 7, Yaw(Range(0f, 360f)), Vary(_t.Trim, 0.1f), MeshBuilder.Shade(_t.Trim, 1.2f));
                    // Raízes.
                    for (int k = 0; k < 3; k++)
                    {
                        float a = Range(0f, 360f);
                        _mesh.Prism(p, r * 0.45f, 0f, r * 2.2f, 4, Yaw(a) * Quaternion.Euler(0f, 0f, 70f), Vary(_t.Trim, 0.1f), _t.Trim);
                    }
                    _mesh.Rock(p + Vector3.up * (h - 1f), new Vector3(Range(3.2f, 4.4f), Range(2.2f, 3f), Range(3.2f, 4.4f)), Yaw(Range(0f, 360f)),
                        Vary(MeshBuilder.Shade(_t.Bush, 0.7f), 0.12f), NextSeed(), 1, 0.3f);
                }
            }

            /// <summary>Balaustrada de pedra clara na beira da ilha; ao norte, trechos de muralha mais altos.</summary>
            private void Balustrade(Edge e)
            {
                var look = Quaternion.LookRotation(e.Dir);
                Vector3 mid = e.Start + e.Dir * (e.Length / 2f);
                _mesh.Box(mid + Vector3.up * 0.12f, new Vector3(0.9f, 0.24f, e.Length), look, _t.RockAlt, _t.Rock);
                _mesh.Box(mid + Vector3.up * 1.0f, new Vector3(0.55f, 0.16f, e.Length), look, _t.RockAlt, MeshBuilder.Shade(_t.Rock, 1.05f));
                for (float t = 0.3f; t < e.Length; t += 0.75f)
                    _mesh.Prism(e.Start + e.Dir * t + Vector3.up * 0.24f, 0.13f, 0.09f, 0.68f, 6, Quaternion.identity, _t.Rock, _t.Rock, false);

                if (!e.North) return;
                for (float t = Range(2f, 5f); t < e.Length - 3f; t += Range(8f, 12f))
                {
                    float len = Range(3f, 5f);
                    Vector3 c = e.Start + e.Dir * (t + len / 2f) - e.Inward * 0.6f;
                    float h = Range(2.4f, 3.4f);
                    _mesh.Box(c + Vector3.up * (h / 2f), new Vector3(0.8f, h, len), look, Vary(_t.Rock, 0.06f), _t.RockAlt);
                    for (float k = -len / 2f + 0.3f; k < len / 2f - 0.2f; k += 0.9f)
                        if (Chance(0.75f))
                            _mesh.Box(c + e.Dir * k + Vector3.up * (h + 0.2f), new Vector3(0.8f, 0.4f, 0.45f), look, _t.Rock, _t.RockAlt);
                }
            }

            // ------------------------------------------------------------------ obstáculos

            private void BuildObstacle(ObstacleSpec o)
            {
                var c = new Vector3(o.Center.x, 0f, o.Center.y);
                var q = Yaw(o.Yaw);
                bool alongX = o.Size.x >= o.Size.y;
                float length = Mathf.Max(o.Size.x, o.Size.y), width = Mathf.Min(o.Size.x, o.Size.y);
                Vector3 axis = q * (alongX ? Vector3.right : Vector3.forward);
                bool elongated = length / width >= 2f;

                switch (_t.Style)
                {
                    case MapStyle.BrasaFria:
                    {
                        _mesh.Rock(c, new Vector3(o.Size.x * 0.85f, Range(2.2f, 2.6f), o.Size.y * 0.9f), q, Vary(_t.Rock, 0.08f), NextSeed(), 2, 0.28f);
                        _mesh.Rock(c + axis * (length * 0.28f), new Vector3(width * 0.65f, Range(1.4f, 1.9f), width * 0.65f), Yaw(Range(0f, 360f)),
                            Vary(_t.Rock, 0.1f), NextSeed(), 1, 0.3f);
                        _mesh.Rock(c - axis * (length * 0.4f) + q * Vector3.back * (width * 0.3f), new Vector3(0.7f, 0.55f, 0.7f), Yaw(Range(0f, 360f)),
                            Vary(_t.Rock, 0.1f), NextSeed(), 1, 0.35f);
                        if (Chance(0.6f))
                        {
                            // Coluna quebrada encostada na rocha.
                            Vector3 b = c - axis * (length * 0.25f);
                            float h = Range(2.6f, 3.3f);
                            _mesh.Prism(b, 0.42f, 0.38f, h, 8, Yaw(Range(0f, 45f)), Vary(_t.Trim, 0.06f), MeshBuilder.Shade(_t.Trim, 1.1f));
                            _mesh.Rock(b + Vector3.up * (h - 0.05f), new Vector3(0.8f, 0.4f, 0.8f), Yaw(Range(0f, 360f)), _t.Trim, NextSeed(), 0, 0.4f);
                        }
                        // Brilho de brasa na base, para destacar o contorno.
                        _mesh.Ring(c + Vector3.up * 0.012f, Mathf.Max(o.Size.x, o.Size.y) * 0.5f, Mathf.Max(o.Size.x, o.Size.y) * 0.5f + 0.08f, 10,
                            Glow(_t.Accent, 0.55f));
                        break;
                    }
                    case MapStyle.BosqueDoVeu:
                        if (elongated)
                        {
                            // Tronco caído.
                            float r = width * 0.5f;
                            var rot = Quaternion.FromToRotation(Vector3.up, axis);
                            _mesh.Prism(c - axis * (length / 2f) + Vector3.up * r, r, r * 0.9f, length, 8, rot, Vary(_t.Trim, 0.08f),
                                MeshBuilder.Shade(_t.Trim, 1.5f));
                            _mesh.Rock(c + Vector3.up * (r * 1.55f), new Vector3(width * 0.8f, 0.35f, length * 0.65f), Quaternion.LookRotation(axis),
                                Vary(_t.RockAlt, 0.1f), NextSeed(), 1, 0.25f);
                            _mesh.Prism(c + axis * (length * 0.2f) + Vector3.up * (r * 1.4f), 0.14f, 0.05f, 0.9f, 5,
                                Quaternion.Euler(Range(-30f, 30f), Range(0f, 360f), Range(20f, 40f)), _t.Trim, _t.Trim, false);
                            for (int k = 0; k < 3; k++)
                                Mushroom(c - axis * (length * 0.45f) + q * Vector3.forward * Range(-0.6f, 0.6f) + Vector3.up * 0.02f, Range(0.8f, 1.3f));
                        }
                        else
                        {
                            float h = Range(2f, 2.4f);
                            _mesh.Rock(c, new Vector3(o.Size.x * 0.8f, h, o.Size.y * 0.8f), q, Vary(_t.Rock, 0.08f), NextSeed(), 2, 0.25f); // 80%: com a rugosidade, o visual não passa do colisor
                            _mesh.Rock(c + Vector3.up * (h * 0.72f), new Vector3(o.Size.x * 0.8f, 0.5f, o.Size.y * 0.8f), Yaw(Range(0f, 360f)),
                                Vary(_t.RockAlt, 0.1f), NextSeed(), 1, 0.2f);
                        }
                        break;
                    case MapStyle.CidadelaPartida:
                        if (elongated)
                        {
                            // Pedaço de muralha com uma ponta desmoronada.
                            Vector3 main = c - axis * (length * 0.125f);
                            var size = alongX ? new Vector3(length * 0.75f, 2.3f, width) : new Vector3(width, 2.3f, length * 0.75f);
                            _mesh.Box(main + Vector3.up * 1.15f, size, q, Vary(_t.Rock, 0.05f), _t.RockAlt);
                            var endSize = alongX ? new Vector3(length * 0.25f, 1.2f, width) : new Vector3(width, 1.2f, length * 0.25f);
                            _mesh.Box(c + axis * (length * 0.375f) + Vector3.up * 0.6f, endSize, q * Yaw(Range(-4f, 4f)), Vary(_t.Rock, 0.05f), _t.RockAlt);
                            for (float k = -length * 0.5f + 0.3f; k < length * 0.25f - 0.2f; k += 0.9f)
                                _mesh.Box(c + axis * k + Vector3.up * 2.5f,
                                    alongX ? new Vector3(0.45f, 0.4f, width) : new Vector3(width, 0.4f, 0.45f), q, _t.Rock, _t.RockAlt);
                            var band = alongX ? new Vector3(length + 0.06f, 0.12f, width + 0.06f) : new Vector3(width + 0.06f, 0.12f, length + 0.06f);
                            _mesh.Box(c + Vector3.up * 0.35f, band, q, Glow(_t.Trim, 0.25f));
                            _mesh.Rock(c + axis * (length * 0.5f + 0.4f), new Vector3(0.7f, 0.4f, 0.6f), Yaw(Range(0f, 360f)), _t.RockAlt, NextSeed(), 1, 0.3f);
                        }
                        else
                        {
                            // Estátua sem cabeça sobre pedestal.
                            _mesh.Box(c + Vector3.up * 0.4f, new Vector3(o.Size.x, 0.8f, o.Size.y), q, _t.RockAlt, _t.Rock);
                            _mesh.Box(c + Vector3.up * 0.62f, new Vector3(o.Size.x + 0.04f, 0.1f, o.Size.y + 0.04f), q, Glow(_t.Trim, 0.3f));
                            _mesh.Prism(c + Vector3.up * 0.8f, 0.42f, 0.34f, 1.4f, 6, q, _t.Rock, _t.Rock);
                            _mesh.Box(c + Vector3.up * 2.25f, new Vector3(1f, 0.25f, 0.45f), q * Yaw(Range(-20f, 20f)), _t.Rock, MeshBuilder.Shade(_t.Rock, 1.05f));
                            _mesh.Prism(c + Vector3.up * 2.37f, 0.14f, 0.12f, 0.12f, 6, q, _t.RockAlt, _t.RockAlt);
                        }
                        break;
                }
            }

            // ------------------------------------------------------------------ arbustos

            private void BuildBush(BushSpec b)
            {
                var c = new Vector3(b.Center.x, 0f, b.Center.y);
                c.y = PlateauHeightAt(c);
                float r = b.Radius;
                switch (_t.Style)
                {
                    case MapStyle.BrasaFria:
                    {
                        // Capim seco avermelhado em tufos baixos.
                        _mesh.Disc(c + Vector3.up * 0.005f, r, 10, Solid(MeshBuilder.Shade(_t.Bush, 0.45f)));
                        int count = Mathf.RoundToInt(r * r * 5f);
                        for (int i = 0; i < count; i++)
                        {
                            Vector3 p = RandomInDisc(c, r * 0.9f);
                            var tilt = Quaternion.Euler(Range(-15f, 15f), Range(0f, 360f), Range(-15f, 15f));
                            _mesh.Prism(p, Range(0.12f, 0.24f), 0f, Range(0.5f, 0.9f), 5, tilt, Vary(Color.Lerp(_t.Bush, _t.BushAlt, Range(0f, 1f)), 0.1f), _t.Bush);
                        }
                        break;
                    }
                    case MapStyle.BosqueDoVeu:
                    {
                        // Samambaias densas.
                        _mesh.Disc(c + Vector3.up * 0.005f, r, 10, Solid(MeshBuilder.Shade(_t.Bush, 0.5f)));
                        int count = Mathf.RoundToInt(r * r * 4f);
                        for (int i = 0; i < count; i++)
                        {
                            Vector3 p = RandomInDisc(c, r * 0.85f);
                            var tilt = Yaw(Range(0f, 360f)) * Quaternion.Euler(Range(20f, 40f), 0f, 0f);
                            _mesh.Prism(p, Range(0.25f, 0.4f), 0f, Range(0.7f, 1f), 3, tilt, Vary(Color.Lerp(_t.Bush, _t.BushAlt, Range(0f, 1f)), 0.1f), _t.Bush);
                        }
                        break;
                    }
                    case MapStyle.CidadelaPartida:
                    {
                        // Canteiro abandonado com sebe.
                        _mesh.Prism(c, r, r, 0.35f, 10, Quaternion.identity, _t.RockAlt, Solid(new Color(0.3f, 0.24f, 0.18f)));
                        _mesh.Rock(c + Vector3.up * 0.3f, new Vector3(r * 1.7f, 0.7f, r * 1.7f), Yaw(Range(0f, 360f)), Vary(_t.Bush, 0.08f), NextSeed(), 1, 0.2f);
                        for (int i = 0; i < 5; i++)
                            _mesh.Prism(RandomInDisc(c, r * 0.6f) + Vector3.up * 0.8f, 0.06f, 0f, 0.15f, 4, Quaternion.identity,
                                Glow(new Color(0.95f, 0.85f, 0.5f), 0.2f), _t.Bush);
                        break;
                    }
                }
            }

            // ------------------------------------------------------------------ lojas e marco central

            /// <summary>Base de pedra e anel de destaque sob cada baú comum (o baú em si é da loja e não muda aqui).</summary>
            private void BuildShopBases()
            {
                foreach (var p in ArenaLayout.CommonShops)
                {
                    _mesh.Prism(p, 1.45f, 1.35f, 0.05f, 6, Yaw(30f), Solid(MeshBuilder.Shade(_t.Trim, 0.9f)), Solid(_t.RockAlt));
                    _mesh.Ring(p + Vector3.up * 0.012f, 1.7f, 1.85f, 24, Glow(_t.Accent, Mathf.Min(_t.Accent.a, 0.7f)));
                    // Marcadores atrás do baú (ao sul), longe de onde nascem os guardas.
                    foreach (float deg in new[] { 205f, 270f, 335f })
                    {
                        float a = deg * Mathf.Deg2Rad;
                        ShopMarker(p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 2.4f);
                    }
                }
            }

            private void ShopMarker(Vector3 p)
            {
                switch (_t.Style)
                {
                    case MapStyle.BrasaFria:
                        _mesh.Box(p + Vector3.up * 0.28f, new Vector3(0.28f, 0.56f, 0.2f), Yaw(Range(0f, 360f)), Vary(_t.Rock, 0.1f), _t.Rock);
                        _mesh.Box(p + Vector3.up * 0.58f, new Vector3(0.14f, 0.05f, 0.14f), Quaternion.identity, Glow(_t.Accent, 1f));
                        break;
                    case MapStyle.BosqueDoVeu:
                        Mushroom(p, Range(1.2f, 1.6f));
                        Mushroom(p + new Vector3(Range(-0.3f, 0.3f), 0f, Range(-0.3f, 0.3f)), Range(0.7f, 1f));
                        break;
                    case MapStyle.CidadelaPartida:
                        _mesh.Prism(p, 0.14f, 0.11f, 0.55f, 6, Quaternion.identity, _t.Rock, _t.Rock);
                        _mesh.Prism(p + Vector3.up * 0.55f, 0.12f, 0f, 0.14f, 6, Quaternion.identity, Glow(_t.Trim, 0.4f), _t.Trim);
                        break;
                }
            }

            private void Mushroom(Vector3 p, float scale)
            {
                _mesh.Prism(p, 0.05f * scale, 0.04f * scale, 0.18f * scale, 5, Quaternion.identity, Solid(new Color(0.85f, 0.85f, 0.75f)), Solid(new Color(0.85f, 0.85f, 0.75f)));
                _mesh.Prism(p + Vector3.up * (0.16f * scale), 0.15f * scale, 0f, 0.11f * scale, 6, Quaternion.identity, _t.Accent, _t.Accent);
            }

            /// <summary>Marco da loja mítica no centro, diferente em cada mapa.</summary>
            private void BuildLandmark()
            {
                Vector3 c = ArenaLayout.MythicShop;
                switch (_t.Style)
                {
                    case MapStyle.BrasaFria:
                    {
                        // Altar octogonal em dois degraus com quatro braseiros.
                        _mesh.Prism(c, 3f, 2.92f, 0.04f, 8, Yaw(22.5f), Solid(MeshBuilder.Shade(_t.RockAlt, 0.65f)), Solid(MeshBuilder.Shade(_t.RockAlt, 0.72f)));
                        _mesh.Prism(c, 2.1f, 2.02f, 0.08f, 8, Yaw(22.5f), Solid(MeshBuilder.Shade(_t.RockAlt, 0.82f)), Solid(MeshBuilder.Shade(_t.RockAlt, 0.9f)));
                        _mesh.Ring(c + Vector3.up * 0.045f, 2.3f, 2.42f, 8, Glow(_t.Accent, 1f));
                        foreach (float deg in new[] { 30f, 150f, 210f, 330f })
                        {
                            float a = deg * Mathf.Deg2Rad;
                            Brazier(c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 3.6f);
                        }
                        break;
                    }
                    case MapStyle.BosqueDoVeu:
                    {
                        // Círculo de pedras em pé e cristal flutuando sobre o baú.
                        _mesh.Disc(c + Vector3.up * 0.006f, 2.2f, 16, Glow(_t.Accent, 0.25f));
                        for (int i = 0; i < 6; i++)
                        {
                            float deg = 30f + i * 60f, a = deg * Mathf.Deg2Rad;
                            Vector3 p = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 4.2f;
                            float h = Range(1.6f, 2.2f);
                            _mesh.Rock(p, new Vector3(0.8f, h, 0.55f), Yaw(90f - deg), Vary(_t.Rock, 0.08f), NextSeed(), 1, 0.15f);
                            _mesh.Rock(p + Vector3.up * (h * 0.75f), new Vector3(0.7f, 0.3f, 0.5f), Yaw(90f - deg), _t.RockAlt, NextSeed(), 1, 0.2f);
                            CreateCollider("Pedra do círculo", p + Vector3.up, new Vector3(0.8f, 2f, 0.55f), 90f - deg, IgnoreRaycastLayer)
                                .AddComponent<VisionBlocker>();
                        }
                        for (int i = 0; i < 10; i++)
                        {
                            float a = i * Mathf.PI * 2f / 10f + 0.2f;
                            Mushroom(c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 2.6f, Range(0.9f, 1.4f));
                        }
                        var crystal = new MeshBuilder();
                        crystal.Rock(new Vector3(0f, -0.6f, 0f), new Vector3(0.6f, 1.2f, 0.6f), Quaternion.identity, Glow(_t.Accent, 1f), _t.Seed, 0, 0f);
                        CreateMeshObject("Cristal", crystal, c + Vector3.up * 3.2f).AddComponent<Floater>();
                        break;
                    }
                    case MapStyle.CidadelaPartida:
                    {
                        // Torre do relógio quebrada atrás do baú, com orbe dourado no topo.
                        _mesh.Prism(c, 3f, 2.95f, 0.05f, 16, Quaternion.identity, _t.RockAlt, Solid(MeshBuilder.Shade(_t.GroundA, 1.05f)));
                        Vector3 t = c + new Vector3(0f, 0f, 3.6f);
                        _mesh.Box(t + Vector3.up * 1.6f, new Vector3(1.8f, 3.2f, 1.8f), Quaternion.identity, _t.Rock, _t.RockAlt);
                        _mesh.Box(t + Vector3.up * 3.85f, new Vector3(1.5f, 1.3f, 1.5f), Yaw(6f), _t.Rock, _t.RockAlt);
                        _mesh.Box(t + new Vector3(0f, 2.55f, -0.92f), new Vector3(1.05f, 1.05f, 0.05f), Quaternion.identity, Glow(_t.Trim, 0.3f));
                        _mesh.Box(t + new Vector3(0.12f, 2.65f, -0.96f), new Vector3(0.06f, 0.4f, 0.03f), Quaternion.Euler(0f, 0f, -30f), Solid(new Color(0.2f, 0.18f, 0.16f)));
                        _mesh.Rock(t + Vector3.up * 4.5f, new Vector3(1.3f, 0.5f, 1.2f), Yaw(Range(0f, 360f)), _t.RockAlt, NextSeed(), 1, 0.4f);
                        CreateCollider("Torre do relógio", t + Vector3.up * 1.5f, new Vector3(1.8f, 3f, 1.8f), 0f, IgnoreRaycastLayer)
                            .AddComponent<VisionBlocker>();
                        var orb = new MeshBuilder();
                        orb.Rock(new Vector3(0f, -0.35f, 0f), new Vector3(0.7f, 0.7f, 0.7f), Quaternion.identity, Glow(_t.Trim, 0.7f), _t.Seed, 1, 0f);
                        CreateMeshObject("Orbe", orb, t + Vector3.up * 5.6f).AddComponent<Floater>();
                        break;
                    }
                }
            }

            // ------------------------------------------------------------------ platôs e rampas

            private struct Ramp
            {
                public Vector3 LowEdge;
                public Vector3 Uphill;
            }

            private static Ramp RampGeometry(PlateauSpec pl, RampSpec r)
            {
                Vector3 outward = PlateauSpec.Outward(r.Side);
                float half = Mathf.Abs(outward.x) > 0.5f ? pl.Size.x * 0.5f : pl.Size.y * 0.5f;
                var center = new Vector3(pl.Center.x, 0f, pl.Center.y);
                return new Ramp { LowEdge = center + outward * (half + r.Length), Uphill = -outward };
            }

            private static bool InsidePlateau(Vector3 p, PlateauSpec pl, float margin)
            {
                return Mathf.Abs(p.x - pl.Center.x) <= pl.Size.x * 0.5f + margin && Mathf.Abs(p.z - pl.Center.y) <= pl.Size.y * 0.5f + margin;
            }

            private float PlateauHeightAt(Vector3 p)
            {
                foreach (var pl in _plateaus)
                    if (InsidePlateau(p, pl, 0f)) return pl.Height;
                return 0f;
            }

            /// <summary>Verdadeiro se o ponto da borda do platô fica na boca de uma rampa (lá não vão pedras).</summary>
            private static bool AtRampMouth(PlateauSpec pl, Vector3 edgePoint)
            {
                if (pl.Ramps == null) return false;
                foreach (var r in pl.Ramps)
                {
                    var g = RampGeometry(pl, r);
                    Vector3 mouth = g.LowEdge + g.Uphill * r.Length;
                    if (Combat.FlatDistance(edgePoint, mouth) < r.Width * 0.5f + 0.5f) return true;
                }
                return false;
            }

            private void BuildPlateau(PlateauSpec pl)
            {
                var c = new Vector3(pl.Center.x, 0f, pl.Center.y);
                float h = pl.Height, sx = pl.Size.x, sz = pl.Size.y;
                Color side, top;
                switch (_t.Style)
                {
                    case MapStyle.BrasaFria:
                        side = Vary(_t.Rock, 0.05f);
                        top = Solid(Color.Lerp(_t.Path, _t.GroundB, 0.45f));
                        break;
                    case MapStyle.BosqueDoVeu:
                        side = Solid(Color.Lerp(_t.Trim, _t.Cliff, 0.5f));
                        top = Solid(_t.GroundB);
                        break;
                    default:
                        side = _t.Rock;
                        top = Solid(MeshBuilder.Shade(_t.GroundA, 1.05f));
                        break;
                }
                _mesh.Box(c + Vector3.up * (h / 2f), new Vector3(sx, h, sz), Quaternion.identity, side, top);

                // Contorno: pedras (Brasa, Bosque) ou friso dourado (Cidadela), sem tampar a boca das rampas.
                if (_t.Style == MapStyle.CidadelaPartida)
                {
                    _mesh.Box(c + Vector3.up * (h - 0.12f), new Vector3(sx + 0.06f, 0.1f, sz + 0.06f), Quaternion.identity, Glow(_t.Trim, 0.3f));
                }
                else
                {
                    float perimeter = 2f * (sx + sz);
                    for (float d = Range(0f, 0.6f); d < perimeter; d += Range(1f, 1.4f))
                    {
                        Vector3 e = PerimeterPoint(c, sx, sz, d, out Vector3 outward);
                        if (AtRampMouth(pl, e)) continue;
                        float rh = h * Range(0.85f, 1.2f);
                        _mesh.Rock(e - outward * 0.3f, new Vector3(Range(0.8f, 1.2f), rh, Range(0.7f, 1f)), Yaw(Range(0f, 360f)), Vary(_t.Rock, 0.12f), NextSeed(), 1, 0.3f);
                        if (_t.Style == MapStyle.BosqueDoVeu && Chance(0.5f))
                            _mesh.Rock(e - outward * 0.3f + Vector3.up * (rh * 0.8f), new Vector3(0.8f, 0.25f, 0.7f), Yaw(Range(0f, 360f)), Vary(_t.RockAlt, 0.1f), NextSeed(), 1, 0.2f);
                    }
                }
                if (_t.Style == MapStyle.BrasaFria)
                {
                    for (int i = 0; i < 3; i++)
                    {
                        var start = c + new Vector3(Range(-sx * 0.25f, sx * 0.25f), h + 0.008f, Range(-sz * 0.25f, sz * 0.25f));
                        float a = Range(0f, Mathf.PI * 2f);
                        var pts = new List<Vector3> { start };
                        for (int k = 0; k < 2; k++)
                        {
                            a += Range(-0.5f, 0.5f);
                            pts.Add(pts[pts.Count - 1] + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.45f);
                        }
                        _mesh.Strip(pts, 0.08f, Glow(_t.Accent, 1f));
                    }
                }

                if (pl.Ramps == null) return;
                foreach (var r in pl.Ramps)
                {
                    var g = RampGeometry(pl, r);
                    if (_t.Style == MapStyle.CidadelaPartida)
                    {
                        // Escadaria (visual); o colisor continua sendo uma rampa lisa.
                        int steps = Mathf.Max(3, Mathf.RoundToInt(r.Length / 0.35f));
                        float depth = r.Length / steps;
                        var look = Quaternion.LookRotation(g.Uphill);
                        for (int i = 0; i < steps; i++)
                        {
                            float stepTop = h * (i + 1) / (steps + 1);
                            _mesh.Box(g.LowEdge + g.Uphill * (depth * (i + 0.5f)) + Vector3.up * (stepTop / 2f),
                                new Vector3(r.Width, stepTop, depth), look, _t.RockAlt, Solid(_t.GroundA));
                        }
                    }
                    else
                    {
                        Color slope = _t.Style == MapStyle.BosqueDoVeu ? Solid(_t.Path) : Solid(Color.Lerp(_t.Path, _t.RockAlt, 0.4f));
                        _mesh.Wedge(g.LowEdge, g.Uphill, r.Width, r.Length, h, slope, side);
                    }
                }
            }

            /// <summary>Ponto a <paramref name="distance"/> metros ao longo do contorno do retângulo, e a direção para fora.</summary>
            private static Vector3 PerimeterPoint(Vector3 c, float sx, float sz, float distance, out Vector3 outward)
            {
                float hx = sx / 2f, hz = sz / 2f;
                if (distance < sx) { outward = Vector3.back; return c + new Vector3(-hx + distance, 0f, -hz); }
                distance -= sx;
                if (distance < sz) { outward = Vector3.right; return c + new Vector3(hx, 0f, -hz + distance); }
                distance -= sz;
                if (distance < sx) { outward = Vector3.forward; return c + new Vector3(hx - distance, 0f, hz); }
                distance -= sx;
                outward = Vector3.left;
                return c + new Vector3(-hx, 0f, hz - Mathf.Min(distance, sz));
            }

            // ------------------------------------------------------------------ marcos fora da arena (orientação)

            /// <summary>
            /// Marcos grandes do lado de fora das bordas: ajudam a saber onde se está sem mudar a jogabilidade.
            /// Os altos ficam ao norte (fundo da câmera) e nas laterais, nunca ao sul, para não tampar a visão.
            /// </summary>
            private void BuildOuterLandmarks()
            {
                float north = HalfWidth + 2.6f, side = HalfLength + 2.4f;
                var northSpots = new[] { new Vector3(-15f, 0f, north), new Vector3(15f, 0f, north) };
                var sideSpots = new[] { new Vector3(-side, 0f, -9f), new Vector3(side, 0f, 9f) };
                foreach (var p in northSpots)
                {
                    switch (_t.Style)
                    {
                        case MapStyle.BrasaFria: Colossus(p); break;
                        case MapStyle.BosqueDoVeu: AncientTree(p); break;
                        case MapStyle.CidadelaPartida: BrokenArch(p); break;
                    }
                }
                foreach (var p in sideSpots)
                {
                    switch (_t.Style)
                    {
                        case MapStyle.BrasaFria: Obelisk(p); break;
                        case MapStyle.BosqueDoVeu: CrystalCluster(p); break;
                        case MapStyle.CidadelaPartida: BellTower(p); break;
                    }
                }
            }

            /// <summary>Colosso ajoelhado de basalto, de frente para a arena, com olhos de brasa.</summary>
            private void Colossus(Vector3 p)
            {
                var stone = _t.Rock;
                _mesh.Box(p + Vector3.up * 0.5f, new Vector3(4.6f, 1f, 3.2f), Quaternion.identity, Vary(stone, 0.05f), _t.RockAlt);
                _mesh.Box(p + new Vector3(-1f, 1.9f, 0.3f), new Vector3(1.3f, 1.8f, 2.4f), Yaw(4f), stone, stone);
                _mesh.Box(p + new Vector3(1f, 1.9f, 0.3f), new Vector3(1.3f, 1.8f, 2.4f), Yaw(-4f), stone, stone);
                _mesh.Box(p + new Vector3(0f, 4.3f, 0.5f), new Vector3(3f, 3.2f, 1.8f), Quaternion.identity, stone, stone);
                _mesh.Box(p + new Vector3(0f, 6.2f, 0.5f), new Vector3(4.2f, 0.9f, 2f), Quaternion.identity, stone, _t.RockAlt);
                _mesh.Box(p + new Vector3(-2.3f, 4.6f, 0.4f), new Vector3(0.9f, 2.8f, 1f), Quaternion.Euler(0f, 0f, -6f), stone, stone);
                if (Chance(0.5f))
                    _mesh.Box(p + new Vector3(2.3f, 4.6f, 0.4f), new Vector3(0.9f, 2.8f, 1f), Quaternion.Euler(0f, 0f, 6f), stone, stone);
                else
                    _mesh.Rock(p + new Vector3(2.6f, 1f, -0.9f), new Vector3(1.4f, 0.9f, 1.2f), Yaw(Range(0f, 360f)), stone, NextSeed(), 1, 0.35f);
                _mesh.Rock(p + new Vector3(0f, 6.6f, 0.4f), new Vector3(1.6f, 1.6f, 1.5f), Yaw(Range(-15f, 15f)), stone, NextSeed(), 1, 0.15f);
                _mesh.Box(p + new Vector3(-0.32f, 7.5f, -0.3f), new Vector3(0.25f, 0.12f, 0.1f), Quaternion.identity, Glow(_t.Accent, 1f));
                _mesh.Box(p + new Vector3(0.32f, 7.5f, -0.3f), new Vector3(0.25f, 0.12f, 0.1f), Quaternion.identity, Glow(_t.Accent, 1f));
                _mesh.Ring(p + Vector3.up * 1.01f, 1.6f, 1.75f, 12, Glow(_t.Accent, 0.8f));
            }

            private void Obelisk(Vector3 p)
            {
                _mesh.Box(p + Vector3.up * 0.4f, new Vector3(2.2f, 0.8f, 2.2f), Yaw(45f), _t.Rock, _t.RockAlt);
                _mesh.Prism(p + Vector3.up * 0.8f, 0.85f, 0.5f, 6f, 4, Yaw(45f), Vary(_t.Trim, 0.05f), _t.Trim);
                _mesh.Prism(p + Vector3.up * 6.8f, 0.5f, 0f, 1.1f, 4, Yaw(45f), Glow(_t.Accent, 1f), _t.Accent);
                for (int i = 0; i < 4; i++)
                    _mesh.Rock(RandomInDisc(p, 2f), new Vector3(0.8f, 0.5f, 0.8f), Yaw(Range(0f, 360f)), Vary(_t.Rock, 0.12f), NextSeed(), 1, 0.35f);
            }

            /// <summary>Árvore anciã gigante com raízes e cogumelos brilhando na base.</summary>
            private void AncientTree(Vector3 p)
            {
                _mesh.Prism(p, 2f, 1.3f, 9f, 9, Yaw(Range(0f, 40f)), Vary(_t.Trim, 0.05f), _t.Trim);
                for (int i = 0; i < 6; i++)
                    _mesh.Prism(p, 0.9f, 0f, 3.4f, 5, Yaw(i * 60f + Range(-10f, 10f)) * Quaternion.Euler(0f, 0f, 68f), Vary(_t.Trim, 0.08f), _t.Trim);
                for (int i = 0; i < 4; i++)
                {
                    Vector3 offset = new Vector3(Range(-2.2f, 2.2f), Range(7.5f, 9.5f), Range(-1.5f, 2.2f));
                    _mesh.Rock(p + offset, new Vector3(Range(5f, 6.5f), Range(3f, 4f), Range(5f, 6.5f)), Yaw(Range(0f, 360f)),
                        Vary(MeshBuilder.Shade(_t.Bush, 0.65f), 0.1f), NextSeed(), 1, 0.3f);
                }
                for (int i = 0; i < 6; i++) Mushroom(RandomInDisc(p, 3f) + Vector3.back * 1.5f, Range(2f, 3.2f));
            }

            private void CrystalCluster(Vector3 p)
            {
                _mesh.Rock(p, new Vector3(2.6f, 0.9f, 2.6f), Yaw(Range(0f, 360f)), _t.Rock, NextSeed(), 1, 0.3f);
                for (int i = 0; i < 5; i++)
                {
                    float hgt = i == 0 ? 3.6f : Range(1.4f, 2.6f);
                    var tilt = Quaternion.Euler(Range(-25f, 25f), Range(0f, 360f), Range(-25f, 25f));
                    if (i == 0) tilt = Quaternion.identity;
                    _mesh.Rock(p + new Vector3(Range(-0.8f, 0.8f), 0.4f, Range(-0.8f, 0.8f)), new Vector3(hgt * 0.32f, hgt, hgt * 0.32f), tilt,
                        Glow(_t.Accent, 0.8f), NextSeed(), 0, 0f);
                }
            }

            /// <summary>Arco quebrado de pedra clara com pedra-chave dourada.</summary>
            private void BrokenArch(Vector3 p)
            {
                _mesh.Box(p + new Vector3(-2.4f, 3.5f, 0f), new Vector3(1.2f, 7f, 1.3f), Quaternion.identity, _t.Rock, _t.RockAlt);
                _mesh.Box(p + new Vector3(2.4f, 2.4f, 0f), new Vector3(1.2f, 4.8f, 1.3f), Quaternion.identity, _t.Rock, _t.RockAlt);
                _mesh.Box(p + new Vector3(-0.9f, 7.4f, 0f), new Vector3(4.2f, 0.9f, 1.4f), Quaternion.Euler(0f, 0f, -4f), _t.Rock, _t.RockAlt);
                _mesh.Box(p + new Vector3(0.1f, 7.4f, -0.72f), new Vector3(0.7f, 0.8f, 0.06f), Quaternion.identity, Glow(_t.Trim, 0.5f));
                _mesh.Box(p + new Vector3(2.9f, 0.4f, -1.4f), new Vector3(2f, 0.8f, 1.3f), Yaw(Range(10f, 30f)), _t.Rock, _t.RockAlt);
                _mesh.Box(p + new Vector3(2.4f, 5.05f, 0f), new Vector3(1.3f, 0.5f, 1.4f), Yaw(8f), _t.RockAlt, _t.Rock);
            }

            private void BellTower(Vector3 p)
            {
                _mesh.Box(p + Vector3.up * 3.5f, new Vector3(2.4f, 7f, 2.4f), Quaternion.identity, _t.Rock, _t.RockAlt);
                _mesh.Prism(p + Vector3.up * 7f, 1.95f, 0f, 2.2f, 4, Yaw(45f), MeshBuilder.Shade(_t.RockAlt, 0.85f), _t.RockAlt);
                _mesh.Prism(p + new Vector3(0f, 5f, 0f), 0.65f, 0.3f, 0.8f, 8, Quaternion.identity, Glow(_t.Trim, 0.6f), _t.Trim);
                _mesh.Box(p + new Vector3(0f, 1.6f, -1.22f), new Vector3(1f, 2f, 0.06f), Quaternion.identity, Solid(new Color(0.3f, 0.24f, 0.18f)));
            }

            /// <summary>Colunas com luz da cor do time atrás de cada renascimento: azul a oeste, vermelho a leste.</summary>
            private void BuildTeamBeacons()
            {
                var blue = new Color(0.3f, 0.55f, 1f, 1f);
                var red = new Color(1f, 0.35f, 0.3f, 1f);
                float x = HalfLength + 1.9f;
                foreach (float z in new[] { -4.5f, 4.5f })
                {
                    TeamBeacon(new Vector3(-x, 0f, z), blue);
                    TeamBeacon(new Vector3(x, 0f, z), red);
                }
            }

            private void TeamBeacon(Vector3 p, Color glow)
            {
                _mesh.Prism(p, 0.55f, 0.45f, 3.2f, 6, Quaternion.identity, Vary(_t.Trim, 0.05f), _t.Trim);
                _mesh.Prism(p + Vector3.up * 3.2f, 0.4f, 0.4f, 0.5f, 6, Quaternion.identity, glow, glow);
                _mesh.Prism(p + Vector3.up * 3.7f, 0.5f, 0f, 0.5f, 6, Quaternion.identity, _t.Trim, _t.Trim);
            }

            private void Brazier(Vector3 b)
            {
                _mesh.Prism(b, 0.36f, 0.3f, 1.2f, 8, Quaternion.identity, Vary(_t.Trim, 0.05f), _t.Trim);
                _mesh.Prism(b + Vector3.up * 1.2f, 0.25f, 0.55f, 0.3f, 8, Quaternion.identity, MeshBuilder.Shade(_t.Rock, 0.7f), Glow(MeshBuilder.Shade(_t.Accent, 0.7f), 0.8f));
                _mesh.Prism(b + Vector3.up * 1.48f, 0.4f, 0f, 0.75f, 6, Yaw(Range(0f, 60f)), Glow(_t.Accent, 1f), _t.Accent);
                _mesh.Prism(b + Vector3.up * 1.48f, 0.22f, 0f, 1.05f, 5, Yaw(Range(0f, 60f)), Glow(new Color(1f, 0.85f, 0.4f), 1f), _t.Accent);
                CreateCollider("Braseiro", b + Vector3.up, new Vector3(0.7f, 2f, 0.7f), 0f, IgnoreRaycastLayer);
            }

            // ------------------------------------------------------------------ detalhes soltos

            /// <summary>Pedrinhas, cogumelos, cacos de lajota: baixos e sem colisão, espelhados como o resto.</summary>
            private void BuildScatter()
            {
                int placed = 0;
                for (int attempt = 0; attempt < 220 && placed < 34; attempt++)
                {
                    var p = new Vector3(Range(-HalfLength + 1.2f, HalfLength - 1.2f), 0f, Range(-HalfWidth + 1.2f, HalfWidth - 1.2f));
                    if (!IsFree(p, 0.3f)) continue;
                    float roll = Range(0f, 1f);
                    int seed = NextSeed();
                    ScatterItem(p, roll, seed);
                    ScatterItem(-p, roll, seed + 1);
                    placed++;
                }
            }

            private void ScatterItem(Vector3 p, float roll, int seed)
            {
                switch (_t.Style)
                {
                    case MapStyle.BrasaFria:
                        if (roll < 0.55f)
                            _mesh.Rock(p, new Vector3(Range(0.25f, 0.6f), Range(0.15f, 0.35f), Range(0.25f, 0.6f)), Yaw(Range(0f, 360f)), Vary(_t.Rock, 0.15f), seed, 1, 0.35f);
                        else if (roll < 0.8f)
                            _mesh.Box(p + Vector3.up * 0.03f, new Vector3(Range(0.6f, 1f), 0.06f, Range(0.4f, 0.8f)), Yaw(Range(0f, 360f)), Vary(_t.RockAlt, 0.1f), MeshBuilder.Shade(_t.RockAlt, 0.8f));
                        else
                        {
                            // Respiro de brasa.
                            _mesh.Disc(p + Vector3.up * 0.01f, Range(0.2f, 0.32f), 7, Glow(_t.Accent, 1f));
                            for (int k = 0; k < 4; k++)
                                _mesh.Rock(RandomInDisc(p, 0.45f), new Vector3(0.2f, 0.12f, 0.2f), Yaw(Range(0f, 360f)), _t.Rock, seed + k * 7, 0, 0.3f);
                        }
                        break;
                    case MapStyle.BosqueDoVeu:
                        if (roll < 0.45f)
                        {
                            int n = _rng.Next(3, 6);
                            for (int k = 0; k < n; k++) Mushroom(RandomInDisc(p, 0.45f), Range(0.6f, 1.3f));
                        }
                        else if (roll < 0.8f)
                        {
                            _mesh.Rock(p, new Vector3(Range(0.3f, 0.6f), Range(0.2f, 0.35f), Range(0.3f, 0.6f)), Yaw(Range(0f, 360f)), Vary(_t.Rock, 0.12f), seed, 1, 0.3f);
                            _mesh.Disc(p + Vector3.up * 0.005f, 0.55f, 7, Solid(_t.RockAlt));
                        }
                        else
                            _mesh.Prism(p, 0.35f, 0.3f, 0.3f, 7, Yaw(Range(0f, 360f)), Vary(_t.Trim, 0.1f), MeshBuilder.Shade(_t.Trim, 1.5f));
                        break;
                    case MapStyle.CidadelaPartida:
                        if (roll < 0.5f)
                            _mesh.Box(p + Vector3.up * 0.04f, new Vector3(Range(0.4f, 0.8f), 0.08f, Range(0.3f, 0.6f)), Quaternion.Euler(Range(-6f, 6f), Range(0f, 360f), Range(-6f, 6f)),
                                Vary(_t.GroundA, 0.06f), _t.GroundA);
                        else if (roll < 0.8f)
                        {
                            for (int k = 0; k < 4; k++)
                                _mesh.Prism(RandomInDisc(p, 0.25f), 0.07f, 0f, Range(0.2f, 0.35f), 4, Quaternion.Euler(Range(-12f, 12f), Range(0f, 90f), Range(-12f, 12f)),
                                    Vary(_t.BushAlt, 0.1f), _t.Bush);
                        }
                        else
                        {
                            _mesh.Prism(p, 0.16f, 0.24f, 0.28f, 8, Quaternion.identity, Vary(new Color(0.7f, 0.45f, 0.3f), 0.08f), Solid(new Color(0.25f, 0.18f, 0.14f)));
                            _mesh.Prism(p + Vector3.up * 0.28f, 0.24f, 0.12f, 0.14f, 8, Quaternion.identity, new Color(0.66f, 0.42f, 0.28f), Solid(new Color(0.2f, 0.15f, 0.12f)));
                        }
                        break;
                }
            }
        }
    }
}
