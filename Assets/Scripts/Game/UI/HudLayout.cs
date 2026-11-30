using System.Globalization;
using System.Text;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>Partes do HUD da partida que o jogador pode mover, aumentar ou diminuir e deixar mais ou menos transparentes.</summary>
    public enum HudElement
    {
        Feed,
        TopBar,
        Comms,
        Minimap,
        Team,
        Joystick,
        Portrait,
        Vitals,
        Items,
        Attack,
        Ability1,
        Ability2,
        Special,
        Flask,
        Interact,
        SwitchTarget,
    }

    /// <summary>
    /// Posição, tamanho e opacidade de cada parte do HUD (Caio, 29/11).
    /// O padrão segue o esboço do Caio: avisos de abates e o placar (A/M/A, tempo, abates dos times) no topo, botões de
    /// Visão livre, MIC, Áudio de equipe e Chat ao lado do minimapa no canto superior direito, retratos da equipe na
    /// coluna da esquerda, analógico embaixo à esquerda, seu campeão e a barra de vida e atributos embaixo no centro,
    /// Hab 1, Hab 2 e Especial em arco à direita, o ataque básico no espaço livre embaixo de Hab 2 e Especial e, colado
    /// nele, o botão pequeno Trocar alvo.
    /// Cada jogador pode mudar tudo isso em Editar HUD, nas configurações fora da partida; a escolha fica salva no
    /// aparelho (PlayerPrefs).
    /// As medidas são em pixels de referência de uma tela de 720 de altura, presas a um canto ou ao centro da tela.
    /// </summary>
    public static class HudLayout
    {
        public const int Count = (int)HudElement.SwitchTarget + 1;
        public const float MinScale = 0.6f, MaxScale = 1.6f;
        public const float MinOpacity = 0.2f, MaxOpacity = 1f;
        private const string PrefsKey = "arena.hud.layout.v1";

        private struct Def
        {
            public string Name;
            /// <summary>Ponto da tela onde a peça se prende (0 a 1, origem no canto superior esquerdo).</summary>
            public Vector2 Anchor;
            /// <summary>Centro da peça em relação à âncora, em pixels de referência.</summary>
            public Vector2 Offset;
            public Vector2 Size;
            /// <summary>Opacidade inicial (os controles começam um pouco transparentes).</summary>
            public float Opacity;
        }

        private static readonly Vector2 TopLeft = new Vector2(0f, 0f), TopCenter = new Vector2(0.5f, 0f), TopRight = new Vector2(1f, 0f);
        private static readonly Vector2 BottomLeft = new Vector2(0f, 1f), BottomCenter = new Vector2(0.5f, 1f), BottomRight = new Vector2(1f, 1f);

        private static readonly Def[] Defaults =
        {
            new Def { Name = "Avisos de abates", Anchor = TopCenter, Offset = new Vector2(-405f, 50f), Size = new Vector2(440f, 84f), Opacity = 1f },
            new Def { Name = "Placar", Anchor = TopCenter, Offset = new Vector2(0f, 30f), Size = new Vector2(340f, 44f), Opacity = 1f },
            new Def { Name = "Visão, voz e chat", Anchor = TopRight, Offset = new Vector2(-341f, 96f), Size = new Vector2(170f, 168f), Opacity = 0.9f },
            new Def { Name = "Minimapa", Anchor = TopRight, Offset = new Vector2(-127f, 70f), Size = new Vector2(230f, 115f), Opacity = 1f },
            new Def { Name = "Equipe", Anchor = TopLeft, Offset = new Vector2(42f, 288f), Size = new Vector2(64f, 300f), Opacity = 1f },
            new Def { Name = "Analógico", Anchor = BottomLeft, Offset = new Vector2(200f, -190f), Size = new Vector2(180f, 180f), Opacity = 0.7f },
            new Def { Name = "Seu campeão", Anchor = BottomCenter, Offset = new Vector2(-300f, -56f), Size = new Vector2(84f, 84f), Opacity = 1f },
            new Def { Name = "Vida e atributos", Anchor = BottomCenter, Offset = new Vector2(0f, -46f), Size = new Vector2(480f, 64f), Opacity = 1f },
            new Def { Name = "Itens e gold", Anchor = BottomCenter, Offset = new Vector2(0f, -110f), Size = new Vector2(400f, 40f), Opacity = 1f },
            new Def { Name = "Ataque básico", Anchor = BottomRight, Offset = new Vector2(-150f, -140f), Size = new Vector2(150f, 150f), Opacity = 0.7f },
            new Def { Name = "Hab 1", Anchor = BottomRight, Offset = new Vector2(-330f, -120f), Size = new Vector2(104f, 104f), Opacity = 0.7f },
            new Def { Name = "Hab 2", Anchor = BottomRight, Offset = new Vector2(-292f, -258f), Size = new Vector2(104f, 104f), Opacity = 0.7f },
            new Def { Name = "Especial", Anchor = BottomRight, Offset = new Vector2(-160f, -312f), Size = new Vector2(104f, 104f), Opacity = 0.7f },
            new Def { Name = "Frasco", Anchor = BottomRight, Offset = new Vector2(-50f, -250f), Size = new Vector2(76f, 76f), Opacity = 0.7f },
            new Def { Name = "Abrir baú", Anchor = BottomRight, Offset = new Vector2(-470f, -230f), Size = new Vector2(100f, 100f), Opacity = 0.8f },
            new Def { Name = "Trocar alvo", Anchor = BottomRight, Offset = new Vector2(-46f, -48f), Size = new Vector2(64f, 64f), Opacity = 0.7f },
        };

        // Ajustes do jogador por cima do padrão.
        private static readonly Vector2[] Moved = new Vector2[Count];
        private static readonly float[] Scale = new float[Count];
        private static readonly float[] Alpha = new float[Count];
        private static bool _loaded;

        /// <summary>
        /// Sobe a cada mudança de posição, tamanho ou opacidade (e ao carregar). O HUD em Canvas só refaz o layout quando
        /// este número ou a resolução mudam, em vez de recalcular tudo a cada quadro.
        /// </summary>
        public static int Version { get; private set; }

        /// <summary>Tela Editar HUD aberta (só nas configurações, fora da partida): cada peça pode ser arrastada.</summary>
        public static bool Editing;

        private static float S => Screen.height / 720f;

        public static string NameOf(HudElement e) => Defaults[(int)e].Name;

        /// <summary>Área da peça na tela, em coordenadas do GUI (origem no canto superior esquerdo). Sem alocação.</summary>
        public static Rect Rect(HudElement e)
        {
            EnsureLoaded();
            int i = (int)e;
            var d = Defaults[i];
            float s = S;
            float w = d.Size.x * Scale[i] * s, h = d.Size.y * Scale[i] * s;
            float cx = d.Anchor.x * Screen.width + (d.Offset.x + Moved[i].x) * s;
            float cy = d.Anchor.y * Screen.height + (d.Offset.y + Moved[i].y) * s;
            // Nunca sai da tela, nem depois de girar o aparelho ou trocar de resolução.
            cx = Mathf.Clamp(cx, w * 0.5f, Mathf.Max(w * 0.5f, Screen.width - w * 0.5f));
            cy = Mathf.Clamp(cy, h * 0.5f, Mathf.Max(h * 0.5f, Screen.height - h * 0.5f));
            return new Rect(cx - w * 0.5f, cy - h * 0.5f, w, h);
        }

        /// <summary>Centro em pixels com origem no canto inferior esquerdo (o mesmo sistema dos toques).</summary>
        public static Vector2 ScreenCenter(HudElement e)
        {
            var r = Rect(e);
            return new Vector2(r.center.x, Screen.height - r.center.y);
        }

        public static float ScaleOf(HudElement e)
        {
            EnsureLoaded();
            return Scale[(int)e];
        }

        public static float Opacity(HudElement e)
        {
            EnsureLoaded();
            return Alpha[(int)e];
        }

        /// <summary>Peças que recebem toque (placar, botões de voz e chat, painel de vida e itens): toque nelas não vira analógico.</summary>
        public static bool BlocksTouch(Vector2 gui)
        {
            return Rect(HudElement.TopBar).Contains(gui) || Rect(HudElement.Comms).Contains(gui) ||
                   Rect(HudElement.Vitals).Contains(gui) || Rect(HudElement.Items).Contains(gui) ||
                   Rect(HudElement.Portrait).Contains(gui);
        }

        /// <summary>Arrasta a peça (delta em pixels da tela).</summary>
        public static void Move(HudElement e, Vector2 screenDelta)
        {
            EnsureLoaded();
            Version++;
            Moved[(int)e] += screenDelta / S;
            // Guarda já o valor que ficou dentro da tela, para a peça não "grudar" fora ao arrastar de volta.
            var r = Rect(e);
            var d = Defaults[(int)e];
            Moved[(int)e] = new Vector2(
                (r.center.x - d.Anchor.x * Screen.width) / S - d.Offset.x,
                (r.center.y - d.Anchor.y * Screen.height) / S - d.Offset.y);
        }

        public static void Resize(HudElement e, float step)
        {
            EnsureLoaded();
            Version++;
            Scale[(int)e] = Mathf.Clamp(Mathf.Round((Scale[(int)e] + step) * 10f) / 10f, MinScale, MaxScale);
        }

        public static void ChangeOpacity(HudElement e, float step)
        {
            EnsureLoaded();
            Version++;
            Alpha[(int)e] = Mathf.Clamp(Mathf.Round((Alpha[(int)e] + step) * 10f) / 10f, MinOpacity, MaxOpacity);
        }

        /// <summary>Muda a opacidade de todos os controles de toque de uma vez (analógico e botões).</summary>
        public static void ChangeControlsOpacity(float step)
        {
            for (int i = (int)HudElement.Joystick; i < Count; i++)
                if (IsControl((HudElement)i)) ChangeOpacity((HudElement)i, step);
        }

        public static bool IsControl(HudElement e)
        {
            return e == HudElement.Joystick || e == HudElement.Attack || e == HudElement.Ability1 || e == HudElement.Ability2 ||
                   e == HudElement.Special || e == HudElement.Flask || e == HudElement.Interact || e == HudElement.SwitchTarget;
        }

        /// <summary>Volta tudo ao esboço padrão (só fica salvo ao tocar em Salvar).</summary>
        public static void ResetToDefault()
        {
            _loaded = true;
            Version++;
            for (int i = 0; i < Count; i++)
            {
                Moved[i] = Vector2.zero;
                Scale[i] = 1f;
                Alpha[i] = Defaults[i].Opacity;
            }
        }

        /// <summary>Descarta o que não foi salvo.</summary>
        public static void Revert()
        {
            _loaded = false;
            EnsureLoaded();
        }

        public static void Save()
        {
            EnsureLoaded();
            var sb = new StringBuilder();
            var inv = CultureInfo.InvariantCulture;
            for (int i = 0; i < Count; i++)
            {
                if (i > 0) sb.Append(';');
                sb.Append(Moved[i].x.ToString("0.#", inv)).Append('|').Append(Moved[i].y.ToString("0.#", inv)).Append('|')
                  .Append(Scale[i].ToString("0.##", inv)).Append('|').Append(Alpha[i].ToString("0.##", inv));
            }
            PlayerPrefs.SetString(PrefsKey, sb.ToString());
            PlayerPrefs.Save();
        }

        private static void EnsureLoaded()
        {
            if (_loaded) return;
            ResetToDefault();
            string saved = PlayerPrefs.GetString(PrefsKey, "");
            if (string.IsNullOrEmpty(saved)) return;
            var inv = CultureInfo.InvariantCulture;
            string[] parts = saved.Split(';');
            for (int i = 0; i < Count && i < parts.Length; i++)
            {
                string[] v = parts[i].Split('|');
                if (v.Length < 4) continue;
                if (!float.TryParse(v[0], NumberStyles.Float, inv, out float x) ||
                    !float.TryParse(v[1], NumberStyles.Float, inv, out float y) ||
                    !float.TryParse(v[2], NumberStyles.Float, inv, out float s) ||
                    !float.TryParse(v[3], NumberStyles.Float, inv, out float a)) continue;
                Moved[i] = new Vector2(x, y);
                Scale[i] = Mathf.Clamp(s, MinScale, MaxScale);
                Alpha[i] = Mathf.Clamp(a, MinOpacity, MaxOpacity);
            }
        }
    }
}
