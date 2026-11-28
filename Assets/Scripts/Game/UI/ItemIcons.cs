using System.Collections.Generic;
using Arena.Core;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>
    /// Ícone de cada item. Se existir uma imagem em Assets/Resources/Conteudo/Itens/Icones/&lt;id do item&gt;.png, ela é usada;
    /// senão o ícone é desenhado por código: fundo na cor da raridade, símbolo do atributo principal,
    /// marcas dos secundários no rodapé e moldura dourada nos míticos. Assim cada item já tem um visual
    /// próprio no protótipo, e a arte final entra só soltando os PNG na pasta.
    /// </summary>
    public static class ItemIcons
    {
        private const int Size = 96;
        private static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();

        public static Texture2D Get(ItemDefinition item)
        {
            if (item == null) return null;
            if (Cache.TryGetValue(item.Id, out var cached) && cached != null) return cached;
            var art = Resources.Load<Texture2D>(GameData.ItemIconsFolder + item.Id);
            var texture = art != null ? art : Draw(item);
            Cache[item.Id] = texture;
            return texture;
        }

        public static Color RarityColor(Rarity rarity)
        {
            switch (rarity)
            {
                case Rarity.Comum: return new Color(0.45f, 0.47f, 0.5f);
                case Rarity.Incomum: return new Color(0.2f, 0.55f, 0.3f);
                case Rarity.Epico: return new Color(0.45f, 0.25f, 0.65f);
                case Rarity.Raro: return new Color(0.15f, 0.4f, 0.75f);
                default: return new Color(0.8f, 0.55f, 0.1f);
            }
        }

        public static Color StatColor(StatType stat)
        {
            switch (stat)
            {
                case StatType.Damage: return new Color(0.95f, 0.45f, 0.3f);
                case StatType.MaxHealth: return new Color(0.4f, 0.9f, 0.4f);
                case StatType.MagicPower: return new Color(0.5f, 0.7f, 1f);
                case StatType.CritChance: return new Color(1f, 0.9f, 0.3f);
                case StatType.Bleed: return new Color(0.85f, 0.1f, 0.15f);
                case StatType.Lifesteal: return new Color(0.9f, 0.3f, 0.6f);
                case StatType.PhysicalArmor: return new Color(0.75f, 0.75f, 0.75f);
                case StatType.MagicArmor: return new Color(0.4f, 0.85f, 0.95f);
                case StatType.MoveSpeed: return new Color(0.6f, 1f, 0.8f);
                case StatType.AttackSpeed: return new Color(1f, 0.65f, 0.2f);
                default: return new Color(0.9f, 0.9f, 0.9f);
            }
        }

        // ---------- desenho ----------

        private static Texture2D Draw(ItemDefinition item)
        {
            var pixels = new Color[Size * Size];
            Color rarity = RarityColor(item.Rarity);
            bool mythic = item.IsMythic;
            StatType? main = item.Stats.Count > 0 ? item.Stats[0].Stat : (StatType?)null;
            Color symbol = main.HasValue ? Color.Lerp(Color.white, StatColor(main.Value), 0.35f) : new Color(0.7f, 1f, 0.6f);
            int variant = Variant(item.Id);

            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    // Coordenadas de −1 a 1, com y para cima.
                    float u = (x + 0.5f) / Size * 2f - 1f;
                    float v = (y + 0.5f) / Size * 2f - 1f;
                    float px = 2f / Size;

                    float box = RoundedBox(u, v, 0.92f, 0.92f, 0.18f);
                    if (box > px)
                    {
                        pixels[y * Size + x] = Color.clear;
                        continue;
                    }
                    Color c = Color.Lerp(rarity * 0.55f, rarity * 1.15f, (v + 1f) * 0.5f);
                    c.a = 1f;

                    // Símbolo um pouco menor e mais alto, para não encostar nas marcas do rodapé.
                    const float k = 1.3f;
                    float su = u * k, sv = (v - 0.14f) * k;
                    float shape = (item.EffectId == "furtividade" ? Cloak(su, sv)
                        : main.HasValue ? Symbol(main.Value, item.Slot, variant, su, sv) : Flask(su, sv)) / k;
                    c = Mix(c, Color.black, Coverage(shape - 0.06f, px) * 0.45f);
                    c = Mix(c, symbol, Coverage(shape, px));

                    // Marcas dos atributos secundários no rodapé.
                    for (int i = 1; i < item.Stats.Count && i <= 3; i++)
                    {
                        float cx = -0.5f + 0.5f * (i - 1) + (item.Stats.Count == 2 ? 0.5f : 0f);
                        float dot = Circle(u - cx, v + 0.72f, 0.11f);
                        c = Mix(c, Color.black, Coverage(dot - 0.035f, px) * 0.7f);
                        c = Mix(c, StatColor(item.Stats[i].Stat), Coverage(dot, px));
                    }

                    // Moldura: dourada e mais grossa nos míticos.
                    float border = Mathf.Abs(box) - (mythic ? 0.07f : 0.035f);
                    Color frame = mythic ? new Color(1f, 0.85f, 0.35f) : Color.Lerp(rarity, Color.white, 0.45f);
                    c = Mix(c, frame, Coverage(border, px));
                    if (mythic)
                    {
                        float star = Star(u - 0.66f, v - 0.66f, 0.17f, 0.07f);
                        c = Mix(c, new Color(1f, 0.92f, 0.5f), Coverage(star, px));
                    }

                    c.a = Coverage(box, px);
                    pixels[y * Size + x] = c;
                }
            }

            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                name = "Ícone " + item.Name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return texture;
        }

        /// <summary>Variação do símbolo: pelo nome do item (machado, lança, orbe) ou por um código estável do id.</summary>
        private static int Variant(string id)
        {
            if (id.Contains("machado")) return 1;
            if (id.Contains("lanca") || id.Contains("orbe") || id.Contains("olho")) return 2;
            if (id.Contains("lamina") || id.Contains("gume") || id.Contains("talisma")) return 0;
            int hash = 0;
            foreach (char ch in id) hash = (hash * 31 + ch) & 0x7fffffff;
            return hash % 3;
        }

        /// <summary>Distância com sinal do símbolo do atributo principal (negativo = dentro).</summary>
        private static float Symbol(StatType stat, SlotType slot, int variant, float u, float v)
        {
            if (slot == SlotType.Movimentacao) return Boot(u, v);
            switch (stat)
            {
                case StatType.Damage:
                    return variant == 0 ? Sword(u, v) : variant == 1 ? Axe(u, v) : Spear(u, v);
                case StatType.MaxHealth:
                    return Heart(u, v);
                case StatType.MagicPower:
                    return variant == 2 ? Orb(u, v) : Star(u, v, 0.55f, 0.24f);
                case StatType.CritChance:
                    return Mathf.Min(Mathf.Abs(Circle(u, v, 0.42f)) - 0.07f, Circle(u, v, 0.12f));
                case StatType.Bleed:
                case StatType.Lifesteal:
                    return Drop(u, v);
                case StatType.PhysicalArmor:
                    return Shield(u, v);
                case StatType.MagicArmor:
                    return Mathf.Max(Shield(u, v), -Star(u, v + 0.05f, 0.22f, 0.1f));
                case StatType.AttackSpeed:
                    return Mathf.Min(Segment(u, v, -0.45f, -0.35f, -0.05f, 0.45f, 0.07f),
                        Mathf.Min(Segment(u, v, -0.1f, -0.35f, 0.3f, 0.45f, 0.07f), Segment(u, v, 0.25f, -0.35f, 0.65f, 0.45f, 0.07f)));
                case StatType.PhysicalPenetration:
                case StatType.MagicPenetration:
                    return Spear(u, v);
                default:
                    return Star(u, v, 0.5f, 0.22f);
            }
        }

        private static float Sword(float u, float v)
        {
            float blade = Segment(u, v, -0.42f, -0.42f, 0.45f, 0.45f, 0.08f);
            float guard = Segment(u, v, -0.42f, -0.05f, -0.05f, -0.42f, 0.06f);
            float grip = Segment(u, v, -0.42f, -0.42f, -0.6f, -0.6f, 0.06f);
            return Mathf.Min(blade, Mathf.Min(guard, grip));
        }

        private static float Axe(float u, float v)
        {
            float handle = Segment(u, v, -0.45f, -0.55f, 0.25f, 0.5f, 0.06f);
            float head = Mathf.Max(Circle(u - 0.2f, v - 0.3f, 0.38f), -Circle(u - 0.55f, v - 0.0f, 0.32f));
            head = Mathf.Max(head, -(u - 0.02f));
            return Mathf.Min(handle, head);
        }

        private static float Spear(float u, float v)
        {
            float shaft = Segment(u, v, -0.55f, -0.55f, 0.25f, 0.25f, 0.05f);
            float tip = Triangle(u, v, new Vector2(0.62f, 0.62f), new Vector2(0.12f, 0.38f), new Vector2(0.38f, 0.12f));
            return Mathf.Min(shaft, tip);
        }

        private static float Heart(float u, float v)
        {
            float left = Circle(u + 0.22f, v - 0.15f, 0.27f);
            float right = Circle(u - 0.22f, v - 0.15f, 0.27f);
            float bottom = Triangle(u, v, new Vector2(-0.47f, 0.05f), new Vector2(0.47f, 0.05f), new Vector2(0f, -0.55f));
            return Mathf.Min(Mathf.Min(left, right), bottom);
        }

        private static float Orb(float u, float v)
        {
            return Mathf.Min(Circle(u, v + 0.05f, 0.38f), Segment(u, v, -0.3f, -0.55f, 0.3f, -0.55f, 0.06f));
        }

        private static float Drop(float u, float v)
        {
            float body = Circle(u, v + 0.15f, 0.33f);
            float top = Triangle(u, v, new Vector2(-0.3f, 0.02f), new Vector2(0.3f, 0.02f), new Vector2(0f, 0.6f));
            return Mathf.Min(body, top);
        }

        private static float Shield(float u, float v)
        {
            float top = RoundedBox(u, v - 0.15f, 0.42f, 0.32f, 0.08f);
            float bottom = Triangle(u, v, new Vector2(-0.42f, -0.05f), new Vector2(0.42f, -0.05f), new Vector2(0f, -0.6f));
            return Mathf.Min(top, bottom);
        }

        private static float Boot(float u, float v)
        {
            float leg = RoundedBox(u + 0.1f, v - 0.15f, 0.18f, 0.38f, 0.06f);
            float foot = RoundedBox(u - 0.08f, v + 0.35f, 0.38f, 0.14f, 0.08f);
            float wing = Mathf.Min(Segment(u, v, 0.15f, 0.35f, 0.55f, 0.5f, 0.04f), Segment(u, v, 0.15f, 0.15f, 0.5f, 0.25f, 0.04f));
            return Mathf.Min(Mathf.Min(leg, foot), wing);
        }

        /// <summary>Capuz com o rosto na sombra (itens de furtividade).</summary>
        private static float Cloak(float u, float v)
        {
            float hood = Circle(u, v - 0.22f, 0.32f);
            float body = Triangle(u, v, new Vector2(-0.5f, -0.6f), new Vector2(0.5f, -0.6f), new Vector2(0f, 0.25f));
            float face = Circle(u, v - 0.17f, 0.17f);
            return Mathf.Max(Mathf.Min(hood, body), -face);
        }

        private static float Flask(float u, float v)
        {
            float body = Circle(u, v + 0.2f, 0.36f);
            float neck = RoundedBox(u, v - 0.3f, 0.12f, 0.2f, 0.03f);
            return Mathf.Min(body, neck);
        }

        // ---------- funções de distância ----------

        private static float Circle(float u, float v, float r) => Mathf.Sqrt(u * u + v * v) - r;

        private static float RoundedBox(float u, float v, float hw, float hh, float r)
        {
            float qx = Mathf.Abs(u) - hw + r;
            float qy = Mathf.Abs(v) - hh + r;
            float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
            return outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        private static float Segment(float u, float v, float ax, float ay, float bx, float by, float width)
        {
            var p = new Vector2(u, v);
            var a = new Vector2(ax, ay);
            var b = new Vector2(bx, by);
            Vector2 pa = p - a, ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
            return (pa - ba * h).magnitude - width;
        }

        private static float Triangle(float u, float v, Vector2 a, Vector2 b, Vector2 c)
        {
            var p = new Vector2(u, v);
            float d = Mathf.Min(SegmentDistance(p, a, b), Mathf.Min(SegmentDistance(p, b, c), SegmentDistance(p, c, a)));
            bool inside = SameSide(p, a, b, c) && SameSide(p, b, c, a) && SameSide(p, c, a, b);
            return inside ? -d : d;
        }

        private static float Star(float u, float v, float outer, float inner)
        {
            float angle = Mathf.Atan2(u, v);
            float sector = Mathf.PI * 2f / 5f;
            float a = Mathf.Repeat(angle + sector / 2f, sector) - sector / 2f;
            float r = Mathf.Sqrt(u * u + v * v);
            float t = Mathf.Abs(a) / (sector / 2f);
            float edge = Mathf.Lerp(outer, inner, t);
            return r - edge;
        }

        private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 pa = p - a, ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
            return (pa - ba * h).magnitude;
        }

        private static bool SameSide(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float cp1 = Cross(b - a, p - a);
            float cp2 = Cross(b - a, c - a);
            return cp1 * cp2 >= 0f;
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        /// <summary>Cobertura suavizada de uma forma (1 dentro, 0 fora, 1 pixel de transição).</summary>
        private static float Coverage(float distance, float pixel) => Mathf.Clamp01(0.5f - distance / pixel);

        private static Color Mix(Color a, Color b, float t)
        {
            var c = Color.Lerp(a, b, Mathf.Clamp01(t));
            c.a = 1f;
            return c;
        }
    }
}
