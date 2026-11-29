using System.Collections.Generic;
using Arena.Core.Data;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>
    /// Monta o modelo 3D de um mob a partir das peças do JSON (mesmo formato do "model" dos campeões).
    /// Ossos: raiz (parado), corpo (respira e avança no golpe), cabeca (olha em volta), ataque (garra, mandíbula, arma)
    /// e flutua (sobe e desce: espectros, constructos, fragmentos). Peças com nome começando em "brilho" brilham.
    /// </summary>
    public static class MobModel
    {
        private static readonly string[] BoneNames = { "raiz", "corpo", "cabeca", "ataque", "flutua" };

        public static MobRig Build(MobSpeciesData species, Transform parent, float scale)
        {
            var model = species?.model;
            if (model?.parts == null || model.parts.Length == 0) return null;

            var root = new GameObject("Modelo " + species.name).transform;
            root.SetParent(parent, false);
            root.localScale = Vector3.one * scale;
            var rig = root.gameObject.AddComponent<MobRig>();
            rig.Height = model.height > 0.3f ? model.height : 1.5f;

            // Pivô de cada osso: centro das peças; o do "ataque" fica no alto (ombro, base da mandíbula).
            var pivots = new Dictionary<string, Vector3>();
            foreach (var bone in BoneNames)
            {
                Vector3 sum = Vector3.zero;
                float top = float.MinValue;
                int n = 0;
                foreach (var p in model.parts)
                {
                    if (BoneOf(p.bone) != bone) continue;
                    Vector3 pos = Vec(p.pos, Vector3.zero);
                    sum += pos;
                    top = Mathf.Max(top, pos.y + Vec(p.scale, Vector3.one * 0.3f).y * 0.4f);
                    n++;
                }
                Vector3 pivot = n > 0 ? sum / n : new Vector3(0f, rig.Height * 0.5f, 0f);
                if (bone == "ataque" && n > 0) pivot.y = top;
                if (bone == "raiz") pivot = Vector3.zero;
                pivots[bone] = pivot;
            }

            rig.Root = Bone("raiz", root, Vector3.zero, Vector3.zero);
            rig.Body = Bone("corpo", rig.Root, pivots["corpo"], Vector3.zero);
            rig.Head = Bone("cabeca", rig.Body, pivots["cabeca"], pivots["corpo"]);
            rig.Attack = Bone("ataque", rig.Body, pivots["ataque"], pivots["corpo"]);
            rig.Float = Bone("flutua", rig.Root, pivots["flutua"], Vector3.zero);

            foreach (var p in model.parts)
            {
                string bone = BoneOf(p.bone);
                Transform t = bone == "corpo" ? rig.Body : bone == "cabeca" ? rig.Head : bone == "ataque" ? rig.Attack : bone == "flutua" ? rig.Float : rig.Root;
                Color color = Prims.Hex(p.color, Color.gray);
                bool glow = !string.IsNullOrEmpty(p.name) && p.name.StartsWith("brilho", System.StringComparison.Ordinal);
                Part(ShapeOf(p.shape), string.IsNullOrEmpty(p.name) ? p.shape : p.name, Vec(p.pos, Vector3.zero) - pivots[bone],
                    Vec(p.scale, Vector3.one * 0.3f), Vec(p.rot, Vector3.zero), glow ? Prims.GlowMaterial(color) : Prims.OpaqueMaterial(color), t);
            }
            rig.CaptureBase();
            return rig;
        }

        private static string BoneOf(string bone)
        {
            switch (bone)
            {
                case "corpo":
                case "cabeca":
                case "ataque":
                case "flutua":
                    return bone;
                default:
                    return "raiz";
            }
        }

        private static Transform Bone(string name, Transform parent, Vector3 pivot, Vector3 parentPivot)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pivot - parentPivot;
            return t;
        }

        private static void Part(PrimitiveType type, string name, Vector3 localPos, Vector3 scale, Vector3 rot, Material material, Transform bone)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Prims.DestroySafe(go.GetComponent<Collider>());
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            go.transform.SetParent(bone, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(rot);
            go.transform.localScale = scale;
        }

        private static PrimitiveType ShapeOf(string shape)
        {
            switch ((shape ?? "").ToLowerInvariant())
            {
                case "sphere": return PrimitiveType.Sphere;
                case "capsule": return PrimitiveType.Capsule;
                case "cylinder": return PrimitiveType.Cylinder;
                default: return PrimitiveType.Cube;
            }
        }

        private static Vector3 Vec(float[] v, Vector3 fallback)
        {
            if (v == null || v.Length == 0) return fallback;
            if (v.Length == 1) return Vector3.one * v[0];
            return new Vector3(v[0], v.Length > 1 ? v[1] : 0f, v.Length > 2 ? v[2] : 0f);
        }
    }

    /// <summary>
    /// Animação simples do mob, só rotações e deslocamentos de poucos ossos (quase nada de custo):
    /// respiração parada, passo ao andar, golpe (preparo, golpe, volta) e golpe especial (ergue e bate).
    /// </summary>
    public sealed class MobRig : MonoBehaviour
    {
        public Transform Root, Body, Head, Attack, Float;
        public float Height = 1.5f;
        /// <summary>0 parado, 1 andando.</summary>
        public float MoveAmount;

        private Vector3 _bodyPos, _floatPos;
        private Quaternion _bodyRot, _headRot, _attackRot;
        private float _phase;
        private float _attackTime = -1f;
        private float _specialTime = -1f;
        private float _specialDuration = 1f;
        private float _flinch;

        public void CaptureBase()
        {
            _bodyPos = Body.localPosition;
            _bodyRot = Body.localRotation;
            _headRot = Head.localRotation;
            _attackRot = Attack.localRotation;
            _floatPos = Float.localPosition;
            _phase = Random.Range(0f, 10f);
        }

        public void PlayAttack() => _attackTime = 0f;

        /// <summary>Golpe especial: ergue o corpo durante o aviso e bate no fim.</summary>
        public void PlaySpecial(float warning)
        {
            _specialTime = 0f;
            _specialDuration = Mathf.Max(0.3f, warning);
        }

        public void Flinch() => _flinch = 1f;

        private void Update()
        {
            float dt = Time.deltaTime;
            _phase += dt * (1f + MoveAmount * 4f);
            _flinch = Mathf.MoveTowards(_flinch, 0f, dt * 5f);

            float bob = Mathf.Sin(_phase * 2f) * (0.015f + 0.05f * MoveAmount);
            Vector3 bodyPos = _bodyPos + Vector3.up * bob;
            float bodyPitch = MoveAmount * 4f - _flinch * 10f;

            // Golpe básico: preparo (0 a 0,15 s), golpe (até 0,3 s), volta (até 0,55 s).
            float swing = 0f, lunge = 0f;
            if (_attackTime >= 0f)
            {
                _attackTime += dt;
                float t = _attackTime;
                if (t < 0.15f) swing = 35f * (t / 0.15f);
                else if (t < 0.3f)
                {
                    float k = (t - 0.15f) / 0.15f;
                    swing = Mathf.Lerp(35f, -55f, k);
                    lunge = 0.18f * k;
                }
                else if (t < 0.55f)
                {
                    float k = (t - 0.3f) / 0.25f;
                    swing = Mathf.Lerp(-55f, 0f, k);
                    lunge = 0.18f * (1f - k);
                }
                else _attackTime = -1f;
            }

            // Especial: sobe e inclina para trás no aviso, cai com tudo no fim.
            float lift = 0f;
            if (_specialTime >= 0f)
            {
                _specialTime += dt;
                float k = _specialTime / _specialDuration;
                if (k < 1f)
                {
                    lift = 0.3f * Mathf.SmoothStep(0f, 1f, k);
                    bodyPitch -= 14f * k;
                    swing = 50f * k;
                }
                else if (k < 1.35f)
                {
                    float s = (k - 1f) / 0.35f;
                    lift = 0.3f * (1f - s);
                    bodyPitch += Mathf.Lerp(-14f, 10f, s);
                    swing = Mathf.Lerp(50f, -70f, s);
                }
                else _specialTime = -1f;
            }

            Body.localPosition = bodyPos + Vector3.forward * lunge + Vector3.up * lift;
            Body.localRotation = _bodyRot * Quaternion.Euler(bodyPitch, 0f, 0f);
            Head.localRotation = _headRot * Quaternion.Euler(Mathf.Sin(_phase * 0.9f) * 4f, Mathf.Sin(_phase * 0.45f) * 10f, 0f);
            Attack.localRotation = _attackRot * Quaternion.Euler(swing, 0f, 0f);
            Float.localPosition = _floatPos + Vector3.up * (0.1f + Mathf.Sin(_phase * 1.3f) * 0.12f);
        }
    }

    /// <summary>Projétil dos conjuradores (só visual; o dano é aplicado no disparo). Reaproveita esferas, sem criar uma por tiro.</summary>
    public sealed class MobBolt : MonoBehaviour
    {
        private const float Duration = 0.3f;
        private static readonly List<MobBolt> Pool = new List<MobBolt>();

        private Renderer _renderer;
        private Vector3 _from;
        private Transform _target;
        private float _time;

        public static void Fire(Vector3 from, Transform target, Color color)
        {
            MobBolt bolt = null;
            for (int i = Pool.Count - 1; i >= 0; i--)
            {
                if (Pool[i] == null) { Pool.RemoveAt(i); continue; }
                if (!Pool[i].gameObject.activeSelf) { bolt = Pool[i]; break; }
            }
            if (bolt == null)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = "Projétil de mob";
                Destroy(go.GetComponent<Collider>());
                go.transform.localScale = Vector3.one * 0.32f;
                bolt = go.AddComponent<MobBolt>();
                bolt._renderer = go.GetComponent<Renderer>();
                bolt._renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Pool.Add(bolt);
            }
            bolt._renderer.sharedMaterial = Prims.GlowMaterial(color);
            bolt._from = from;
            bolt._target = target;
            bolt._time = 0f;
            bolt.transform.position = from;
            bolt.gameObject.SetActive(true);
        }

        private void Update()
        {
            _time += Time.deltaTime / Duration;
            if (_target == null || _time >= 1f)
            {
                gameObject.SetActive(false);
                return;
            }
            Vector3 to = _target.position + Vector3.up;
            transform.position = Vector3.Lerp(_from, to, _time) + Vector3.up * (Mathf.Sin(_time * Mathf.PI) * 0.6f);
        }
    }
}
