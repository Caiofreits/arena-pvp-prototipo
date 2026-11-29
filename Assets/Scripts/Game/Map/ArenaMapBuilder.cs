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
    /// chão, bordas, obstáculos, arbustos, bases das lojas, marco central, cenário de fundo, céu, luz e névoa.
    ///
    /// Direção de arte (doc "Direção de arte dos mapas"):
    /// - Templo Gelado (estilo BrasaFria): neve azulada, lajes de pedra, blocos escuros com neve no topo,
    ///   paredes de gelo, estalactites na borda, zimbros com neve, portão do templo ao norte; fogo só nos braseiros.
    /// - Bosque do Véu: grama clara, trilhas de terra, ruínas de pedra com musgo, troncos caídos, moitas redondas
    ///   azuladas, cristais ciano; pinheiros e árvores só fora da arena.
    /// - Cidadela Partida: calçada clara, casas brancas cortadas no térreo, arcos góticos, lanternas douradas,
    ///   ilhas flutuantes com cascatas e céu rosado ao fundo.
    /// Regras de leitura: nada acima de 2,5 m dentro da arena; obstáculos que cortam visão com silhueta escura e
    /// topo claro; arbustos com cor própria; fora da arena mais escuro e com névoa.
    ///
    /// Desempenho (celular): o cenário inteiro é UMA malha com UM material de cor por vértice (1 chamada de desenho),
    /// mais o céu e os objetos flutuantes. Sem texturas. A sombra de contato no chão é "assada" na cor dos vértices;
    /// a sombra real do sol só existe no perfil Alto. Os colisores são caixas invisíveis vindas do JSON do mapa,
    /// então trocar o visual não muda a jogabilidade.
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
            private readonly float HalfLength = ArenaLayout.Length / 2f;
            private readonly float HalfWidth = ArenaLayout.Width / 2f;
            /// <summary>Quanto o mapa cresceu em relação ao de referência (60 x 30), em cada eixo.</summary>
            private readonly float _scaleX = ArenaLayout.Length / ArenaLayout.ReferenceLength;
            private readonly float _scaleZ = ArenaLayout.Width / ArenaLayout.ReferenceWidth;
            /// <summary>Área em relação ao mapa de referência (4 na pequena, 7,1 na grande).</summary>
            private readonly float _areaRatio = ArenaLayout.Length * ArenaLayout.Width / (ArenaLayout.ReferenceLength * ArenaLayout.ReferenceWidth);
            /// <summary>
            /// Densidade dos detalhes soltos (montes de neve, tufos, pedrinhas) em relação ao mapa de referência.
            /// Menor que 1 para o cenário do mapa grande caber em 100 mil triângulos.
            /// </summary>
            private const float DetailDensity = 0.45f;
            /// <summary>Quanto o cenário de fora (montanhas, floresta, ilhas) é empurrado para longe, em x e em z.</summary>
            private readonly float _pushX = ArenaLayout.Length / 2f - ArenaLayout.ReferenceLength / 2f;
            private readonly float _pushZ = ArenaLayout.Width / 2f - ArenaLayout.ReferenceWidth / 2f;
            private const float LedgeSize = 4f;
            private const float AbyssDepth = 12f;
            /// <summary>Altura máxima de cenário dentro da arena (a câmera não pode perder o personagem).</summary>
            private const float InteriorMax = 2.5f;
            /// <summary>Altura máxima de algo na borda sul, para não tampar o jogador visto pela câmera.</summary>
            private const float SouthMaxHeight = 1.6f;
            /// <summary>Lado de cada quadrado da malha do chão: cresce com o mapa para manter ~12 mil quadrados.</summary>
            private readonly float GroundStep = Mathf.Max(0.5f, Mathf.Sqrt((ArenaLayout.Length + 8f) * (ArenaLayout.Width + 8f) / 12000f));

            private readonly MapTheme _t;
            private readonly Transform _parent;
            private readonly System.Random _rng;
            private readonly MeshBuilder _mesh = new MeshBuilder();
            private readonly List<ClearPoint> _clear = new List<ClearPoint>();
            private readonly List<ObstacleSpec> _obstacles = new List<ObstacleSpec>();
            private readonly List<BushSpec> _bushes = new List<BushSpec>();
            private readonly List<PlateauSpec> _plateaus = new List<PlateauSpec>();
            /// <summary>Platôs do JSON (na posição escalada) e quanto cada um foi empurrado para sair de cima de um lugar de jogo.</summary>
            private readonly List<KeyValuePair<PlateauSpec, Vector2>> _plateauShifts = new List<KeyValuePair<PlateauSpec, Vector2>>();
            /// <summary>Pontos quentes (braseiros) que tingem o chão de laranja no Templo Gelado.</summary>
            private readonly List<Vector3> _warm = new List<Vector3>();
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
                BuildLandmarks();
                BuildScatter();
                BuildOuterLandmarks();
                BuildTeamBeacons();

                CreateMeshObject("Cenário (" + _t.Name + ")", _mesh, Vector3.zero, _material);
                BuildSky();
                Debug.Log("Mapa " + _t.Name + ": " + _mesh.VertexCount + " vértices, " + _mesh.TriangleCount + " triângulos em 1 malha.");
            }

            // ------------------------------------------------------------------ utilidades

            private float Range(float min, float max) => min + (float)_rng.NextDouble() * (max - min);
            private bool Chance(float p) => _rng.NextDouble() < p;
            private int NextSeed() => _t.Seed * 31 + (++_seedCounter);
            private static Quaternion Yaw(float degrees) => Quaternion.Euler(0f, degrees, 0f);
            private Color Vary(Color c, float amount) => MeshBuilder.Shade(c, 1f + Range(-amount, amount));
            private static Color Glow(Color c, float alpha) => new Color(c.r, c.g, c.b, alpha);
            private static Color Solid(Color c) => new Color(c.r, c.g, c.b, 0f);
            private static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? Solid(c) : Color.magenta;
            private static Color Mix(Color a, Color b, float t) => Solid(Color.Lerp(a, b, t));

            /// <summary>Liga a neve/musgo automático do shader para as peças desenhadas dentro do bloco.</summary>
            private void Covered(bool on) => _mesh.Extra = on ? MeshBuilder.TopCover : MeshBuilder.None;
            private void Swaying(float amount) => _mesh.Extra = MeshBuilder.Sway(amount);
            private void Still() => _mesh.Extra = MeshBuilder.None;

            private Vector3 RandomInDisc(Vector3 center, float radius)
            {
                float a = Range(0f, Mathf.PI * 2f);
                float r = Mathf.Sqrt(Range(0f, 1f)) * radius;
                return center + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            }

            private GameObject CreateMeshObject(string name, MeshBuilder builder, Vector3 position, Material material, bool shadows = true)
            {
                var go = new GameObject(name);
                go.transform.SetParent(_parent, false);
                go.transform.position = position;
                var mesh = builder.ToMesh(name);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var owner = go.AddComponent<GeneratedMesh>();
                owner.Mesh = mesh;
                owner.Material = material;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                // Sombra do sol só existe no perfil Alto do URP; no Leve isto não custa nada.
                renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                renderer.receiveShadows = shadows;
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

            // ------------------------------------------------------------------ luz, material e céu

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
                // A câmera de jogo fica mais longe que a de quando os números foram escolhidos: empurra a névoa junto.
                RenderSettings.fogStartDistance = _t.FogStart + FollowCamera.FogDistanceOffset;
                RenderSettings.fogEndDistance = _t.FogEnd + FollowCamera.FogDistanceOffset;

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
                    // O céu fica em volta do centro: de um canto do mapa até o lado oposto do céu.
                    float far = SkyRadius + HalfLength + 30f;
                    if (cam.farClipPlane < far) cam.farClipPlane = far;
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

            private float SkyRadius => 230f + _pushX;

            /// <summary>Cúpula de céu em gradiente (sem luz e sem névoa), uma chamada de desenho a mais.</summary>
            private void BuildSky()
            {
                if (!_t.HasSky) return;
                Shader shader = Resources.Load<Shader>("Shaders/ArenaSky");
                if (shader == null) shader = Shader.Find("Arena/Sky");
                if (shader == null || !shader.isSupported) return;
                var sky = new MeshBuilder();
                sky.SkyDome(Vector3.zero, SkyRadius, _t.SkyTop, _t.SkyHorizon, _t.Fog);
                var m = new Material(shader) { name = "Céu " + _t.Name };
                CreateMeshObject("Céu", sky, Vector3.zero, m, false);
            }

            // ------------------------------------------------------------------ layout e colisores

            private void CollectLayout()
            {
                foreach (var p in ArenaLayout.CommonShops)
                {
                    _clear.Add(new ClearPoint(p, 3.2f));
                    // Lugares dos até 5 guardas em volta do baú.
                    foreach (var slot in ShopStation.GuardSlots) _clear.Add(new ClearPoint(p + slot, 1.5f));
                }
                foreach (var m in ArenaLayout.MythicShops) _clear.Add(new ClearPoint(m, 6f));
                foreach (var c in ArenaLayout.Camps) _clear.Add(new ClearPoint(c.Center, c.Kind == MobKind.Pequeno ? 3f : 3.5f));
                // Grupos soltos patrulham em volta do ponto: o miolo da área fica livre.
                foreach (var r in ArenaLayout.RoamingGroups) _clear.Add(new ClearPoint(r, 4f));
                _clear.Add(new ClearPoint(ArenaLayout.SpawnBlue, 4.5f));
                _clear.Add(new ClearPoint(ArenaLayout.SpawnRed, 4.5f));

                // Posições do JSON estão na escala do mapa de referência (60 x 30): só a posição cresce, o tamanho não.
                // Simetria central: o lado vermelho é o azul girado 180°. O que cair em cima de loja, acampamento ou
                // renascimento é empurrado para o lugar livre mais perto (até 9 m); se não achar, é pulado (aviso no log).
                if (_t.Plateaus != null)
                {
                    foreach (var pl0 in _t.Plateaus)
                    {
                        var pl = pl0;
                        pl.Center = new Vector2(pl.Center.x * _scaleX, pl.Center.y * _scaleZ);
                        Vector2 before = pl.Center;
                        if (PlateauBlocksPlay(pl) && Nudge(ref pl.Center, c => { var t = pl; t.Center = c; return PlateauBlocksPlay(t); }))
                        {
                            Debug.Log("Mapa " + _t.Name + ": platô em " + pl.Center + " pulado (em cima de loja/acampamento).");
                            continue;
                        }
                        _plateaus.Add(pl);
                        _plateaus.Add(pl.Mirrored());
                        // Arbustos em cima do platô (capim para emboscar do alto) andam junto com ele.
                        var moved = pl;
                        moved.Center = before;
                        _plateauShifts.Add(new KeyValuePair<PlateauSpec, Vector2>(moved, pl.Center - before));
                    }
                }
                foreach (var o0 in _t.Obstacles)
                {
                    var o = new ObstacleSpec(o0.Center.x * _scaleX, o0.Center.y * _scaleZ, o0.Size.x, o0.Size.y, o0.Yaw);
                    float reach = Mathf.Max(o.Size.x, o.Size.y) * 0.5f + 0.8f;
                    if (BlocksPlay(new Vector3(o.Center.x, 0f, o.Center.y), reach) &&
                        Nudge(ref o.Center, c => BlocksPlay(new Vector3(c.x, 0f, c.y), reach) || OverlapsPlateau(c, reach)))
                    {
                        Debug.Log("Mapa " + _t.Name + ": obstáculo em " + o.Center + " pulado (em cima de loja/acampamento).");
                        continue;
                    }
                    _obstacles.Add(o);
                    _obstacles.Add(new ObstacleSpec(-o.Center.x, -o.Center.y, o.Size.x, o.Size.y, o.Yaw));
                }
                foreach (var b0 in _t.Bushes)
                {
                    var b = new BushSpec(b0.Center.x * _scaleX, b0.Center.y * _scaleZ, b0.Radius);
                    foreach (var shift in _plateauShifts)
                        if (InsidePlateau(new Vector3(b.Center.x, 0f, b.Center.y), shift.Key, 0f)) b.Center += shift.Value;
                    if (BlocksPlay(new Vector3(b.Center.x, 0f, b.Center.y), b.Radius) &&
                        Nudge(ref b.Center, c => BlocksPlay(new Vector3(c.x, 0f, c.y), b.Radius)))
                    {
                        Debug.Log("Mapa " + _t.Name + ": arbusto em " + b.Center + " pulado (em cima de loja/acampamento).");
                        continue;
                    }
                    _bushes.Add(b);
                    _bushes.Add(new BushSpec(-b.Center.x, -b.Center.y, b.Radius));
                }
                FillExtraCover();

                if (_t.Style == MapStyle.BrasaFria)
                    foreach (var m in ArenaLayout.MythicShops)
                        foreach (float deg in BrazierAngles)
                            _warm.Add(m + Polar(deg, 3.6f));
            }

            /// <summary>
            /// Procura, em anéis de 1,5 m até 9 m, o ponto mais perto que não está bloqueado (sempre do lado azul).
            /// Devolve verdadeiro se NÃO achou (e o item deve ser pulado).
            /// </summary>
            private static bool Nudge(ref Vector2 center, System.Func<Vector2, bool> blocked)
            {
                for (float r = 1.5f; r <= 9f; r += 1.5f)
                for (int i = 0; i < 16; i++)
                {
                    float a = i * Mathf.PI / 8f;
                    var c = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                    if (c.x > -1.5f) continue;
                    if (blocked(c)) continue;
                    center = c;
                    return false;
                }
                return true;
            }

            private bool OverlapsPlateau(Vector2 c, float reach)
            {
                foreach (var pl in _plateaus)
                    if (InsidePlateau(new Vector3(c.x, 0f, c.y), pl, reach + 1f)) return true;
                return false;
            }

            private bool BlocksPlay(Vector3 p, float radius)
            {
                foreach (var c in _clear)
                    if (Combat.FlatDistance(p, c.Position) < c.Radius + radius) return true;
                return false;
            }

            private bool PlateauBlocksPlay(PlateauSpec pl)
            {
                foreach (var c in _clear)
                    if (InsidePlateau(c.Position, pl, c.Radius + 2.5f)) return true;
                return false;
            }

            /// <summary>
            /// Rochas e arbustos a mais para preencher o mapa maior, na mesma proporção por área do mapa de referência
            /// (vezes a densidade do JSON, "fillDensity"). Formatos copiados dos do próprio mapa (só posição e giro mudam),
            /// posições sorteadas com semente fixa (o mapa sai igual em todo aparelho), longe de lojas, acampamentos,
            /// grupos soltos e renascimentos, e com pelo menos 4 m de passagem entre obstáculos. Espelhados como o resto.
            /// </summary>
            private void FillExtraCover()
            {
                if (_t.Obstacles.Length == 0 || _t.Bushes.Length == 0) return;
                var rng = new System.Random(_t.Seed * 7 + (int)ArenaLayout.Size * 101 + 17);
                float extra = Mathf.Max(0f, _areaRatio - 1f) * _t.FillDensity;
                int obstacles = Mathf.RoundToInt(_t.Obstacles.Length * extra);
                int bushes = Mathf.RoundToInt(_t.Bushes.Length * extra);
                int placedObstacles = 0, placedBushes = 0;
                for (int attempt = 0; attempt < 800 && (placedObstacles < obstacles || placedBushes < bushes); attempt++)
                {
                    bool obstacle = placedObstacles < obstacles && (placedBushes >= bushes || rng.NextDouble() < 0.5);
                    // Só o lado azul (x < -2); o espelho cuida do vermelho.
                    var p = new Vector3(-2f - (float)rng.NextDouble() * (HalfLength - 3.5f), 0f, ((float)rng.NextDouble() * 2f - 1f) * (HalfWidth - 2.5f));
                    if (obstacle)
                    {
                        var shape = _t.Obstacles[rng.Next(_t.Obstacles.Length)];
                        var o = new ObstacleSpec(p.x, p.z, shape.Size.x, shape.Size.y, (float)rng.NextDouble() * 180f);
                        float reach = Mathf.Max(o.Size.x, o.Size.y) * 0.5f;
                        if (!IsFree(p, reach + 1.5f) || TooCloseToObstacle(p, reach + 4f)) continue;
                        _obstacles.Add(o);
                        _obstacles.Add(new ObstacleSpec(-p.x, -p.z, o.Size.x, o.Size.y, o.Yaw));
                        placedObstacles++;
                    }
                    else
                    {
                        float radius = _t.Bushes[rng.Next(_t.Bushes.Length)].Radius;
                        if (!IsFree(p, radius + 1f)) continue;
                        _bushes.Add(new BushSpec(p.x, p.z, radius));
                        _bushes.Add(new BushSpec(-p.x, -p.z, radius));
                        placedBushes++;
                    }
                }
                Debug.Log("Mapa " + _t.Name + " (" + ArenaLayout.Length + " x " + ArenaLayout.Width + "): +" + placedObstacles * 2 + " obstáculos e +" +
                          placedBushes * 2 + " arbustos de preenchimento (total " + _obstacles.Count + " obstáculos, " + _bushes.Count + " arbustos).");
            }

            private bool TooCloseToObstacle(Vector3 p, float distance)
            {
                foreach (var o in _obstacles)
                    if (ObstacleDistance(p, o) < distance) return true;
                return false;
            }

            private static readonly float[] BrazierAngles = { 30f, 150f, 210f, 330f };
            private static Vector3 Polar(float degrees, float radius)
            {
                float a = degrees * Mathf.Deg2Rad;
                return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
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

            /// <summary>Distância no plano de um ponto até a caixa do obstáculo (0 dentro dela).</summary>
            private static float ObstacleDistance(Vector3 p, ObstacleSpec o)
            {
                Vector3 local = Quaternion.Inverse(Yaw(o.Yaw)) * (p - new Vector3(o.Center.x, 0f, o.Center.y));
                float dx = Mathf.Max(Mathf.Abs(local.x) - o.Size.x * 0.5f, 0f);
                float dz = Mathf.Max(Mathf.Abs(local.z) - o.Size.y * 0.5f, 0f);
                return Mathf.Sqrt(dx * dx + dz * dz);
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

            /// <summary>Trilha gasta entre os renascimentos e a praça central.</summary>
            private float PathMask(float x, float z)
            {
                float wobble = (Noise(x, 0f, 0.08f, 7f) - 0.5f) * 4f;
                float width = 2f + Noise(x, 0f, 0.2f, 3f) * 1.4f;
                float lane = 1f - Mathf.SmoothStep(0f, 1f, (Mathf.Abs(z - wobble) - width + 1f) / 1.6f);
                float plaza = 0f;
                foreach (var shop in ArenaLayout.MythicShops)
                    plaza = Mathf.Max(plaza, 1f - Mathf.SmoothStep(0f, 1f, (Vector2.Distance(new Vector2(x, z), new Vector2(shop.x, shop.z)) - 4.5f) / 2f));
                float blue = 1f - Mathf.SmoothStep(0f, 1f, (Vector2.Distance(new Vector2(x, z), new Vector2(ArenaLayout.SpawnBlue.x, 0f)) - 3.5f) / 2f);
                float red = 1f - Mathf.SmoothStep(0f, 1f, (Vector2.Distance(new Vector2(x, z), new Vector2(ArenaLayout.SpawnRed.x, 0f)) - 3.5f) / 2f);
                float m = Mathf.Max(Mathf.Max(lane, plaza), Mathf.Max(blue, red));
                return Mathf.Clamp01(m * (0.7f + 0.3f * Noise(x, z, 0.6f, 19f)));
            }

            /// <summary>
            /// Sombra de contato "assada": escurece o chão perto de obstáculos, platôs, arbustos e bordas,
            /// e um pouco mais do lado oposto ao sol. Barata (feita uma vez ao montar o mapa) e vale nos dois perfis.
            /// </summary>
            private float Occlusion(float x, float z)
            {
                var p = new Vector3(x, 0f, z);
                Vector3 sunDir = Quaternion.Euler(_t.SunEuler) * Vector3.forward;
                var away = new Vector3(sunDir.x, 0f, sunDir.z).normalized * 0.6f; // a sombra cai para longe do sol
                float occ = 0f;
                foreach (var o in _obstacles)
                {
                    float d = Mathf.Min(ObstacleDistance(p, o), ObstacleDistance(p - away, o) + 0.15f);
                    occ += 0.42f * Mathf.Exp(-d * 2.2f);
                }
                foreach (var pl in _plateaus)
                {
                    float dx = Mathf.Max(Mathf.Abs(x - pl.Center.x) - pl.Size.x * 0.5f, 0f);
                    float dz = Mathf.Max(Mathf.Abs(z - pl.Center.y) - pl.Size.y * 0.5f, 0f);
                    occ += 0.25f * Mathf.Exp(-Mathf.Sqrt(dx * dx + dz * dz) * 3f);
                }
                foreach (var b in _bushes)
                {
                    float d = Mathf.Max(Combat.FlatDistance(p, new Vector3(b.Center.x, 0f, b.Center.y)) - b.Radius * 0.85f, 0f);
                    occ += 0.25f * Mathf.Exp(-d * 3.5f);
                }
                float edge = Mathf.Min(HalfLength - Mathf.Abs(x), HalfWidth - Mathf.Abs(z));
                if (edge > -0.5f) occ += 0.32f * Mathf.Exp(-Mathf.Max(edge, 0f) * 1.1f);
                return 1f - Mathf.Min(occ, 0.5f);
            }

            private Color GroundColor(float x, float z)
            {
                float n1 = Noise(x, z, 0.11f, 0f);
                float n2 = Noise(x, z, 0.45f, 31.7f);
                float n3 = Noise(x, z, 1.3f, 71.3f);
                float outside = Mathf.Max(Mathf.Abs(x) - HalfLength, Mathf.Abs(z) - HalfWidth);
                Color c;
                switch (_t.Style)
                {
                    case MapStyle.CidadelaPartida:
                        // Calçada clara; canteiros de grama em manchas grandes.
                        c = Color.Lerp(_t.GroundA, _t.GroundB, n1 * 0.7f + n2 * 0.3f);
                        // Margem de pedra clara em volta da fenda (onde não há lajotas).
                        if (outside <= 0f && OnCrack(new Vector3(x, 0f, z), 2.8f)) c = Color.Lerp(_t.Rock, _t.GroundA, 0.45f);
                        break;
                    case MapStyle.BrasaFria:
                    {
                        // Neve azulada média (não branca: efeitos claros precisam aparecer), pisada nos caminhos.
                        c = Color.Lerp(_t.GroundA, _t.GroundB, Mathf.Clamp01(n1 * 0.8f + n2 * 0.4f - 0.15f));
                        c = MeshBuilder.Shade(c, 0.95f + n3 * 0.08f);
                        if (outside <= 0f) c = Color.Lerp(c, Color.Lerp(_t.GroundA, _t.Path, 0.35f), PathMask(x, z) * 0.6f);
                        break;
                    }
                    default:
                    {
                        // Grama clara e amarelada com trilhas de terra.
                        c = Color.Lerp(_t.GroundA, _t.GroundB, Mathf.Clamp01(n1 * 0.8f + n2 * 0.35f - 0.1f));
                        c = MeshBuilder.Shade(c, 0.94f + n3 * 0.1f);
                        if (outside <= 0f) c = Color.Lerp(c, _t.Path, PathMask(x, z) * 0.85f);
                        break;
                    }
                }
                if (outside > 0f) c = Color.Lerp(c, _t.Ledge, Mathf.Clamp01(outside / 1.5f));
                c = MeshBuilder.Shade(c, Occlusion(x, z));

                // Ilhas de luz laranja em volta dos braseiros (Templo Gelado).
                float warmth = 0f;
                foreach (var w in _warm)
                {
                    float d2 = (x - w.x) * (x - w.x) + (z - w.z) * (z - w.z);
                    warmth += Mathf.Exp(-d2 / 13f);
                }
                if (warmth > 0.01f)
                {
                    warmth = Mathf.Min(warmth, 1f);
                    c = Color.Lerp(c, new Color(0.95f, 0.55f, 0.28f), warmth * 0.6f);
                    return new Color(c.r, c.g, c.b, warmth * 0.38f);
                }
                return Solid(c);
            }

            private void BuildGround()
            {
                float ex = HalfLength + LedgeSize, ez = HalfWidth + LedgeSize;
                int nx = Mathf.RoundToInt(2f * ex / GroundStep), nz = Mathf.RoundToInt(2f * ez / GroundStep);
                // Passo exato em cada eixo, para a malha fechar certinho na beira do penhasco.
                float stepX = 2f * ex / nx, stepZ = 2f * ez / nz;
                var colors = new Color[(nx + 1) * (nz + 1)];
                for (int i = 0; i <= nx; i++)
                for (int j = 0; j <= nz; j++)
                    colors[i * (nz + 1) + j] = GroundColor(-ex + i * stepX, -ez + j * stepZ);

                float y = _t.Style == MapStyle.CidadelaPartida ? -0.08f : 0f;
                for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    float x0 = -ex + i * stepX, z0 = -ez + j * stepZ;
                    _mesh.GroundQuad(x0, z0, x0 + stepX, z0 + stepZ, y,
                        colors[i * (nz + 1) + j], colors[i * (nz + 1) + j + 1], colors[(i + 1) * (nz + 1) + j + 1], colors[(i + 1) * (nz + 1) + j]);
                }

                switch (_t.Style)
                {
                    case MapStyle.CidadelaPartida: BuildPavement(); break;
                    case MapStyle.BrasaFria: BuildTempleSlabs(); break;
                }
            }

            /// <summary>Lajotas grandes e lisas da Cidadela, sem desenho miúdo; canteiros de grama onde faltam lajotas.</summary>
            private void BuildPavement()
            {
                // Lajotas maiores no mapa grande (o número de lajotas é boa parte dos triângulos da Cidadela).
                float cell = ArenaLayout.Length > 140f ? 3.2f : 2.5f;
                for (float x = -HalfLength; x < HalfLength; x += cell)
                for (float z = -HalfWidth; z < HalfWidth; z += cell)
                {
                    var key = new Vector3(x, 0f, z);
                    Vector3 center = new Vector3(x + cell / 2f, -0.01f, z + cell / 2f);
                    // Nenhuma lajota pode tocar o canal da fenda (nem o meio-fio): confere o centro e os quatro cantos.
                    if (TouchesCrack(center, cell * 0.5f, 1.4f)) continue;
                    float occ = Occlusion(center.x, center.z);
                    // Canteiros: lajotas inteiras de grama, com borda definida, no lugar das de pedra.
                    if (IsPlanter(center.x, center.z))
                    {
                        Color grass = Solid(MeshBuilder.Shade(Vary(_t.Path, 0.06f), occ));
                        _mesh.Box(center + Vector3.down * 0.012f, new Vector3(cell - 0.14f, 0.05f, cell - 0.14f), Quaternion.identity,
                            Solid(MeshBuilder.Shade(_t.RockAlt, occ)), grass);
                        continue;
                    }
                    if (MeshBuilder.Hash01(key, _t.Seed) < 0.04f) continue;
                    Color c = Solid(MeshBuilder.Shade(Color.Lerp(_t.GroundA, _t.GroundB, MeshBuilder.Hash01(key, _t.Seed + 1)), occ));
                    float size = cell - 0.1f;
                    _mesh.Box(center, new Vector3(size, 0.06f, size), Yaw(Range(-0.8f, 0.8f)), MeshBuilder.Shade(c, 0.8f), c);
                }
            }

            /// <summary>A rachadura que parte a Cidadela: corre de norte a sul, longe da praça central.</summary>
            private bool IsPlanter(float x, float z) => Noise(x, z, 0.16f, 51f) > 0.64f && !OnCrack(new Vector3(x, 0f, z), 1.6f) && !ArenaLayout.NearMythic(new Vector3(x, 0f, z), 7f);

            private void CrackChannel(float z0, float z1)
            {
                var pts = new List<Vector3>();
                for (float z = z0; z <= z1 + 0.01f; z += 0.5f) pts.Add(new Vector3(Mathf.Sin(z * 0.35f) * 2.5f, -0.07f, z));
                _mesh.Strip(pts, 1.9f, Solid(MeshBuilder.Shade(_t.RockAlt, 0.55f)));
                for (int i = 0; i < pts.Count; i++) pts[i] += Vector3.up * 0.006f;
                _mesh.Strip(pts, 1.1f, Glow(new Color(0.31f, 0.66f, 0.85f), 0.3f));
                // Meio-fio dos dois lados: pedra clara, topo na altura das lajotas.
                Color curb = Solid(MeshBuilder.Shade(_t.Rock, 0.97f));
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    Vector3 a = pts[i], b = pts[i + 1];
                    Vector3 dir = (b - a).normalized;
                    Vector3 side = new Vector3(-dir.z, 0f, dir.x);
                    var look = Quaternion.LookRotation(dir);
                    float len = Vector3.Distance(a, b) + 0.22f; // sobrepõe o vizinho: meio-fio contínuo nas curvas
                    Vector3 mid = (a + b) * 0.5f;
                    foreach (float s in new[] { -1.05f, 1.05f })
                        _mesh.Box(new Vector3(mid.x, -0.03f, mid.z) + side * s, new Vector3(0.32f, 0.1f, len), look, Solid(_t.RockAlt), curb);
                }
            }

            private static bool TouchesCrack(Vector3 c, float half, float clearance)
            {
                for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                    if (OnCrack(c + new Vector3(i * half, 0f, j * half), clearance)) return true;
                return false;
            }

            private static bool OnCrack(Vector3 p, float halfWidth)
            {
                float crackX = Mathf.Sin(p.z * 0.35f) * 2.5f;
                return Mathf.Abs(p.x - crackX) < halfWidth && !InPlaza(p.z);
            }

            /// <summary>A rachadura passa pelo eixo central e para nas praças das lojas míticas e nos acampamentos do chefe (todos em x = 0).</summary>
            private static bool InPlaza(float z)
            {
                foreach (var m in ArenaLayout.MythicShops)
                    if (Mathf.Abs(z - m.z) < PlazaHalf) return true;
                // Os acampamentos do chefe também ficam no eixo central: a fenda contorna por baixo deles.
                foreach (var c in ArenaLayout.Camps)
                    if (c.BossCamp && Mathf.Abs(z - c.Center.z) < 4.5f) return true;
                return false;
            }

            private const float PlazaHalf = 6.5f;

            /// <summary>Trechos da rachadura de borda a borda, cortados nas praças das lojas míticas.</summary>
            private void CrackChannels()
            {
                float start = -HalfWidth;
                bool open = true;
                for (float z = -HalfWidth; z <= HalfWidth + 0.01f; z += 0.5f)
                {
                    bool plaza = InPlaza(z);
                    if (open && plaza)
                    {
                        if (z - 0.5f > start) CrackChannel(start, z - 0.5f);
                        open = false;
                    }
                    else if (!open && !plaza)
                    {
                        start = z;
                        open = true;
                    }
                }
                if (open && HalfWidth > start) CrackChannel(start, HalfWidth);
            }

            /// <summary>Lajes de pedra do templo aparecendo onde a neve foi pisada (trilhas e praça).</summary>
            private void BuildTempleSlabs()
            {
                const float cell = 1.5f;
                for (float x = -HalfLength + 0.25f; x < HalfLength - cell; x += cell)
                for (float z = -HalfWidth + 0.25f; z < HalfWidth - cell; z += cell)
                {
                    Vector3 center = new Vector3(x + cell / 2f, 0.015f, z + cell / 2f);
                    float path = PathMask(center.x, center.z);
                    var key = new Vector3(x, 0f, z);
                    if (path < 0.5f || MeshBuilder.Hash01(key, _t.Seed + 5) > (path - 0.35f) * 1.5f) continue;
                    center += new Vector3(Range(-0.2f, 0.2f), 0f, Range(-0.2f, 0.2f));
                    float occ = Occlusion(center.x, center.z);
                    Color slab = Solid(MeshBuilder.Shade(Vary(_t.Path, 0.1f), occ));
                    float size = cell - Range(0.12f, 0.22f);
                    _mesh.Box(center, new Vector3(size, 0.04f, size * Range(0.8f, 1f)), Yaw(Range(-4f, 4f)), MeshBuilder.Shade(slab, 0.8f), slab);
                }
            }

            /// <summary>Penhasco ao redor do mapa e o fundo lá embaixo (a névoa esconde o fim).</summary>
            private void BuildOutside()
            {
                float ex = HalfLength + LedgeSize, ez = HalfWidth + LedgeSize, d = -AbyssDepth;
                var inside = new Vector3(0f, d * 0.5f, 0f);
                Color cliffTop = Solid(_t.Cliff), cliffBottom = Solid(MeshBuilder.Shade(_t.Cliff, 0.55f));
                _mesh.Quad(new Vector3(-ex, 0f, ez), new Vector3(ex, 0f, ez), new Vector3(ex, d, ez), new Vector3(-ex, d, ez), cliffTop, cliffTop, cliffBottom, cliffBottom, inside);
                _mesh.Quad(new Vector3(-ex, 0f, -ez), new Vector3(ex, 0f, -ez), new Vector3(ex, d, -ez), new Vector3(-ex, d, -ez), cliffTop, cliffTop, cliffBottom, cliffBottom, inside);
                _mesh.Quad(new Vector3(ex, 0f, -ez), new Vector3(ex, 0f, ez), new Vector3(ex, d, ez), new Vector3(ex, d, -ez), cliffTop, cliffTop, cliffBottom, cliffBottom, inside);
                _mesh.Quad(new Vector3(-ex, 0f, -ez), new Vector3(-ex, 0f, ez), new Vector3(-ex, d, ez), new Vector3(-ex, d, -ez), cliffTop, cliffTop, cliffBottom, cliffBottom, inside);

                // Rochas na beira do penhasco quebram a linha reta.
                Covered(_t.Style == MapStyle.BrasaFria);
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
                Still();

                float big = 240f + _pushX;
                _mesh.Quad(new Vector3(-big, d, -big), new Vector3(-big, d, big), new Vector3(big, d, big), new Vector3(big, d, -big),
                    _t.Abyss, new Vector3(0f, d - 1f, 0f));

                switch (_t.Style)
                {
                    case MapStyle.BrasaFria: Mountains(); break;
                    case MapStyle.BosqueDoVeu: DistantForest(); break;
                    case MapStyle.CidadelaPartida: FloatingIslands(); break;
                }
            }

            /// <summary>Empurra um ponto do cenário de fora para longe, o quanto o mapa cresceu (mantém a distância até a borda).</summary>
            private Vector3 Push(Vector3 p)
            {
                return new Vector3(p.x + Mathf.Sign(p.x) * _pushX, p.y, p.z + Mathf.Sign(p.z) * _pushZ);
            }

            /// <summary>Quantidade de detalhes soltos proporcional à área, com a densidade reduzida dos mapas grandes.</summary>
            private int Detail(int referenceCount) => Mathf.RoundToInt(referenceCount * Mathf.Max(1f, _areaRatio * DetailDensity));

            private void CliffRock(Vector3 edgePoint, bool south)
            {
                float h = south ? Range(1f, 2.2f) : Range(2f, 4f);
                float sink = Range(2f, 3.5f);
                var size = new Vector3(Range(2.4f, 3.8f), h + sink, Range(2f, 3.2f));
                _mesh.Rock(edgePoint + Vector3.down * sink, size, Yaw(Range(0f, 360f)), Vary(Solid(_t.Cliff), 0.15f), NextSeed(), 1, 0.35f);
            }

            /// <summary>Montanhas nevadas ao longe (Templo Gelado): cones grandes com o pico coberto de neve.</summary>
            private void Mountains()
            {
                Color stone = Solid(MeshBuilder.Shade(_t.Cliff, 0.9f));
                for (int i = 0; i < 14; i++)
                {
                    float a = (i / 14f) * Mathf.PI * 2f + Range(-0.1f, 0.1f);
                    float dist = Range(90f, 140f);
                    var p = Push(new Vector3(Mathf.Cos(a) * dist * 1.3f, -AbyssDepth, Mathf.Sin(a) * dist));
                    float south = -40f - _pushZ;
                    if (p.z < south) p.z = south - Range(60f, 90f); // ao sul ficam longe e baixas (atrás da câmera)
                    float h = p.z > 0f ? Range(45f, 70f) : Range(25f, 40f);
                    float r = h * Range(0.55f, 0.75f);
                    int seed = NextSeed();
                    Covered(true);
                    _mesh.Rock(p, new Vector3(r * 2f, h, r * 1.8f), Yaw(Range(0f, 360f)), stone, seed, 1, 0.22f);
                    Still();
                }
                // Encosta nevada logo abaixo da beira (o "chão" lá embaixo).
                int slopes = Mathf.RoundToInt(26f * (HalfLength + HalfWidth) / 45f);
                for (int i = 0; i < slopes; i++)
                {
                    float a = (i / (float)slopes) * Mathf.PI * 2f;
                    var p = new Vector3(Mathf.Cos(a) * (HalfLength + 22f), -AbyssDepth - 2f, Mathf.Sin(a) * (HalfWidth + 19f));
                    Covered(true);
                    _mesh.Rock(p, new Vector3(Range(14f, 22f), Range(6f, 9f), Range(12f, 18f)), Yaw(Range(0f, 360f)), Solid(_t.Ledge), NextSeed(), 1, 0.2f);
                    Still();
                }
            }

            /// <summary>Pinheiros altos lá embaixo e ao redor, sumindo na névoa (Bosque do Véu).</summary>
            private void DistantForest()
            {
                for (int i = 0; i < 120; i++)
                {
                    float a = Range(0f, Mathf.PI * 2f);
                    float dist = Range(46f, 110f);
                    var p = Push(new Vector3(Mathf.Cos(a) * dist * 1.25f, -AbyssDepth, Mathf.Sin(a) * dist));
                    if (Mathf.Abs(p.x) < HalfLength + 10f && Mathf.Abs(p.z) < HalfWidth + 10f) continue;
                    Pine(p, Range(12f, 22f), 0.8f);
                }
            }

            /// <summary>Ilhas flutuantes com casas e cascatas ao fundo; nuvens lá embaixo (Cidadela Partida).</summary>
            private void FloatingIslands()
            {
                var spots = new[]
                {
                    new Vector3(-55f, -4f, 48f), new Vector3(-10f, 6f, 70f), new Vector3(40f, -2f, 55f), new Vector3(78f, 8f, 30f),
                    new Vector3(-85f, 4f, 12f), new Vector3(70f, -8f, -30f), new Vector3(-70f, -10f, -35f), new Vector3(15f, 14f, 105f),
                };
                foreach (var s in spots) FloatingIsland(Push(s), Range(7f, 13f));

                // Nuvens fofas abaixo da ilha principal.
                var cloud = new Color(1f, 0.95f, 0.93f, 0.1f);
                for (int i = 0; i < 40; i++)
                {
                    float a = Range(0f, Mathf.PI * 2f), dist = Range(42f, 120f);
                    var p = Push(new Vector3(Mathf.Cos(a) * dist * 1.3f, -AbyssDepth + Range(-2f, 3f), Mathf.Sin(a) * dist));
                    _mesh.Rock(p, new Vector3(Range(10f, 20f), Range(3f, 5f), Range(8f, 14f)), Yaw(Range(0f, 360f)), cloud, NextSeed(), 1, 0.15f);
                }
            }

            private void FloatingIsland(Vector3 top, float radius)
            {
                // Base de rocha em cone virado para baixo; tampa de grama; casinhas brancas de telhado vermelho.
                var rock = Solid(_t.Cliff);
                _mesh.Prism(top + Vector3.down * radius * 1.4f, radius * 0.15f, radius, radius * 1.4f, 9, Yaw(Range(0f, 40f)), Vary(rock, 0.08f), rock, false);
                _mesh.Prism(top, radius, radius * 0.95f, 0.5f, 9, Yaw(Range(0f, 40f)), Solid(_t.BushAlt), Solid(_t.Path));
                int houses = Mathf.RoundToInt(radius / 4f);
                for (int i = 0; i < houses; i++)
                    House(RandomInDisc(top + Vector3.up * 0.5f, radius * 0.5f), Range(2.5f, 4f), Range(3f, 4.5f), Range(0f, 360f), 99f);
                // Cascata caindo da borda.
                var waterTop = new Color(0.31f, 0.72f, 0.88f, 0.35f);
                var waterBottom = new Color(0.31f, 0.72f, 0.88f, 0f);
                Vector3 edge = top + Polar(Range(200f, 340f), radius * 0.92f);
                Vector3 side = Vector3.Cross(Vector3.up, (edge - top).normalized) * Range(0.6f, 1.2f);
                Vector3 outward = (edge - top).normalized * 0.4f;
                float fall = Range(18f, 30f);
                _mesh.Quad(edge - side + outward, edge + side + outward, edge + side + outward * 2f + Vector3.down * fall, edge - side + outward * 2f + Vector3.down * fall,
                    waterTop, waterTop, waterBottom, waterBottom, top);
            }

            // ------------------------------------------------------------------ detalhes no chão

            private void BuildGroundDetails()
            {
                switch (_t.Style)
                {
                    case MapStyle.BrasaFria:
                    {
                        // Montes de neve soprada (claros, com o lado da sombra mais azul) e sulcos de pegadas (mais escuros).
                        int mounds = Detail(130);
                        for (int i = 0; i < mounds; i++)
                        {
                            var p = new Vector3(Range(-HalfLength + 1f, HalfLength - 1f), 0f, Range(-HalfWidth + 1f, HalfWidth - 1f));
                            if (!IsFree(p, 0f) || PathMask(p.x, p.z) > 0.4f) continue;
                            float big = Range(0f, 1f);
                            _mesh.Rock(p + Vector3.down * 0.05f, new Vector3(Range(0.8f, 2.4f), 0.12f + big * 0.28f, Range(0.6f, 1.6f)), Yaw(Range(0f, 360f)),
                                Solid(MeshBuilder.Shade(_t.GroundB, 1.1f + big * 0.06f)), NextSeed(), 1, 0.1f);
                        }
                        Color furrow = Solid(MeshBuilder.Shade(Color.Lerp(_t.GroundA, _t.Path, 0.3f), 0.82f));
                        int furrows = Detail(26);
                        for (int i = 0; i < furrows; i++)
                        {
                            var start = new Vector3(Range(-HalfLength + 2f, HalfLength - 2f), 0.006f, Range(-HalfWidth + 2f, HalfWidth - 2f));
                            float heading = Range(0f, Mathf.PI * 2f);
                            var pts = new List<Vector3> { start };
                            Vector3 p = start;
                            int n = _rng.Next(6, 14);
                            for (int k = 0; k < n; k++)
                            {
                                heading += Range(-0.25f, 0.25f);
                                p += new Vector3(Mathf.Cos(heading), 0f, Mathf.Sin(heading)) * 0.8f;
                                if (Mathf.Abs(p.x) > HalfLength - 1f || Mathf.Abs(p.z) > HalfWidth - 1f) break;
                                pts.Add(p);
                            }
                            _mesh.Strip(pts, Range(0.18f, 0.35f), furrow);
                        }
                        Color rune = Glow(new Color(1f, 0.62f, 0.25f), 0.9f);
                        foreach (var m in ArenaLayout.MythicShops)
                        {
                            _mesh.Ring(m + new Vector3(0f, 0.02f, 0f), 5.6f, 5.8f, 32, rune);
                            for (int i = 0; i < 12; i++)
                            {
                                Vector3 p = m + Polar(i * 30f + 15f, 5.1f) + Vector3.up * 0.02f;
                                _mesh.Box(p, new Vector3(0.12f, 0.01f, 0.4f), Yaw(-i * 30f), rune);
                            }
                        }
                        break;
                    }
                    case MapStyle.BosqueDoVeu:
                        // Folhas e terra solta.
                        int leaves = Detail(14);
                        for (int i = 0; i < leaves; i++)
                        {
                            var p = new Vector3(Range(-HalfLength + 1f, HalfLength - 1f), 0.006f, Range(-HalfWidth + 1f, HalfWidth - 1f));
                            Color leaf = Mix(_t.Path, _t.GroundA, Range(0.6f, 0.85f));
                            _mesh.Disc(p, Range(0.4f, 0.8f), 9, leaf);
                        }
                        break;
                    case MapStyle.CidadelaPartida:
                    {
                        // Runas douradas: anel da praça central e linha até cada lado.
                        Color gold = Glow(_t.Accent, 0.45f);
                        foreach (var m in ArenaLayout.MythicShops)
                        {
                            Vector3 up = m + Vector3.up * 0.04f;
                            _mesh.Ring(up, 5.7f, 5.95f, 32, gold);
                            for (int i = 0; i < 8; i++)
                            {
                                float a = i * Mathf.PI / 4f + Mathf.PI / 8f;
                                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                                _mesh.Strip(new[] { up + dir * 3.2f, up + dir * 5.7f }, 0.12f, gold);
                            }
                            _mesh.Strip(new[] { up + new Vector3(6.2f, 0f, 0f), up + new Vector3(11.5f, 0f, 0f) }, 0.14f, gold);
                            _mesh.Strip(new[] { up + new Vector3(-6.2f, 0f, 0f), up + new Vector3(-11.5f, 0f, 0f) }, 0.14f, gold);
                        }

                        // A rachadura: canal com meio-fio de pedra clara, um degrau escuro e água azul no fundo
                        // (só visual; o chão continua andável).
                        CrackChannels();
                        break;
                    }
                }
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
                        case MapStyle.BrasaFria: TempleWall(e); break;
                        case MapStyle.BosqueDoVeu: ForestEdge(e); break;
                        case MapStyle.CidadelaPartida: Balustrade(e); break;
                    }
                }
            }

            /// <summary>Muro do templo: blocos escuros com neve no topo, pilastras e estalactites de gelo na face de dentro.</summary>
            private void TempleWall(Edge e)
            {
                var look = Quaternion.LookRotation(e.Dir);
                Color stone = Solid(_t.Rock);
                Color ice = Glow(_t.RockAlt, 0.12f);
                float nextPillar = Range(3f, 5f);
                for (float t = 0f; t < e.Length;)
                {
                    float seg = Mathf.Min(Range(1.4f, 2.2f), e.Length - t);
                    float h = e.South ? Range(0.9f, 1.3f) : e.North ? Range(2.2f, 2.9f) : Range(1.8f, 2.4f);
                    Vector3 c = e.Start + e.Dir * (t + seg / 2f) + Vector3.up * (h / 2f);
                    Covered(true);
                    _mesh.Box(c, new Vector3(Range(1f, 1.2f), h, seg * 0.97f), look * Yaw(Range(-2f, 2f)), Vary(stone, 0.1f), Vary(Solid(_t.Trim), 0.06f));
                    Still();
                    // Estalactites penduradas na quina de dentro (não no sul: a câmera olha por cima dele).
                    if (!e.South)
                    {
                        int n = _rng.Next(1, 4);
                        for (int k = 0; k < n; k++)
                        {
                            Vector3 tip = e.Start + e.Dir * (t + Range(0.1f, seg - 0.1f)) + e.Inward * 0.55f + Vector3.up * h;
                            float len = Range(0.4f, 1.1f);
                            _mesh.Prism(tip, Range(0.07f, 0.14f), 0f, len, 5, Quaternion.Euler(180f, Range(0f, 72f), 0f), ice, ice);
                        }
                    }
                    if (t >= nextPillar && !e.South)
                    {
                        float ph = h + Range(0.6f, 1.1f);
                        Vector3 b = e.Start + e.Dir * t + e.Inward * 0.15f;
                        Covered(true);
                        _mesh.Box(b + Vector3.up * (ph / 2f), new Vector3(1.4f, ph, 1.4f), look, Vary(stone, 0.06f), Solid(_t.Trim));
                        _mesh.Box(b + Vector3.up * (ph + 0.15f), new Vector3(1.7f, 0.3f, 1.7f), look, Solid(_t.Trim), Solid(_t.Trim));
                        Still();
                        nextPillar = t + Range(7f, 10f);
                    }
                    t += seg;
                }
            }

            /// <summary>Mureta baixa de pedra com musgo; atrás dela pinheiros e árvores largas (fora da arena). Ao sul, só a mureta.</summary>
            private void ForestEdge(Edge e)
            {
                var look = Quaternion.LookRotation(e.Dir);
                for (float t = 0.3f; t < e.Length; t += Range(1.2f, 1.7f))
                {
                    Vector3 p = e.Start + e.Dir * t;
                    float h = e.South ? Range(0.8f, 1.2f) : Range(1.1f, 1.6f);
                    Covered(true);
                    _mesh.Rock(p, new Vector3(Range(1.6f, 2.1f), h, Range(1.2f, 1.5f)), look * Yaw(90f + Range(-12f, 12f)),
                        Vary(Solid(_t.Rock), 0.1f), NextSeed(), 1, 0.2f);
                    Still();
                    if (Chance(0.4f))
                    {
                        Swaying(0.5f);
                        Fern(p + e.Inward * Range(0.7f, 1f), Range(0.6f, 0.9f));
                        Still();
                    }
                }
                if (e.South) return;
                for (float t = Range(0.5f, 2f); t < e.Length; t += Range(2.4f, 3.4f))
                {
                    Vector3 p = e.Start + e.Dir * t - e.Inward * Range(1.2f, 2.6f);
                    if (Chance(0.55f)) Pine(p, e.North ? Range(7f, 10f) : Range(5.5f, 8f), 1f);
                    else BroadTree(p, e.North ? Range(5.5f, 7.5f) : Range(4.5f, 6f));
                }
            }

            /// <summary>Pinheiro em camadas de cones (até 2.000 triângulos é o orçamento; este tem ~60).</summary>
            private void Pine(Vector3 p, float height, float shade)
            {
                Color bark = Solid(MeshBuilder.Shade(_t.Trim, shade));
                Color needle = Solid(MeshBuilder.Shade(Color.Lerp(_t.Bush, new Color(0.17f, 0.32f, 0.27f), 0.5f), shade * Range(0.85f, 1.05f)));
                _mesh.Prism(p, height * 0.05f, height * 0.03f, height * 0.35f, 5, Quaternion.identity, bark, bark, false);
                int layers = 3;
                for (int i = 0; i < layers; i++)
                {
                    float y = height * (0.22f + i * 0.22f);
                    float r = height * (0.3f - i * 0.07f);
                    Swaying(0.15f + i * 0.15f);
                    _mesh.Prism(p + Vector3.up * y, r, 0f, height * (0.42f - i * 0.06f), 7, Yaw(i * 20f), Vary(needle, 0.06f), needle);
                }
                Still();
            }

            /// <summary>Árvore de copa larga: tronco grosso e três blocos de folhagem.</summary>
            private void BroadTree(Vector3 p, float height)
            {
                Color bark = Solid(_t.Trim);
                _mesh.Prism(p, 0.5f, 0.35f, height * 0.6f, 7, Yaw(Range(0f, 360f)), Vary(bark, 0.08f), bark, false);
                for (int k = 0; k < 3; k++)
                    _mesh.Prism(p, 0.25f, 0f, 1.4f, 4, Yaw(k * 120f + Range(-20f, 20f)) * Quaternion.Euler(0f, 0f, 70f), bark, bark, false);
                Swaying(0.6f);
                for (int i = 0; i < 3; i++)
                {
                    Vector3 offset = new Vector3(Range(-1f, 1f), height * Range(0.55f, 0.75f), Range(-1f, 1f));
                    _mesh.Rock(p + offset, new Vector3(Range(3f, 4f), Range(2f, 2.8f), Range(3f, 4f)), Yaw(Range(0f, 360f)),
                        Vary(Solid(MeshBuilder.Shade(_t.GroundA, 0.75f)), 0.08f), NextSeed(), 1, 0.22f);
                }
                Still();
            }

            private void Fern(Vector3 p, float size)
            {
                Color leaf = Solid(Color.Lerp(_t.Bush, _t.BushAlt, Range(0f, 1f)));
                int n = _rng.Next(4, 7);
                for (int i = 0; i < n; i++)
                {
                    var tilt = Yaw(i * 360f / n + Range(-15f, 15f)) * Quaternion.Euler(Range(45f, 60f), 0f, 0f);
                    _mesh.Prism(p, 0.12f * size, 0f, size, 3, tilt, Vary(leaf, 0.1f), leaf);
                }
            }

            /// <summary>Balaustrada de pedra clara com lanternas douradas; atrás, ao norte, casas inteiras com telhado vermelho.</summary>
            private void Balustrade(Edge e)
            {
                var look = Quaternion.LookRotation(e.Dir);
                Vector3 mid = e.Start + e.Dir * (e.Length / 2f);
                Color wall = Solid(_t.Rock), skirt = Solid(_t.RockAlt);
                _mesh.Box(mid + Vector3.up * 0.15f, new Vector3(0.9f, 0.3f, e.Length), look, skirt, MeshBuilder.Shade(wall, 0.95f));
                _mesh.Box(mid + Vector3.up * 1.0f, new Vector3(0.55f, 0.16f, e.Length), look, wall, MeshBuilder.Shade(wall, 1.03f));
                for (float t = 0.3f; t < e.Length; t += 0.75f)
                    _mesh.Prism(e.Start + e.Dir * t + Vector3.up * 0.3f, 0.13f, 0.09f, 0.62f, 6, Quaternion.identity, wall, wall, false);
                for (float t = 3f; t < e.Length - 1f; t += 6f)
                    Lantern(e.Start + e.Dir * t + Vector3.up * 1.08f, 0.8f);

                if (!e.North) return;
                for (float t = Range(1f, 3f); t < e.Length - 3f; t += Range(6.5f, 9f))
                {
                    Vector3 c = e.Start + e.Dir * t - e.Inward * Range(3f, 4.5f);
                    House(c, Range(3.5f, 5f), Range(4f, 6f), Random90(), 99f);
                }
            }

            private float Random90() => _rng.Next(0, 4) * 90f + Range(-6f, 6f);

            /// <summary>
            /// Casa de reboco branco com rodapé escuro, porta e janelas, vigas de madeira e telhado de telha vermelha.
            /// <paramref name="cutHeight"/> corta a casa (dentro da arena só o térreo até 2,5 m, sem telhado).
            /// </summary>
            private void House(Vector3 baseCenter, float width, float depth, float yaw, float cutHeight)
            {
                var q = Yaw(yaw);
                float wallH = Mathf.Min(3.2f, cutHeight);
                Color wall = Vary(Solid(_t.Rock), 0.03f), skirt = Solid(_t.RockAlt), roof = Vary(Solid(_t.Trim), 0.06f);
                Color dark = Solid(new Color(0.24f, 0.2f, 0.18f)), wood = Solid(new Color(0.42f, 0.3f, 0.22f));
                _mesh.Box(baseCenter + Vector3.up * 0.3f, new Vector3(width + 0.08f, 0.6f, depth + 0.08f), q, skirt, skirt);
                _mesh.Box(baseCenter + Vector3.up * (wallH / 2f), new Vector3(width, wallH, depth), q, wall, MeshBuilder.Shade(wall, 0.92f));
                // Porta e janelas na frente (lado -z local) e atrás.
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 face = baseCenter + q * new Vector3(0f, 0f, side * (depth / 2f + 0.01f));
                    _mesh.Box(face + q * new Vector3(-width * 0.2f, 0.85f, 0f), new Vector3(0.8f, 1.5f, 0.04f), q, dark);
                    if (wallH > 2f)
                        _mesh.Box(face + q * new Vector3(width * 0.22f, 1.55f, 0f), new Vector3(0.6f, 0.6f, 0.04f), q, Glow(_t.Accent, 0.18f));
                }
                if (cutHeight < 3.2f)
                {
                    // Térreo cortado: pedaços de parede quebrada e vigas expostas, sem telhado.
                    _mesh.Box(baseCenter + q * new Vector3(-width * 0.3f, wallH + 0.2f, 0f), new Vector3(width * 0.35f, 0.4f, depth), q, wall, MeshBuilder.Shade(wall, 0.9f));
                    _mesh.Box(baseCenter + q * new Vector3(0f, wallH - 0.05f, -depth / 2f + 0.15f), new Vector3(width + 0.1f, 0.12f, 0.18f), q, wood);
                    _mesh.Box(baseCenter + q * new Vector3(0f, wallH - 0.05f, depth / 2f - 0.15f), new Vector3(width + 0.1f, 0.12f, 0.18f), q, wood);
                    return;
                }
                // Telhado de duas águas.
                float roofH = width * 0.45f;
                Vector3 top = baseCenter + Vector3.up * wallH;
                Vector3 l0 = top + q * new Vector3(-width / 2f - 0.25f, 0f, -depth / 2f - 0.25f);
                Vector3 l1 = top + q * new Vector3(-width / 2f - 0.25f, 0f, depth / 2f + 0.25f);
                Vector3 r0 = top + q * new Vector3(width / 2f + 0.25f, 0f, -depth / 2f - 0.25f);
                Vector3 r1 = top + q * new Vector3(width / 2f + 0.25f, 0f, depth / 2f + 0.25f);
                Vector3 k0 = top + q * new Vector3(0f, roofH, -depth / 2f - 0.25f);
                Vector3 k1 = top + q * new Vector3(0f, roofH, depth / 2f + 0.25f);
                Vector3 inside = top + Vector3.up * (roofH * 0.3f);
                _mesh.Quad(l0, l1, k1, k0, roof, inside);
                _mesh.Quad(r0, r1, k1, k0, MeshBuilder.Shade(roof, 0.9f), inside);
                _mesh.Triangle(l0, r0, k0, wall, inside);
                _mesh.Triangle(l1, r1, k1, wall, inside);
            }

            private void Lantern(Vector3 p, float scale)
            {
                Color iron = Solid(new Color(0.22f, 0.2f, 0.2f));
                _mesh.Box(p + Vector3.up * (0.05f * scale), new Vector3(0.28f, 0.1f, 0.28f) * scale, Quaternion.identity, iron);
                _mesh.Box(p + Vector3.up * (0.27f * scale), new Vector3(0.22f, 0.34f, 0.22f) * scale, Quaternion.identity, Glow(_t.Accent, 1f));
                _mesh.Prism(p + Vector3.up * (0.44f * scale), 0.2f * scale, 0f, 0.2f * scale, 4, Yaw(45f), iron, iron);
            }

            // ------------------------------------------------------------------ obstáculos

            private void BuildObstacle(ObstacleSpec o)
            {
                var c = new Vector3(o.Center.x, 0f, o.Center.y);
                var q = Yaw(o.Yaw);
                bool alongX = o.Size.x >= o.Size.y;
                float length = Mathf.Max(o.Size.x, o.Size.y), width = Mathf.Min(o.Size.x, o.Size.y);
                Vector3 axis = q * (alongX ? Vector3.right : Vector3.forward);
                Quaternion axisLook = Quaternion.LookRotation(axis);
                bool elongated = length / width >= 2f;

                switch (_t.Style)
                {
                    case MapStyle.BrasaFria:
                        if (elongated) IceWall(c, axis, axisLook, length, width);
                        else TempleBlock(c, q, o.Size);
                        break;
                    case MapStyle.BosqueDoVeu:
                        if (elongated && MeshBuilder.Hash01(c, _t.Seed) < 0.5f) FallenLog(c, axis, q, length, width);
                        else if (elongated) MossyRuinWall(c, axisLook, length, width);
                        else GreyBoulder(c, q, o.Size);
                        break;
                    case MapStyle.CidadelaPartida:
                        if (elongated) House(c, length * 0.98f, width * 0.98f, Quaternion.LookRotation(axis).eulerAngles.y + 90f, InteriorMax - 0.2f);
                        else GothicPillar(c, q, o.Size);
                        break;
                }
            }

            /// <summary>Parede de gelo: placas de cristal azul sobre base de pedra escura (silhueta clara, mas ainda "parede").</summary>
            private void IceWall(Vector3 c, Vector3 axis, Quaternion look, float length, float width)
            {
                Color stone = Solid(_t.Rock);
                _mesh.Box(c + Vector3.up * 0.25f, new Vector3(width, 0.5f, length), look, stone, MeshBuilder.Shade(stone, 1.15f));
                int pieces = Mathf.Max(2, Mathf.RoundToInt(length / 1.1f));
                for (int i = 0; i < pieces; i++)
                {
                    float t = (i + 0.5f) / pieces - 0.5f;
                    Vector3 p = c + axis * (t * length * 0.9f) + Vector3.up * 0.4f;
                    float h = Range(1.6f, 2.2f);
                    Color ice = Glow(Vary(_t.RockAlt, 0.06f), 0.1f);
                    _mesh.Rock(p, new Vector3(width * 0.85f, h, length / pieces * 1.25f), look * Yaw(Range(-8f, 8f)) * Quaternion.Euler(Range(-6f, 6f), 0f, Range(-5f, 5f)),
                        ice, NextSeed(), 0, 0.12f);
                }
                Covered(true);
                _mesh.Rock(c + Vector3.up * 2.0f + axis * Range(-0.3f, 0.3f), new Vector3(width * 0.7f, 0.35f, length * 0.6f), look, Solid(_t.TopColor), NextSeed(), 1, 0.15f);
                Still();
            }

            /// <summary>Bloco de templo caído: pedra escura em dois volumes, neve no topo, estela ou coluna quebrada ao lado.</summary>
            private void TempleBlock(Vector3 c, Quaternion q, Vector2 size)
            {
                Color stone = Solid(_t.Rock), carved = Solid(_t.Trim);
                float h = Range(1.6f, 2f);
                Covered(true);
                _mesh.Box(c + Vector3.up * (h / 2f), new Vector3(size.x * 0.92f, h, size.y * 0.92f), q * Yaw(Range(-4f, 4f)), Vary(stone, 0.06f), carved);
                _mesh.Box(c + Vector3.up * (h + 0.2f), new Vector3(size.x * 0.7f, 0.4f, size.y * 0.7f), q * Yaw(Range(-10f, 10f)), Vary(stone, 0.06f), carved);
                Still();
                // Friso entalhado: uma faixa mais clara na face.
                _mesh.Box(c + Vector3.up * (h * 0.65f), new Vector3(size.x * 0.94f, 0.12f, size.y * 0.94f), q, MeshBuilder.Shade(carved, 1.1f));
                if (Chance(0.6f))
                {
                    Vector3 b = c + q * new Vector3(size.x * 0.32f, 0f, -size.y * 0.55f);
                    Covered(true);
                    _mesh.Prism(b, 0.3f, 0.27f, Range(1.4f, 2.2f), 8, Yaw(Range(0f, 45f)), Vary(carved, 0.06f), carved);
                    Still();
                }
                // Neve acumulada na base.
                _mesh.Rock(c + q * new Vector3(-size.x * 0.4f, 0f, -size.y * 0.45f) + Vector3.down * 0.05f, new Vector3(1.2f, 0.3f, 0.8f), Yaw(Range(0f, 360f)),
                    Solid(MeshBuilder.Shade(_t.GroundB, 1.05f)), NextSeed(), 1, 0.12f);
            }

            private void FallenLog(Vector3 c, Vector3 axis, Quaternion q, float length, float width)
            {
                float r = width * 0.5f;
                var rot = Quaternion.FromToRotation(Vector3.up, axis);
                Color bark = Solid(_t.Trim);
                _mesh.Prism(c - axis * (length / 2f) + Vector3.up * r, r, r * 0.9f, length, 8, rot, Vary(bark, 0.08f), Solid(new Color(0.72f, 0.55f, 0.36f)));
                Covered(true);
                _mesh.Rock(c + Vector3.up * (r * 1.55f), new Vector3(width * 0.75f, 0.3f, length * 0.6f), Quaternion.LookRotation(axis),
                    Vary(Solid(_t.Trim), 0.1f), NextSeed(), 1, 0.25f);
                Still();
                _mesh.Prism(c + axis * (length * 0.2f) + Vector3.up * (r * 1.4f), 0.14f, 0.05f, 0.9f, 5,
                    Quaternion.Euler(Range(-30f, 30f), Range(0f, 360f), Range(20f, 40f)), bark, bark, false);
                for (int k = 0; k < 4; k++)
                    Mushroom(c - axis * (length * 0.45f) + q * Vector3.forward * Range(-0.6f, 0.6f) + Vector3.up * 0.02f, Range(0.8f, 1.3f));
            }

            /// <summary>Muro de ruína baixo: blocos de pedra cinza, musgo nas faces de cima, topo mais claro.</summary>
            private void MossyRuinWall(Vector3 c, Quaternion look, float length, float width)
            {
                Color stone = Solid(_t.Rock), top = Solid(_t.RockAlt);
                int blocks = Mathf.Max(2, Mathf.RoundToInt(length / 1.1f));
                Covered(true);
                for (int i = 0; i < blocks; i++)
                {
                    float t = (i + 0.5f) / blocks - 0.5f;
                    float h = Range(1.5f, 2.3f);
                    Vector3 p = c + look * Vector3.forward * (t * length);
                    _mesh.Box(p + Vector3.up * (h / 2f), new Vector3(width * 0.95f, h, length / blocks * 0.96f), look * Yaw(Range(-3f, 3f)), Vary(stone, 0.08f), top);
                }
                Still();
                Swaying(0.4f);
                Fern(c + look * Vector3.right * (width * 0.7f), 0.7f);
                Still();
            }

            /// <summary>Rocha cinza sem musgo no topo (leitura: rocha não pode parecer moita).</summary>
            private void GreyBoulder(Vector3 c, Quaternion q, Vector2 size)
            {
                float h = Range(1.8f, 2.3f);
                _mesh.Rock(c, new Vector3(size.x * 0.82f, h, size.y * 0.82f), q, Vary(Solid(_t.Rock), 0.06f), NextSeed(), 2, 0.22f);
                _mesh.Rock(c + Vector3.up * (h * 0.75f), new Vector3(size.x * 0.65f, 0.45f, size.y * 0.65f), Yaw(Range(0f, 360f)),
                    Vary(Solid(_t.RockAlt), 0.06f), NextSeed(), 1, 0.15f);
            }

            /// <summary>Pilar de arco gótico quebrado: base, fuste e o começo do arco ogival.</summary>
            private void GothicPillar(Vector3 c, Quaternion q, Vector2 size)
            {
                Color wall = Solid(_t.Rock), skirt = Solid(_t.RockAlt);
                _mesh.Box(c + Vector3.up * 0.3f, new Vector3(size.x, 0.6f, size.y), q, skirt, MeshBuilder.Shade(wall, 0.95f));
                _mesh.Box(c + Vector3.up * 1.3f, new Vector3(size.x * 0.7f, 1.4f, size.y * 0.7f), q, wall, wall);
                _mesh.Box(c + Vector3.up * 2.05f, new Vector3(size.x * 0.85f, 0.16f, size.y * 0.85f), q, skirt, MeshBuilder.Shade(wall, 1.05f));
                // Começo do arco, inclinado para fora (quebrado antes do topo).
                _mesh.Box(c + q * new Vector3(size.x * 0.15f, 2.3f, 0f), new Vector3(size.x * 0.5f, 0.4f, size.y * 0.6f), q * Quaternion.Euler(0f, 0f, -28f), wall, wall);
                Lantern(c + q * new Vector3(0f, 0f, -size.y * 0.5f - 0.12f) + Vector3.up * 1.2f, 0.7f);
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
                        // Moita de zimbro: cones verde-escuros com neve no topo.
                        _mesh.Disc(c + Vector3.up * 0.005f, r, 10, Solid(MeshBuilder.Shade(_t.Bush, 0.55f)));
                        int count = Mathf.RoundToInt(r * r * 2.2f) + 2;
                        for (int i = 0; i < count; i++)
                        {
                            Vector3 p = RandomInDisc(c, r * 0.75f);
                            float h = Range(0.7f, 1.2f);
                            Color needle = Vary(Solid(Color.Lerp(_t.Bush, _t.BushAlt, Range(0f, 1f))), 0.08f);
                            _mesh.Extra = new Vector2(1f, 0.3f);
                            _mesh.Prism(p, Range(0.35f, 0.55f), 0f, h, 6, Yaw(Range(0f, 60f)), needle, needle);
                            Still();
                        }
                        break;
                    }
                    case MapStyle.BosqueDoVeu:
                    {
                        // Moitas redondas azuladas, mais escuras que a grama, com samambaias por cima.
                        _mesh.Disc(c + Vector3.up * 0.005f, r, 12, Solid(MeshBuilder.Shade(_t.Bush, 0.5f)));
                        int count = Mathf.RoundToInt(r * r * 1.5f) + 2;
                        Swaying(0.25f);
                        for (int i = 0; i < count; i++)
                        {
                            Vector3 p = RandomInDisc(c, r * 0.6f);
                            float s = Range(0.9f, 1.3f);
                            _mesh.Rock(p, new Vector3(s, Range(0.7f, 1f), s), Yaw(Range(0f, 360f)), Vary(Solid(Color.Lerp(_t.Bush, _t.BushAlt, Range(0f, 1f))), 0.08f), NextSeed(), 1, 0.12f);
                        }
                        Swaying(0.5f);
                        Fern(c + Vector3.up * 0.4f, r * 0.6f);
                        Still();
                        break;
                    }
                    case MapStyle.CidadelaPartida:
                    {
                        // Canteiro redondo com cerca baixa de pedra e sebe.
                        _mesh.Prism(c, r, r, 0.3f, 14, Quaternion.identity, Solid(_t.RockAlt), Solid(new Color(0.3f, 0.24f, 0.18f)));
                        _mesh.Prism(c + Vector3.up * 0.3f, r + 0.05f, r + 0.05f, 0.08f, 14, Quaternion.identity, Solid(_t.Rock), Solid(_t.Rock));
                        Swaying(0.2f);
                        _mesh.Rock(c + Vector3.up * 0.25f, new Vector3(r * 1.7f, 0.75f, r * 1.7f), Yaw(Range(0f, 360f)), Vary(Solid(_t.Bush), 0.06f), NextSeed(), 1, 0.12f);
                        Still();
                        for (int i = 0; i < 5; i++)
                            _mesh.Prism(RandomInDisc(c, r * 0.6f) + Vector3.up * 0.85f, 0.07f, 0f, 0.14f, 4, Quaternion.identity,
                                Glow(new Color(0.95f, 0.75f, 0.85f), 0.15f), _t.Bush);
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
                    _mesh.Prism(p, 1.45f, 1.35f, 0.06f, 6, Yaw(30f), Solid(MeshBuilder.Shade(_t.RockAlt, 0.8f)), Mix(_t.Rock, _t.RockAlt, 0.45f));
                    _mesh.Ring(p + Vector3.up * 0.012f, 1.7f, 1.85f, 24, Glow(new Color(1f, 0.82f, 0.4f), 0.7f));
                    // Marcadores atrás do baú (ao sul), longe de onde nascem os guardas.
                    foreach (float deg in new[] { 205f, 270f, 335f })
                        ShopMarker(p + Polar(deg, 2.4f));
                }
            }

            private void ShopMarker(Vector3 p)
            {
                switch (_t.Style)
                {
                    case MapStyle.BrasaFria:
                        Covered(true);
                        _mesh.Box(p + Vector3.up * 0.3f, new Vector3(0.3f, 0.6f, 0.22f), Yaw(Range(0f, 360f)), Vary(Solid(_t.Rock), 0.1f), Solid(_t.Trim));
                        Still();
                        _mesh.Box(p + Vector3.up * 0.4f, new Vector3(0.32f, 0.08f, 0.24f), Quaternion.identity, Glow(_t.Accent, 0.8f));
                        break;
                    case MapStyle.BosqueDoVeu:
                        Mushroom(p, Range(1.2f, 1.6f));
                        Mushroom(p + new Vector3(Range(-0.3f, 0.3f), 0f, Range(-0.3f, 0.3f)), Range(0.7f, 1f));
                        break;
                    case MapStyle.CidadelaPartida:
                        Lantern(p, 1f);
                        break;
                }
            }

            private void Mushroom(Vector3 p, float scale)
            {
                Color stem = Solid(new Color(0.85f, 0.85f, 0.75f));
                _mesh.Prism(p, 0.05f * scale, 0.04f * scale, 0.18f * scale, 5, Quaternion.identity, stem, stem);
                _mesh.Prism(p + Vector3.up * (0.16f * scale), 0.15f * scale, 0f, 0.11f * scale, 6, Quaternion.identity, Glow(_t.Accent, 0.9f), Glow(_t.Accent, 0.9f));
            }

            /// <summary>Marco de cada loja mítica (no centro na arena pequena; norte e sul na grande), diferente em cada mapa.</summary>
            private void BuildLandmarks()
            {
                foreach (var m in ArenaLayout.MythicShops) BuildLandmark(m);
            }

            private void BuildLandmark(Vector3 c)
            {
                switch (_t.Style)
                {
                    case MapStyle.BrasaFria:
                    {
                        // Altar octogonal em dois degraus com quatro braseiros grandes (marca do mapa).
                        Covered(true);
                        _mesh.Prism(c, 3f, 2.92f, 0.08f, 8, Yaw(22.5f), Solid(MeshBuilder.Shade(_t.Path, 0.85f)), Solid(_t.Path));
                        _mesh.Prism(c, 2.1f, 2.02f, 0.16f, 8, Yaw(22.5f), Solid(MeshBuilder.Shade(_t.Path, 0.95f)), Solid(MeshBuilder.Shade(_t.Path, 1.1f)));
                        Still();
                        _mesh.Ring(c + Vector3.up * 0.09f, 2.3f, 2.42f, 8, Glow(_t.Accent, 0.9f));
                        foreach (float deg in BrazierAngles) Brazier(c + Polar(deg, 3.6f), 1f, _t.Accent, true);
                        break;
                    }
                    case MapStyle.BosqueDoVeu:
                    {
                        // Círculo de pedras em pé com musgo e cristal ciano flutuando sobre o baú.
                        // Círculo de pedrinhas e cristais pequenos no chão em volta do baú (brilho ciano discreto).
                        for (int i = 0; i < 14; i++)
                        {
                            Vector3 p = c + Polar(i * (360f / 14f), 2.1f);
                            if (i % 2 == 0)
                                _mesh.Rock(p, new Vector3(0.45f, 0.16f, 0.35f), Yaw(i * 25f), Vary(Solid(_t.RockAlt), 0.06f), NextSeed(), 1, 0.15f);
                            else
                                _mesh.Rock(p, new Vector3(0.14f, Range(0.3f, 0.45f), 0.14f), Quaternion.Euler(Range(-12f, 12f), Range(0f, 90f), Range(-12f, 12f)),
                                    Glow(_t.Accent, 0.55f), NextSeed(), 0, 0.05f);
                        }
                        for (int i = 0; i < 6; i++)
                        {
                            float deg = 30f + i * 60f;
                            Vector3 p = c + Polar(deg, 4.2f);
                            float h = Range(1.6f, 2.2f);
                            Covered(true);
                            _mesh.Rock(p, new Vector3(0.8f, h, 0.55f), Yaw(90f - deg), Vary(Solid(_t.Rock), 0.08f), NextSeed(), 1, 0.15f);
                            Still();
                            _mesh.Box(p + Vector3.up * (h * 0.55f) - Polar(deg, 0.29f), new Vector3(0.3f, 0.3f, 0.04f), Yaw(90f - deg), Glow(_t.Accent, 0.8f));
                            CreateCollider("Pedra do círculo", p + Vector3.up, new Vector3(0.8f, 2f, 0.55f), 90f - deg, IgnoreRaycastLayer)
                                .AddComponent<VisionBlocker>();
                        }
                        for (int i = 0; i < 10; i++)
                            Mushroom(c + Polar(i * 36f + 11f, 2.6f), Range(0.9f, 1.4f));
                        var crystal = new MeshBuilder();
                        crystal.Rock(new Vector3(0f, -0.6f, 0f), new Vector3(0.6f, 1.2f, 0.6f), Quaternion.identity, Glow(_t.Accent, 1f), _t.Seed, 0, 0f);
                        CreateMeshObject("Cristal", crystal, c + Vector3.up * 3.2f, _material, false).AddComponent<Floater>();
                        break;
                    }
                    case MapStyle.CidadelaPartida:
                    {
                        // Praça com fonte rasa e torre do relógio quebrada atrás do baú, orbe dourado no topo.
                        _mesh.Prism(c, 3f, 2.95f, 0.06f, 16, Quaternion.identity, Solid(_t.RockAlt), Solid(MeshBuilder.Shade(_t.GroundA, 1.05f)));
                        _mesh.Ring(c + Vector3.up * 0.07f, 2.6f, 2.95f, 16, Solid(_t.Rock));
                        Vector3 t = c + new Vector3(0f, 0f, 3.6f);
                        Color wall = Solid(_t.Rock), skirt = Solid(_t.RockAlt);
                        _mesh.Box(t + Vector3.up * 0.35f, new Vector3(2f, 0.7f, 2f), Quaternion.identity, skirt, skirt);
                        _mesh.Box(t + Vector3.up * 1.6f, new Vector3(1.8f, 3.2f, 1.8f), Quaternion.identity, wall, wall);
                        _mesh.Box(t + Vector3.up * 3.85f, new Vector3(1.5f, 1.3f, 1.5f), Yaw(6f), wall, skirt);
                        _mesh.Box(t + new Vector3(0f, 2.55f, -0.92f), new Vector3(1.05f, 1.05f, 0.05f), Quaternion.identity, Glow(_t.Accent, 0.35f));
                        _mesh.Box(t + new Vector3(0.12f, 2.65f, -0.96f), new Vector3(0.06f, 0.4f, 0.03f), Quaternion.Euler(0f, 0f, -30f), Solid(new Color(0.2f, 0.18f, 0.16f)));
                        _mesh.Rock(t + Vector3.up * 4.5f, new Vector3(1.3f, 0.5f, 1.2f), Yaw(Range(0f, 360f)), skirt, NextSeed(), 1, 0.4f);
                        CreateCollider("Torre do relógio", t + Vector3.up * 1.5f, new Vector3(1.8f, 3f, 1.8f), 0f, IgnoreRaycastLayer)
                            .AddComponent<VisionBlocker>();
                        var orb = new MeshBuilder();
                        orb.Rock(new Vector3(0f, -0.35f, 0f), new Vector3(0.7f, 0.7f, 0.7f), Quaternion.identity, Glow(_t.Accent, 0.8f), _t.Seed, 1, 0f);
                        CreateMeshObject("Orbe", orb, t + Vector3.up * 5.6f, _material, false).AddComponent<Floater>();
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
                Color side, top, rim, step;
                switch (_t.Style)
                {
                    case MapStyle.BrasaFria:
                        side = Solid(_t.Rock);
                        top = Solid(MeshBuilder.Shade(_t.GroundB, 1.02f));
                        rim = Solid(_t.TopColor);
                        step = Solid(_t.Path);
                        break;
                    case MapStyle.BosqueDoVeu:
                        side = Solid(MeshBuilder.Shade(_t.Rock, 0.85f));
                        top = Solid(MeshBuilder.Shade(_t.GroundB, 1.04f));
                        rim = Solid(_t.RockAlt);
                        step = Solid(_t.Rock);
                        break;
                    default:
                        side = Solid(_t.RockAlt);
                        top = Solid(MeshBuilder.Shade(_t.GroundA, 1.06f));
                        rim = Glow(_t.Accent, 0.35f);
                        step = Solid(_t.Rock);
                        break;
                }
                Covered(_t.Style == MapStyle.BrasaFria);
                _mesh.Box(c + Vector3.up * (h / 2f), new Vector3(sx, h, sz), Quaternion.identity, side, top);
                Still();

                // Borda clara de 15 a 20 cm no topo (a altura tem que ser lida de cima), sem tampar a boca das rampas.
                float perimeter = 2f * (sx + sz);
                for (float d = 0f; d < perimeter; d += 0.5f)
                {
                    Vector3 e = PerimeterPoint(c, sx, sz, d + 0.25f, out Vector3 outward);
                    if (AtRampMouth(pl, e)) continue;
                    Vector3 along = Vector3.Cross(Vector3.up, outward);
                    _mesh.Box(e - outward * 0.09f + Vector3.up * (h + 0.025f), new Vector3(0.18f, 0.05f, 0.5f), Quaternion.LookRotation(along), rim);
                }
                if (_t.Style == MapStyle.BosqueDoVeu)
                {
                    // Arco de ruína sobre o platô (marca do mapa): dois pilares e uma verga, até 2,5 m.
                    Covered(true);
                    Vector3 a = c + new Vector3(-sx * 0.5f + 0.3f, h, sz * 0.5f - 0.3f);
                    Vector3 b = c + new Vector3(sx * 0.5f - 0.3f, h, sz * 0.5f - 0.3f);
                    float ah = InteriorMax - h;
                    _mesh.Box(a + Vector3.up * (ah / 2f), new Vector3(0.45f, ah, 0.45f), Quaternion.identity, Solid(_t.Rock), Solid(_t.RockAlt));
                    _mesh.Box(b + Vector3.up * (ah * 0.35f), new Vector3(0.45f, ah * 0.7f, 0.45f), Quaternion.identity, Solid(_t.Rock), Solid(_t.RockAlt));
                    _mesh.Box((a + b) / 2f + Vector3.up * (ah - 0.12f) + Vector3.left * 0.6f, new Vector3(Vector3.Distance(a, b) * 0.65f, 0.24f, 0.5f),
                        Quaternion.Euler(0f, 0f, 4f), Solid(_t.Rock), Solid(_t.RockAlt));
                    Still();
                }

                if (pl.Ramps == null) return;
                foreach (var r in pl.Ramps)
                {
                    // Escadaria (visual); o colisor continua sendo uma rampa lisa.
                    var g = RampGeometry(pl, r);
                    int steps = Mathf.Max(3, Mathf.RoundToInt(r.Length / 0.35f));
                    float depth = r.Length / steps;
                    var look = Quaternion.LookRotation(g.Uphill);
                    Covered(_t.Style == MapStyle.BrasaFria);
                    for (int i = 0; i < steps; i++)
                    {
                        float stepTop = h * (i + 1) / (steps + 1);
                        _mesh.Box(g.LowEdge + g.Uphill * (depth * (i + 0.5f)) + Vector3.up * (stepTop / 2f),
                            new Vector3(r.Width, stepTop, depth), look, MeshBuilder.Shade(step, 0.85f), MeshBuilder.Shade(step, i % 2 == 0 ? 1f : 1.08f));
                    }
                    Still();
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
                // Os marcos acompanham o tamanho: no lado norte a ±25% do comprimento, nas laterais a ±30% da largura.
                float nx = HalfLength * 0.5f, sz = HalfWidth * 0.6f;
                switch (_t.Style)
                {
                    case MapStyle.BrasaFria:
                        TempleGate(new Vector3(0f, 0f, north + 1.5f));
                        foreach (var p in new[] { new Vector3(-side, 0f, -sz), new Vector3(side, 0f, sz) }) Obelisk(p);
                        break;
                    case MapStyle.BosqueDoVeu:
                        foreach (var p in new[] { new Vector3(-nx, 0f, north + 0.6f), new Vector3(nx, 0f, north + 0.6f) }) AncientTree(p);
                        foreach (var p in new[] { new Vector3(-side, 0f, -sz), new Vector3(side, 0f, sz) }) CrystalCluster(p);
                        break;
                    case MapStyle.CidadelaPartida:
                        foreach (var p in new[] { new Vector3(-nx, 0f, north + 1f), new Vector3(nx, 0f, north + 1f) }) GothicArch(p);
                        foreach (var p in new[] { new Vector3(-side - 0.5f, 0f, -sz), new Vector3(side + 0.5f, 0f, sz) }) BellTower(p);
                        // Cascatas onde a rachadura encontra a borda.
                        CrackFall(new Vector3(Mathf.Sin(HalfWidth * 0.35f) * 2.5f, 0f, HalfWidth + LedgeSize));
                        CrackFall(new Vector3(Mathf.Sin(-HalfWidth * 0.35f) * 2.5f, 0f, -HalfWidth - LedgeSize));
                        break;
                }
            }

            /// <summary>Portão gigante do templo ao norte: dois pilares, verga com runas acesas e passagem escura.</summary>
            private void TempleGate(Vector3 p)
            {
                Color stone = Solid(_t.Rock), carved = Solid(_t.Trim);
                Covered(true);
                _mesh.Box(p + Vector3.up * 0.6f, new Vector3(14f, 1.2f, 4f), Quaternion.identity, stone, carved);
                foreach (float x in new[] { -4.2f, 4.2f })
                {
                    _mesh.Box(p + new Vector3(x, 5f, 0f), new Vector3(2.4f, 8f, 2.6f), Quaternion.identity, Vary(stone, 0.04f), carved);
                    _mesh.Box(p + new Vector3(x, 9.3f, 0f), new Vector3(3f, 0.6f, 3.2f), Quaternion.identity, carved, carved);
                }
                _mesh.Box(p + new Vector3(0f, 10.4f, 0f), new Vector3(12f, 1.6f, 3f), Quaternion.identity, stone, carved);
                _mesh.Prism(p + new Vector3(0f, 11.2f, 0f), 3.4f, 0f, 2.4f, 4, Yaw(45f), carved, carved);
                Still();
                // Passagem escura e runas laranja.
                _mesh.Box(p + new Vector3(0f, 5f, 0.6f), new Vector3(6f, 8f, 0.3f), Quaternion.identity, Solid(new Color(0.06f, 0.07f, 0.11f)));
                for (int i = 0; i < 5; i++)
                    _mesh.Box(p + new Vector3(-3.2f + i * 1.6f, 10.4f, -1.52f), new Vector3(0.5f, 0.5f, 0.05f), Quaternion.Euler(0f, 0f, 45f), Glow(_t.Accent, 1f));
                Brazier(p + new Vector3(-6.3f, 1.2f, -1.2f), 1.3f, _t.Accent, false);
                Brazier(p + new Vector3(6.3f, 1.2f, -1.2f), 1.3f, _t.Accent, false);
                // Estalactites na verga.
                Color ice = Glow(_t.RockAlt, 0.12f);
                for (float x = -5.5f; x <= 5.5f; x += Range(0.5f, 0.9f))
                    _mesh.Prism(p + new Vector3(x, 9.6f, -1.4f), Range(0.1f, 0.2f), 0f, Range(0.6f, 1.6f), 5, Quaternion.Euler(180f, 0f, 0f), ice, ice);
            }

            private void Obelisk(Vector3 p)
            {
                Covered(true);
                _mesh.Box(p + Vector3.up * 0.4f, new Vector3(2.2f, 0.8f, 2.2f), Yaw(45f), Solid(_t.Rock), Solid(_t.Trim));
                _mesh.Prism(p + Vector3.up * 0.8f, 0.85f, 0.5f, 6f, 4, Yaw(45f), Vary(Solid(_t.Rock), 0.05f), Solid(_t.Trim));
                Still();
                _mesh.Prism(p + Vector3.up * 6.8f, 0.5f, 0f, 1.1f, 4, Yaw(45f), Glow(_t.RockAlt, 0.5f), _t.RockAlt);
                for (int i = 0; i < 4; i++)
                    _mesh.Rock(RandomInDisc(p, 2f), new Vector3(1f, 0.4f, 1f), Yaw(Range(0f, 360f)), Solid(_t.GroundB), NextSeed(), 1, 0.15f);
            }

            /// <summary>Árvore anciã gigante com raízes e cogumelos brilhando na base.</summary>
            private void AncientTree(Vector3 p)
            {
                Color bark = Solid(_t.Trim);
                _mesh.Prism(p, 2f, 1.3f, 9f, 9, Yaw(Range(0f, 40f)), Vary(bark, 0.05f), bark);
                for (int i = 0; i < 6; i++)
                    _mesh.Prism(p, 0.9f, 0f, 3.4f, 5, Yaw(i * 60f + Range(-10f, 10f)) * Quaternion.Euler(0f, 0f, 68f), Vary(bark, 0.08f), bark);
                Swaying(0.3f);
                for (int i = 0; i < 4; i++)
                {
                    Vector3 offset = new Vector3(Range(-2.2f, 2.2f), Range(7.5f, 9.5f), Range(-1f, 2.2f));
                    _mesh.Rock(p + offset, new Vector3(Range(5f, 6.5f), Range(3f, 4f), Range(5f, 6.5f)), Yaw(Range(0f, 360f)),
                        Vary(Solid(MeshBuilder.Shade(_t.GroundA, 0.7f)), 0.08f), NextSeed(), 1, 0.3f);
                }
                Still();
                for (int i = 0; i < 6; i++) Mushroom(RandomInDisc(p, 3f) + Vector3.back * 1.5f, Range(2f, 3.2f));
            }

            private void CrystalCluster(Vector3 p)
            {
                Covered(true);
                _mesh.Rock(p, new Vector3(2.6f, 0.9f, 2.6f), Yaw(Range(0f, 360f)), Solid(_t.Rock), NextSeed(), 1, 0.3f);
                Still();
                for (int i = 0; i < 5; i++)
                {
                    float hgt = i == 0 ? 3.6f : Range(1.4f, 2.6f);
                    var tilt = i == 0 ? Quaternion.identity : Quaternion.Euler(Range(-25f, 25f), Range(0f, 360f), Range(-25f, 25f));
                    _mesh.Rock(p + new Vector3(Range(-0.8f, 0.8f), 0.4f, Range(-0.8f, 0.8f)), new Vector3(hgt * 0.32f, hgt, hgt * 0.32f), tilt,
                        Glow(_t.Accent, 0.8f), NextSeed(), 0, 0f);
                }
            }

            /// <summary>Arco gótico inteiro (ogival) de pedra clara, com lanterna pendurada.</summary>
            private void GothicArch(Vector3 p)
            {
                Color wall = Solid(_t.Rock), skirt = Solid(_t.RockAlt);
                foreach (float x in new[] { -2.4f, 2.4f })
                {
                    _mesh.Box(p + new Vector3(x, 0.4f, 0f), new Vector3(1.4f, 0.8f, 1.4f), Quaternion.identity, skirt, skirt);
                    _mesh.Box(p + new Vector3(x, 2.8f, 0f), new Vector3(1.1f, 4.8f, 1.1f), Quaternion.identity, wall, wall);
                }
                // Ogiva feita de segmentos.
                const int seg = 6;
                for (int s = 0; s < 2; s++)
                {
                    float sign = s == 0 ? -1f : 1f;
                    for (int i = 0; i < seg; i++)
                    {
                        float a0 = i / (float)seg * 60f, a1 = (i + 1) / (float)seg * 60f;
                        Vector3 c0 = new Vector3(sign * (2.4f - 4.8f * (1f - Mathf.Cos(a0 * Mathf.Deg2Rad))), 5.2f + 4.8f * Mathf.Sin(a0 * Mathf.Deg2Rad), 0f);
                        Vector3 c1 = new Vector3(sign * (2.4f - 4.8f * (1f - Mathf.Cos(a1 * Mathf.Deg2Rad))), 5.2f + 4.8f * Mathf.Sin(a1 * Mathf.Deg2Rad), 0f);
                        Vector3 mid = (c0 + c1) / 2f;
                        var rot = Quaternion.FromToRotation(Vector3.right, (c1 - c0).normalized);
                        _mesh.Box(p + mid, new Vector3((c1 - c0).magnitude + 0.15f, 0.9f, 1.1f), rot, wall, wall);
                    }
                }
                Lantern(p + new Vector3(0f, 6.4f, 0f), 1.4f);
            }

            private void BellTower(Vector3 p)
            {
                Color wall = Solid(_t.Rock), skirt = Solid(_t.RockAlt), roof = Solid(_t.Trim);
                _mesh.Box(p + Vector3.up * 0.4f, new Vector3(2.8f, 0.8f, 2.8f), Quaternion.identity, skirt, skirt);
                _mesh.Box(p + Vector3.up * 3.5f, new Vector3(2.4f, 7f, 2.4f), Quaternion.identity, wall, skirt);
                _mesh.Prism(p + Vector3.up * 7f, 1.95f, 0f, 2.6f, 4, Yaw(45f), roof, roof);
                _mesh.Prism(p + new Vector3(0f, 5f, 0f), 0.65f, 0.3f, 0.8f, 8, Quaternion.identity, Glow(_t.Accent, 0.6f), _t.Accent);
                _mesh.Box(p + new Vector3(0f, 1.6f, -1.22f), new Vector3(1f, 2f, 0.06f), Quaternion.identity, Solid(new Color(0.3f, 0.24f, 0.18f)));
            }

            /// <summary>Cascata caindo da rachadura para o vazio.</summary>
            private void CrackFall(Vector3 edge)
            {
                var top = new Color(0.31f, 0.72f, 0.88f, 0.55f);
                var bottom = new Color(0.31f, 0.72f, 0.88f, 0f);
                float outward = Mathf.Sign(edge.z);
                Vector3 side = Vector3.right * 0.9f;
                Vector3 o = Vector3.forward * outward;
                _mesh.Quad(edge - side + o * 0.1f, edge + side + o * 0.1f, edge + side + o * 1.5f + Vector3.down * 16f, edge - side + o * 1.5f + Vector3.down * 16f,
                    top, top, bottom, bottom, edge - o * 2f);
            }

            /// <summary>Marcas da cor do time atrás de cada renascimento: azul a oeste, vermelho a leste.</summary>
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
                switch (_t.Style)
                {
                    case MapStyle.BrasaFria:
                        // Braseiro com fogo da cor do time.
                        Brazier(p, 1.1f, glow, false);
                        break;
                    case MapStyle.BosqueDoVeu:
                        // Cristal da cor do time sobre pedra com musgo (cristais marcam os renascimentos).
                        Covered(true);
                        _mesh.Rock(p, new Vector3(1.4f, 1.2f, 1.4f), Yaw(Range(0f, 360f)), Solid(_t.Rock), NextSeed(), 1, 0.2f);
                        Still();
                        _mesh.Rock(p + Vector3.up * 0.9f, new Vector3(0.6f, 2.4f, 0.6f), Quaternion.identity, Glow(glow, 0.9f), NextSeed(), 0, 0f);
                        break;
                    default:
                        _mesh.Prism(p, 0.55f, 0.45f, 3.2f, 6, Quaternion.identity, Solid(_t.Rock), Solid(_t.Rock));
                        _mesh.Prism(p + Vector3.up * 3.2f, 0.4f, 0.4f, 0.5f, 6, Quaternion.identity, glow, glow);
                        _mesh.Prism(p + Vector3.up * 3.7f, 0.5f, 0f, 0.5f, 6, Quaternion.identity, Solid(_t.Trim), Solid(_t.Trim));
                        break;
                }
            }

            /// <summary>Braseiro de ferro torcido com chama (a chama pulsa pelo shader e balança com o "vento").</summary>
            private void Brazier(Vector3 b, float scale, Color fire, bool collider)
            {
                // Braseiro grande (escala 1 = 1,6 m até a borda da cuba) com gaiola de ferro em volta do fogo.
                // Dentro da arena a chama não passa de 2,5 m.
                Color iron = Solid(new Color(0.18f, 0.17f, 0.19f));
                float s = scale * 1.15f;
                _mesh.Prism(b, 0.42f * s, 0.32f * s, 0.12f * s, 6, Quaternion.identity, iron, iron);
                _mesh.Prism(b, 0.3f * s, 0.18f * s, 1.1f * s, 6, Quaternion.identity, iron, iron);
                for (int k = 0; k < 3; k++)
                    _mesh.Prism(b, 0.07f * s, 0.05f * s, 1.15f * s, 4, Yaw(k * 120f) * Quaternion.Euler(0f, 0f, 16f), iron, iron, false);
                float rim = 1.42f * s;
                _mesh.Prism(b + Vector3.up * (1.1f * s), 0.25f * s, 0.62f * s, 0.32f * s, 8, Quaternion.identity, iron,
                    Glow(MeshBuilder.Shade(fire, 0.75f), 1f));
                // Gaiola: barras verticais curvas e um aro no alto.
                float cageH = 0.5f * s;
                for (int k = 0; k < 6; k++)
                {
                    Vector3 foot = b + Vector3.up * rim + Polar(k * 60f + 15f, 0.6f * s);
                    _mesh.Box(foot + Vector3.up * (cageH / 2f), new Vector3(0.05f, cageH, 0.05f) * s, Yaw(-k * 60f - 15f) * Quaternion.Euler(-8f, 0f, 0f), iron);
                }
                _mesh.Ring(b + Vector3.up * (rim + cageH), 0.5f * s, 0.58f * s, 12, iron);
                float maxFlame = collider || b.y < 0.5f && Mathf.Abs(b.x) < HalfLength && Mathf.Abs(b.z) < HalfWidth
                    ? Mathf.Max(0.4f, InteriorMax - rim) : 1.3f * s;
                Swaying(0.8f);
                _mesh.Prism(b + Vector3.up * rim, 0.48f * s, 0f, Mathf.Min(0.75f * s, maxFlame * 0.75f), 6, Yaw(Range(0f, 60f)), Glow(fire, 1f), fire);
                _mesh.Prism(b + Vector3.up * rim, 0.26f * s, 0f, Mathf.Min(1.2f * s, maxFlame), 5, Yaw(Range(0f, 60f)), Glow(Color.Lerp(fire, new Color(1f, 0.92f, 0.6f), 0.6f), 1f), fire);
                Still();
                if (collider) CreateCollider("Braseiro", b + Vector3.up, new Vector3(0.7f, 2f, 0.7f), 0f, IgnoreRaycastLayer);
            }

            // ------------------------------------------------------------------ detalhes soltos

            /// <summary>Pedrinhas, tufos, cogumelos, cacos: baixos e sem colisão, espelhados como o resto.</summary>
            private void BuildScatter()
            {
                int placed = 0;
                int wanted = Detail(_t.Style == MapStyle.BosqueDoVeu ? 60 : 38);
                for (int attempt = 0; attempt < wanted * 10 && placed < wanted; attempt++)
                {
                    var p = new Vector3(Range(-HalfLength + 1.2f, HalfLength - 1.2f), 0f, Range(-HalfWidth + 1.2f, HalfWidth - 1.2f));
                    if (!IsFree(p, 0.3f)) continue;
                    if (_t.Style == MapStyle.CidadelaPartida && OnCrack(p, 1.4f)) continue;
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
                        if (roll < 0.45f)
                        {
                            Covered(true);
                            _mesh.Rock(p, new Vector3(Range(0.3f, 0.6f), Range(0.18f, 0.35f), Range(0.3f, 0.6f)), Yaw(Range(0f, 360f)), Vary(Solid(_t.Rock), 0.12f), seed, 1, 0.3f);
                            Still();
                        }
                        else if (roll < 0.9f)
                        {
                            // Tufo de capim seco despontando da neve.
                            Swaying(0.6f);
                            for (int k = 0; k < 5; k++)
                                _mesh.Prism(RandomInDisc(p, 0.2f), 0.04f, 0f, Range(0.25f, 0.45f), 3, Quaternion.Euler(Range(-15f, 15f), Range(0f, 90f), Range(-15f, 15f)),
                                    Solid(new Color(0.62f, 0.56f, 0.42f)), Solid(new Color(0.62f, 0.56f, 0.42f)));
                            Still();
                        }
                        else
                        {
                            // Caco de gelo.
                            _mesh.Rock(p, new Vector3(0.25f, Range(0.35f, 0.6f), 0.25f), Quaternion.Euler(Range(-20f, 20f), Range(0f, 360f), Range(-20f, 20f)),
                                Glow(_t.RockAlt, 0.15f), seed, 0, 0.1f);
                        }
                        break;
                    case MapStyle.BosqueDoVeu:
                        if (roll < 0.4f)
                        {
                            // Tufo de grama alta (balança com o vento).
                            Swaying(1f);
                            Color grass = Solid(MeshBuilder.Shade(_t.GroundB, 1.15f));
                            for (int k = 0; k < 6; k++)
                                _mesh.Prism(RandomInDisc(p, 0.25f), 0.05f, 0f, Range(0.35f, 0.6f), 3, Quaternion.Euler(Range(-18f, 18f), Range(0f, 90f), Range(-18f, 18f)), Vary(grass, 0.1f), grass);
                            Still();
                        }
                        else if (roll < 0.65f)
                        {
                            int n = _rng.Next(3, 6);
                            for (int k = 0; k < n; k++) Mushroom(RandomInDisc(p, 0.45f), Range(0.6f, 1.3f));
                        }
                        else if (roll < 0.85f)
                        {
                            _mesh.Rock(p, new Vector3(Range(0.3f, 0.6f), Range(0.2f, 0.35f), Range(0.3f, 0.6f)), Yaw(Range(0f, 360f)), Vary(Solid(_t.Rock), 0.12f), seed, 1, 0.3f);
                        }
                        else
                        {
                            // Flores pequenas.
                            Swaying(0.6f);
                            Color petal = Solid(Chance(0.5f) ? new Color(0.95f, 0.92f, 0.7f) : new Color(0.8f, 0.85f, 1f));
                            for (int k = 0; k < 4; k++)
                            {
                                Vector3 f = RandomInDisc(p, 0.3f);
                                _mesh.Prism(f, 0.015f, 0.015f, 0.25f, 3, Quaternion.identity, Solid(_t.Bush), Solid(_t.Bush), false);
                                _mesh.Prism(f + Vector3.up * 0.25f, 0.07f, 0f, 0.05f, 5, Quaternion.identity, petal, petal);
                            }
                            Still();
                        }
                        break;
                    case MapStyle.CidadelaPartida:
                        if (roll < 0.35f)
                            _mesh.Box(p + Vector3.up * 0.04f, new Vector3(Range(0.4f, 0.8f), 0.08f, Range(0.3f, 0.6f)), Quaternion.Euler(Range(-6f, 6f), Range(0f, 360f), Range(-6f, 6f)),
                                Vary(Solid(_t.GroundA), 0.06f), Solid(_t.GroundA));
                        else if (roll < 0.6f)
                        {
                            // Caixotes de madeira empilhados (baixos).
                            Color wood = Vary(Solid(new Color(0.55f, 0.4f, 0.27f)), 0.08f);
                            _mesh.Box(p + Vector3.up * 0.25f, new Vector3(0.5f, 0.5f, 0.5f), Yaw(Range(0f, 90f)), wood, MeshBuilder.Shade(wood, 1.1f));
                            if (Chance(0.5f))
                                _mesh.Box(p + Vector3.up * 0.7f, new Vector3(0.4f, 0.4f, 0.4f), Yaw(Range(0f, 90f)), wood, MeshBuilder.Shade(wood, 1.1f));
                        }
                        else if (roll < 0.8f)
                        {
                            // Vaso de barro com planta.
                            _mesh.Prism(p, 0.16f, 0.24f, 0.32f, 8, Quaternion.identity, Vary(Solid(new Color(0.72f, 0.42f, 0.28f)), 0.08f), Solid(new Color(0.25f, 0.18f, 0.14f)));
                            Swaying(0.4f);
                            _mesh.Rock(p + Vector3.up * 0.3f, new Vector3(0.4f, 0.35f, 0.4f), Yaw(Range(0f, 360f)), Solid(_t.BushAlt), seed, 1, 0.15f);
                            Still();
                        }
                        else
                        {
                            // Banco de pedra.
                            _mesh.Box(p + Vector3.up * 0.38f, new Vector3(1.4f, 0.12f, 0.45f), Yaw(Random90()), Solid(_t.Rock), Solid(_t.Rock));
                            _mesh.Box(p + Vector3.up * 0.16f, new Vector3(1.1f, 0.32f, 0.3f), Yaw(Random90()), Solid(_t.RockAlt), Solid(_t.RockAlt));
                        }
                        break;
                }
            }
        }
    }
}
