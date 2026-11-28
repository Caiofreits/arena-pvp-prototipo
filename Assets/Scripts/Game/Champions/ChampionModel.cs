using System.Collections.Generic;
using Arena.Core.Data;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>
    /// Monta o modelo 3D do personagem a partir das peças do JSON ("model" no arquivo do personagem).
    /// O mesmo modelo é usado na partida e na loja de personagens. Cada peça fica presa a uma parte do corpo
    /// (raiz, tronco, cabeca, bracoD, bracoE, arma), e as partes são o que as animações dos golpes movem.
    /// </summary>
    public static class ChampionModel
    {
        public static ChampionRig Build(ChampionData data, Transform parent)
        {
            var model = data.model;
            float h = model != null && model.height > 0.5f ? model.height : 2f;

            var root = new GameObject("Modelo").transform;
            root.SetParent(parent, false);
            var rig = root.gameObject.AddComponent<ChampionRig>();
            rig.Height = h;
            rig.Root = new GameObject("raiz").transform;
            rig.Root.SetParent(root, false);
            rig.Torso = Bone("tronco", rig.Root, new Vector3(0f, 0.45f * h, 0f));
            rig.Head = Bone("cabeca", rig.Torso, new Vector3(0f, 0.8f * h, 0f));
            rig.ArmRight = Bone("bracoD", rig.Torso, new Vector3(0.24f * h, 0.7f * h, 0f));
            rig.ArmLeft = Bone("bracoE", rig.Torso, new Vector3(-0.24f * h, 0.7f * h, 0f));
            rig.Weapon = Bone("arma", rig.ArmRight, new Vector3(0.26f * h, 0.42f * h, 0.08f * h));

            if (model?.parts == null || model.parts.Length == 0)
            {
                // Sem modelo no JSON: o boneco simples de antes (corpo e um bloco na frente).
                Color color = Prims.Hex(data.color, Color.gray);
                Part(rig, PrimitiveType.Capsule, "Corpo", new Vector3(0f, 1f, 0f), Vector3.one, Vector3.zero, color, rig.Torso);
                Part(rig, PrimitiveType.Cube, "Frente", new Vector3(0f, 1.3f, 0.5f), new Vector3(0.3f, 0.3f, 0.4f), Vector3.zero, Color.white, rig.Head);
                return rig;
            }

            foreach (var p in model.parts)
            {
                Color color = Prims.Hex(p.color, Prims.Hex(data.color, Color.gray));
                Part(rig, ShapeOf(p.shape), string.IsNullOrEmpty(p.name) ? p.shape : p.name,
                    Vec(p.pos, Vector3.zero), Vec(p.scale, Vector3.one * 0.3f), Vec(p.rot, Vector3.zero), color, rig.BoneByName(p.bone));
            }
            return rig;
        }

        private static Transform Bone(string name, Transform parent, Vector3 modelPosition)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            // Posições do JSON são a partir dos pés; o osso guarda a mesma referência.
            t.localPosition = modelPosition - ModelPositionOf(parent);
            return t;
        }

        private static Vector3 ModelPositionOf(Transform bone)
        {
            Vector3 p = Vector3.zero;
            for (var t = bone; t != null && t.name != "raiz"; t = t.parent) p += t.localPosition;
            return p;
        }

        private static void Part(ChampionRig rig, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Vector3 rot,
            Color color, Transform bone)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = Prims.OpaqueMaterial(color);
            go.transform.SetParent(bone, false);
            go.transform.localPosition = pos - ModelPositionOf(bone);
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
    /// Esqueleto simples do modelo e as poses dos golpes. Cada pose tem três momentos: preparo, golpe e volta.
    /// É tudo rotação de poucas peças, então custa quase nada no celular.
    /// </summary>
    public sealed class ChampionRig : MonoBehaviour
    {
        public Transform Root, Torso, Head, ArmRight, ArmLeft, Weapon;
        public float Height = 2f;
        /// <summary>Na loja o modelo respira um pouco mais, para parecer vivo girando no pedestal.</summary>
        public bool Showcase;

        private float _time, _duration;
        private bool _playing;
        private float _idlePhase;

        private struct Pose
        {
            // Graus: tronco (inclina para frente, gira), braço direito e esquerdo (frente/trás, abre), arma (gira).
            public float TorsoX, TorsoY, ArmRX, ArmRZ, ArmLX, ArmLZ, WeaponX;
            // Metros: altura e avanço do corpo. Giro: volta inteira do corpo (Giro Brutal).
            public float Lift, Forward, Spin;
        }

        public Transform BoneByName(string name)
        {
            switch (name)
            {
                case "tronco": return Torso;
                case "cabeca": return Head;
                case "bracoD": return ArmRight;
                case "bracoE": return ArmLeft;
                case "arma": return Weapon;
                default: return Root;
            }
        }

        /// <summary>Toca uma pose: lunge, slash, thrust, spin, raise, throw, crouch, slam.</summary>
        public void Play(string pose, float duration = 0.45f)
        {
            if (string.IsNullOrEmpty(pose) || pose == "none") return;
            if (!Poses.TryGetValue(pose, out var keys)) return;
            _windup = keys[0];
            _strike = keys[1];
            _time = 0f;
            _duration = Mathf.Max(0.15f, duration);
            _playing = true;
        }

        private Pose _windup, _strike;

        // Momentos de cada pose: [preparo, golpe]. A volta é sempre para a posição parada.
        private static readonly Dictionary<string, Pose[]> Poses = new Dictionary<string, Pose[]>
        {
            ["lunge"] = new[]
            {
                new Pose { TorsoX = -10, ArmRX = 40, ArmLX = 30, Lift = -0.1f, Forward = -0.15f },
                new Pose { TorsoX = 30, ArmRX = -95, ArmLX = 50, Forward = 0.45f },
            },
            ["slash"] = new[]
            {
                new Pose { TorsoY = -35, ArmRX = -150, ArmRZ = 45, ArmLX = -20, WeaponX = -20 },
                new Pose { TorsoX = 12, TorsoY = 40, ArmRX = -55, ArmRZ = -35, ArmLX = 25, WeaponX = 30, Forward = 0.15f },
            },
            ["thrust"] = new[]
            {
                new Pose { TorsoY = -20, ArmRX = 35, ArmLX = -40, Forward = -0.1f },
                new Pose { TorsoX = 15, TorsoY = 15, ArmRX = -90, ArmLX = 20, Forward = 0.3f },
            },
            ["spin"] = new[]
            {
                new Pose { TorsoX = 10, ArmRZ = 70, ArmLZ = -70, Lift = -0.1f },
                new Pose { ArmRZ = 85, ArmLZ = -85, Spin = 360, Lift = 0.05f },
            },
            ["raise"] = new[]
            {
                new Pose { TorsoX = -12, ArmRX = -170, ArmLX = -170, Lift = 0.1f },
                new Pose { TorsoX = 15, ArmRX = -80, ArmLX = -80, Forward = 0.1f },
            },
            ["throw"] = new[]
            {
                new Pose { TorsoY = -30, TorsoX = -8, ArmRX = 70, ArmLX = -40 },
                new Pose { TorsoY = 25, TorsoX = 15, ArmRX = -110, ArmLX = 20, Forward = 0.1f },
            },
            ["crouch"] = new[]
            {
                new Pose { TorsoX = 35, ArmRX = 30, ArmLX = 30, Lift = -0.35f },
                new Pose { TorsoX = 20, ArmRX = -70, ArmLX = -70, Lift = 0.15f, Forward = 0.2f },
            },
            ["slam"] = new[]
            {
                new Pose { TorsoX = -15, ArmRX = -175, ArmLX = -175, Lift = 0.45f },
                new Pose { TorsoX = 40, ArmRX = -60, ArmLX = -60, Lift = -0.2f, Forward = 0.25f },
            },
        };

        private void Update()
        {
            float dt = Time.deltaTime;
            _idlePhase += dt * (Showcase ? 2.2f : 3f);
            Pose p = default;
            if (_playing)
            {
                _time += dt;
                float t = _time / _duration;
                if (t >= 1f) _playing = false;
                // 0-35%: prepara; 35-55%: golpe rápido; 55-100%: volta.
                if (t < 0.35f) p = Lerp(default, _windup, Smooth(t / 0.35f));
                else if (t < 0.55f) p = Lerp(_windup, _strike, Smooth((t - 0.35f) / 0.2f));
                else
                {
                    var rest = default(Pose);
                    rest.Spin = Mathf.Round(_strike.Spin / 360f) * 360f; // termina o giro em vez de desgirar
                    p = Lerp(_strike, rest, Smooth((t - 0.55f) / 0.45f));
                }
            }

            float breathe = Mathf.Sin(_idlePhase) * (Showcase ? 0.03f : 0.015f);
            Root.localPosition = new Vector3(0f, p.Lift + breathe * 0.5f, p.Forward);
            Root.localRotation = Quaternion.Euler(0f, p.Spin, 0f);
            Torso.localRotation = Quaternion.Euler(p.TorsoX + breathe * 40f, p.TorsoY, 0f);
            ArmRight.localRotation = Quaternion.Euler(p.ArmRX, 0f, p.ArmRZ + breathe * 60f);
            ArmLeft.localRotation = Quaternion.Euler(p.ArmLX, 0f, p.ArmLZ - breathe * 60f);
            Weapon.localRotation = Quaternion.Euler(p.WeaponX, 0f, 0f);
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);

        private static Pose Lerp(Pose a, Pose b, float t) => new Pose
        {
            TorsoX = Mathf.Lerp(a.TorsoX, b.TorsoX, t),
            TorsoY = Mathf.Lerp(a.TorsoY, b.TorsoY, t),
            ArmRX = Mathf.Lerp(a.ArmRX, b.ArmRX, t),
            ArmRZ = Mathf.Lerp(a.ArmRZ, b.ArmRZ, t),
            ArmLX = Mathf.Lerp(a.ArmLX, b.ArmLX, t),
            ArmLZ = Mathf.Lerp(a.ArmLZ, b.ArmLZ, t),
            WeaponX = Mathf.Lerp(a.WeaponX, b.WeaponX, t),
            Lift = Mathf.Lerp(a.Lift, b.Lift, t),
            Forward = Mathf.Lerp(a.Forward, b.Forward, t),
            Spin = Mathf.Lerp(a.Spin, b.Spin, t),
        };
    }
}
