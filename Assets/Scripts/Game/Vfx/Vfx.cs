using System.Collections.Generic;
using Arena.Core.Data;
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
    /// </summary>
    public static class Vfx
    {
        private static Mesh _arc, _ring;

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
            caster.StartCoroutine(AfterimageRoutine(rig, color));
        }

        /// <summary>Rastro entre dois pontos (teleporte): as cópias ficam espalhadas pelo caminho, da origem ao destino.</summary>
        public static void AfterimageLine(Champion caster, Vector3 from, Vector3 to, Color color)
        {
            var rig = caster.Rig;
            if (rig == null || !rig.gameObject.activeInHierarchy) return;
            const int copies = 4;
            for (int i = 0; i < copies; i++)
            {
                float t = i / (float)(copies - 1);
                Vector3 p = Vector3.Lerp(from, to, t);
                p.y = ArenaGround.HeightAt(p) + (rig.transform.position.y - caster.transform.position.y);
                var ghost = Object.Instantiate(rig.gameObject, p, rig.transform.rotation);
                Object.Destroy(ghost.GetComponent<ChampionRig>());
                var mat = Prims.TransparentMaterial(new Color(color.r, color.g, color.b, 0.35f));
                foreach (var r in ghost.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mat;
                Fade.Add(ghost, 0.2f + 0.06f * i, mat, 0.35f);
            }
        }

        private static System.Collections.IEnumerator AfterimageRoutine(ChampionRig rig, Color color)
        {
            // Para se o personagem morreu (o modelo fica inativo): nada de fantasmas depois da morte.
            for (int i = 0; i < 4 && rig != null && rig.gameObject.activeInHierarchy; i++)
            {
                var ghost = Object.Instantiate(rig.gameObject, rig.transform.position, rig.transform.rotation);
                Object.Destroy(ghost.GetComponent<ChampionRig>());
                var mat = Prims.TransparentMaterial(new Color(color.r, color.g, color.b, 0.35f));
                foreach (var r in ghost.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mat;
                Fade.Add(ghost, 0.3f, mat, 0.35f);
                yield return new WaitForSeconds(0.05f);
            }
        }

        /// <summary>Meia-lua do corte, girando rápido na frente do personagem.</summary>
        public static void Arc(Transform owner, VfxStyle style, float reach, float angle, bool mirror = false)
        {
            if (_arc == null) _arc = BuildArc();
            var go = new GameObject("Corte");
            go.transform.SetParent(owner, false);
            go.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            float r = Mathf.Max(1f, reach) * style.Scale;
            go.transform.localScale = new Vector3(r, 1f, r);
            go.AddComponent<MeshFilter>().sharedMesh = _arc;
            var mat = Prims.TransparentMaterial(style.Color);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            float half = Mathf.Clamp(angle, 40f, 360f) * 0.5f;
            // Corte espelhado: inclinado e girando no sentido contrário, junto com o anterior forma o X.
            if (mirror) go.transform.localRotation = Quaternion.Euler(0f, 0f, 30f);
            var f = Fade.Add(go, 0.22f, mat, 0.8f);
            f.SpinFrom = mirror ? half : -half;
            f.SpinTo = mirror ? -half : half;
        }

        /// <summary>Estocada: um traço fino que dispara para frente, preso na mão e crescendo só para frente.</summary>
        public static void Thrust(Transform owner, VfxStyle style, float reach)
        {
            // O pivô fica na mão; o traço é filho dele, deslocado meia unidade para frente. Escalar o pivô estica só para frente.
            var pivot = new GameObject("Estocada").transform;
            pivot.SetParent(owner, false);
            pivot.localPosition = new Vector3(0.3f, 1.1f, 0.2f);
            pivot.localRotation = Quaternion.identity;
            var bar = Prims.Create(PrimitiveType.Cube, "Traço", owner.position, Vector3.one, Color.white, pivot, false);
            bar.transform.localPosition = new Vector3(0f, 0f, 0.5f);
            bar.transform.localRotation = Quaternion.identity;
            bar.transform.localScale = Vector3.one;
            pivot.localScale = new Vector3(0.08f, 0.08f, Mathf.Max(0.5f, reach)) * style.Scale;
            var mat = Prims.TransparentMaterial(style.Accent);
            bar.GetComponent<Renderer>().sharedMaterial = mat;
            var f = Fade.Add(pivot.gameObject, 0.18f, mat, 0.9f);
            f.Grow = new Vector3(0f, 0f, 0.4f);
        }

        /// <summary>Raio rápido entre dois pontos (ataque básico à distância).</summary>
        public static void Beam(Vector3 from, Vector3 to, VfxStyle style)
        {
            Vector3 d = to - from;
            if (d.sqrMagnitude < 0.01f) return;
            var go = Prims.Create(PrimitiveType.Cube, "Raio", from + d * 0.5f, Vector3.one, Color.white, null, false);
            go.transform.rotation = Quaternion.LookRotation(d);
            go.transform.localScale = new Vector3(0.12f, 0.12f, d.magnitude) * 1f;
            var mat = Prims.TransparentMaterial(style.Color);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            var f = Fade.Add(go, 0.15f, mat, 0.9f);
            f.ScaleTo = new Vector3(0.02f, 0.02f, d.magnitude);
        }

        /// <summary>Anel no chão que abre e some.</summary>
        public static void Ring(Vector3 point, float radius, Color color)
        {
            if (_ring == null) _ring = BuildRing();
            var go = new GameObject("Onda");
            go.transform.position = point + Vector3.up * 0.06f;
            go.transform.localScale = Vector3.one * radius * 0.3f;
            go.AddComponent<MeshFilter>().sharedMesh = _ring;
            var mat = Prims.TransparentMaterial(color);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            var f = Fade.Add(go, 0.4f, mat, 0.8f);
            f.ScaleTo = Vector3.one * radius;
        }

        /// <summary>Clarão: esfera que cresce e some.</summary>
        public static void Flash(Vector3 point, float radius, Color color)
        {
            var go = Prims.Create(PrimitiveType.Sphere, "Clarão", point, Vector3.one * radius * 0.4f, Color.white, null, false);
            var mat = Prims.TransparentMaterial(color);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            var f = Fade.Add(go, 0.2f, mat, 0.7f);
            f.ScaleTo = Vector3.one * radius * 1.4f;
        }

        /// <summary>Coluna de energia que sobe do chão (explosões mágicas).</summary>
        public static void Pillar(Vector3 point, float radius, VfxStyle style)
        {
            var go = Prims.Create(PrimitiveType.Cylinder, "Coluna", point + Vector3.up * 2f,
                new Vector3(radius * 1.6f, 2f, radius * 1.6f), Color.white, null, false);
            var mat = Prims.TransparentMaterial(style.Color);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            var f = Fade.Add(go, 0.45f, mat, 0.6f);
            f.ScaleTo = new Vector3(radius * 0.2f, 3f, radius * 0.2f);
        }

        /// <summary>Lâminas caindo do alto e cravando no chão.</summary>
        public static void Shards(Vector3 point, float radius, VfxStyle style)
        {
            int n = Mathf.Clamp(style.Particles / 2, 2, 8);
            for (int i = 0; i < n; i++)
            {
                Vector2 o = Random.insideUnitCircle * radius * 0.6f;
                var start = point + new Vector3(o.x, 4f, o.y);
                var go = Prims.Create(PrimitiveType.Cube, "Lâmina", start, new Vector3(0.08f, 0.7f, 0.2f) * style.Scale,
                    Color.white, null, false);
                go.transform.rotation = Quaternion.Euler(Random.Range(-15f, 15f), Random.Range(0f, 360f), 0f);
                var mat = Prims.TransparentMaterial(i % 2 == 0 ? style.Color : style.Accent);
                go.GetComponent<Renderer>().sharedMaterial = mat;
                var f = Fade.Add(go, 0.3f, mat, 1f);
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
                var go = Prims.Create(PrimitiveType.Cube, "Faísca", point, Vector3.one * 0.14f * style.Scale, Color.white, null, false);
                var mat = Prims.TransparentMaterial(i % 3 == 0 ? style.Accent : style.Color);
                go.GetComponent<Renderer>().sharedMaterial = mat;
                var f = Fade.Add(go, Random.Range(0.3f, 0.5f), mat, 1f);
                Vector3 dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) + 0.3f;
                f.Velocity = dir.normalized * Random.Range(3f, 6f) * Mathf.Max(0.6f, spread);
                f.Gravity = 14f;
                f.ScaleTo = Vector3.zero;
            }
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

    /// <summary>Anima e apaga um efeito: move, cresce, gira, esmaece e se destrói junto com o material.</summary>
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

        private float _age;
        private float _alpha;
        private Material _material;
        private Vector3 _startScale;
        private Quaternion _startRotation;

        public static Fade Add(GameObject go, float life, Material material, float alpha)
        {
            var f = go.AddComponent<Fade>();
            f.Life = Mathf.Max(0.05f, life);
            f._material = material;
            f._alpha = alpha;
            f._startScale = go.transform.localScale;
            f._startRotation = go.transform.localRotation;
            return f;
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
                var c = _material.color;
                c.a = _alpha * k;
                _material.color = c;
            }
            if (_age >= Life) Destroy(gameObject);
        }

        private void OnDestroy()
        {
            // Materiais compartilhados entre peças do rastro são destruídos uma vez só (Destroy ignora repetição).
            if (_material != null) Destroy(_material);
        }
    }
}
