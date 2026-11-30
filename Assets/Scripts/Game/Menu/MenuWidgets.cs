using System;
using Arena.Core;
using Arena.Core.Data;
using UnityEngine;
using UnityEngine.UI;

namespace Arena.Game
{
    /// <summary>Peças maiores usadas por várias telas: campo de texto, controle deslizante, cartão de campeão e textos.</summary>
    public static class MenuWidgets
    {
        /// <summary>Campo de texto de uma linha (no celular abre o teclado do aparelho).</summary>
        public static InputField Field(Transform parent, string value, string placeholder, int limit, Action<string> onEnd, int fontSize = 22)
        {
            var bg = MenuKit.Rounded(parent, MenuKit.Alpha(Color.black, 0.35f), "Campo");
            bg.raycastTarget = true;
            var text = MenuKit.Label(bg.transform, "", fontSize, MenuKit.Ink, TextAnchor.MiddleLeft);
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            MenuKit.Stretch(text, 14, 4, 14, 4);
            var hint = MenuKit.Label(bg.transform, placeholder, fontSize, MenuKit.Alpha(MenuKit.Muted, 0.7f), TextAnchor.MiddleLeft, FontStyle.Italic, "Dica");
            MenuKit.Stretch(hint, 14, 4, 14, 4);
            var field = bg.gameObject.AddComponent<InputField>();
            field.targetGraphic = bg;
            field.textComponent = text;
            field.placeholder = hint;
            field.characterLimit = limit;
            field.lineType = InputField.LineType.SingleLine;
            field.navigation = new Navigation { mode = Navigation.Mode.None };
            field.text = value;
            if (onEnd != null) field.onEndEdit.AddListener(v => onEnd(v));
            return field;
        }

        /// <summary>Controle deslizante de 0 a 1.</summary>
        public static Slider Slider(Transform parent, float value, Action<float> onChange)
        {
            var root = MenuKit.Node(parent, "Deslizante");
            var back = MenuKit.Box(root, MenuKit.Alpha(Color.black, 0.45f), "Trilho", MenuKit.Pill);
            var backRt = (RectTransform)back.transform;
            backRt.anchorMin = new Vector2(0f, 0.35f);
            backRt.anchorMax = new Vector2(1f, 0.65f);
            backRt.offsetMin = backRt.offsetMax = Vector2.zero;

            var fillArea = MenuKit.Node(root, "Área do preenchimento");
            fillArea.anchorMin = new Vector2(0f, 0.35f);
            fillArea.anchorMax = new Vector2(1f, 0.65f);
            fillArea.offsetMin = new Vector2(4f, 0f);
            fillArea.offsetMax = new Vector2(-14f, 0f);
            var fill = MenuKit.Box(fillArea, MenuKit.Gold, "Preenchimento", MenuKit.Pill);
            var fillRt = (RectTransform)fill.transform;
            fillRt.sizeDelta = new Vector2(10f, 0f);

            var handleArea = MenuKit.Node(root, "Área do botão");
            handleArea.anchorMin = Vector2.zero;
            handleArea.anchorMax = Vector2.one;
            handleArea.offsetMin = new Vector2(14f, 0f);
            handleArea.offsetMax = new Vector2(-14f, 0f);
            var handle = MenuKit.Box(handleArea, MenuKit.Ink, "Botão", MenuKit.Pill);
            handle.raycastTarget = true;
            var handleRt = (RectTransform)handle.transform;
            handleRt.sizeDelta = new Vector2(30f, 0f);

            var s = root.gameObject.AddComponent<Slider>();
            s.fillRect = fillRt;
            s.handleRect = handleRt;
            s.targetGraphic = handle;
            s.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            s.minValue = 0f;
            s.maxValue = 1f;
            s.navigation = new Navigation { mode = Navigation.Mode.None };
            s.value = value;
            if (onChange != null) s.onValueChanged.AddListener(v => onChange(v));
            return s;
        }

        /// <summary>Número com vírgula decimal ("1,5").</summary>
        public static string Num(float v)
        {
            float r = Mathf.Round(v * 10f) / 10f;
            if (Mathf.Approximately(r, Mathf.Round(r))) return Mathf.RoundToInt(r).ToString();
            return r.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');
        }

        public static string Thousands(int v) => v.ToString("N0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', '.');

        /// <summary>Linha de detalhe de uma habilidade para a apresentação: "Recarga 6 s · alcance 9 m".</summary>
        public static string AbilityStats(AbilityData a)
        {
            if (a == null) return "";
            var parts = new System.Text.StringBuilder();
            if (a.cooldown > 0f) parts.Append("Recarga ").Append(Num(a.cooldown)).Append(" s");
            if (a.range > 0f) parts.Append(parts.Length > 0 ? " · " : "").Append("alcance ").Append(Num(a.range)).Append(" m");
            if (a.baseDamage > 0f) parts.Append(parts.Length > 0 ? " · " : "").Append("dano ").Append(Num(a.baseDamage));
            return parts.ToString();
        }

        public static string SpecialKind(AbilityData a)
        {
            if (a == null || string.IsNullOrEmpty(a.specialKind)) return "Dano";
            switch (a.specialKind)
            {
                case "Control": return "Controle";
                case "Support": return "Suporte";
                default: return "Dano";
            }
        }

        public static string BasicStats(BasicAttackData b)
        {
            if (b == null) return "";
            return "Dano " + Num(b.damage) + " · a cada " + Num(b.interval) + " s · alcance " + Num(b.range) + " m";
        }

        /// <summary>Cor de uma habilidade (a do efeito visual, senão a do campeão), para o ícone provisório.</summary>
        public static Color AbilityColor(VfxData vfx, ChampionData owner)
        {
            if (vfx != null && !string.IsNullOrEmpty(vfx.color)) return Prims.Hex(vfx.color, MenuKit.Muted);
            return owner != null ? Prims.Hex(owner.color, MenuKit.Muted) : MenuKit.Muted;
        }

        public static string OutcomeName(MatchOutcome o)
        {
            switch (o)
            {
                case MatchOutcome.Vitoria: return "Vitória";
                case MatchOutcome.Empate: return "Empate";
                case MatchOutcome.Derrota: return "Derrota";
                default: return "Desistência";
            }
        }

        public static Color OutcomeColor(MatchOutcome o) =>
            o == MatchOutcome.Vitoria ? MenuKit.Green : o == MatchOutcome.Empate ? MenuKit.Muted : MenuKit.Red;

        public static Color TierColor(RankTier tier)
        {
            switch (tier)
            {
                case RankTier.Bronze: return MenuKit.Hex("B07A4A");
                case RankTier.Prata: return MenuKit.Hex("BFC7D5");
                case RankTier.Ouro: return MenuKit.Hex("F0C04A");
                case RankTier.Platina: return MenuKit.Hex("5ED6C8");
                case RankTier.Diamante: return MenuKit.Hex("7FB2FF");
                default: return MenuKit.Hex("D27CFF");
            }
        }

        /// <summary>Nome do modo para os botões: "Casual · 3x3", "Ranqueada · 1x1", "Personalizada".</summary>
        public static string ModeText(QueueKind queue, MatchSetup setup)
        {
            if (queue == QueueKind.Personalizada) return "Personalizada";
            string size = setup.PlayersPerTeam + "x" + setup.PlayersPerTeam;
            return AccountStore.QueueName(queue) + " · " + size;
        }

        /// <summary>Retrato do campeão com moldura (a textura fica pronta um quadro depois de pedida).</summary>
        public static RawImage Portrait(Transform parent, ChampionData c, string name = "Retrato")
        {
            var frame = MenuKit.Rounded(parent, MenuKit.Stage, name);
            var raw = MenuKit.Raw(frame.transform, ChampionPortraits.Get(c), "Rosto");
            // Sem campeão, a moldura fica vazia (uma RawImage sem textura apareceria branca).
            raw.enabled = c != null;
            MenuKit.Stretch(raw, 3, 3, 3, 3);
            return raw;
        }
    }
}
