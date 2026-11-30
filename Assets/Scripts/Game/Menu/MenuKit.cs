using System;
using UnityEngine;
using UnityEngine.UI;

namespace Arena.Game
{
    /// <summary>Canto ou lado da tela a que um elemento fica preso (as telas se ajustam a celulares mais largos).</summary>
    public enum Anchor { TopLeft, Top, TopRight, Left, Center, Right, BottomLeft, Bottom, BottomRight }

    public enum ButtonKind { Normal, Primary, Ghost, Danger, Tab, TabOn }

    /// <summary>
    /// Peças das telas fora da partida, feitas em Canvas (uGUI) por código: painéis arredondados, textos, botões,
    /// listas com rolagem pelo dedo. Tudo é montado uma vez ao abrir o jogo; nada é criado a cada quadro.
    /// Tela de referência 1280 x 720 (a altura manda; celulares mais largos ganham espaço nos lados).
    /// </summary>
    public static class MenuKit
    {
        public const float RefWidth = 1280f;
        public const float RefHeight = 720f;

        public static readonly Color Bg = Hex("0D121C");
        public static readonly Color Panel = Hex("172033");
        public static readonly Color Panel2 = Hex("202B42");
        public static readonly Color Line = Hex("33405E");
        public static readonly Color Ink = Hex("E7EBF3");
        public static readonly Color Muted = Hex("98A3BA");
        public static readonly Color Gold = Hex("F0AD3C");
        public static readonly Color GoldDark = Hex("2A1C05");
        public static readonly Color Blue = Hex("4FA3FF");
        public static readonly Color Red = Hex("FF6363");
        public static readonly Color Green = Hex("5CCB8A");
        public static readonly Color Stage = Hex("1A2438");

        private static Font _font;
        private static Sprite _round, _pill;

        public static Font Font
        {
            get
            {
                if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return _font;
            }
        }

        /// <summary>Quadrado de cantos arredondados (raio 14) que estica sem deformar os cantos.</summary>
        public static Sprite Round
        {
            get
            {
                if (_round == null) _round = MakeRounded(48, 14, "Cantos");
                return _round;
            }
        }

        /// <summary>Pílula: pontas totalmente redondas.</summary>
        public static Sprite Pill
        {
            get
            {
                if (_pill == null) _pill = MakeRounded(64, 32, "Pílula");
                return _pill;
            }
        }

        public static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString("#" + hex, out var c) ? c : Color.magenta;
        }

        public static Color Alpha(Color c, float a)
        {
            c.a = a;
            return c;
        }

        private static Sprite MakeRounded(int size, int radius, string name)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
            };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float cx = x < radius ? radius - 0.5f : x >= size - radius ? size - radius - 0.5f : x;
                    float cy = y < radius ? radius - 0.5f : y >= size - radius ? size - radius - 0.5f : y;
                    float dx = x - cx, dy = y - cy;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    byte a = (byte)(Mathf.Clamp01(radius - d + 0.5f) * 255f);
                    px[y * size + x] = new Color32(255, 255, 255, a);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(radius, radius, radius, radius));
        }

        // ---------- posição ----------

        public static RectTransform Node(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        private static Vector2 Point(Anchor a)
        {
            switch (a)
            {
                case Anchor.TopLeft: return new Vector2(0f, 1f);
                case Anchor.Top: return new Vector2(0.5f, 1f);
                case Anchor.TopRight: return new Vector2(1f, 1f);
                case Anchor.Left: return new Vector2(0f, 0.5f);
                case Anchor.Center: return new Vector2(0.5f, 0.5f);
                case Anchor.Right: return new Vector2(1f, 0.5f);
                case Anchor.BottomLeft: return new Vector2(0f, 0f);
                case Anchor.Bottom: return new Vector2(0.5f, 0f);
                default: return new Vector2(1f, 0f);
            }
        }

        /// <summary>
        /// Prende o elemento num canto ou lado: <paramref name="x"/> e <paramref name="y"/> são a distância para dentro da
        /// tela a partir desse canto (no centro, x positivo vai para a direita e y positivo para baixo).
        /// </summary>
        public static RectTransform Place(RectTransform rt, Anchor a, float x, float y, float w, float h)
        {
            var p = Point(a);
            rt.anchorMin = p;
            rt.anchorMax = p;
            rt.pivot = p;
            float px = p.x >= 1f ? -x : x;
            float py = p.y <= 0f ? y : -y;
            rt.anchoredPosition = new Vector2(px, py);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        public static RectTransform Place(Component c, Anchor a, float x, float y, float w, float h) =>
            Place((RectTransform)c.transform, a, x, y, w, h);

        /// <summary>Ocupa o pai inteiro, menos as margens.</summary>
        public static RectTransform Stretch(RectTransform rt, float left, float top, float right, float bottom)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        public static RectTransform Stretch(Component c, float left, float top, float right, float bottom) =>
            Stretch((RectTransform)c.transform, left, top, right, bottom);

        // ---------- peças ----------

        public static Image Box(Transform parent, Color color, string name = "Painel", Sprite sprite = null)
        {
            var rt = Node(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.sprite = sprite;
            if (sprite != null) img.type = Image.Type.Sliced;
            img.raycastTarget = false;
            return img;
        }

        public static Image Rounded(Transform parent, Color color, string name = "Painel") => Box(parent, color, name, Round);

        public static Text Label(Transform parent, string text, int size, Color color, TextAnchor align = TextAnchor.MiddleLeft,
            FontStyle style = FontStyle.Normal, string name = "Texto")
        {
            var rt = Node(parent, name);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.text = text;
            return t;
        }

        public static Color ButtonColor(ButtonKind kind)
        {
            switch (kind)
            {
                case ButtonKind.Primary: return Gold;
                case ButtonKind.Ghost: return Alpha(Line, 0.45f);
                case ButtonKind.Danger: return Hex("8E2C34");
                case ButtonKind.Tab: return Alpha(Panel2, 0.9f);
                case ButtonKind.TabOn: return Hex("3A4C74");
                default: return Panel2;
            }
        }

        public static Color ButtonTextColor(ButtonKind kind) => kind == ButtonKind.Primary ? GoldDark : Ink;

        /// <summary>Botão com texto centralizado. O texto fica no primeiro filho (<see cref="TextOf"/>).</summary>
        public static Button Button(Transform parent, string text, ButtonKind kind, Action onClick, int fontSize = 20, string name = null)
        {
            var img = Box(parent, ButtonColor(kind), name ?? ("Botão " + text), kind == ButtonKind.Tab || kind == ButtonKind.TabOn ? Pill : Round);
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var colors = b.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.92f, 0.92f, 0.92f, 1f);
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.72f, 0.72f, 0.72f, 1f);
            colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.45f);
            colors.fadeDuration = 0.06f;
            b.colors = colors;
            // Sem navegação por setas: no celular só atrapalha (botão fica "selecionado" com outra cor).
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            var label = Label(img.transform, text, fontSize, ButtonTextColor(kind), TextAnchor.MiddleCenter,
                kind == ButtonKind.Primary ? FontStyle.Bold : FontStyle.Normal);
            Stretch(label, 8, 2, 8, 2);
            // Abas são estreitas: o texto pode passar um pouco da borda em vez de quebrar a palavra.
            if (kind == ButtonKind.Tab || kind == ButtonKind.TabOn) label.horizontalOverflow = HorizontalWrapMode.Overflow;
            if (onClick != null) b.onClick.AddListener(() => onClick());
            return b;
        }

        public static Text TextOf(Button b) => b.transform.childCount > 0 ? b.transform.GetChild(0).GetComponent<Text>() : null;

        /// <summary>Muda o estilo de um botão já criado (aba ligada/desligada, por exemplo).</summary>
        public static void SetKind(Button b, ButtonKind kind)
        {
            var img = b.targetGraphic as Image;
            if (img != null) img.color = ButtonColor(kind);
            var t = TextOf(b);
            if (t != null) t.color = ButtonTextColor(kind);
        }

        /// <summary>Área invisível que recebe toque (para fechar um painel ao tocar fora, por exemplo).</summary>
        public static Button Hit(Transform parent, Action onClick, string name = "Toque")
        {
            var img = Box(parent, new Color(0, 0, 0, 0), name);
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            if (onClick != null) b.onClick.AddListener(() => onClick());
            return b;
        }

        public static RawImage Raw(Transform parent, Texture tex, string name = "Imagem")
        {
            var rt = Node(parent, name);
            var img = rt.gameObject.AddComponent<RawImage>();
            img.texture = tex;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Losango dourado da Essência.</summary>
        public static Image EssenceIcon(Transform parent, float size)
        {
            var holder = Node(parent, "Ícone da Essência");
            var img = Box(holder, Gold, "Losango");
            var rt = (RectTransform)img.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size * 0.68f, size * 0.68f);
            rt.localRotation = Quaternion.Euler(0f, 0f, 45f);
            return img;
        }

        /// <summary>Chip com o saldo de Essência; devolve o texto para atualizar.</summary>
        public static Text EssenceChip(Transform parent, Anchor a, float x, float y, float w, float h)
        {
            var chip = Box(parent, Alpha(Panel2, 0.95f), "Essência", Pill);
            Place(chip, a, x, y, w, h);
            var icon = EssenceIcon(chip.transform, h * 0.6f);
            Place((RectTransform)icon.transform.parent, Anchor.Left, h * 0.35f, 0, h * 0.6f, h * 0.6f);
            var t = Label(chip.transform, "", Mathf.RoundToInt(h * 0.45f), Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
            Stretch(t, h * 1.05f, 0, 10, 0);
            return t;
        }

        /// <summary>Barra de progresso simples; devolve o preenchimento (mude a escala x de 0 a 1).</summary>
        public static RectTransform Bar(Transform parent, Color fill, out Image back)
        {
            back = Box(parent, Alpha(Color.black, 0.45f), "Barra", Pill);
            var f = Box(back.transform, fill, "Preenchimento", Pill);
            var rt = (RectTransform)f.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static void SetBar(RectTransform fill, float fraction)
        {
            fraction = Mathf.Clamp01(fraction);
            fill.anchorMax = new Vector2(fraction, 1f);
            fill.offsetMax = Vector2.zero;
        }

        /// <summary>
        /// Lista com rolagem pelo dedo. O conteúdo cresce sozinho conforme os itens: em grade (células do mesmo tamanho,
        /// quantas couberem por linha) ou em coluna (cada item com a altura do seu LayoutElement).
        /// </summary>
        public static ScrollRect Scroll(Transform parent, out RectTransform content, Vector2 gridCell, float spacing = 10f, float padding = 8f)
        {
            var view = Node(parent, "Rolagem");
            var hit = view.gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0);
            view.gameObject.AddComponent<RectMask2D>();
            var sr = view.gameObject.AddComponent<ScrollRect>();
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Elastic;
            sr.inertia = true;
            sr.decelerationRate = 0.12f;
            sr.scrollSensitivity = 40f;

            content = Node(view, "Conteúdo");
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;
            int pad = Mathf.RoundToInt(padding);
            if (gridCell != Vector2.zero)
            {
                var grid = content.gameObject.AddComponent<GridLayoutGroup>();
                grid.cellSize = gridCell;
                grid.spacing = new Vector2(spacing, spacing);
                grid.padding = new RectOffset(pad, pad, pad, pad);
                grid.childAlignment = TextAnchor.UpperCenter;
                grid.constraint = GridLayoutGroup.Constraint.Flexible;
            }
            else
            {
                var col = content.gameObject.AddComponent<VerticalLayoutGroup>();
                col.spacing = spacing;
                col.padding = new RectOffset(pad, pad, pad, pad);
                col.childControlHeight = true;
                col.childControlWidth = true;
                col.childForceExpandHeight = false;
                col.childForceExpandWidth = true;
            }
            var fit = content.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            sr.content = content;
            sr.viewport = view;
            return sr;
        }

        /// <summary>Linha de uma lista em coluna, com altura fixa.</summary>
        public static Image Row(Transform content, float height, Color color, string name = "Linha")
        {
            var img = Rounded(content, color, name);
            var le = img.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
            return img;
        }

        /// <summary>Retângulo com a inicial do nome, para avatar e ícones de habilidade até chegar a arte.</summary>
        public static Text Initial(Transform parent, string name, Color color, float size, bool pill = false)
        {
            var bg = Box(parent, color, "Inicial", pill ? Pill : Round);
            ((RectTransform)bg.transform).sizeDelta = new Vector2(size, size);
            string letter = string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1).ToUpperInvariant();
            var t = Label(bg.transform, letter, Mathf.RoundToInt(size * 0.5f), Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(t, 0, 0, 0, 0);
            return t;
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(t.GetChild(i).gameObject);
        }

        /// <summary>Cor da classe do campeão (texto e detalhes).</summary>
        public static Color ClassColor(string championClass)
        {
            switch (championClass)
            {
                case "Assassino": return Hex("B985FF");
                case "Berserker": return Hex("FF8A5B");
                case "Mago": return Hex("5FB8FF");
                default: return Muted;
            }
        }

        public static string ClassLabel(Arena.Core.Data.ChampionData c) =>
            string.IsNullOrEmpty(c.secondaryClass) ? c.championClass : c.championClass + " / " + c.secondaryClass;
    }
}
