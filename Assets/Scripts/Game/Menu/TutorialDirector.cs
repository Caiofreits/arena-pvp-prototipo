using Arena.Core;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>
    /// Treino da primeira vez (Caio, 29/11): 1x1 com passos curtos no alto da tela. Mover, atacar um mob, usar as duas
    /// habilidades, abrir um baú e derrotar o bot de treino, que fica parado na base dele até o último passo.
    /// "Pular treino" encerra a qualquer momento. Não conta no histórico nem dá Essência.
    /// </summary>
    public sealed class TutorialDirector : MonoBehaviour
    {
        private enum Step { Move, Attack, Abilities, Chest, Fight, Done }

        private static readonly string[] Titles =
        {
            "1/5 · Mova-se",
            "2/5 · Ataque básico",
            "3/5 · Habilidades",
            "4/5 · Baú de compras",
            "5/5 · Luta",
            "Treino concluído!",
        };

        private static readonly string[] Texts =
        {
            "Arraste o analógico embaixo à esquerda (ou WASD) para andar alguns metros.",
            "Chegue perto de um mob e segure o botão de ataque (ou J). Mobs dão gold e experiência.",
            "Use a Hab 1 e a Hab 2 (ou K e L). Toque rápido mira sozinho; arrastar o botão mira à mão.",
            "Vá até um baú e toque nele (ou E) para abrir a loja. Os guardas atacam quem compra.",
            "O bot de treino saiu da base vermelha. Derrote-o uma vez!",
            "Você já sabe o básico. As partidas de verdade estão na tela inicial.",
        };

        private const float MoveDistance = 5f;

        private Champion _player;
        private MatchManager _match;
        private SimpleBot _enemyBot;
        private Vector3 _start;
        private Step _step;
        private bool _usedFirst, _usedSecond;
        private GUIStyle _title, _text, _button;
        private Texture2D _white;

        public void Begin(Champion player, MatchManager match)
        {
            _player = player;
            _match = match;
            _start = player.transform.position;
            foreach (var c in match.Champions)
            {
                if (c.Team == player.Team) continue;
                _enemyBot = c.GetComponent<SimpleBot>();
                if (_enemyBot != null) _enemyBot.enabled = false;
            }
            _step = Step.Move;
        }

        private void Update()
        {
            if (_player == null || _match == null || _match.State == null) return;
            if (_match.State.Phase == MatchPhase.Ended && _step != Step.Done)
            {
                _step = Step.Done;
                return;
            }
            switch (_step)
            {
                case Step.Move:
                    if (Combat.FlatDistance(_player.transform.position, _start) >= MoveDistance) Next();
                    break;
                case Step.Attack:
                    if (_player.BasicCooldownLeft > 0f) Next();
                    break;
                case Step.Abilities:
                    if (_player.CooldownLeft[0] > 0f) _usedFirst = true;
                    if (_player.CooldownLeft[1] > 0f) _usedSecond = true;
                    if (_usedFirst && _usedSecond) Next();
                    break;
                case Step.Chest:
                    if (PlayerControls.LocalOpenShop != null) Next();
                    break;
                case Step.Fight:
                    if (_player.Kills > 0) Next();
                    break;
            }
        }

        private void Next()
        {
            _step++;
            // O bot só entra na luta no último passo.
            if (_step == Step.Fight && _enemyBot != null) _enemyBot.enabled = true;
        }

        private void Finish()
        {
            AccountStore.Current.tutorialDone = true;
            AccountStore.Save();
            PrototypeBootstrap.Setup = MatchSetup.For(MatchMode.Duelo1x1);
            if (MenuController.Instance != null) MenuController.Instance.LeaveMatch(false);
        }

        private void EnsureStyles()
        {
            if (_title != null) return;
            float s = Screen.height / 720f;
            _white = Texture2D.whiteTexture;
            _title = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(22 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperLeft };
            _title.normal.textColor = new Color(0.94f, 0.68f, 0.24f);
            _text = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(17 * s), wordWrap = true, alignment = TextAnchor.UpperLeft };
            _text.normal.textColor = Color.white;
            _button = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(16 * s), fontStyle = FontStyle.Bold };
        }

        private void OnGUI()
        {
            if (_player == null) return;
            EnsureStyles();
            float s = Screen.height / 720f;
            int i = (int)_step;
            bool done = _step == Step.Done;
            float w = 560 * s, h = (done ? 150 : 112) * s;
            var rect = new Rect(Screen.width / 2f - w / 2f, (done ? 260 : 96) * s, w, h);
            var old = GUI.color;
            GUI.color = new Color(0.05f, 0.07f, 0.11f, 0.86f);
            GUI.DrawTexture(rect, _white);
            GUI.color = old;
            GUI.Label(new Rect(rect.x + 16 * s, rect.y + 10 * s, w - 170 * s, 30 * s), Titles[i], _title);
            GUI.Label(new Rect(rect.x + 16 * s, rect.y + 42 * s, w - (done ? 32 : 170) * s, 64 * s), Texts[i], _text);
            if (done)
            {
                Time.timeScale = 0f;
                if (GUI.Button(new Rect(rect.center.x - 130 * s, rect.yMax - 52 * s, 260 * s, 42 * s), "Ir para a tela inicial", _button)) Finish();
            }
            else if (GUI.Button(new Rect(rect.xMax - 146 * s, rect.y + 12 * s, 132 * s, 38 * s), "Pular treino", _button))
            {
                Finish();
            }
        }
    }
}
