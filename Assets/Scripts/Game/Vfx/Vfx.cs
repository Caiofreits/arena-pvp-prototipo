using System.Collections.Generic;
using Arena.Core.Data;
using UnityEngine.Rendering;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>Visual de um golpe já resolvido: o que veio do JSON ("vfx") com os padrões do formato.</summary>
    public sealed class VfxStyle
    {
        public Color Color = Color.white;
        public Color Accent = Color.white;
        public string Pose = "none";
        public string Swing = "none";
        public bool Trail;
        public string Impact = "burst";
        public int Particles = 8;
        public float Shake;
        public float Scale = 1f;

        /// <summary>Padrão de cada formato. O JSON só precisa dizer o que for diferente.</summary>
        public static VfxStyle For(AbilityData ability, Color championColor)
        {
            var s = new VfxStyle { Color = championColor };
            switch (ability.shape)
            {
                case "Dash": s.Pose = "lunge"; s.Trail = true; s.Impact = "burst"; s.Shake = 0.3f; break;
                case "SelfPulse": s.Pose = "spin"; s.Impact = "ring"; s.Swing = "arc"; break;
                case "TeleportBehind": s.Pose = "crouch"; s.Trail = true; s.Impact = "shards"; break;
                case "Cone": s.Pose = "slash"; s.Swing = "arc"; s.Impact = "burst"; break;
                case "Projectile": s.Pose = "throw"; s.Impact = "burst"; break;
                case "GroundCircle": s.Pose = "raise"; s.Impact = "pillar"; s.Shake = 0.25f; break;
                case "GroundRain": s.Pose = "raise"; s.Impact = "shards"; break;
                case "SupportPulse": s.Pose = "raise"; s.Impact = "ring"; break;
                case "LeapStrike": s.Pose = "slam"; s.Trail = true; s.Impact = "burst"; s.Shake = 0.4f; break;
                case "LineBursts": s.Pose = "throw"; s.Impact = "burst"; break;
            }
            if (ability.isSpecial) { s.Shake = Mathf.Max(s.Shake, 0.6f); s.Particles = 14; }
            return s.Apply(ability.vfx);
        }

        public static VfxStyle ForBasic(BasicAttackData attack, Color championColor, bool ranged)
        {
            var s = new VfxStyle
            {
                Color = championColor,
                Pose = ranged ? "throw" : "slash",
                Swing = ranged ? "none" : "arc",
                Impact = "burst",
                Particles = 4,
                Scale = 0.7f,
            };
            return s.Apply(attack?.vfx);
        }

        private VfxStyle Apply(VfxData d)
        {
            // JsonUtility cria o objeto mesmo quando "vfx" não está no arquivo; campos vazios mantêm o padrão.
            if (d == null) return this;
            Color = Prims.Hex(d.color, Color);
            Accent = Prims.Hex(d.accent, Accent);
            if (!string.IsNullOrEmpty(d.pose)) Pose = d.pose;
            if (!string.IsNullOrEmpty(d.swing)) Swing = d.swing;
            if (d.trail) Trail = true;
            if (!string.IsNullOrEmpty(d.impact)) Impact = d.impact;
            if (d.particles > 0) Particles = d.particles;
            if (d.shake > 0f) Shake = Mathf.Clamp01(d.shake);
            if (d.scale > 0f) Scale = d.scale;
            return this;
        }
    }

    /// <summary>
    /// Efeitos dos golpes, todos feitos com formas simples e transparência (sem sistema de partículas
    /// nem texturas), para rodar leve no celular. Cada efeito some sozinho em menos de 1 s.
    /// Nada é criado nem destruído durante a luta: cada peça (cubo, esfera, cilindro, corte, anel, estocada e as cópias
    /// do modelo no rastro) vem de um pool, com o próprio material, que só troca de cor (antes cada faísca criava um
    /// GameObject e um material novos e destruía os dois em seguida).
    /// </summary>
    public static class Vfx
    {
        private static readonly WaitForSeconds GhostInterval = new WaitForSeconds(0.05f);

        /// <summary>Cria as peças mais usadas antes da partida, para o primeiro golpe não engasgar.</summary>
        public static void Prewarm() => VfxPool.Prewarm();

        /// <summary>Começo do golpe: pose do corpo, rastro e o corte na frente.</summary>
        /// <param name="mirror">Corte no sentido contrário (o segundo corte das Lâminas Cruzadas forma o X).</param>
        /// <param name="duration">Duração da pose do corpo.</param>
        public static void Cast(Champion caster, VfxStyle style, float reach, float angle = 120f, bool mirror = false,
            float duration = ChampionRig.DefaultDuration)
        {
            if (caster == null || !caster.VisibleToLocal) return;
            if (caster.Rig != null) caster.Rig.Play(style.Pose, duration);
            if (style.Trail) Afterimage(caster, style.Color);
            if (style.Swing == "arc") Arc(caster.transform, style, reach, angle, mirror);
            else if (style.Swing == "thrust") Thrust(caster.transform, style, reach);
        }

        /// <summary>Acerto ou explosão no ponto.</summary>
        public static void Impact(Vector3 point, VfxStyle style, float radius = 1f)
        {
            point.y = ArenaGround.HeightAt(point);
            float r = Mathf.Max(0.5f, radius) * style.Scale;
            switch (style.Impact)
            {
                case "none": break;
                case "ring":
                    Ring(point, r, style.Color);
                    Burst(point + Vector3.up * 0.5f, style, style.Particles / 2, r * 0.6f);
                    break;
                case "pillar":
                    Pillar(point, r, style);
                    Ring(point, r, style.Accent);
                    Burst(point + Vector3.up * 0.5f, style, style.Particles, r);
                    break;
                case "shards":
                    Shards(point, r, style);
                    break;
                default:
                    Flash(point + Vector3.up, r * 0.8f, style.Accent);
                    Burst(point + Vector3.up, style, style.Particles, r * 0.7f);
                    break;
            }
            if (style.Shake > 0f) FollowCamera.Shake(style.Shake, point);
        }

        // ---------- peças ----------

        /// <summary>Cópias transparentes do modelo deixadas pelo caminho (avanços e teleportes).</summary>
        public static void Afterimage(Champion caster, Color color)
        {
            var rig = caster.Rig;
            if (rig == null) return;
            caster.StartCoroutine(AfterimageRoutine(caster, rig, color));
        }

        /// <summary>Rastro entre dois pontos (teleporte): as cópias ficam espalhadas pelo caminho, da origem ao destino.</summary>
        public static void AfterimageLine(Champion caster, Vector3 from, Vector3 to, Color color)
        {
            var rig = caster.Rig;
            if (rig == null || !rig.gameObject.activeInHierarchy) return;
            var pool = AfterimagePool.For(caster, rig);
            float lift = rig.transform.position.y - caster.transform.position.y;
            const int copies = 4;
            for (int i = 0; i < copies; i++)
            {
                float t = i / (float)(copies - 1);
                Vector3 p = Vector3.Lerp(from, to, t);
                p.y = ArenaGround.HeightAt(p) + lift;
                pool.Spawn(p, rig.transform.rotation, color, 0.2f + 0.06f * i);
            }
        }

        private static System.Collections.IEnumerator AfterimageRoutine(Champion caster, ChampionRig rig, Color color)
        {
            // Para se o personagem morreu (o modelo fica inativo): nada de fantasmas depois da morte.
            for (int i = 0; i < 4 && rig != null && caster != null && rig.gameObject.activeInHierarchy; i++)
            {
                AfterimagePool.For(caster, rig).Spawn(rig.transform.position, rig.transform.rotation, color, 0.3f);
                yield return GhostInterval;
            }
        }

        /// <summary>Meia-lua do corte, girando rápido na frente do personagem.</summary>
        public static void Arc(Transform owner, VfxStyle style, float reach, float angle, bool mirror = false)
        {
            var f = VfxPool.Take(VfxShape.Arc, owner);
            var tr = f.transform;
            tr.localPosition = new Vector3(0f, 1.1f, 0f);
            // Corte espelhado: inclinado e girando no sentido contrário, junto com o anterior forma o X.
            tr.localRotation = mirror ? Quaternion.Euler(0f, 0f, 30f) : Quaternion.identity;
            float r = Mathf.Max(1f, reach) * style.Scale;
            tr.localScale = new Vector3(r, 1f, r);
            float half = Mathf.Clamp(angle, 40f, 360f) * 0.5f;
            f.Begin(0.22f, style.Color, 0.8f);
            f.SpinFrom = mirror ? half : -half;
            f.SpinTo = mirror ? -half : half;
        }

        /// <summary>Estocada: um traço fino que dispara para frente, preso na mão e crescendo só para frente.</summary>
        public static void Thrust(Transform owner, VfxStyle style, float reach)
        {
            // O pivô fica na mão; o traço é filho dele, deslocado meia unidade para frente. Escalar o pivô estica só para frente.
            var f = VfxPool.Take(VfxShape.Thrust, owner);
            var pivot = f.transform;
            pivot.localPosition = new Vector3(0.3f, 1.1f, 0.2f);
            pivot.localRotation = Quaternion.identity;
            pivot.localScale = new Vector3(0.08f, 0.08f, Mathf.Max(0.5f, reach)) * style.Scale;
            f.Begin(0.18f, style.Accent, 0.9f);
            f.Grow = new Vector3(0f, 0f, 0.4f);
        }

        /// <summary>Raio rápido entre dois pontos (ataque básico à distância).</summary>
        public static void Beam(Vector3 from, Vector3 to, VfxStyle style)
        {
            Vector3 d = to - from;
            if (d.sqrMagnitude < 0.01f) return;
            var f = VfxPool.Take(VfxShape.Cube, null);
            var tr = f.transform;
            tr.SetPositionAndRotation(from + d * 0.5f, Quaternion.LookRotation(d));
            float length = d.magnitude;
            tr.localScale = new Vector3(0.12f, 0.12f, length);
            f.Begin(0.15f, style.Color, 0.9f);
            f.ScaleTo = new Vector3(0.02f, 0.02f, length);
        }

        /// <summary>Anel no chão que abre e some.</summary>
        public static void Ring(Vector3 point, float radius, Color color)
        {
            var f = VfxPool.Take(VfxShape.Ring, null);
            var tr = f.transform;
            tr.SetPositionAndRotation(point + Vector3.up * 0.06f, Quaternion.identity);
            tr.localScale = Vector3.one * radius * 0.3f;
            f.Begin(0.4f, color, 0.8f);
            f.ScaleTo = Vector3.one * radius;
        }

        /// <summary>Clarão: esfera que cresce e some.</summary>
        public static void Flash(Vector3 point, float radius, Color color)
        {
            var f = VfxPool.Take(VfxShape.Sphere, null);
            var tr = f.transform;
            tr.SetPositionAndRotation(point, Quaternion.identity);
            tr.localScale = Vector3.one * radius * 0.4f;
            f.Begin(0.2f, color, 0.7f);
            f.ScaleTo = Vector3.one * radius * 1.4f;
        }

        /// <summary>Coluna de energia que sobe do chão (explosões mágicas).</summary>
        public static void Pillar(Vector3 point, float radius, VfxStyle style)
        {
            var f = VfxPool.Take(VfxShape.Cylinder, null);
            var tr = f.transform;
            tr.SetPositionAndRotation(point + Vector3.up * 2f, Quaternion.identity);
            tr.localScale = new Vector3(radius * 1.6f, 2f, radius * 1.6f);
            f.Begin(0.45f, style.Color, 0.6f);
            f.ScaleTo = new Vector3(radius * 0.2f, 3f, radius * 0.2f);
        }

        /// <summary>Lâminas caindo do alto e cravando no chão.</summary>
        public static void Shards(Vector3 point, float radius, VfxStyle style)
        {
            int n = Mathf.Clamp(style.Particles / 2, 2, 8);
            for (int i = 0; i < n; i++)
            {
                Vector2 o = Random.insideUnitCircle * radius * 0.6f;
                var f = VfxPool.Take(VfxShape.Cube, null);
                var tr = f.transform;
                tr.SetPositionAndRotation(point + new Vector3(o.x, 4f, o.y),
                    Quaternion.Euler(Random.Range(-15f, 15f), Random.Range(0f, 360f), 0f));
                tr.localScale = new Vector3(0.08f, 0.7f, 0.2f) * style.Scale;
                f.Begin(0.3f, i % 2 == 0 ? style.Color : style.Accent, 1f);
                f.Velocity = Vector3.down * 13f;
                f.FadeStart = 0.6f;
            }
            Ring(point, radius * 0.6f, style.Accent);
        }

        /// <summary>Faíscas: cubinhos que voam para fora, caem e encolhem.</summary>
        public static void Burst(Vector3 point, VfxStyle style, int count, float spread)
        {
            count = Mathf.Clamp(count, 0, 20);
            for (int i = 0; i < count; i++)
            {
                var f = VfxPool.Take(VfxShape.Cube, null);
                var tr = f.transform;
                tr.SetPositionAndRotation(point, Quaternion.identity);
                tr.localScale = Vector3.one * 0.14f * style.Scale;
                f.Begin(Random.Range(0.3f, 0.5f), i % 3 == 0 ? style.Accent : style.Color, 1f);
                Vector3 dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) + 0.3f;
                f.Velocity = dir.normalized * Random.Range(3f, 6f) * Mathf.Max(0.6f, spread);
                f.Gravity = 14f;
                f.ScaleTo = Vector3.zero;
            }
        }
    }

    /// <summary>Formas que os efeitos usam. Ghost (cópia do modelo) não entra no pool comum: cada campeão tem o seu.</summary>
    public enum VfxShape { Cube, Sphere, Cylinder, Arc, Ring, Thrust, Ghost }

    /// <summary>
    /// Pool das peças dos efeitos. Cada peça tem o próprio material (a cor muda a cada uso, sem material novo) e volta
    /// desativada para cá ao terminar. Ao recarregar a cena (voltar ao menu), o pool recomeça vazio.
    /// </summary>
    public static class VfxPool
    {
        private const int PooledShapes = (int)VfxShape.Ghost;
        private static readonly Stack<Fade>[] Free = BuildStacks();
        private static Transform _root;
        private static Mesh _arc, _ring;

        /// <summary>Peças criadas desde que o jogo abriu (para conferir no Profiler que o número para de subir).</summary>
        public static int Created { get; private set; }

        private static Stack<Fade>[] BuildStacks()
        {
            var stacks = new Stack<Fade>[PooledShapes];
            for (int i = 0; i < stacks.Length; i++) stacks[i] = new Stack<Fade>(32);
            return stacks;
        }

        private static Transform Root
        {
            get
            {
                if (_root != null) return _root;
                // Cena nova: as peças antigas foram destruídas com a cena anterior.
                for (int i = 0; i < Free.Length; i++) Free[i].Clear();
                _root = new GameObject("Efeitos (pool)").transform;
                return _root;
            }
        }

        public static void Prewarm()
        {
            Warm(VfxShape.Cube, 48);
            Warm(VfxShape.Sphere, 4);
            Warm(VfxShape.Cylinder, 2);
            Warm(VfxShape.Arc, 4);
            Warm(VfxShape.Ring, 6);
            Warm(VfxShape.Thrust, 2);
        }

        private static void Warm(VfxShape shape, int count)
        {
            var root = Root;
            var stack = Free[(int)shape];
            while (stack.Count < count) stack.Push(Create(shape, root));
        }

        /// <summary>Pega uma peça ativa, presa a <paramref name="parent"/> (ou solta no mundo, se nulo).</summary>
        public static Fade Take(VfxShape shape, Transform parent)
        {
            var root = Root;
            var stack = Free[(int)shape];
            Fade f = null;
            // Peças destruídas por fora (presas a um campeão que saiu da partida) são puladas.
            while (f == null && stack.Count > 0) f = stack.Pop();
            if (f == null) f = Create(shape, root);
            f.transform.SetParent(parent != null ? parent : root, false);
            f.gameObject.SetActive(true);
            return f;
        }

        public static void Return(Fade f)
        {
            int shape = (int)f.Shape;
            if (_root == null || shape >= PooledShapes)
            {
                Object.Destroy(f.gameObject);
                return;
            }
            f.gameObject.SetActive(false);
            f.transform.SetParent(_root, false);
            Free[shape].Push(f);
        }

        private static Fade Create(VfxShape shape, Transform root)
        {
            GameObject go;
            Renderer renderer;
            switch (shape)
            {
                case VfxShape.Arc:
                case VfxShape.Ring:
                    go = new GameObject(shape == VfxShape.Arc ? "Corte" : "Onda");
                    if (_arc == null) _arc = BuildArc();
                    if (_ring == null) _ring = BuildRing();
                    go.AddComponent<MeshFilter>().sharedMesh = shape == VfxShape.Arc ? _arc : _ring;
                    renderer = go.AddComponent<MeshRenderer>();
                    break;
                case VfxShape.Thrust:
                    go = new GameObject("Estocada");
                    var bar = Primitive(PrimitiveType.Cube, "Traço");
                    bar.transform.SetParent(go.transform, false);
                    bar.transform.localPosition = new Vector3(0f, 0f, 0.5f);
                    renderer = bar.GetComponent<Renderer>();
                    break;
                case VfxShape.Sphere:
                    go = Primitive(PrimitiveType.Sphere, "Clarão");
                    renderer = go.GetComponent<Renderer>();
                    break;
                case VfxShape.Cylinder:
                    go = Primitive(PrimitiveType.Cylinder, "Coluna");
                    renderer = go.GetComponent<Renderer>();
                    break;
                default:
                    go = Primitive(PrimitiveType.Cube, "Faísca");
                    renderer = go.GetComponent<Renderer>();
                    break;
            }
            go.transform.SetParent(root, false);
            var material = Prims.TransparentMaterial(Color.white);
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var f = go.AddComponent<Fade>();
            f.Setup(shape, material, null);
            go.SetActive(false);
            Created++;
            return f;
        }

        private static GameObject Primitive(PrimitiveType type, string name)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var collider = go.GetComponent<Collider>();
            if (collider != null) Object.Destroy(collider);
            return go;
        }

        // ---------- malhas ----------

        private static Mesh BuildArc()
        {
            // Faixa curva de 90° (o componente Fade gira de um lado ao outro), mais grossa na ponta.
            const int segments = 12;
            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var tris = new List<int>();
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                float a = Mathf.Lerp(-45f, 45f, t) * Mathf.Deg2Rad;
                Vector3 d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                float thick = Mathf.Lerp(0.05f, 0.35f, t);
                verts.Add(d * (1f - thick));
                verts.Add(d);
                colors.Add(new Color(1, 1, 1, t * 0.6f));
                colors.Add(new Color(1, 1, 1, t));
                if (i < segments)
                {
                    int k = i * 2;
                    tris.AddRange(new[] { k, k + 1, k + 2, k + 1, k + 3, k + 2 });
                }
            }
            var mesh = new Mesh { name = "Corte" };
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            return mesh;
        }

        private static Mesh BuildRing()
        {
            const int sides = 32;
            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var tris = new List<int>();
            for (int i = 0; i <= sides; i++)
            {
                float a = i / (float)sides * Mathf.PI * 2f;
                Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                verts.Add(d * 0.82f);
                verts.Add(d);
                colors.Add(new Color(1, 1, 1, 0.2f));
                colors.Add(Color.white);
                if (i < sides)
                {
                    int k = i * 2;
                    tris.AddRange(new[] { k, k + 1, k + 2, k + 1, k + 3, k + 2 });
                }
            }
            var mesh = new Mesh { name = "Onda" };
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            return mesh;
        }
    }

    /// <summary>
    /// Cópias transparentes do modelo de um campeão (rastro de avanços e teleportes), reaproveitadas: cada cópia é
    /// montada uma vez e, a cada uso, copia a pose atual do modelo. Fica no objeto do campeão e some junto com ele.
    /// </summary>
    public sealed class AfterimagePool : MonoBehaviour
    {
        private ChampionRig _rig;
        private Transform[] _rigBones;
        private Renderer[] _rigRenderers;
        private readonly Stack<Fade> _free = new Stack<Fade>(8);
        private readonly List<Fade> _all = new List<Fade>(8);

        public static AfterimagePool For(Champion caster, ChampionRig rig)
        {
            var pool = caster.GetComponent<AfterimagePool>();
            if (pool == null) pool = caster.gameObject.AddComponent<AfterimagePool>();
            if (pool._rig != rig) pool.Bind(rig);
            return pool;
        }

        private void Bind(ChampionRig rig)
        {
            Clear();
            _rig = rig;
            _rigBones = rig.GetComponentsInChildren<Transform>(true);
            _rigRenderers = rig.GetComponentsInChildren<Renderer>(true);
        }

        public void Spawn(Vector3 position, Quaternion rotation, Color color, float life)
        {
            if (_rig == null) return;
            Fade ghost = null;
            while (ghost == null && _free.Count > 0) ghost = _free.Pop();
            if (ghost == null) ghost = CreateGhost();
            CopyPose(ghost);
            var tr = ghost.transform;
            tr.SetPositionAndRotation(position, rotation);
            tr.localScale = _rig.transform.localScale;
            ghost.gameObject.SetActive(true);
            ghost.Begin(life, color, 0.35f);
        }

        public void Return(Fade ghost)
        {
            ghost.gameObject.SetActive(false);
            _free.Push(ghost);
        }

        private Fade CreateGhost()
        {
            var go = Instantiate(_rig.gameObject);
            go.name = "Rastro";
            // Sem o animador: a cópia fica parada na pose copiada.
            var copyRig = go.GetComponent<ChampionRig>();
            if (copyRig != null) DestroyImmediate(copyRig);
            var material = Prims.TransparentMaterial(Color.white);
            var parts = go.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < parts.Length; i++)
            {
                parts[i].sharedMaterial = material;
                parts[i].shadowCastingMode = ShadowCastingMode.Off;
                parts[i].receiveShadows = false;
            }
            var fade = go.AddComponent<Fade>();
            fade.Setup(VfxShape.Ghost, material, this);
            fade.Bones = go.GetComponentsInChildren<Transform>(true);
            fade.Parts = parts;
            go.SetActive(false);
            _all.Add(fade);
            return fade;
        }

        /// <summary>Copia a pose (cada osso) e quais peças estão visíveis no modelo agora.</summary>
        private void CopyPose(Fade ghost)
        {
            var bones = ghost.Bones;
            int n = Mathf.Min(bones.Length, _rigBones.Length);
            for (int i = 1; i < n; i++)
            {
                var from = _rigBones[i];
                var to = bones[i];
                if (from == null || to == null) continue;
                to.localPosition = from.localPosition;
                to.localRotation = from.localRotation;
                to.localScale = from.localScale;
            }
            var parts = ghost.Parts;
            int m = Mathf.Min(parts.Length, _rigRenderers.Length);
            for (int i = 0; i < m; i++)
                if (parts[i] != null) parts[i].enabled = _rigRenderers[i] != null && _rigRenderers[i].enabled;
        }

        private void Clear()
        {
            for (int i = 0; i < _all.Count; i++)
                if (_all[i] != null) Destroy(_all[i].gameObject);
            _all.Clear();
            _free.Clear();
        }

        private void OnDestroy() => Clear();
    }

    /// <summary>Anima um efeito: move, cresce, gira e esmaece; no fim volta para o pool (não é destruído).</summary>
    public sealed class Fade : MonoBehaviour
    {
        public float Life;
        public Vector3 Velocity;
        public float Gravity;
        public Vector3? ScaleTo;
        public Vector3 Grow;
        public float SpinFrom, SpinTo;
        /// <summary>A partir de que parte da vida começa a esmaecer (0 = desde o início).</summary>
        public float FadeStart;

        public VfxShape Shape { get; private set; }
        /// <summary>Ossos e peças da cópia do modelo (só no rastro).</summary>
        internal Transform[] Bones;
        internal Renderer[] Parts;

        private float _age;
        private float _alpha;
        private Color _color;
        private Material _material;
        private AfterimagePool _owner;
        private Vector3 _startScale;
        private Quaternion _startRotation;

        internal void Setup(VfxShape shape, Material material, AfterimagePool owner)
        {
            Shape = shape;
            _material = material;
            _owner = owner;
        }

        /// <summary>Recomeça o efeito a partir da posição, escala e rotação atuais da peça.</summary>
        internal void Begin(float life, Color color, float alpha)
        {
            Life = Mathf.Max(0.05f, life);
            _age = 0f;
            _alpha = alpha;
            Velocity = Vector3.zero;
            Gravity = 0f;
            ScaleTo = null;
            Grow = Vector3.zero;
            SpinFrom = 0f;
            SpinTo = 0f;
            FadeStart = 0f;
            var tr = transform;
            _startScale = tr.localScale;
            _startRotation = tr.localRotation;
            color.a = alpha;
            _color = color;
            if (_material != null) _material.color = color;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _age += dt;
            float t = Mathf.Clamp01(_age / Life);
            var tr = transform;
            if (Velocity != Vector3.zero || Gravity > 0f)
            {
                Velocity += Vector3.down * Gravity * dt;
                tr.position += Velocity * dt;
                float ground = ArenaGround.HeightAt(tr.position);
                if (tr.position.y < ground) { tr.position = new Vector3(tr.position.x, ground, tr.position.z); Velocity = Vector3.zero; Gravity = 0f; }
            }
            if (ScaleTo.HasValue) tr.localScale = Vector3.Lerp(_startScale, ScaleTo.Value, 1f - (1f - t) * (1f - t));
            if (Grow != Vector3.zero) tr.localScale += Vector3.Scale(Grow, _startScale) * dt / Life;
            if (SpinFrom != SpinTo) tr.localRotation = _startRotation * Quaternion.Euler(0f, Mathf.Lerp(SpinFrom, SpinTo, t), 0f);
            if (_material != null)
            {
                float k = t <= FadeStart ? 1f : 1f - (t - FadeStart) / Mathf.Max(0.01f, 1f - FadeStart);
                var c = _color;
                c.a = _alpha * k;
                _material.color = c;
            }
            if (_age < Life) return;
            if (_owner != null) _owner.Return(this);
            else VfxPool.Return(this);
        }

        private void OnDestroy()
        {
            // Só quando a peça sai de vez (cena recarregada ou campeão removido): o material vai junto.
            if (_material != null) Destroy(_material);
        }
    }
}
