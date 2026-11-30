using UnityEngine;

namespace Arena.Game
{
    /// <summary>
    /// Tela Editar HUD das configurações, fora da partida (Caio, 29/11). Mostra cada peça do HUD no lugar, com o nome:
    /// arrastar move; tocar numa peça escolhe e a barra do meio muda tamanho e opacidade dela; sem peça escolhida, muda
    /// a opacidade de todos os controles de uma vez. Salvar guarda no aparelho, Cancelar descarta e Voltar ao padrão
    /// volta ao esboço. Desenhada pelo HudEditorHost enquanto estiver aberta.
    /// </summary>
    public static class HudEditor
    {
        public static bool IsOpen => HudLayout.Editing;

        private static int _selected = -1;
        private static bool _dragging;
        private static GUIStyle _name, _info, _button;
        private static int _styleHeight;
        private static Texture2D _white;
        // Texto da peça escolhida: refeito só quando a escolha, o tamanho ou a opacidade mudam.
        private static string _infoText = "";
        private static int _infoKey = -2;
        private static float _infoScale = -1f, _infoAlpha = -1f;

        private static float S => Screen.height / 720f;

        public static void Open()
        {
            HudLayout.Revert();
            HudLayout.Editing = true;
            _selected = -1;
            _dragging = false;
        }

        private static void Close() => HudLayout.Editing = false;

        public static void Draw()
        {
            if (!IsOpen) return;
            EnsureStyles();
            Box(new Rect(0, 0, Screen.width, Screen.height), new Color(0.06f, 0.07f, 0.1f, 0.92f));

            for (int i = 0; i < HudLayout.Count; i++)
            {
                var e = (HudElement)i;
                var r = HudLayout.Rect(e);
                float alpha = HudLayout.Opacity(e);
                Color fill = HudLayout.IsControl(e) ? new Color(1f, 1f, 1f, 0.3f * alpha) : new Color(0.4f, 0.6f, 0.9f, 0.35f * alpha);
                if (HudLayout.IsControl(e)) Circle(r, fill);
                else Box(r, fill);
                bool selected = i == _selected;
                Outline(r, selected ? new Color(1f, 0.85f, 0.3f, 1f) : new Color(1f, 1f, 1f, 0.6f), selected ? 3f * S : 1.5f * S);
                GUI.Label(r, HudLayout.NameOf(e), _name);
            }

            float w = 640 * S, h = 150 * S;
            var bar = new Rect(Screen.width * 0.5f - w * 0.5f, Screen.height * 0.36f - h * 0.5f, w, h);
            Box(bar, new Color(0.05f, 0.05f, 0.1f, 0.95f));
            float pad = 10 * S, bh = 40 * S, bw = (w - 5 * pad) / 4f;
            bool hasSelection = _selected >= 0;
            var sel = (HudElement)Mathf.Max(0, _selected);
            GUI.Label(new Rect(bar.x + pad, bar.y + 6 * S, w - 2 * pad, 30 * S), Info(hasSelection, sel), _info);
            float y1 = bar.y + 40 * S, y2 = y1 + bh + pad;
            if (hasSelection)
            {
                if (GUI.Button(new Rect(bar.x + pad, y1, bw, bh), "Tamanho −", _button)) HudLayout.Resize(sel, -0.1f);
                if (GUI.Button(new Rect(bar.x + 2 * pad + bw, y1, bw, bh), "Tamanho +", _button)) HudLayout.Resize(sel, 0.1f);
                if (GUI.Button(new Rect(bar.x + 3 * pad + 2 * bw, y1, bw, bh), "Opacidade −", _button)) HudLayout.ChangeOpacity(sel, -0.1f);
                if (GUI.Button(new Rect(bar.x + 4 * pad + 3 * bw, y1, bw, bh), "Opacidade +", _button)) HudLayout.ChangeOpacity(sel, 0.1f);
            }
            else
            {
                float half = (w - 3 * pad) / 2f;
                if (GUI.Button(new Rect(bar.x + pad, y1, half, bh), "Controles mais transparentes", _button)) HudLayout.ChangeControlsOpacity(-0.1f);
                if (GUI.Button(new Rect(bar.x + 2 * pad + half, y1, half, bh), "Controles mais visíveis", _button)) HudLayout.ChangeControlsOpacity(0.1f);
            }
            float third = (w - 4 * pad) / 3f;
            if (GUI.Button(new Rect(bar.x + pad, y2, third, bh), "Voltar ao padrão", _button))
            {
                HudLayout.ResetToDefault();
                _selected = -1;
            }
            if (GUI.Button(new Rect(bar.x + 2 * pad + third, y2, third, bh), "Cancelar", _button))
            {
                HudLayout.Revert();
                Close();
                return;
            }
            if (GUI.Button(new Rect(bar.x + 3 * pad + 2 * third, y2, third, bh), "Salvar", _button))
            {
                HudLayout.Save();
                Close();
                return;
            }

            // Toque e arraste nas peças (os botões acima já pegaram os toques deles).
            var ev = Event.current;
            if (ev.type == EventType.MouseDown && !bar.Contains(ev.mousePosition))
            {
                _selected = -1;
                // Da última para a primeira: os botões pequenos ganham das peças grandes.
                for (int i = HudLayout.Count - 1; i >= 0; i--)
                {
                    if (!HudLayout.Rect((HudElement)i).Contains(ev.mousePosition)) continue;
                    _selected = i;
                    break;
                }
                _dragging = _selected >= 0;
                ev.Use();
            }
            else if (ev.type == EventType.MouseDrag && _dragging && _selected >= 0)
            {
                HudLayout.Move((HudElement)_selected, ev.delta);
                ev.Use();
            }
            else if (ev.type == EventType.MouseUp)
            {
                _dragging = false;
            }
        }

        private static string Info(bool hasSelection, HudElement sel)
        {
            int key = hasSelection ? (int)sel : -1;
            float scale = hasSelection ? HudLayout.ScaleOf(sel) : 0f, alpha = hasSelection ? HudLayout.Opacity(sel) : 0f;
            if (key == _infoKey && scale == _infoScale && alpha == _infoAlpha) return _infoText;
            _infoKey = key;
            _infoScale = scale;
            _infoAlpha = alpha;
            _infoText = hasSelection
                ? HudLayout.NameOf(sel) + "  ·  tamanho " + Mathf.RoundToInt(scale * 100f) + "%  ·  opacidade " + Mathf.RoundToInt(alpha * 100f) + "%"
                : "Arraste uma peça para mover. Toque nela para mudar tamanho e opacidade.";
            return _infoText;
        }

        private static void EnsureStyles()
        {
            if (_name != null && _styleHeight == Screen.height) return;
            _styleHeight = Screen.height;
            _white = Texture2D.whiteTexture;
            _name = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(14 * S), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            _name.normal.textColor = Color.white;
            _info = new GUIStyle(_name) { fontSize = Mathf.RoundToInt(15 * S), fontStyle = FontStyle.Normal };
            _button = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(16 * S), wordWrap = true };
        }

        private static void Box(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, _white);
            GUI.color = old;
        }

        private static void Circle(Rect r, Color c)
        {
            // Sem textura de círculo no protótipo: o quadrado arredondado da skin basta, como no HUD.
            var old = GUI.color;
            GUI.color = c;
            GUI.Box(r, GUIContent.none);
            GUI.color = old;
        }

        private static void Outline(Rect r, Color color, float t)
        {
            Box(new Rect(r.x, r.y, r.width, t), color);
            Box(new Rect(r.x, r.yMax - t, r.width, t), color);
            Box(new Rect(r.x, r.y, t, r.height), color);
            Box(new Rect(r.xMax - t, r.y, t, r.height), color);
        }
    }

    /// <summary>
    /// Desenha o Editar HUD (OnGUI) só enquanto ele está aberto. Fora disso fica desligado: a Unity não chama OnGUI de
    /// componente desligado, então nenhum OnGUI roda durante a partida.
    /// </summary>
    public sealed class HudEditorHost : MonoBehaviour
    {
        private static HudEditorHost _instance;

        public static void Show()
        {
            if (_instance == null) _instance = new GameObject("Editar HUD").AddComponent<HudEditorHost>();
            _instance.enabled = true;
        }

        private void Update()
        {
            if (!HudEditor.IsOpen) enabled = false;
        }

        private void OnGUI()
        {
            if (HudEditor.IsOpen) HudEditor.Draw();
        }
    }
}
