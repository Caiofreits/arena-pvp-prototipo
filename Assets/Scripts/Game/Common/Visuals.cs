using System.Collections.Generic;
using Arena.Core;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>Blocos simples no lugar da arte (escopo do protótipo).</summary>
    public static class Prims
    {
        private static Shader _transparent;
        private static readonly Dictionary<Color, Material> Opaque = new Dictionary<Color, Material>();

        public static GameObject Create(PrimitiveType type, string name, Vector3 position, Vector3 scale, Color color,
            Transform parent = null, bool keepCollider = true)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.localScale = scale;
            if (!keepCollider) Object.Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = OpaqueMaterial(color);
            return go;
        }

        public static Material OpaqueMaterial(Color color)
        {
            if (Opaque.TryGetValue(color, out var m) && m != null) return m;
            var baseMat = GameObject.CreatePrimitive(PrimitiveType.Cube);
            m = new Material(baseMat.GetComponent<Renderer>().sharedMaterial) { color = color };
            DestroySafe(baseMat);
            Opaque[color] = m;
            return m;
        }

        /// <summary>Destroy no jogo, DestroyImmediate no editor (a ferramenta de capturas monta mobs fora do Play).</summary>
        public static void DestroySafe(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }

        private static readonly Dictionary<Color, Material> Glowing = new Dictionary<Color, Material>();

        /// <summary>Material opaco que brilha na própria cor (olhos, núcleos, chamas dos mobs). Um por cor, reaproveitado.</summary>
        public static Material GlowMaterial(Color color)
        {
            if (Glowing.TryGetValue(color, out var m) && m != null) return m;
            m = new Material(OpaqueMaterial(color)) { name = "Brilho " + ColorUtility.ToHtmlStringRGB(color) };
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * 1.4f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            Glowing[color] = m;
            return m;
        }

        public static Material TransparentMaterial(Color color)
        {
            if (_transparent == null) _transparent = Shader.Find("Sprites/Default");
            return new Material(_transparent) { color = color };
        }

        public static Color Hex(string hex, Color fallback)
        {
            return ColorUtility.TryParseHtmlString(hex, out var c) ? c : fallback;
        }
    }

    /// <summary>Aviso no chão antes de um golpe em área (centro destacado, como pede o GDD).</summary>
    public sealed class GroundTelegraph : MonoBehaviour
    {
        private float _life;

        // Materiais compartilhados por cor: os avisos não mudam de cor nem de transparência, então não
        // é preciso um material novo por aviso (antes eram 2 por aviso, nunca destruídos).
        private static readonly Dictionary<Color, Material> Materials = new Dictionary<Color, Material>();

        private static Material SharedMaterial(Color color)
        {
            if (Materials.TryGetValue(color, out var m) && m != null) return m;
            m = Prims.TransparentMaterial(color);
            Materials[color] = m;
            return m;
        }

        /// <param name="showCore">Destaca o miolo de 1 m onde as especiais dão dano cheio. Desligado em golpes sem queda na borda.</param>
        public static GroundTelegraph Show(Vector3 center, float radius, float duration, Color color, bool showCore = true)
        {
            var root = new GameObject("Aviso");
            // Em cima do relevo: sobre um platô o aviso fica no topo, não escondido dentro dele.
            root.transform.position = new Vector3(center.x, ArenaGround.HeightAt(center) + 0.03f, center.z);
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(disc.GetComponent<Collider>());
            disc.transform.SetParent(root.transform, false);
            disc.transform.localScale = new Vector3(radius * 2f, 0.01f, radius * 2f);
            disc.GetComponent<Renderer>().sharedMaterial = SharedMaterial(new Color(color.r, color.g, color.b, 0.25f));

            var t = root.AddComponent<GroundTelegraph>();
            t._life = Mathf.Max(0.15f, duration);
            if (!showCore) return t;

            var core = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(core.GetComponent<Collider>());
            core.transform.SetParent(root.transform, false);
            core.transform.localPosition = new Vector3(0f, 0.005f, 0f);
            float coreDiameter = Mathf.Min(radius * 2f, SpecialFalloff.CenterRadius * 2f);
            core.transform.localScale = new Vector3(coreDiameter, 0.01f, coreDiameter);
            core.GetComponent<Renderer>().sharedMaterial = SharedMaterial(new Color(color.r, color.g, color.b, 0.55f));
            return t;
        }

        private void Update()
        {
            _life -= Time.deltaTime;
            if (_life <= 0f) Destroy(gameObject);
        }
    }

    /// <summary>Números de dano flutuantes desenhados com IMGUI.</summary>
    public sealed class FloatingText : MonoBehaviour
    {
        private struct Entry
        {
            public Vector3 World;
            public string Text;
            public Color Color;
            public float Age;
        }

        private static FloatingText _instance;
        private readonly List<Entry> _entries = new List<Entry>();
        private GUIStyle _style;

        public static void Spawn(Vector3 world, float amount, bool crit, DamageKind kind)
        {
            if (_instance == null)
            {
                _instance = new GameObject("TextosFlutuantes").AddComponent<FloatingText>();
            }
            if (amount < 1f) return;
            Color color = kind == DamageKind.Special ? new Color(1f, 0.55f, 0.1f)
                : crit ? new Color(1f, 0.9f, 0.2f)
                : kind == DamageKind.Mob ? new Color(0.9f, 0.3f, 0.3f) : Color.white;
            _instance._entries.Add(new Entry
            {
                World = world + Vector3.up * 2.2f + Random.insideUnitSphere * 0.3f,
                Text = Mathf.RoundToInt(amount) + (crit ? "!" : ""),
                Color = color,
            });
        }

        private void Update()
        {
            for (int i = _entries.Count - 1; i >= 0; i--)
            {
                var e = _entries[i];
                e.Age += Time.deltaTime;
                e.World += Vector3.up * Time.deltaTime * 1.2f;
                if (e.Age > 0.9f) _entries.RemoveAt(i);
                else _entries[i] = e;
            }
        }

        private void OnGUI()
        {
            if (MenuController.EndScreenOpen) return;
            var cam = Camera.main;
            if (cam == null) return;
            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label)
                {
                    fontSize = Mathf.RoundToInt(Screen.height / 32f),
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter,
                };
            }
            foreach (var e in _entries)
            {
                Vector3 p = cam.WorldToScreenPoint(e.World);
                if (p.z < 0f) continue;
                _style.normal.textColor = e.Color;
                GUI.Label(new Rect(p.x - 60f, Screen.height - p.y - 20f, 120f, 40f), e.Text, _style);
            }
        }
    }
}
