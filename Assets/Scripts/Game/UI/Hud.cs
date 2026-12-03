using System.Collections.Generic;
using System.Text;
using Arena.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ARENA_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

namespace Arena.Game
{
    /// <summary>
    /// HUD da partida em Canvas (uGUI), no layout do esboço do Caio (29/11): avisos e placar no topo, minimapa no canto
    /// superior direito com Visão livre, MIC, Áudio de equipe e Chat ao lado, retratos da equipe à esquerda, analógico
    /// embaixo à esquerda, seu campeão com vida, atributos e itens embaixo no centro e os botões de ataque à direita.
    /// Onde fica cada peça, o tamanho e a opacidade vêm do HudLayout, que o jogador muda em Editar HUD, nas
    /// configurações fora da partida.
    /// Desempenho (30/11): antes era OnGUI, que roda várias vezes por quadro e redesenha tudo sempre. Agora as peças
    /// são montadas uma vez; o layout só é refeito quando a resolução ou o Editar HUD mudam; textos são remontados no
    /// máximo 4 vezes por segundo e só trocam quando o valor muda; as partes que mexem a cada quadro (vida, botões,
    /// analógico, avisos) ficam em Canvas próprios para não refazer o resto.
    /// Os toques continuam com o PlayerControls: o HUD só informa as áreas que bloqueiam toque (loja, placar, janelas).
    /// A arte final fica para depois do protótipo (GDD, Perguntas abertas: Interface).
    /// </summary>
    public sealed class Hud : MonoBehaviour
    {
        public Champion Player;
        public PlayerControls Controls;

        /// <summary>Camada do minimapa (o Minimap monta as peças dele aqui, abaixo das janelas).</summary>
        public RectTransform MinimapLayer { get; private set; }

        private Canvas _canvas;
        private RectTransform _content, _alwaysLayer, _playLayer, _controlsLayer, _popupLayer, _shopLayer, _scoreLayer, _endLayer;
        private bool _visible = true, _endedLayout;

        /// <summary>Escala do HUD: tela de referência com 720 de altura, como no layout.</summary>
        private float S => Screen.height / 720f;

        // Textos com o tamanho de referência (refeitos quando a resolução muda).
        private readonly List<Text> _texts = new List<Text>(128);
        private readonly List<int> _textSizes = new List<int>(128);

        // Peças presas ao HudLayout (posição, tamanho e opacidade).
        private readonly RectTransform[] _groups = new RectTransform[HudLayout.Count];
        private readonly CanvasGroup[] _groupAlpha = new CanvasGroup[HudLayout.Count];
        private int _layoutVersion = -1, _layoutWidth, _layoutHeight;

        private static Sprite _circle;

        // ---------- montagem ----------

        private void Awake()
        {
            EnsureEventSystem();
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // Abaixo das telas fora da partida (fim de partida, sortingOrder 10).
            _canvas.sortingOrder = 5;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            // Medidas em pixels da tela: o HudLayout já escala tudo pela altura (S).
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = 1f;
            gameObject.AddComponent<GraphicRaycaster>();

            var root = (RectTransform)transform;
            _content = MenuKit.Stretch(MenuKit.Node(root, "Conteúdo"), 0, 0, 0, 0);
            _alwaysLayer = Layer("Sempre", false, false);
            _playLayer = Layer("Partida", true, true);
            MinimapLayer = Layer("Minimapa", false, false);
            _controlsLayer = Layer("Controles", true, false);
            _popupLayer = Layer("Janelas", false, false);
            _shopLayer = Layer("Loja", false, false);
            _scoreLayer = Layer("Placar", false, false);
            _endLayer = Layer("Fim", false, false);

            BuildSeatBanner();
            BuildFeed();
            BuildTop();
            BuildTeam();
            BuildPortrait();
            BuildVitals();
            BuildItems();
            BuildComms();
            BuildRespawn();
            BuildControls();
            BuildStatsPopup();
            BuildItemPopup();
            BuildChat();
            BuildShop();
            BuildScoreboard();
            _endLayer.gameObject.SetActive(false);
        }

        private static void EnsureEventSystem()
        {
            if (FindFirstObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem").AddComponent<EventSystem>();
#if ARENA_INPUT_SYSTEM
            es.gameObject.AddComponent<InputSystemUIInputModule>();
#else
            es.gameObject.AddComponent<StandaloneInputModule>();
#endif
        }

        /// <summary>Camada cheia; com <paramref name="ownCanvas"/>, as mudanças dela não refazem o resto do HUD.</summary>
        private RectTransform Layer(string name, bool ownCanvas, bool raycast)
        {
            var rt = MenuKit.Stretch(MenuKit.Node(_content, name), 0, 0, 0, 0);
            if (ownCanvas) SubCanvas(rt, raycast);
            return rt;
        }

        private static void SubCanvas(RectTransform rt, bool raycast)
        {
            rt.gameObject.AddComponent<Canvas>();
            if (raycast) rt.gameObject.AddComponent<GraphicRaycaster>();
        }

        private RectTransform Group(Transform parent, HudElement e, string name)
        {
            var rt = MenuKit.Node(parent, name);
            _groups[(int)e] = rt;
            _groupAlpha[(int)e] = rt.gameObject.AddComponent<CanvasGroup>();
            return rt;
        }

        private Text Label(Transform parent, int size, TextAnchor align, FontStyle style = FontStyle.Normal, bool wrap = true,
            Color? color = null, string name = "Texto")
        {
            var t = MenuKit.Label(parent, "", size, color ?? Color.white, align, style, name);
            t.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            _texts.Add(t);
            _textSizes.Add(size);
            return t;
        }

        private static Image Box(Transform parent, Color color, string name = "Caixa") => MenuKit.Box(parent, color, name);

        private static Image Circle(Transform parent, Color color, string name = "Círculo")
        {
            if (_circle == null) _circle = MakeCircle(128);
            var img = MenuKit.Box(parent, color, name);
            img.sprite = _circle;
            img.type = Image.Type.Simple;
            return img;
        }

        private static RawImage Raw(Transform parent, string name = "Imagem") => MenuKit.Raw(parent, null, name);

        private static Button Hit(Transform parent, System.Action onClick) => MenuKit.Hit(parent, onClick);

        private Button TextButton(Transform parent, string text, System.Action onClick, int size = 16, ButtonKind kind = ButtonKind.Normal)
        {
            var b = MenuKit.Button(parent, text, kind, onClick, size);
            var t = MenuKit.TextOf(b);
            if (t != null)
            {
                MenuKit.Stretch(t, 4, 2, 4, 2);
                _texts.Add(t);
                _textSizes.Add(size);
            }
            return b;
        }

        /// <summary>Posição em pixels a partir do canto superior esquerdo do pai (como os Rect do layout).</summary>
        private static RectTransform Put(Component c, float x, float y, float w, float h)
        {
            var rt = (RectTransform)c.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(Mathf.Max(0f, w), Mathf.Max(0f, h));
            return rt;
        }

        private static RectTransform Put(Component c, Rect r) => Put(c, r.x, r.y, r.width, r.height);

        private static void Show(Component c, bool on)
        {
            var go = c.gameObject;
            if (go.activeSelf != on) go.SetActive(on);
        }

        private static void SetText(Text t, string s)
        {
            // O setter do Text já ignora texto igual; a comparação por referência evita até isso.
            if (!ReferenceEquals(t.text, s)) t.text = s;
        }

        private static void SetWidth(RectTransform rt, float w)
        {
            w = Mathf.Max(0f, w);
            var size = rt.sizeDelta;
            if (Mathf.Abs(size.x - w) < 0.25f) return;
            size.x = w;
            rt.sizeDelta = size;
        }

        private static Sprite MakeCircle(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Círculo do HUD", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
            };
            var px = new Color32[size * size];
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - r, dy = y + 0.5f - r;
                byte a = (byte)(Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy)) * 255f);
                px[y * size + x] = new Color32(255, 255, 255, a);
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        // ---------- layout ----------

        /// <summary>Refaz posições, tamanhos, opacidades e letras: só quando a resolução ou o Editar HUD mudam.</summary>
        private void CheckLayout()
        {
            if (_layoutVersion == HudLayout.Version && _layoutWidth == Screen.width && _layoutHeight == Screen.height) return;
            float s = S;
            for (int i = 0; i < _texts.Count; i++)
                if (_texts[i] != null) _texts[i].fontSize = Mathf.Max(1, Mathf.RoundToInt(_textSizes[i] * s));
            for (int i = 0; i < HudLayout.Count; i++)
            {
                if (_groups[i] == null) continue;
                Put(_groups[i], HudLayout.Rect((HudElement)i));
                _groupAlpha[i].alpha = HudLayout.Opacity((HudElement)i);
            }
            LayoutSeatBanner();
            LayoutFeed();
            LayoutTop();
            LayoutTeam();
            LayoutPortrait();
            LayoutVitals();
            LayoutItems();
            LayoutComms();
            LayoutRespawn();
            LayoutControls();
            LayoutChat();
            LayoutShop();
            _scoreLayoutCount = -1;
            _statsLayoutKey = null;
            _layoutVersion = HudLayout.Version;
            _layoutWidth = Screen.width;
            _layoutHeight = Screen.height;
        }

        // ---------- quadro a quadro ----------

        private void Update()
        {
            var match = MatchManager.Instance;
            bool ok = Player != null && Player.Data != null && match != null && match.State != null;
            // O fim de partida agora é uma tela das telas fora da partida (Canvas por cima); o HUD sai da frente.
            bool ended = ok && match.State.Phase == MatchPhase.Ended;
            SetVisible(ok && !(ended && MenuController.Instance != null));
            PlayerControls.BlockedRect = Rect.zero;
            PlayerControls.PopupRect = Rect.zero;
            if (!_visible)
            {
                PlayerControls.KeyboardBlocked = false;
                return;
            }

            CheckLayout();
            ChampionPortraits.Tick();
            HandleKeys(match);
            TrackFeed(match);
            // Digitando no chat, o teclado não move nem ataca.
            PlayerControls.KeyboardBlocked = _chatOpen;
            // A faixa branca atrás da vida mostra o dano que acabou de entrar e desce devagar.
            float hp = Player.MaxHealth > 0f ? Player.Health / Player.MaxHealth : 0f;
            _healthTrail = _healthTrail < 0f || hp > _healthTrail ? hp : Mathf.MoveTowards(_healthTrail, hp, Time.deltaTime * 0.6f);

            _textTimer -= Time.unscaledDeltaTime;
            if (_textTimer <= 0f || _healthText == null)
            {
                _textTimer = 0.25f;
                RefreshTexts(match);
            }

            if (ended != _endedLayout)
            {
                _endedLayout = ended;
                Show(_playLayer, !ended);
                Show(_controlsLayer, !ended);
                Show(_popupLayer, !ended);
                Show(_shopLayer, !ended);
                Show(_scoreLayer, !ended);
                Show(_endLayer, ended);
                if (ended) BuildEnd(match);
            }

            UpdateSeatBanner(match);
            UpdateFeed();
            UpdateTop();
            UpdateTeam();
            if (ended)
            {
                PlayerControls.BlockedRect = _endRect;
                return;
            }
            UpdatePortrait();
            UpdateVitals();
            UpdateItems();
            UpdateComms();
            UpdateRespawn();
            UpdateJoystick();
            UpdateButtons();
            UpdateShop(match);
            UpdateScoreboard(match);
        }

        private void LateUpdate()
        {
            // Botões do HUD não ficam "selecionados" no EventSystem: senão Enter apertaria de novo o último botão tocado.
            if (!_visible) return;
            var es = EventSystem.current;
            if (es == null) return;
            var selected = es.currentSelectedGameObject;
            if (selected != null && selected != _chatField.gameObject) es.SetSelectedGameObject(null);
        }

        private void SetVisible(bool on)
        {
            if (_visible == on) return;
            _visible = on;
            Show(_content, on);
        }

        private void OnDestroy()
        {
            PlayerControls.BlockedRect = Rect.zero;
            PlayerControls.PopupRect = Rect.zero;
            PlayerControls.KeyboardBlocked = false;
        }

        // ---------- teclas ----------

        private int _chatClosedFrame = -10;

        /// <summary>
        /// Tab abre e fecha o placar completo; Enter abre o chat e envia a mensagem digitada; Esc fecha o chat; F9 simula
        /// cair da partida e voltar (teste da regra de queda, sem online ainda).
        /// </summary>
        private void HandleKeys(MatchManager match)
        {
            if (_chatOpen)
            {
                if (KeyDown(HudKey.Escape)) CloseChat();
                return;
            }
            if (KeyDown(HudKey.Tab)) SetScoreboard(!_tabOpen);
            if (KeyDown(HudKey.F9))
            {
                var seat = match.LocalSeat;
                if (seat != null)
                {
                    if (seat.Rule.Control == SeatControl.Jogador) match.Disconnect(seat);
                    else match.Reconnect(seat);
                }
            }
            // A mesma tecla Enter que enviou a mensagem não reabre o chat.
            if (KeyDown(HudKey.Enter) && Time.frameCount - _chatClosedFrame > 1) OpenChat();
        }

        private enum HudKey { Tab, F9, Enter, Escape }

#if ARENA_INPUT_SYSTEM
        private static bool KeyDown(HudKey key)
        {
            var k = Keyboard.current;
            if (k == null) return false;
            switch (key)
            {
                case HudKey.Tab: return k.tabKey.wasPressedThisFrame;
                case HudKey.F9: return k.f9Key.wasPressedThisFrame;
                case HudKey.Enter: return k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame;
                default: return k.escapeKey.wasPressedThisFrame;
            }
        }
#else
        private static bool KeyDown(HudKey key)
        {
            switch (key)
            {
                case HudKey.Tab: return Input.GetKeyDown(KeyCode.Tab);
                case HudKey.F9: return Input.GetKeyDown(KeyCode.F9);
                case HudKey.Enter: return Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
                default: return Input.GetKeyDown(KeyCode.Escape);
            }
        }
#endif

        // ---------- textos (4 vezes por segundo) ----------

        /// <summary>Atributos do painel: cor, sigla, nome e como ler o valor do campeão.</summary>
        private struct StatChipDef
        {
            public Color Color;
            public string Tag, Name;
            public System.Func<Champion, string> Value;
        }

        private static readonly StatChipDef[] MainStats =
        {
            new StatChipDef { Color = new Color(0.95f, 0.45f, 0.2f), Tag = "DN", Name = "Dano do ataque", Value = c => Mathf.RoundToInt(c.BasicDamage).ToString() },
            new StatChipDef { Color = new Color(0.65f, 0.4f, 1f), Tag = "PM", Name = "Poder mágico", Value = c => Mathf.RoundToInt(c.Stats.Get(StatType.MagicPower)).ToString() },
            new StatChipDef { Color = new Color(1f, 0.85f, 0.3f), Tag = "CR", Name = "Crítico", Value = c => Pct(c.Stats.Get(StatType.CritChance)) },
            new StatChipDef { Color = new Color(0.6f, 0.7f, 0.85f), Tag = "AF", Name = "Armadura física", Value = c => Pct(c.Stats.Get(StatType.PhysicalArmor)) },
            new StatChipDef { Color = new Color(0.35f, 0.85f, 0.85f), Tag = "AM", Name = "Armadura mágica", Value = c => Pct(c.Stats.Get(StatType.MagicArmor)) },
            new StatChipDef { Color = new Color(0.5f, 0.9f, 0.45f), Tag = "VL", Name = "Velocidade", Value = c => c.MoveSpeed.ToString("0.0") },
        };

        private static readonly StatType[] ExtraStats =
        {
            StatType.AttackSpeed, StatType.PhysicalPenetration, StatType.MagicPenetration, StatType.Lifesteal,
            StatType.Bleed, StatType.AntiHeal, StatType.AntiCrit, StatType.AntiBleed, StatType.MaxHealthDamage,
            StatType.SlowOnHit, StatType.AbilityDamage, StatType.SpecialDamage,
        };

        private static string Pct(float v) => Mathf.RoundToInt(v * 100f) + "%";

        private readonly string[] _statValues = new string[6];
        private string _healthText, _goldText, _extraText = "", _statsHeader = "";
        private float _textTimer, _healthTrail = -1f;
        private readonly StringBuilder _sb = new StringBuilder(256);

        private void RefreshTexts(MatchManager match)
        {
            for (int i = 0; i < MainStats.Length; i++)
            {
                string v = MainStats[i].Value(Player);
                if (v != _statValues[i]) _statValues[i] = v;
            }
            _healthText = Mathf.CeilToInt(Player.Health) + " / " + Mathf.CeilToInt(Player.MaxHealth) +
                          (Player.Shield > 0 ? "   +" + Mathf.CeilToInt(Player.Shield) + " escudo" : "");
            string levelText = Player.Data.name.Split(',')[0] + "  ·  nível " + Player.Level +
                               (Player.Status.Invisible ? "  ·  invisível" : "") + (Player.Status.SpawnProtected ? "  ·  protegido" : "");
            _goldText = Player.Wallet.Gold + " gold";
            _statsHeader = levelText + "   (toque de novo para fechar)";
            RefreshTopAndTeam(match);
            _sb.Length = 0;
            foreach (var s in ExtraStats)
            {
                float v = Player.Stats.Get(s);
                if (v <= 0f) continue;
                if (_sb.Length > 0) _sb.Append('\n');
                _sb.Append(ItemText.StatName(s)).Append(' ').Append(ItemText.FormatValue(s, v));
            }
            string extra = _sb.Length > 0 ? _sb.ToString() : "Sem outros atributos de itens ainda.";
            if (extra != _extraText) _extraText = extra;
            if (_tabOpen) RefreshScoreboard(match);
            if (Controls != null && Controls.OpenShop != null) RefreshShopTexts();
            if (_inspected != null) _itemPopupView.RefreshLive();
        }

        // ---------- topo: aviso de queda, avisos, placar ----------

        private Image _seatBanner;
        private Text _seatText;

        private void BuildSeatBanner()
        {
            _seatBanner = Box(_alwaysLayer, new Color(0.6f, 0.1f, 0.1f, 0.75f), "Aviso de queda");
            _seatText = Label(_seatBanner.transform, 15, TextAnchor.MiddleCenter);
            MenuKit.Stretch(_seatText, 0, 0, 0, 0);
            Show(_seatBanner, false);
        }

        private void LayoutSeatBanner()
        {
            float s = S;
            Put(_seatBanner, Screen.width / 2f - 260 * s, 72 * s, 520 * s, 30 * s);
        }

        /// <summary>Aviso de queda do jogador deste aparelho: prazo para voltar ou bot jogando no lugar.</summary>
        private void UpdateSeatBanner(MatchManager match)
        {
            var seat = match.LocalSeat;
            bool show = seat != null && seat.Rule.Control != SeatControl.Jogador;
            Show(_seatBanner, show);
            if (!show) return;
            int left = Mathf.CeilToInt(seat.Rule.SecondsUntilBot);
            int key = seat.Rule.Control == SeatControl.Desconectado ? left : -1;
            if (key == _seatKey) return;
            _seatKey = key;
            _seatText.text = seat.Rule.Control == SeatControl.Desconectado
                ? "Você caiu. Um bot entra no seu lugar em " + left + " s  (F9 para voltar)"
                : "Um bot está jogando no seu lugar  (F9 para voltar e assumir o personagem dele)";
        }

        private int _seatKey = int.MinValue;

        // Avisos de mortes e abates.
        /// <summary>Quanto tempo (s) cada aviso fica na tela; no último segundo ele some aos poucos.</summary>
        private const float FeedShowSeconds = 4f;
        private const int FeedMaxShown = 3;
        private readonly string[] _feedLines = new string[FeedMaxShown];
        private readonly float[] _feedTimes = new float[FeedMaxShown];
        private int _feedCount;
        private string _feedLastSeen;
        private readonly CanvasGroup[] _feedRows = new CanvasGroup[FeedMaxShown];
        private readonly Text[] _feedTexts = new Text[FeedMaxShown];

        private void BuildFeed()
        {
            var g = Group(_alwaysLayer, HudElement.Feed, "Avisos");
            SubCanvas(g, false);
            for (int i = 0; i < FeedMaxShown; i++)
            {
                var row = MenuKit.Node(g, "Aviso " + (i + 1));
                _feedRows[i] = row.gameObject.AddComponent<CanvasGroup>();
                MenuKit.Stretch(Box(row, new Color(0f, 0f, 0f, 0.4f)), 0, 0, 0, 0);
                _feedTexts[i] = Label(row, 15, TextAnchor.MiddleLeft);
                _feedTexts[i].verticalOverflow = VerticalWrapMode.Truncate;
                row.gameObject.SetActive(false);
            }
        }

        private void LayoutFeed()
        {
            var r = HudLayout.Rect(HudElement.Feed);
            float line = r.height / FeedMaxShown, s = S;
            for (int i = 0; i < FeedMaxShown; i++)
            {
                Put(_feedRows[i], 0f, i * line, r.width, line);
                Put(_feedTexts[i], 6 * s, 0f, r.width - 6 * s, line);
            }
        }

        /// <summary>
        /// Pega os avisos novos da partida. Cada um aparece, fica alguns segundos e some, sem ocupar espaço fixo na tela
        /// (Caio, 29/11).
        /// </summary>
        private void TrackFeed(MatchManager match)
        {
            var feed = match.Feed;
            if (feed.Count == 0 || ReferenceEquals(feed[feed.Count - 1], _feedLastSeen)) return;
            // Volta do fim até o último aviso já visto: o que vem depois dele é novo.
            int start = 0;
            for (int i = feed.Count - 1; i >= 0; i--)
            {
                if (!ReferenceEquals(feed[i], _feedLastSeen)) continue;
                start = i + 1;
                break;
            }
            for (int i = start; i < feed.Count; i++) PushFeed(feed[i]);
            _feedLastSeen = feed[feed.Count - 1];
        }

        private void PushFeed(string line)
        {
            if (_feedCount == FeedMaxShown)
            {
                for (int i = 1; i < FeedMaxShown; i++)
                {
                    _feedLines[i - 1] = _feedLines[i];
                    _feedTimes[i - 1] = _feedTimes[i];
                }
                _feedCount--;
            }
            _feedLines[_feedCount] = line;
            _feedTimes[_feedCount] = Time.unscaledTime;
            _feedCount++;
        }

        /// <summary>Avisos recentes à esquerda da barra do topo; os antigos já sumiram.</summary>
        private void UpdateFeed()
        {
            float now = Time.unscaledTime;
            int row = 0;
            for (int i = 0; i < _feedCount; i++)
            {
                float age = now - _feedTimes[i];
                if (age > FeedShowSeconds) continue;
                var cg = _feedRows[row];
                Show(cg, true);
                float a = Mathf.Clamp01(FeedShowSeconds - age);
                if (cg.alpha != a) cg.alpha = a;
                SetText(_feedTexts[row], _feedLines[i]);
                row++;
            }
            for (; row < FeedMaxShown; row++) Show(_feedRows[row], false);
        }

        // Barra do topo.
        private Text _amaLabel, _clockLabel, _scoreLabel;
        private string _amaText = "", _clockText = "", _scoreText = "";

        /// <summary>
        /// Barra do topo do esboço: A/M/A do jogador (abates, mortes, assistências), tempo e abates dos times (o seu
        /// primeiro, em azul). Tocar abre e fecha o placar completo (o mesmo do Tab).
        /// </summary>
        private void BuildTop()
        {
            var g = Group(_alwaysLayer, HudElement.TopBar, "Placar do topo");
            MenuKit.Stretch(Box(g, new Color(0, 0, 0, 0.55f)), 0, 0, 0, 0);
            _amaLabel = Label(g, 20, TextAnchor.MiddleLeft, FontStyle.Bold, false);
            _clockLabel = Label(g, 20, TextAnchor.MiddleCenter, FontStyle.Bold, false);
            _scoreLabel = Label(g, 20, TextAnchor.MiddleRight, FontStyle.Bold, false);
            MenuKit.Stretch(Hit(g, () =>
            {
                var m = MatchManager.Instance;
                if (m != null && m.State != null && m.State.Phase != MatchPhase.Ended) SetScoreboard(!_tabOpen);
            }), 0, 0, 0, 0);
        }

        private void LayoutTop()
        {
            var r = HudLayout.Rect(HudElement.TopBar);
            float s = S, k = r.height / (44f * s), third = r.width / 3f;
            Put(_amaLabel, 10 * s * k, 0f, third, r.height);
            Put(_clockLabel, third, 0f, third, r.height);
            Put(_scoreLabel, 2f * third - 10 * s * k, 0f, third, r.height);
        }

        private void UpdateTop()
        {
            SetText(_amaLabel, _amaText);
            SetText(_clockLabel, _clockText);
            SetText(_scoreLabel, _scoreText);
        }

        // ---------- equipe (coluna da esquerda) ----------

        private const int MaxAllies = 4;
        private readonly Champion[] _allies = new Champion[MaxAllies];
        private readonly Texture[] _allyFaces = new Texture[MaxAllies];
        private int _allyCount;
        private Texture _playerFace;
        private string _levelBadge = "", _playerRespawnText = "";
        private string _attackLabel = "", _attackLockedLabel = "", _flaskLabel = "";
        private readonly string[] _abilityLabels = new string[3];

        private sealed class AllyView
        {
            public RectTransform Root;
            public Image Border, Dead;
            public RawImage Face;
            public RectTransform HpBack, HpFill;
            public Text Respawn;
            public float Hp = -1f;
            public bool IsDead;
            public int RespawnSeconds = -1;
        }

        private readonly AllyView[] _allyViews = new AllyView[MaxAllies];

        /// <summary>Textos do topo, retratos e rótulos dos botões, 4 vezes por segundo.</summary>
        private void RefreshTopAndTeam(MatchManager match)
        {
            var st = match.State;
            _amaText = Player.Kills + " / " + Player.Deaths + " / " + Player.AssistCount;
            _clockText = st.Phase == MatchPhase.SuddenDeath
                ? "MORTE SÚBITA " + Mathf.CeilToInt(st.Rules.SuddenDeathSeconds - st.SuddenDeathElapsed)
                : Format(st.TimeLeft);
            int mine = Player.Team, other = Player.Team == 0 ? 1 : 0;
            _scoreText = "<color=#66B3FF>" + st.Kills(mine) + "</color>  X  <color=#FF6666>" + st.Kills(other) + "</color>";
            _levelBadge = "Nv " + Player.Level;
            _playerRespawnText = Mathf.CeilToInt(Player.RespawnTimeLeft) + " s";
            _playerFace = ChampionPortraits.Get(Player.Data);
            _attackLabel = Player.Data.basicAttack.name + "\n(J)";
            _attackLockedLabel = Player.Data.basicAttack.name + "\n(alvo travado)";
            _flaskLabel = "Frasco " + Player.Inventory.Consumables + "\n(Q)";
            for (int slot = 0; slot < 3; slot++)
            {
                var a = Player.Abilities[slot];
                _abilityLabels[slot] = (a != null ? a.name : "-") + "\n(" + (slot == 0 ? "K" : slot == 1 ? "L" : "Espaço") + ")";
            }

            _allyCount = 0;
            var list = match.Champions;
            for (int i = 0; i < list.Count && _allyCount < MaxAllies; i++)
            {
                var c = list[i];
                if (c == null || c == Player || c.Team != Player.Team) continue;
                _allies[_allyCount] = c;
                // A primeira vez monta o modelo e a câmera do retrato.
                _allyFaces[_allyCount] = ChampionPortraits.Get(c.Data);
                _allyCount++;
            }
        }

        private void BuildTeam()
        {
            var g = Group(_alwaysLayer, HudElement.Team, "Equipe");
            SubCanvas(g, false);
            for (int i = 0; i < MaxAllies; i++)
            {
                var v = new AllyView { Root = MenuKit.Node(g, "Aliado " + (i + 1)) };
                v.Border = Box(v.Root, new Color(0.4f, 0.7f, 1f, 0.9f), "Moldura");
                v.Face = Raw(v.Root, "Rosto");
                v.HpBack = (RectTransform)Box(v.Root, new Color(0, 0, 0, 0.6f), "Vida").transform;
                v.HpFill = (RectTransform)Box(v.HpBack, new Color(0.25f, 0.8f, 0.3f), "Preenchimento").transform;
                v.Dead = Box(v.Root, new Color(0f, 0f, 0f, 0.65f), "Morto");
                v.Respawn = Label(v.Dead.transform, 20, TextAnchor.MiddleCenter, FontStyle.Bold);
                MenuKit.Stretch(v.Respawn, 0, 0, 0, 0);
                Show(v.Dead, false);
                v.Root.gameObject.SetActive(false);
                _allyViews[i] = v;
            }
        }

        private void LayoutTeam()
        {
            var r = HudLayout.Rect(HudElement.Team);
            float s = S, slot = r.height / 5f, face = Mathf.Min(r.width, slot - 10f * s);
            for (int i = 0; i < MaxAllies; i++)
            {
                var v = _allyViews[i];
                float fx = r.width * 0.5f - face * 0.5f, fy = i * slot;
                Put(v.Root, 0f, 0f, r.width, r.height);
                Put(v.Border, fx - 2 * s, fy - 2 * s, face + 4 * s, face + 4 * s);
                Put(v.Face, fx, fy, face, face);
                Put(v.Dead, fx, fy, face, face);
                Put(v.HpBack, fx, fy + face + 2 * s, face, 5 * s);
                Put(v.HpFill, 0f, 0f, face, 5 * s);
                v.Hp = -1f;
            }
        }

        /// <summary>Retratos dos aliados com a vida; morto, escurece e mostra o tempo para renascer. Vazia no 1x1.</summary>
        private void UpdateTeam()
        {
            float faceWidth = 0f;
            for (int i = 0; i < MaxAllies; i++)
            {
                var v = _allyViews[i];
                var c = i < _allyCount ? _allies[i] : null;
                Show(v.Root, c != null);
                if (c == null) continue;
                if (v.Face.texture != _allyFaces[i]) v.Face.texture = _allyFaces[i];
                Show(v.Face, _allyFaces[i] != null);
                if (faceWidth <= 0f) faceWidth = v.HpBack.sizeDelta.x;
                float hp = c.MaxHealth > 0f ? Mathf.Clamp01(c.Health / c.MaxHealth) : 0f;
                if (Mathf.Abs(hp - v.Hp) > 0.002f)
                {
                    v.Hp = hp;
                    SetWidth(v.HpFill, faceWidth * hp);
                }
                if (v.IsDead != c.IsDead)
                {
                    v.IsDead = c.IsDead;
                    Show(v.Dead, c.IsDead);
                }
                if (c.IsDead)
                {
                    int secs = Mathf.CeilToInt(c.RespawnTimeLeft);
                    if (secs != v.RespawnSeconds)
                    {
                        v.RespawnSeconds = secs;
                        v.Respawn.text = CooldownText(c.RespawnTimeLeft);
                    }
                }
            }
        }

        // ---------- seu campeão: retrato, vida, atributos ----------

        private Image _portraitBorder, _portraitBlank, _portraitDead, _portraitBadge;
        private RawImage _portraitFace;
        private Text _portraitRespawn, _portraitLevel;
        private bool _statsExpanded;

        /// <summary>Retrato do seu campeão com o nível; morto, mostra quanto falta para renascer. Tocar abre os atributos.</summary>
        private void BuildPortrait()
        {
            var g = Group(_playLayer, HudElement.Portrait, "Seu campeão");
            _portraitBorder = Box(g, new Color(0.4f, 0.7f, 1f, 0.9f), "Moldura");
            _portraitBlank = Box(g, new Color(0.12f, 0.11f, 0.16f), "Sem retrato");
            MenuKit.Stretch(_portraitBlank, 0, 0, 0, 0);
            _portraitFace = Raw(g, "Rosto");
            MenuKit.Stretch(_portraitFace, 0, 0, 0, 0);
            _portraitDead = Box(g, new Color(0f, 0f, 0f, 0.6f), "Morto");
            MenuKit.Stretch(_portraitDead, 0, 0, 0, 0);
            _portraitRespawn = Label(_portraitDead.transform, 20, TextAnchor.MiddleCenter, FontStyle.Bold);
            MenuKit.Stretch(_portraitRespawn, 0, 0, 0, 0);
            _portraitBadge = Box(g, new Color(0f, 0f, 0f, 0.65f), "Nível");
            _portraitLevel = Label(_portraitBadge.transform, 15, TextAnchor.MiddleCenter, FontStyle.Bold);
            MenuKit.Stretch(_portraitLevel, 0, 0, 0, 0);
            MenuKit.Stretch(Hit(g, () => _statsExpanded = !_statsExpanded), 0, 0, 0, 0);
        }

        private void LayoutPortrait()
        {
            var r = HudLayout.Rect(HudElement.Portrait);
            float s = S;
            Put(_portraitBorder, -3 * s, -3 * s, r.width + 6 * s, r.height + 6 * s);
            Put(_portraitBadge, 0f, r.height - 22 * s, r.width, 22 * s);
        }

        private void UpdatePortrait()
        {
            if (_portraitFace.texture != _playerFace) _portraitFace.texture = _playerFace;
            Show(_portraitFace, _playerFace != null);
            Show(_portraitBlank, _playerFace == null);
            Show(_portraitDead, Player.IsDead);
            if (Player.IsDead) SetText(_portraitRespawn, _playerRespawnText);
            SetText(_portraitLevel, _levelBadge);
        }

        // Vida e atributos.
        private readonly Text[] _chipValues = new Text[6];
        private readonly Image[] _chipBacks = new Image[6], _chipBadges = new Image[6];
        private readonly Text[] _chipTags = new Text[6];
        private Image _vitalsBack, _hpBack, _hpTrail, _hpFill, _hpShield, _xpBack, _xpFill;
        private Text _hpLabel;
        private Button _chipsHit;
        private RectTransform _hpTicks;
        private readonly List<Image> _tickPool = new List<Image>(48);
        private float _hpBarWidth, _xpBarWidth, _shownHp = -1f, _shownTrail = -1f, _shownShield = -1f, _shownXp = -1f, _ticksMax = -1f;

        /// <summary>
        /// Barra de baixo do esboço: atributos (dano, poder mágico, crítico, armaduras, velocidade), vida e XP. Tocar nos
        /// atributos abre a lista completa logo acima.
        /// </summary>
        private void BuildVitals()
        {
            var g = Group(_playLayer, HudElement.Vitals, "Vida e atributos");
            // Vida e XP mudam a cada golpe: Canvas próprio para não refazer o resto do HUD.
            SubCanvas(g, true);
            _vitalsBack = Box(g, new Color(0, 0, 0, 0.45f), "Fundo");
            for (int i = 0; i < 6; i++)
            {
                _chipBacks[i] = Box(g, new Color(0f, 0f, 0f, 0.35f), "Atributo " + MainStats[i].Tag);
                _chipBadges[i] = Box(_chipBacks[i].transform, MainStats[i].Color, "Sigla");
                _chipTags[i] = Label(_chipBadges[i].transform, 11, TextAnchor.MiddleCenter, FontStyle.Bold, false, new Color(0.08f, 0.08f, 0.1f));
                MenuKit.Stretch(_chipTags[i], 0, 0, 0, 0);
                _chipTags[i].text = MainStats[i].Tag;
                _chipValues[i] = Label(_chipBacks[i].transform, 17, TextAnchor.MiddleLeft, FontStyle.Bold, false);
            }
            _hpBack = Box(g, new Color(0.1f, 0.1f, 0.12f, 0.9f), "Vida");
            _hpTrail = Box(_hpBack.transform, new Color(1f, 1f, 1f, 0.55f), "Dano recente");
            _hpFill = Box(_hpBack.transform, new Color(0.25f, 0.8f, 0.3f), "Preenchimento");
            _hpShield = Box(_hpBack.transform, new Color(0.55f, 0.8f, 1f, 0.85f), "Escudo");
            _hpTicks = MenuKit.Stretch(MenuKit.Node(_hpBack.transform, "Marcas"), 0, 0, 0, 0);
            _hpLabel = Label(_hpBack.transform, 15, TextAnchor.MiddleCenter, FontStyle.Bold, false);
            MenuKit.Stretch(_hpLabel, 0, 0, 0, 0);
            _xpBack = Box(g, new Color(0, 0, 0, 0.6f), "XP");
            _xpFill = Box(_xpBack.transform, new Color(0.6f, 0.4f, 1f), "Preenchimento");
            _chipsHit = Hit(g, () => _statsExpanded = !_statsExpanded);
        }

        private void LayoutVitals()
        {
            var r = HudLayout.Rect(HudElement.Vitals);
            float s = S, k = r.height / 64f;
            Put(_vitalsBack, -4 * k, -4 * k, r.width + 8 * k, r.height + 8 * k);
            float chipGap = 4f * k, chipH = 26f * k, cw = (r.width - 5 * chipGap) / 6f;
            float badge = chipH - 6 * s;
            for (int i = 0; i < 6; i++)
            {
                Put(_chipBacks[i], i * (cw + chipGap), 0f, cw, chipH);
                Put(_chipBadges[i], 3 * s, 3 * s, badge, badge);
                float vx = 3 * s + badge + 5 * s;
                Put(_chipValues[i], vx, 0f, cw - (3 * s + badge) - 6 * s, chipH);
            }
            Put(_chipsHit, 0f, 0f, r.width, chipH);
            _hpBarWidth = r.width;
            float barH = 24f * k;
            Put(_hpBack, 0f, 30f * k, r.width, barH);
            Put(_hpTrail, 0f, 0f, 0f, barH);
            Put(_hpFill, 0f, 0f, 0f, barH);
            Put(_hpShield, 0f, 0f, 0f, barH);
            _xpBarWidth = r.width;
            Put(_xpBack, 0f, 57f * k, r.width, 6f * k);
            Put(_xpFill, 0f, 0f, 0f, 6f * k);
            _shownHp = _shownTrail = _shownShield = _shownXp = _ticksMax = -1f;
        }

        /// <summary>Vida com cor pela porcentagem, marcas a cada 100 de vida, dano recente em branco e escudo em azul.</summary>
        private void UpdateVitals()
        {
            for (int i = 0; i < 6; i++) SetText(_chipValues[i], _statValues[i]);
            float max = Mathf.Max(1f, Player.MaxHealth);
            float hp = Mathf.Clamp01(Player.Health / max);
            float shield = Mathf.Clamp01(Player.Shield / max);
            float trail = _healthTrail > hp ? _healthTrail : 0f;
            bool hpChanged = Mathf.Abs(hp - _shownHp) > 0.0005f;
            if (hpChanged)
            {
                _shownHp = hp;
                SetWidth((RectTransform)_hpFill.transform, _hpBarWidth * hp);
                _hpFill.color = hp > 0.5f ? new Color(0.25f, 0.8f, 0.3f) : hp > 0.25f ? new Color(0.95f, 0.75f, 0.2f) : new Color(0.9f, 0.25f, 0.2f);
            }
            if (Mathf.Abs(trail - _shownTrail) > 0.0005f)
            {
                _shownTrail = trail;
                SetWidth((RectTransform)_hpTrail.transform, _hpBarWidth * trail);
            }
            if (hpChanged || Mathf.Abs(shield - _shownShield) > 0.0005f)
            {
                _shownShield = shield;
                var rt = (RectTransform)_hpShield.transform;
                float sx = Mathf.Min(_hpBarWidth, _hpBarWidth * hp);
                rt.anchoredPosition = new Vector2(sx, 0f);
                SetWidth(rt, Mathf.Min(_hpBarWidth - sx, _hpBarWidth * shield));
            }
            Show(_hpShield, shield > 0f);
            if (max != _ticksMax) BuildTicks(max);
            if (_healthText != null) SetText(_hpLabel, _healthText);
            float xp = Player.Xp.XpNeededThisLevel > 0 ? (float)Player.Xp.XpIntoLevel / Player.Xp.XpNeededThisLevel : 1f;
            xp = Mathf.Clamp01(xp);
            if (Mathf.Abs(xp - _shownXp) > 0.001f)
            {
                _shownXp = xp;
                SetWidth((RectTransform)_xpFill.transform, _xpBarWidth * xp);
            }
            UpdateStatsPopup();
        }

        /// <summary>Marcas: fina a cada 100 de vida, grossa a cada 1000 (com muita vida, só as de 1000). Refeitas só quando a vida máxima muda.</summary>
        private void BuildTicks(float max)
        {
            _ticksMax = max;
            float s = S, h = ((RectTransform)_hpBack.transform).sizeDelta.y;
            bool fine = max / 100f <= 40f;
            int used = 0;
            for (int v = 100; v < max; v += 100)
            {
                bool big = v % 1000 == 0;
                if (!big && !fine) continue;
                if (used == _tickPool.Count) _tickPool.Add(Box(_hpTicks, Color.black, "Marca"));
                var tick = _tickPool[used++];
                Show(tick, true);
                tick.color = new Color(0f, 0f, 0f, big ? 0.6f : 0.4f);
                Put(tick, _hpBarWidth * (v / max), 0f, big ? 2f * s : 1f, big ? h : h * 0.45f);
            }
            for (int i = used; i < _tickPool.Count; i++) Show(_tickPool[i], false);
        }

        // Janela de atributos (acima da barra de vida).
        private Image _statsPopup;
        private Text _statsHeaderLabel, _statsBody;
        private string _statsLayoutKey;

        private void BuildStatsPopup()
        {
            _statsPopup = Box(_popupLayer, new Color(0.05f, 0.05f, 0.1f, 0.9f), "Atributos");
            _statsHeaderLabel = Label(_statsPopup.transform, 15, TextAnchor.UpperLeft);
            _statsBody = Label(_statsPopup.transform, 15, TextAnchor.UpperLeft);
            MenuKit.Stretch(Hit(_statsPopup.transform, () => _statsExpanded = false), 0, 0, 0, 0);
            Show(_statsPopup, false);
        }

        private void UpdateStatsPopup()
        {
            Show(_statsPopup, _statsExpanded);
            if (!_statsExpanded) return;
            SetText(_statsHeaderLabel, _statsHeader);
            if (!ReferenceEquals(_statsLayoutKey, _extraText))
            {
                // Altura pelo número de linhas (cada atributo numa linha curta).
                _statsLayoutKey = _extraText;
                _statsBody.text = _extraText;
                float s = S;
                var r = HudLayout.Rect(HudElement.Vitals);
                var items = HudLayout.Rect(HudElement.Items);
                float w = Mathf.Max(r.width, 320 * s);
                int lines = 1;
                for (int i = 0; i < _extraText.Length; i++) if (_extraText[i] == '\n') lines++;
                float lh = lines * Mathf.Round(15 * s) * 1.2f;
                float top = Mathf.Min(items.y, r.y) - lh - 50 * s;
                _statsRect = new Rect(r.center.x - w * 0.5f, Mathf.Max(0f, top), w, lh + 40 * s);
                Put(_statsPopup, _statsRect);
                Put(_statsHeaderLabel, 6 * s, 4 * s, w, 24 * s);
                Put(_statsBody, 14 * s, 28 * s, w - 16 * s, lh);
            }
            PlayerControls.PopupRect = _statsRect;
        }

        private Rect _statsRect;

        // ---------- itens e gold ----------

        private sealed class SlotView
        {
            public Image Empty, Selected;
            public Text SlotLabel, Level;
            public RawImage Icon;
            public Button Hit;
            public OwnedItem Item;
            public int LevelShown = -1;
        }

        private readonly SlotView[] _slots = new SlotView[SlotOrder.Length];
        private Image _itemsBack;
        private Text _goldLabel;
        private OwnedItem _inspected;
        private readonly List<OwnedItem> _usedItems = new List<OwnedItem>(8);

        private static readonly SlotType[] SlotOrder =
        {
            SlotType.Normal, SlotType.Normal, SlotType.Normal, SlotType.Movimentacao,
            SlotType.Equipamento, SlotType.Raro, SlotType.Raro,
        };

        private static readonly string[] LevelTags = { "", "", "+1", "+2", "+3", "+4" };

        private static string LevelTag(int level) => level >= 0 && level < LevelTags.Length ? LevelTags[level] : "+" + (level - 1);

        /// <summary>
        /// Os 7 espaços de itens em ícones e o gold, logo acima da barra de vida. Tocar num item mostra os atributos
        /// dele numa janela acima.
        /// </summary>
        private void BuildItems()
        {
            var g = Group(_playLayer, HudElement.Items, "Itens e gold");
            _itemsBack = Box(g, new Color(0, 0, 0, 0.45f), "Fundo");
            for (int i = 0; i < SlotOrder.Length; i++)
            {
                var v = new SlotView();
                v.Selected = Box(g, new Color(1f, 0.9f, 0.4f, 0.9f), "Escolhido");
                v.Empty = Box(g, new Color(1, 1, 1, 0.08f), "Vazio");
                v.SlotLabel = Label(v.Empty.transform, 11, TextAnchor.MiddleCenter, FontStyle.Bold);
                MenuKit.Stretch(v.SlotLabel, 0, 0, 0, 0);
                v.SlotLabel.text = SlotShort(SlotOrder[i]);
                v.Icon = Raw(g, "Ícone");
                v.Level = Label(v.Icon.transform, 15, TextAnchor.LowerRight, FontStyle.Bold, false);
                int index = i;
                v.Hit = Hit(g, () => ToggleInspect(index));
                Show(v.Selected, false);
                Show(v.Icon, false);
                _slots[i] = v;
            }
            _goldLabel = Label(g, 20, TextAnchor.MiddleRight, FontStyle.Bold, false, new Color(1f, 0.85f, 0.35f));
        }

        private void ToggleInspect(int slot)
        {
            var item = _slots[slot].Item;
            if (item == null) return;
            _inspected = _inspected == item ? null : item;
        }

        private void LayoutItems()
        {
            var area = HudLayout.Rect(HudElement.Items);
            float s = S, tile = area.height, gap = 5f * area.height / 40f;
            Put(_itemsBack, -4 * s, -4 * s, area.width + 8 * s, area.height + 8 * s);
            for (int i = 0; i < _slots.Length; i++)
            {
                var v = _slots[i];
                float x = i * (tile + gap);
                Put(v.Selected, x - 2 * s, -2 * s, tile + 4 * s, tile + 4 * s);
                Put(v.Empty, x, 0f, tile, tile);
                Put(v.Icon, x, 0f, tile, tile);
                Put(v.Level, 0f, tile - 16 * s, tile - 3 * s, 16 * s);
                Put(v.Hit, x, 0f, tile, tile);
            }
            float goldX = SlotOrder.Length * (tile + gap);
            // Mais alto que o espaço dos itens para as letras de baixo ("g") não serem cortadas.
            Put(_goldLabel, goldX, -8 * s, area.width - goldX, tile + 16 * s);
        }

        private void UpdateItems()
        {
            var inventory = Player.Inventory.Items;
            _usedItems.Clear();
            for (int i = 0; i < SlotOrder.Length; i++)
            {
                OwnedItem owned = null;
                for (int k = 0; k < inventory.Count; k++)
                {
                    var it = inventory[k];
                    if (it.Definition.Slot == SlotOrder[i] && !_usedItems.Contains(it))
                    {
                        owned = it;
                        _usedItems.Add(it);
                        break;
                    }
                }
                var v = _slots[i];
                if (v.Item != owned)
                {
                    v.Item = owned;
                    v.LevelShown = -1;
                    Show(v.Empty, owned == null);
                    Show(v.Icon, owned != null);
                    if (owned != null) v.Icon.texture = ItemIcons.Get(owned.Definition);
                }
                if (owned != null && owned.Level != v.LevelShown)
                {
                    v.LevelShown = owned.Level;
                    v.Level.text = owned.Level > 1 ? LevelTag(owned.Level) : "";
                }
                Show(v.Selected, owned != null && owned == _inspected);
            }
            if (_goldText != null) SetText(_goldLabel, _goldText);

            // Janela de detalhes acima dos itens (fecha ao morrer).
            if (Player.IsDead) _inspected = null;
            if (_inspected != null && !IsOwned(inventory, _inspected)) _inspected = null;
            bool showDetail = _inspected != null && (Controls == null || Controls.OpenShop == null);
            Show(_itemPopup, showDetail);
            if (!showDetail) return;
            var area = HudLayout.Rect(HudElement.Items);
            float s = S, dw = 300 * s, dh = 300 * s;
            var detail = new Rect(Mathf.Clamp(area.center.x - dw * 0.5f, 0f, Screen.width - dw), Mathf.Max(0f, area.y - dh - 12 * s), dw, dh);
            if (detail != _itemPopupRect)
            {
                _itemPopupRect = detail;
                Put(_itemPopup, detail);
                _itemPopupView.Layout(10 * s, 10 * s, dw - 20 * s, dh - 20 * s, s);
            }
            _itemPopupView.Show(_inspected.Definition, _inspected, null);
            PlayerControls.PopupRect = detail;
        }

        private static bool IsOwned(IReadOnlyList<OwnedItem> list, OwnedItem item)
        {
            for (int i = 0; i < list.Count; i++) if (list[i] == item) return true;
            return false;
        }

        private Image _itemPopup;
        private Rect _itemPopupRect;
        private ItemDetailsView _itemPopupView;

        private void BuildItemPopup()
        {
            _itemPopup = Box(_popupLayer, new Color(0.05f, 0.05f, 0.1f, 0.9f), "Item");
            _itemPopupView = new ItemDetailsView(this, _itemPopup.transform, false);
            Show(_itemPopup, false);
        }

        private static string SlotShort(SlotType slot)
        {
            switch (slot)
            {
                case SlotType.Normal: return "Normal";
                case SlotType.Movimentacao: return "Mov.";
                case SlotType.Equipamento: return "Equip.";
                default: return "Raro";
            }
        }

        // ---------- visão livre, voz e chat ----------

        private bool _micOn, _teamAudioOn = true, _chatOpen, _chatToAll;
        private const int ChatMaxLength = 80;
        private static readonly string[] QuickChat = { "Atacar!", "Recuar!", "Preciso de ajuda", "Indo na loja", "Inimigo sumiu" };

        private readonly Image[] _commsDots = new Image[4];
        private readonly Text[] _commsLabels = new Text[4];
        private readonly Button[] _commsHits = new Button[4];
        private int _commsState = -1;

        /// <summary>
        /// Coluna ao lado do minimapa: Visão livre, MIC, Áudio de equipe e Chat. Voz e chat ainda não passam pela rede
        /// (entram com o Photon): os botões guardam o estado e as mensagens aparecem nos seus avisos.
        /// </summary>
        private void BuildComms()
        {
            var g = Group(_playLayer, HudElement.Comms, "Visão, voz e chat");
            for (int i = 0; i < 4; i++)
            {
                _commsDots[i] = Circle(g, new Color(1f, 1f, 1f, 0.3f));
                _commsLabels[i] = Label(g, 14, TextAnchor.MiddleRight, FontStyle.Normal, false);
                int index = i;
                _commsHits[i] = Hit(g, () => OnComms(index));
            }
        }

        private void OnComms(int index)
        {
            switch (index)
            {
                case 0: FollowCamera.SetFreeLook(!FollowCamera.FreeLook); break;
                case 1: _micOn = !_micOn; break;
                case 2: _teamAudioOn = !_teamAudioOn; break;
                default:
                    if (_chatOpen) CloseChat();
                    else OpenChat();
                    break;
            }
        }

        private void LayoutComms()
        {
            var r = HudLayout.Rect(HudElement.Comms);
            float s = S, row = r.height / 4f, radius = row * 0.4f;
            for (int i = 0; i < 4; i++)
            {
                Put(_commsDots[i], r.width - 2 * radius - 2 * s, i * row + row * 0.5f - radius, 2 * radius, 2 * radius);
                Put(_commsLabels[i], 0f, i * row, r.width - radius * 2f - 8 * s, row);
                Put(_commsHits[i], 0f, i * row, r.width, row);
            }
            _commsState = -1;
        }

        private void UpdateComms()
        {
            if (Player.IsDead && FollowCamera.FreeLook) FollowCamera.SetFreeLook(false);
            if (_chatOpen) PlayerControls.PopupRect = _chatRect;
            int state = (FollowCamera.FreeLook ? 1 : 0) | (_micOn ? 2 : 0) | (_teamAudioOn ? 4 : 0) | (_chatOpen ? 8 : 0);
            if (state == _commsState) return;
            _commsState = state;
            SetComms(0, FollowCamera.FreeLook ? "Visão livre: ligada" : "Visão livre", FollowCamera.FreeLook);
            SetComms(1, _micOn ? "MIC ligado" : "MIC", _micOn);
            SetComms(2, _teamAudioOn ? "Áudio de equipe" : "Áudio de equipe: mudo", _teamAudioOn);
            SetComms(3, "Chat", _chatOpen);
        }

        private void SetComms(int i, string label, bool on)
        {
            _commsLabels[i].text = label;
            _commsDots[i].color = on ? new Color(0.35f, 0.8f, 0.45f, 0.85f) : new Color(1f, 1f, 1f, 0.3f);
        }

        // Chat.
        private Image _chatPanel;
        private Text _chatTitle;
        private Button _chatClose, _chatTeam, _chatAll, _chatSend;
        private InputField _chatField;
        private readonly Button[] _quickButtons = new Button[QuickChat.Length];
        private Rect _chatRect;

        /// <summary>
        /// Chat: texto livre para a equipe ou para todos (os dois times) e mensagens rápidas. Enter envia, Esc fecha.
        /// No celular, tocar no campo abre o teclado do aparelho.
        /// </summary>
        private void BuildChat()
        {
            _chatPanel = Box(_popupLayer, new Color(0.05f, 0.05f, 0.1f, 0.92f), "Chat");
            var p = _chatPanel.transform;
            _chatTitle = Label(p, 15, TextAnchor.MiddleLeft);
            _chatTitle.text = "Chat";
            _chatClose = TextButton(p, "X", CloseChat);
            _chatTeam = TextButton(p, "» Equipe", () => SetChatTarget(false));
            _chatAll = TextButton(p, "Todos", () => SetChatTarget(true));
            _chatField = MenuWidgets.Field(p, "", "Mensagem", ChatMaxLength, OnChatEndEdit, 16);
            var fieldText = _chatField.textComponent;
            if (fieldText != null)
            {
                _texts.Add(fieldText);
                _textSizes.Add(16);
            }
            if (_chatField.placeholder is Text hint)
            {
                _texts.Add(hint);
                _textSizes.Add(16);
            }
            _chatSend = TextButton(p, "Enviar", () => SendChat(_chatField.text), 16, ButtonKind.Primary);
            for (int i = 0; i < QuickChat.Length; i++)
            {
                string msg = QuickChat[i];
                _quickButtons[i] = TextButton(p, msg, () => SendChat(msg));
            }
            Show(_chatPanel, false);
        }

        private void LayoutChat()
        {
            float s = S, w = 300 * s, line = 40 * s, pad = 8 * s;
            float h = 34 * s + line + pad + line + pad + QuickChat.Length * (line + 2 * s) + pad;
            var comms = HudLayout.Rect(HudElement.Comms);
            _chatRect = new Rect(Mathf.Max(0f, comms.x - w - 10 * s), comms.y, w, h);
            Put(_chatPanel, _chatRect);
            float y = 4 * s, half = (w - 3 * pad) / 2f;
            Put(_chatTitle, pad, y, w - 2 * pad - 36 * s, 28 * s);
            Put(_chatClose, w - pad - 32 * s, y, 32 * s, 28 * s);
            y += 30 * s;
            Put(_chatTeam, pad, y, half, line);
            Put(_chatAll, 2 * pad + half, y, half, line);
            y += line + pad;
            Put(_chatField, pad, y, w - 3 * pad - 80 * s, line);
            Put(_chatSend, w - pad - 80 * s, y, 80 * s, line);
            y += line + pad;
            for (int i = 0; i < _quickButtons.Length; i++)
            {
                Put(_quickButtons[i], pad, y, w - 2 * pad, line);
                y += line + 2 * s;
            }
        }

        private void SetChatTarget(bool all)
        {
            _chatToAll = all;
            MenuKit.TextOf(_chatTeam).text = all ? "Equipe" : "» Equipe";
            MenuKit.TextOf(_chatAll).text = all ? "» Todos" : "Todos";
        }

        private void OpenChat()
        {
            if (_chatOpen) return;
            _chatOpen = true;
            Show(_chatPanel, true);
            // No computador o cursor já vai para o campo; no celular o teclado só abre ao tocar nele (as mensagens
            // rápidas ficam à vista).
            if (!Application.isMobilePlatform) _chatField.ActivateInputField();
        }

        private void CloseChat()
        {
            if (!_chatOpen) return;
            _chatOpen = false;
            _chatClosedFrame = Time.frameCount;
            _chatField.DeactivateInputField();
            Show(_chatPanel, false);
            var es = EventSystem.current;
            if (es != null && es.currentSelectedGameObject == _chatField.gameObject) es.SetSelectedGameObject(null);
        }

        /// <summary>Enter no teclado envia; perder o foco (tocar em outro botão) só guarda o texto. No celular, Enviar.</summary>
        private void OnChatEndEdit(string text)
        {
            if (_chatOpen && KeyDown(HudKey.Enter)) SendChat(text);
        }

        /// <summary>Por enquanto a mensagem só aparece nos seus avisos; com a rede vai para a equipe ou para os dois times.</summary>
        private void SendChat(string text)
        {
            var match = MatchManager.Instance;
            if (match == null || string.IsNullOrEmpty(text) || text.Trim().Length == 0) return;
            string who = string.IsNullOrEmpty(Player.Nickname) ? "Você" : Player.Nickname;
            match.AddFeed((_chatToAll ? "[Todos] " : "[Equipe] ") + who + ": " + text.Trim());
            _chatField.text = "";
            CloseChat();
        }

        // ---------- renascendo ----------

        private Text _respawnLabel;
        private int _respawnTenths = -1;

        private void BuildRespawn()
        {
            _respawnLabel = Label(_playLayer, 20, TextAnchor.MiddleCenter, FontStyle.Bold, false);
            Show(_respawnLabel, false);
        }

        private void LayoutRespawn() => Put(_respawnLabel, 0f, Screen.height * 0.4f, Screen.width, 60 * S);

        private void UpdateRespawn()
        {
            Show(_respawnLabel, Player.IsDead);
            if (!Player.IsDead) return;
            int tenths = Mathf.Max(0, Mathf.RoundToInt(Player.RespawnTimeLeft * 10f));
            if (tenths == _respawnTenths) return;
            _respawnTenths = tenths;
            _respawnLabel.text = "Renascendo em " + (tenths / 10) + "," + (tenths % 10) + " s";
        }

        // ---------- analógico e botões ----------

        private CanvasGroup _joystickGroup;
        private Image _joystickBase, _joystickKnob;
        private Vector2 _joystickBaseShown = new Vector2(float.NaN, 0f), _joystickKnobShown;
        private float _joystickRadiusShown;
        private bool _joystickWasActive = true;

        private sealed class ButtonView
        {
            public CanvasGroup Group;
            public Image Circle;
            public Text Label, Cooldown;
            public Vector3 Shown = new Vector3(float.NaN, 0, 0);
            public int CooldownShown = -1;
        }

        private const int ButtonKinds = 7;
        private readonly ButtonView[] _buttonViews = new ButtonView[ButtonKinds];
        private readonly bool[] _buttonSeen = new bool[ButtonKinds];

        private void BuildControls()
        {
            var joy = MenuKit.Stretch(MenuKit.Node(_controlsLayer, "Analógico"), 0, 0, 0, 0);
            _joystickGroup = joy.gameObject.AddComponent<CanvasGroup>();
            _joystickBase = Circle(joy, new Color(1, 1, 1, 0.12f), "Base");
            _joystickKnob = Circle(joy, new Color(1, 1, 1, 0.3f), "Manete");
            for (int i = 0; i < ButtonKinds; i++)
            {
                var v = new ButtonView();
                v.Circle = Circle(_controlsLayer, new Color(1, 1, 1, 0.25f), "Botão " + (PlayerControls.Button)i);
                v.Group = v.Circle.gameObject.AddComponent<CanvasGroup>();
                v.Label = Label(v.Circle.transform, 15, TextAnchor.MiddleCenter);
                MenuKit.Stretch(v.Label, 4, 4, 4, 4);
                v.Cooldown = Label(v.Circle.transform, 20, TextAnchor.MiddleCenter, FontStyle.Bold, false);
                MenuKit.Stretch(v.Cooldown, 0, 0, 0, 0);
                Show(v.Cooldown, false);
                Show(v.Circle, false);
                _buttonViews[i] = v;
            }
        }

        private void LayoutControls()
        {
            _joystickGroup.alpha = HudLayout.Opacity(HudElement.Joystick);
            _joystickBaseShown.x = float.NaN;
            for (int i = 0; i < ButtonKinds; i++)
            {
                _buttonViews[i].Group.alpha = HudLayout.Opacity(ElementOf((PlayerControls.Button)i));
                _buttonViews[i].Shown.x = float.NaN;
            }
        }

        private static HudElement ElementOf(PlayerControls.Button b)
        {
            switch (b)
            {
                case PlayerControls.Button.Attack: return HudElement.Attack;
                case PlayerControls.Button.Ability1: return HudElement.Ability1;
                case PlayerControls.Button.Ability2: return HudElement.Ability2;
                case PlayerControls.Button.Special: return HudElement.Special;
                case PlayerControls.Button.Interact: return HudElement.Interact;
                case PlayerControls.Button.SwitchTarget: return HudElement.SwitchTarget;
                default: return HudElement.Flask;
            }
        }

        /// <summary>Analógico fixo do esboço; enquanto o dedo segura, desenha onde ele nasceu.</summary>
        private void UpdateJoystick()
        {
            Show(_joystickGroup, Controls != null);
            if (Controls == null) return;
            float r = Controls.JoystickRadius;
            Vector2 o, knob;
            bool active = Controls.JoystickActive;
            if (active)
            {
                o = Gui(Controls.JoystickOrigin);
                Vector2 c = Gui(Controls.JoystickCurrent);
                knob = o + Vector2.ClampMagnitude(c - o, r);
            }
            else
            {
                o = HudLayout.Rect(HudElement.Joystick).center;
                knob = o;
            }
            if (o != _joystickBaseShown || knob != _joystickKnobShown || r != _joystickRadiusShown)
            {
                _joystickBaseShown = o;
                _joystickKnobShown = knob;
                _joystickRadiusShown = r;
                Put(_joystickBase, o.x - r, o.y - r, 2f * r, 2f * r);
                float kr = r * 0.45f;
                Put(_joystickKnob, knob.x - kr, knob.y - kr, 2f * kr, 2f * kr);
            }
            if (active != _joystickWasActive)
            {
                _joystickWasActive = active;
                _joystickBase.color = new Color(1, 1, 1, active ? 0.2f : 0.12f);
                _joystickKnob.color = new Color(1, 1, 1, active ? 0.55f : 0.3f);
            }
        }

        private void UpdateButtons()
        {
            System.Array.Clear(_buttonSeen, 0, _buttonSeen.Length);
            if (Controls != null)
            {
                bool locked = Player.LockedTarget != null;
                var buttons = Controls.Buttons;
                for (int i = 0; i < buttons.Count; i++)
                {
                    var b = buttons[i];
                    int id = (int)b.Id;
                    if (id < 0 || id >= ButtonKinds) continue;
                    _buttonSeen[id] = true;
                    var v = _buttonViews[id];
                    Show(v.Circle, true);
                    Vector2 center = Gui(b.Center);
                    var key = new Vector3(center.x, center.y, b.Radius);
                    if (key != v.Shown)
                    {
                        v.Shown = key;
                        Put(v.Circle, center.x - b.Radius, center.y - b.Radius, b.Radius * 2f, b.Radius * 2f);
                    }
                    string label;
                    float cooldown = 0f;
                    bool specialLocked = false;
                    switch (b.Id)
                    {
                        case PlayerControls.Button.Attack:
                            label = locked ? _attackLockedLabel : _attackLabel;
                            break;
                        case PlayerControls.Button.Ability1:
                        case PlayerControls.Button.Ability2:
                        case PlayerControls.Button.Special:
                            int slot = b.Id == PlayerControls.Button.Ability1 ? 0 : b.Id == PlayerControls.Button.Ability2 ? 1 : 2;
                            label = _abilityLabels[slot];
                            cooldown = Player.CooldownLeft[slot];
                            specialLocked = slot == Champion.SlotSpecial && !Player.SpecialUnlocked;
                            if (specialLocked) label = "Especial\nnível 4";
                            break;
                        case PlayerControls.Button.Interact:
                            label = "Abrir baú\n(E)";
                            break;
                        case PlayerControls.Button.SwitchTarget:
                            label = "Trocar\nalvo";
                            break;
                        default:
                            label = _flaskLabel;
                            break;
                    }
                    v.Circle.color = specialLocked ? new Color(0.2f, 0.2f, 0.2f, 0.5f)
                        : cooldown > 0f ? new Color(0.3f, 0.3f, 0.3f, 0.6f)
                        : b.Id == PlayerControls.Button.Special ? new Color(1f, 0.5f, 0.1f, 0.6f)
                        : b.Id == PlayerControls.Button.Interact ? new Color(0.9f, 0.7f, 0.2f, 0.6f)
                        : b.Id == PlayerControls.Button.SwitchTarget && locked ? new Color(1f, 0.3f, 0.25f, 0.6f)
                        : new Color(1, 1, 1, 0.25f);
                    bool onCooldown = cooldown > 0f;
                    Show(v.Label, !onCooldown);
                    Show(v.Cooldown, onCooldown);
                    if (onCooldown)
                    {
                        int n = Mathf.CeilToInt(cooldown);
                        if (n != v.CooldownShown)
                        {
                            v.CooldownShown = n;
                            v.Cooldown.text = CooldownText(cooldown);
                        }
                    }
                    else if (label != null) SetText(v.Label, label);
                }
            }
            for (int i = 0; i < ButtonKinds; i++)
                if (!_buttonSeen[i]) Show(_buttonViews[i].Circle, false);
        }

        private static readonly string[] SmallNumbers = BuildNumbers(120);

        private static string[] BuildNumbers(int count)
        {
            var list = new string[count + 1];
            for (int i = 0; i <= count; i++) list[i] = i.ToString();
            return list;
        }

        /// <summary>Segundos restantes sem montar texto novo a cada quadro.</summary>
        private static string CooldownText(float seconds)
        {
            int n = Mathf.CeilToInt(seconds);
            return n >= 0 && n < SmallNumbers.Length ? SmallNumbers[n] : n.ToString();
        }

        // ---------- loja do baú ----------

        private sealed class ShopCell
        {
            public RectTransform Root;
            public Image Selected;
            public RawImage Icon;
            public Text Owned, Price;
            public Button Hit;
            public ItemDefinition Item;
            public int PriceShown = -1, LevelShown = -1;
            public bool AvailableShown = true, SelectedShown;
        }

        private Image _shopPanel, _shopOrderBack, _shopOrderFill;
        private Text _shopTitle, _shopOrderText, _shopEmpty;
        private Button _shopClose;
        private const int MaxClaims = 6;
        private readonly Button[] _claimButtons = new Button[MaxClaims];
        private readonly PurchaseOrder[] _claimOrders = new PurchaseOrder[MaxClaims];
        private readonly Button[] _tabButtons = new Button[ShopTabs.All.Length];
        private readonly Image[] _tabUnderlines = new Image[ShopTabs.All.Length];
        private readonly int[] _tabCounts = new int[ShopTabs.All.Length];
        private ScrollRect _shopScroll;
        private RectTransform _shopGrid;
        private Image _shopDetailBack;
        private ItemDetailsView _shopDetail;
        private readonly List<ShopCell> _shopCells = new List<ShopCell>(32);
        private readonly List<ItemDefinition> _shopItems = new List<ItemDefinition>(32);
        private ShopTab _shopTab = ShopTab.Geral;
        private ItemDefinition _selected;
        private ShopStation _shownShop;
        private int _shopTopKey = -1, _claimCount, _shownGold = -1;
        private bool _shopItemsDirty = true;
        private Rect _shopRect;

        private void BuildShop()
        {
            _shopPanel = Box(_shopLayer, new Color(0.05f, 0.05f, 0.1f, 0.9f), "Loja do baú");
            var p = _shopPanel.transform;
            _shopTitle = Label(p, 20, TextAnchor.MiddleLeft, FontStyle.Bold, false);
            _shopClose = TextButton(p, "Fechar", () => { if (Controls != null) Controls.CloseShop(); });
            _shopOrderBack = Box(p, new Color(0, 0, 0, 0.6f), "Entrega");
            _shopOrderFill = Box(_shopOrderBack.transform, new Color(1f, 0.8f, 0.2f), "Preenchimento");
            _shopOrderText = Label(_shopOrderBack.transform, 15, TextAnchor.MiddleCenter, FontStyle.Normal, false);
            MenuKit.Stretch(_shopOrderText, 0, 0, 0, 0);
            for (int i = 0; i < MaxClaims; i++)
            {
                int index = i;
                _claimButtons[i] = TextButton(p, "", () => OnClaim(index));
                Show(_claimButtons[i], false);
            }
            var tabs = ShopTabs.All;
            for (int t = 0; t < tabs.Length; t++)
            {
                var tab = tabs[t];
                _tabUnderlines[t] = Box(p, new Color(1f, 0.85f, 0.3f, 1f), "Aba escolhida");
                _tabButtons[t] = TextButton(p, ShopTabs.Name(tab), () => SelectTab(tab), 14);
                var label = MenuKit.TextOf(_tabButtons[t]);
                if (label != null) label.fontStyle = FontStyle.Bold;
            }
            _shopScroll = MenuKit.Scroll(p, out _shopGrid, new Vector2(76, 96), 10f, 0f);
            _shopEmpty = Label(p, 15, TextAnchor.MiddleLeft);
            _shopEmpty.text = "Nenhum item nesta aba.";
            _shopDetailBack = Box(p, new Color(1, 1, 1, 0.05f), "Detalhes");
            _shopDetail = new ItemDetailsView(this, _shopDetailBack.transform, true);
            Show(_shopPanel, false);
        }

        private void LayoutShop()
        {
            float s = S, w = 820 * s, h = 500 * s;
            _shopRect = new Rect(Screen.width / 2f - w / 2f, 70 * s, w, h);
            Put(_shopPanel, _shopRect);
            Put(_shopTitle, 12 * s, 8 * s, w - 140 * s, 26 * s);
            Put(_shopClose, w - 110 * s, 8 * s, 100 * s, 30 * s);
            float tile = 76 * s, gap = 10 * s;
            var grid = _shopGrid.GetComponent<GridLayoutGroup>();
            if (grid != null)
            {
                grid.cellSize = new Vector2(tile, tile + 20 * s);
                grid.spacing = new Vector2(gap, gap);
            }
            for (int i = 0; i < _shopCells.Count; i++) LayoutCell(_shopCells[i]);
            _shopTopKey = -1;
        }

        /// <summary>Barra de entrega e botões de resgate empurram as abas e a grade para baixo.</summary>
        private void LayoutShopBody(bool hasOrder, int claims)
        {
            float s = S, w = _shopRect.width, h = _shopRect.height;
            float y = 42 * s, gridWidth = 450 * s;
            Show(_shopOrderBack, hasOrder);
            if (hasOrder)
            {
                Put(_shopOrderBack, 12 * s, y, w - 24 * s, 18 * s);
                Put(_shopOrderFill, 0f, 0f, 0f, 18 * s);
                y += 24 * s;
            }
            for (int i = 0; i < MaxClaims; i++)
            {
                Show(_claimButtons[i], i < claims);
                if (i >= claims) continue;
                Put(_claimButtons[i], 12 * s, y, gridWidth, 28 * s);
                y += 32 * s;
            }
            var tabs = ShopTabs.All;
            float gap = 6 * s, th = 48 * s, tw = (w - 24 * s - gap * (tabs.Length - 1)) / tabs.Length;
            for (int t = 0; t < tabs.Length; t++)
            {
                float x = 12 * s + t * (tw + gap);
                Put(_tabButtons[t], x, y, tw, th);
                Put(_tabUnderlines[t], x, y + th - 3 * s, tw, 3 * s);
            }
            y += th + 8 * s;
            var view = new Rect(12 * s, y, gridWidth + 18 * s, h - y - 10 * s);
            Put(_shopScroll, view);
            Put(_shopEmpty, 12 * s, y + 10 * s, gridWidth, 30 * s);
            float dx = view.xMax + 12 * s, dw = w - view.xMax - 24 * s, dh = h - view.y - 10 * s;
            Put(_shopDetailBack, dx, view.y, dw, dh);
            _shopDetail.Layout(10 * s, 10 * s, dw - 20 * s, dh - 20 * s, s);
        }

        private void LayoutCell(ShopCell c)
        {
            float s = S, tile = 76 * s;
            Put(c.Selected, -3 * s, -3 * s, tile + 6 * s, tile + 6 * s);
            Put(c.Icon, 0f, 0f, tile, tile);
            Put(c.Owned, 0f, 0f, tile - 4 * s, 20 * s);
            Put(c.Price, -6 * s, tile, tile + 12 * s, 20 * s);
            Put(c.Hit, 0f, 0f, tile, tile);
        }

        private ShopCell CreateCell()
        {
            var c = new ShopCell { Root = MenuKit.Node(_shopGrid, "Item") };
            c.Selected = Box(c.Root, new Color(1f, 0.9f, 0.4f, 0.95f), "Escolhido");
            c.Icon = Raw(c.Root, "Ícone");
            c.Owned = Label(c.Root, 15, TextAnchor.UpperRight, FontStyle.Bold, false);
            c.Price = Label(c.Root, 13, TextAnchor.MiddleCenter, FontStyle.Normal, false);
            c.Owned.fontSize = Mathf.RoundToInt(15 * S);
            c.Price.fontSize = Mathf.RoundToInt(13 * S);
            c.Hit = Hit(c.Root, null);
            c.Hit.onClick.AddListener(() => { if (c.Item != null) _selected = c.Item; });
            LayoutCell(c);
            Show(c.Selected, false);
            _shopCells.Add(c);
            return c;
        }

        private void SelectTab(ShopTab tab)
        {
            if (tab == _shopTab) return;
            _shopTab = tab;
            _selected = null;
            _shopItemsDirty = true;
            _shopScroll.verticalNormalizedPosition = 1f;
        }

        private void OnClaim(int index)
        {
            var shop = Controls != null ? Controls.OpenShop : null;
            var order = _claimOrders[index];
            if (shop != null && order != null) shop.TryClaim(Player, order);
            _textTimer = 0f;
        }

        /// <summary>Loja do baú: grade de ícones à esquerda e, ao tocar num item, os atributos dele à direita.</summary>
        private void UpdateShop(MatchManager match)
        {
            var shop = Controls != null ? Controls.OpenShop : null;
            if (shop == null)
            {
                if (_shownShop != null)
                {
                    _shownShop = null;
                    _selected = null;
                    _shopTab = ShopTab.Geral; // ao abrir de novo, começa pela aba principal
                    _shopItemsDirty = true;
                    Show(_shopPanel, false);
                }
                return;
            }
            if (shop != _shownShop)
            {
                _shownShop = shop;
                _shopItemsDirty = true;
                _shownGold = -1;
                Show(_shopPanel, true);
                RefreshShopTexts();
            }
            PlayerControls.BlockedRect = _shopRect;

            var order = shop.ActiveOrderOf(Player);
            // Resgates são contados a cada 4 Hz (RefreshShopTexts); aqui só a posição das peças.
            int topKey = (order != null ? 1 : 0) + _claimCount * 2;
            if (topKey != _shopTopKey)
            {
                _shopTopKey = topKey;
                LayoutShopBody(order != null, _claimCount);
            }
            if (order != null) SetWidth((RectTransform)_shopOrderFill.transform, (_shopRect.width - 24 * S) * Mathf.Clamp01(order.Progress));

            if (_shopItemsDirty) RebuildShopItems();
            for (int i = 0; i < _shopCells.Count; i++)
            {
                var c = _shopCells[i];
                if (c.Item == null) continue;
                bool sel = c.Item == _selected;
                if (sel != c.SelectedShown)
                {
                    c.SelectedShown = sel;
                    Show(c.Selected, sel);
                }
            }
            Show(_shopDetailBack, _selected != null);
            if (_selected != null) _shopDetail.Show(_selected, Player.Inventory.Find(_selected.Id), shop);
        }

        /// <summary>Itens da aba escolhida (só quando a aba ou a loja mudam).</summary>
        private void RebuildShopItems()
        {
            _shopItemsDirty = false;
            _shopItems.Clear();
            foreach (var item in Player.Db.ItemOrder)
                if (Player.Inventory.ClassAllows(item) && ShopTabs.Contains(_shopTab, item))
                    _shopItems.Add(item);
            if ((_selected == null || !_shopItems.Contains(_selected)) && _shopItems.Count > 0) _selected = _shopItems[0];
            if (_shopItems.Count == 0) _selected = null;
            Show(_shopEmpty, _shopItems.Count == 0);
            while (_shopCells.Count < _shopItems.Count) CreateCell();
            for (int i = 0; i < _shopCells.Count; i++)
            {
                var c = _shopCells[i];
                var item = i < _shopItems.Count ? _shopItems[i] : null;
                Show(c.Root, item != null);
                if (c.Item == item) continue;
                c.Item = item;
                c.PriceShown = -1;
                c.LevelShown = -1;
                c.SelectedShown = false;
                Show(c.Selected, false);
                if (item != null) c.Icon.texture = ItemIcons.Get(item);
            }
            RefreshTabs();
            RefreshCells();
        }

        /// <summary>Contagem de cada aba e qual está escolhida.</summary>
        private void RefreshTabs()
        {
            var tabs = ShopTabs.All;
            for (int t = 0; t < tabs.Length; t++)
            {
                int count = 0;
                foreach (var item in Player.Db.ItemOrder)
                    if (Player.Inventory.ClassAllows(item) && ShopTabs.Contains(tabs[t], item))
                        count++;
                bool selected = tabs[t] == _shopTab;
                var label = MenuKit.TextOf(_tabButtons[t]);
                if (label != null && (_tabCounts[t] != count || label.text.IndexOf('\n') < 0))
                    label.text = ShopTabs.Name(tabs[t]) + "\n" + count;
                _tabCounts[t] = count;
                MenuKit.SetKind(_tabButtons[t], selected ? ButtonKind.TabOn : ButtonKind.Normal);
                if (label != null) label.color = selected ? new Color(1f, 0.85f, 0.3f) : MenuKit.Ink;
                _tabButtons[t].interactable = count > 0 || selected;
                Show(_tabUnderlines[t], selected);
            }
        }

        /// <summary>Preço, nível já comprado e se este baú vende o item (4 vezes por segundo, só troca o que mudou).</summary>
        private void RefreshCells()
        {
            var shop = _shownShop;
            if (shop == null) return;
            for (int i = 0; i < _shopCells.Count; i++)
            {
                var c = _shopCells[i];
                if (c.Item == null) continue;
                bool available = shop.Sells(c.Item);
                if (available != c.AvailableShown)
                {
                    c.AvailableShown = available;
                    c.Icon.color = available ? Color.white : new Color(1, 1, 1, 0.35f);
                }
                int price = Player.Inventory.PriceFor(c.Item);
                if (price != c.PriceShown)
                {
                    c.PriceShown = price;
                    c.Price.text = price.ToString();
                }
                var owned = Player.Inventory.Find(c.Item.Id);
                int level = owned != null ? owned.Level : 0;
                if (level != c.LevelShown)
                {
                    c.LevelShown = level;
                    c.Owned.text = owned != null ? "Nv " + owned.Level : "";
                }
            }
        }

        /// <summary>Título com o gold, botões de resgate e textos que mudam com o tempo (4 vezes por segundo).</summary>
        private void RefreshShopTexts()
        {
            var shop = Controls != null ? Controls.OpenShop : null;
            if (shop == null) return;
            int gold = Player.Wallet.Gold;
            if (gold != _shownGold)
            {
                _shownGold = gold;
                _shopTitle.text = (shop.Kind == ShopKind.Mitica ? "Baú mítico" : "Baú") + "  ·  gold " + gold;
            }
            var order = shop.ActiveOrderOf(Player);
            if (order != null) _shopOrderText.text = "Entregando " + order.Item.Name + " (morrer agora deixa o item no baú)";
            int claims = 0;
            foreach (var o in shop.Orders)
            {
                if (o.State != PurchaseState.Claimable || claims >= MaxClaims) continue;
                bool usable = Player.Inventory.ClassAllows(o.Item);
                string blocked = usable ? WhyCannotClaim(shop, o) : null;
                var b = _claimButtons[claims];
                _claimOrders[claims] = o;
                b.interactable = blocked == null;
                MenuKit.TextOf(b).text = (usable ? "Resgatar " : "Destruir ") + o.Item.Name + " (" + Mathf.CeilToInt(o.ClaimTimeLeft) + " s)" +
                                         (blocked != null ? "  —  " + blocked : "");
                claims++;
            }
            for (int i = claims; i < MaxClaims; i++) _claimOrders[i] = null;
            _claimCount = claims;
            RefreshTabs();
            RefreshCells();
            if (_selected != null) _shopDetail.RefreshLive();
        }

        /// <summary>Por que o jogador não consegue resgatar o item deixado no baú, ou nulo se consegue.</summary>
        private string WhyCannotClaim(ShopStation shop, PurchaseOrder order)
        {
            if (shop.ActiveOrderOf(Player) != null) return "espere sua compra chegar";
            switch (Player.Inventory.CanAdd(order.Item))
            {
                case AddResult.NoFreeSlot: return "sem espaço livre";
                case AddResult.MaxLevel: return "já está no nível 3";
                case AddResult.MythicLimit: return "só 1 mítico por vez";
                default: return null;
            }
        }

        // ---------- detalhes de um item (loja e janela do inventário) ----------

        /// <summary>Ícone, nome, raridade, espaço, cada atributo, efeito e (na loja) a prévia e o botão de compra.</summary>
        private sealed class ItemDetailsView
        {
            private readonly Hud _hud;
            private readonly bool _withShop;
            private readonly RectTransform _root, _column;
            private readonly RawImage _icon;
            private readonly Text _name, _sub, _header, _stats, _gain, _description, _preview, _reason;
            private readonly Button _buy;
            private ItemDefinition _item;
            private OwnedItem _owned;
            private ShopStation _shop;
            private int _level = -1;
            private float _width;

            public ItemDetailsView(Hud hud, Transform parent, bool withShop)
            {
                _hud = hud;
                _withShop = withShop;
                _root = MenuKit.Node(parent, "Detalhes do item");
                _icon = Raw(_root, "Ícone");
                _name = hud.Label(_root, 20, TextAnchor.UpperLeft, FontStyle.Bold);
                _sub = hud.Label(_root, 15, TextAnchor.UpperLeft);
                _header = hud.Label(_root, 20, TextAnchor.UpperLeft, FontStyle.Bold);
                _column = MenuKit.Node(_root, "Texto");
                var layout = _column.gameObject.AddComponent<VerticalLayoutGroup>();
                layout.childControlWidth = true;
                layout.childControlHeight = true;
                layout.childForceExpandWidth = true;
                layout.childForceExpandHeight = false;
                layout.spacing = 6f;
                _stats = ColumnText(hud, 15);
                _gain = ColumnText(hud, 15);
                _description = ColumnText(hud, 15);
                _preview = ColumnText(hud, 15);
                if (!withShop) return;
                _reason = hud.Label(_root, 15, TextAnchor.MiddleCenter);
                _buy = hud.TextButton(_root, "Comprar", OnBuy, 16, ButtonKind.Primary);
            }

            private Text ColumnText(Hud hud, int size)
            {
                var t = hud.Label(_column, size, TextAnchor.UpperLeft);
                t.verticalOverflow = VerticalWrapMode.Truncate;
                return t;
            }

            public void Layout(float x, float y, float w, float h, float s)
            {
                _width = w;
                Put(_root, x, y, w, h);
                float icon = 72 * s, tx = icon + 10 * s;
                Put(_icon, 0f, 0f, icon, icon);
                Put(_name, tx, 0f, w - tx, 44 * s);
                Put(_sub, tx, 46 * s, w - tx, 24 * s);
                float top = icon + 10 * s;
                Put(_header, 0f, top, w, 22 * s);
                float bottom = _withShop ? 80 * s : 0f;
                Put(_column, 8 * s, top + 24 * s, w - 8 * s, Mathf.Max(0f, h - top - 24 * s - bottom));
                _column.GetComponent<VerticalLayoutGroup>().spacing = 6 * s;
                if (!_withShop) return;
                Put(_reason, 0f, h - 76 * s, w, 24 * s);
                Put(_buy, 0f, h - 48 * s, w, 48 * s);
            }

            /// <summary>Mostra o item; os textos só são refeitos quando o item, o nível ou a loja mudam.</summary>
            public void Show(ItemDefinition item, OwnedItem owned, ShopStation shop)
            {
                int level = owned != null ? owned.Level : 0;
                if (item == _item && owned == _owned && level == _level && shop == _shop) return;
                _item = item;
                _owned = owned;
                _level = level;
                _shop = shop;
                if (item == null) return;
                _icon.texture = ItemIcons.Get(item);
                _name.text = item.Name;
                string sub = ItemText.RarityName(item.Rarity) + "  ·  " + ItemText.SlotName(item.Slot);
                if (item.ClassRestriction.HasValue) sub += "  ·  só " + item.ClassRestriction.Value;
                _sub.text = sub;
                _sub.color = Color.Lerp(ItemIcons.RarityColor(item.Rarity), Color.white, 0.5f);
                int shownLevel = owned != null ? owned.Level : 1;
                _header.text = owned != null ? "Atributos (nível " + shownLevel + " de 3)" : "Atributos";
                var sb = _hud._sb;
                sb.Length = 0;
                foreach (var line in ItemText.StatLines(item, shownLevel))
                {
                    if (sb.Length > 0) sb.Append('\n');
                    sb.Append("• ").Append(line);
                }
                if (item.Stats.Count == 0) sb.Append("• Sem atributos");
                _stats.text = sb.ToString();
                bool gain = owned != null && shownLevel < Inventory.MaxItemLevel && item.Stats.Count > 0;
                // O ganho de cada atributo ao subir de nível.
                _gain.text = gain ? "Melhorando (nível " + (shownLevel + 1) + "): " + ItemText.UpgradeGainText(item) : "";
                Hud.Show(_gain, gain);
                bool desc = !string.IsNullOrEmpty(item.Description);
                _description.text = desc ? item.Description : "";
                Hud.Show(_description, desc);
                // Ainda não existe venda no jogo, então o painel não promete um valor de venda.
                Hud.Show(_preview, false);
                RefreshLive();
            }

            /// <summary>Prévia da compra, motivo de bloqueio e preço (4 vezes por segundo, só na loja).</summary>
            public void RefreshLive()
            {
                if (!_withShop || _item == null || _shop == null) return;
                // Prévia: como ficam os atributos depois da compra (verde = ganho, com aviso quando bate no teto).
                string preview = _hud.PreviewText(_item);
                Hud.Show(_preview, preview != null);
                if (preview != null && preview != _preview.text) _preview.text = preview;
                string reason = _shop.WhyCannotBuy(_hud.Player, _item);
                _reason.text = reason ?? "";
                int price = _hud.Player.Inventory.PriceFor(_item);
                string action = _owned != null ? "Melhorar" : "Comprar";
                var label = MenuKit.TextOf(_buy);
                string text = action + "  ·  " + price + " gold";
                if (label != null && label.text != text) label.text = text;
                _buy.interactable = reason == null;
            }

            private void OnBuy()
            {
                if (_shop == null || _item == null) return;
                _shop.TryBuy(_hud.Player, _item);
                _level = -2; // refaz os textos (nível novo ou "Melhorar")
                _hud._textTimer = 0f;
            }
        }

        private ItemDefinition _previewItem;
        private string _previewText;
        private float _previewTime = -1f;

        /// <summary>Texto da prévia de compra, refeito no máximo 4 vezes por segundo.</summary>
        private string PreviewText(ItemDefinition item)
        {
            if (item == _previewItem && Time.unscaledTime - _previewTime < 0.25f) return _previewText;
            _previewItem = item;
            _previewTime = Time.unscaledTime;
            var changes = ItemPreview.Changes(Player.Inventory, item, LevelGrowth.HealthAt(Player.Data.healthLevel1, Player.Level));
            if (changes.Count == 0) return _previewText = null;
            var sb = new StringBuilder("Ao comprar:");
            foreach (var ch in changes)
            {
                sb.Append('\n').Append(ItemText.StatName(ch.Stat)).Append(": ")
                  .Append(Plain(ch.Stat, ch.Before)).Append(" → <color=#7CFF7C>").Append(Plain(ch.Stat, ch.After)).Append("</color>");
                if (ch.HitCap) sb.Append("  <color=#FFB347>(teto)</color>");
            }
            return _previewText = sb.ToString();
        }

        private static string Plain(StatType stat, float value) => ItemText.FormatValue(stat, value).TrimStart('+');

        // ---------- placar completo (tab) ----------

        private bool _tabOpen;
        private string _tabTitle = "Placar";
        private readonly Dictionary<Champion, string> _tabLine = new Dictionary<Champion, string>();
        private readonly Dictionary<Champion, string> _tabStats = new Dictionary<Champion, string>();
        private readonly List<Champion> _tabOrder = new List<Champion>(10);
        private static readonly StatType[] AllStats = (StatType[])System.Enum.GetValues(typeof(StatType));

        private const int MaxRows = 10;
        private const int RowItems = 7;

        private sealed class ScoreRow
        {
            public RectTransform Root;
            public Image Back, Side, FaceBorder, Dead;
            public RawImage Face;
            public Text Line, Stats;
            public readonly RawImage[] Items = new RawImage[RowItems];
            public readonly Text[] ItemLevels = new Text[RowItems];
        }

        private Image _scorePanel;
        private Text _scoreTitle;
        private Button _scoreClose;
        private readonly Text[] _teamHeaders = new Text[2];
        private readonly ScoreRow[] _rows = new ScoreRow[MaxRows];
        private int _scoreLayoutCount = -1;
        private Rect _scoreRect;

        /// <summary>Abre ou fecha as janelas do HUD para as capturas da apresentação (não usado no jogo).</summary>
        public void ShowcasePanels(bool scoreboard, bool chat, bool stats, bool firstItem)
        {
            SetScoreboard(scoreboard);
            if (chat) OpenChat();
            else CloseChat();
            _statsExpanded = stats;
            _inspected = firstItem && Player != null && Player.Inventory.Items.Count > 0 ? Player.Inventory.Items[0] : null;
        }

        private void SetScoreboard(bool open)
        {
            _tabOpen = open;
            Show(_scorePanel, open);
            if (open)
            {
                _tabOrder.Clear();
                _textTimer = 0f;
            }
        }

        private void BuildScoreboard()
        {
            _scorePanel = Box(_scoreLayer, new Color(0.03f, 0.03f, 0.07f, 0.92f), "Placar");
            var p = _scorePanel.transform;
            _scoreTitle = Label(p, 20, TextAnchor.MiddleLeft, FontStyle.Bold, false);
            _scoreClose = TextButton(p, "X", () => SetScoreboard(false));
            for (int t = 0; t < 2; t++) _teamHeaders[t] = Label(p, 15, TextAnchor.MiddleLeft, FontStyle.Normal, false);
            for (int i = 0; i < MaxRows; i++)
            {
                var r = new ScoreRow { Root = MenuKit.Node(p, "Jogador " + (i + 1)) };
                r.Back = Box(r.Root, new Color(1f, 1f, 1f, 0.04f), "Fundo");
                r.Side = Box(r.Root, Color.white, "Time");
                r.FaceBorder = Box(r.Root, Color.white, "Moldura");
                r.Face = Raw(r.Root, "Rosto");
                r.Dead = Box(r.Root, new Color(0f, 0f, 0f, 0.55f), "Morto");
                r.Line = Label(r.Root, 15, TextAnchor.UpperLeft, FontStyle.Normal, false);
                for (int k = 0; k < RowItems; k++)
                {
                    r.Items[k] = Raw(r.Root, "Item");
                    r.ItemLevels[k] = Label(r.Items[k].transform, 11, TextAnchor.LowerRight, FontStyle.Bold, false);
                    MenuKit.Stretch(r.ItemLevels[k], 0, 0, 2, 0);
                }
                r.Stats = Label(r.Root, 12, TextAnchor.UpperLeft);
                r.Root.gameObject.SetActive(false);
                _rows[i] = r;
            }
            Show(_scorePanel, false);
        }

        /// <summary>Textos do placar montados 4 vezes por segundo, não a cada quadro.</summary>
        private void RefreshScoreboard(MatchManager match)
        {
            _tabOrder.Clear();
            // O modo, a meta e o multiplicador de gold saíram da barra do topo (esboço) e ficam aqui.
            _tabTitle = "Placar  ·  " + match.ModeLabel + "  ·  meta " + match.State.Rules.KillTarget + " abates  ·  gold x" +
                        GoldRules.Multiplier(match.State.Elapsed).ToString("0.0") + "  ·  A/M/A = abates/mortes/assist.";
            // Você primeiro, depois seus aliados e por fim os inimigos.
            _tabOrder.Add(Player);
            foreach (var c in match.Champions) if (c != Player && c.Team == Player.Team) _tabOrder.Add(c);
            foreach (var c in match.Champions) if (c.Team != Player.Team) _tabOrder.Add(c);
            if (_tabOrder.Count > MaxRows) _tabOrder.RemoveRange(MaxRows, _tabOrder.Count - MaxRows);

            var sb = _sb;
            foreach (var c in _tabOrder)
            {
                ChampionPortraits.Get(c.Data);
                string nick = string.IsNullOrEmpty(c.Nickname) ? "" : c.Nickname + (c == Player ? " (você)" : "") + "  ·  ";
                string name = nick + c.Data.name.Split(',')[0];
                _tabLine[c] = name + "   nv " + c.Level + "   " + c.Kills + " / " + c.Deaths + " / " + c.AssistCount +
                              "   dano " + Mathf.RoundToInt(c.DamageDealtToHeroes) + (c.IsDead ? "   (morto)" : "");
                // Atributos vindos dos itens (já com os tetos do GDD aplicados).
                sb.Length = 0;
                foreach (var stat in AllStats)
                {
                    float v = c.Stats.Get(stat);
                    if (v <= 0f) continue;
                    if (sb.Length > 0) sb.Append("  ·  ");
                    sb.Append(ItemText.StatName(stat)).Append(' ').Append(ItemText.FormatValue(stat, v));
                }
                _tabStats[c] = sb.Length > 0 ? sb.ToString() : "Sem atributos de itens ainda.";
            }
            FillScoreboard(match);
        }

        /// <summary>
        /// Placar completo: para cada jogador, nível, A/M/A (abates, mortes, assistências), dano em heróis, itens e os
        /// atributos que os itens dão. Seu time em azul, inimigos em vermelho.
        /// </summary>
        private void FillScoreboard(MatchManager match)
        {
            float s = S;
            int count = _tabOrder.Count;
            float w = Mathf.Min(Screen.width - 40 * s, 900 * s);
            float headerH = 40 * s, teamH = 26 * s;
            // Até 10 jogadores (5x5): as linhas encolhem para o placar caber na tela.
            float room = Screen.height - 84 * s - headerH - 2 * teamH - 16 * s;
            float rowH = Mathf.Min(74 * s, room / Mathf.Max(1, count));
            bool relayout = count != _scoreLayoutCount;
            if (relayout)
            {
                _scoreLayoutCount = count;
                float h = headerH + 2 * teamH + count * rowH + 16 * s;
                _scoreRect = new Rect(Screen.width / 2f - w / 2f, 74 * s, w, h);
                Put(_scorePanel, _scoreRect);
                Put(_scoreTitle, 14 * s, 6 * s, w - 72 * s, 30 * s);
                Put(_scoreClose, w - 44 * s, 6 * s, 36 * s, 30 * s);
            }
            SetText(_scoreTitle, _tabTitle);

            var st = match.State;
            float y = headerH;
            float tile = Mathf.Clamp(rowH - 40 * s, 14 * s, 30 * s), gap = 4 * s;
            int lastTeam = -1, header = 0;
            for (int i = 0; i < MaxRows; i++)
            {
                var row = _rows[i];
                var c = i < count ? _tabOrder[i] : null;
                Show(row.Root, c != null);
                if (c == null) continue;
                bool ally = c.Team == Player.Team;
                Color side = ally ? new Color(0.4f, 0.7f, 1f) : new Color(1f, 0.4f, 0.4f);
                // Cabeçalho de cada time com o total de abates (o que conta para a vitória).
                if (c.Team != lastTeam && header < 2)
                {
                    lastTeam = c.Team;
                    var ht = _teamHeaders[header++];
                    Show(ht, true);
                    if (relayout) Put(ht, 14 * s, y, w - 28 * s, teamH);
                    string head = (ally ? "Seu time" : "Inimigos") + " (" + (c.Team == 0 ? "azul" : "vermelho") + ")  ·  " +
                                  st.Kills(c.Team) + " / " + st.Rules.KillTarget + " abates";
                    ht.text = "<color=" + (c.Team == 0 ? "#66B3FF" : "#FF6666") + ">" + head + "</color>";
                    y += teamH;
                }
                if (relayout || row.Root.anchoredPosition.y != -y)
                {
                    float rh = rowH - 6 * s, face = rh - 8 * s, left = 12 * s + face + 10 * s, rw = w - 16 * s;
                    Put(row.Root, 8 * s, y, rw, rh);
                    Put(row.Back, 0f, 0f, rw, rh);
                    Put(row.Side, 0f, 0f, 5 * s, rh);
                    Put(row.FaceBorder, 12 * s - 2 * s, 4 * s - 2 * s, face + 4 * s, face + 4 * s);
                    Put(row.Face, 12 * s, 4 * s, face, face);
                    Put(row.Dead, 12 * s, 4 * s, face, face);
                    Put(row.Line, left, 2 * s, rw - left - 6 * s, 26 * s);
                    for (int k = 0; k < RowItems; k++) Put(row.Items[k], left + k * (tile + gap), 28 * s, tile, tile);
                    float statsX = left + RowItems * (tile + gap) + 8 * s;
                    Put(row.Stats, statsX, 26 * s, rw - statsX - 6 * s, tile + 6 * s);
                }
                row.Back.color = c == Player ? new Color(1f, 1f, 1f, 0.10f) : new Color(1f, 1f, 1f, 0.04f);
                row.Side.color = side;
                row.FaceBorder.color = side;
                var portrait = ChampionPortraits.Get(c.Data);
                if (row.Face.texture != portrait) row.Face.texture = portrait;
                Show(row.Dead, c.IsDead);
                if (_tabLine.TryGetValue(c, out var line)) SetText(row.Line, line);
                if (_tabStats.TryGetValue(c, out var stats)) SetText(row.Stats, stats);
                // Itens: ícones na ordem do inventário.
                var items = c.Inventory.Items;
                for (int k = 0; k < RowItems; k++)
                {
                    bool has = k < items.Count;
                    Show(row.Items[k], has);
                    if (!has) continue;
                    var tex = ItemIcons.Get(items[k].Definition);
                    if (row.Items[k].texture != tex) row.Items[k].texture = tex;
                    SetText(row.ItemLevels[k], items[k].Level > 1 ? LevelTag(items[k].Level) : "");
                }
                y += rowH;
            }
            for (; header < 2; header++) Show(_teamHeaders[header], false);
        }

        private void UpdateScoreboard(MatchManager match)
        {
            if (!_tabOpen) return;
            if (_scoreLayoutCount < 0 && _tabOrder.Count > 0) FillScoreboard(match);
            PlayerControls.BlockedRect = _scoreRect;
        }

        // ---------- fim de partida (só sem as telas fora da partida) ----------

        private Rect _endRect;

        private void BuildEnd(MatchManager match)
        {
            MenuKit.Clear(_endLayer);
            var st = match.State;
            float s = S;
            // Linhas por time (até 5 cada); a caixa cresce com o número de jogadores.
            float line = (match.Champions.Count > 4 ? 24f : 30f) * s, teamH = 28 * s;
            float h = 60 * s + 2 * teamH + match.Champions.Count * line + 110 * s;
            _endRect = new Rect(Screen.width / 2f - 280 * s, Screen.height / 2f - h / 2f, 560 * s, h);
            var panel = Box(_endLayer, new Color(0, 0, 0, 0.85f), "Fim de partida");
            Put(panel, _endRect);
            var title = Label(panel.transform, 32, TextAnchor.MiddleCenter, FontStyle.Bold, false);
            title.fontSize = Mathf.RoundToInt(32 * s);
            title.text = st.Winner == MatchState.Draw ? "Empate" : st.Winner == MatchManager.LocalTeam ? "Vitória!" : "Derrota";
            Put(title, 0f, 10 * s, _endRect.width, 40 * s);
            float y = 60 * s;
            for (int team = 0; team < MatchSetup.TeamCount; team++)
            {
                string side = team == 0 ? "Azul" : "Vermelho";
                string mark = team == st.Winner ? "  · venceu" : "";
                var head = Label(panel.transform, 15, TextAnchor.MiddleLeft, FontStyle.Normal, false);
                head.fontSize = Mathf.RoundToInt(15 * s);
                head.text = "<color=" + (team == 0 ? "#66B3FF" : "#FF6666") + "><b>" + side + (team == MatchManager.LocalTeam ? " (seu time)" : "") +
                            "  ·  " + st.Kills(team) + " abates" + mark + "</b></color>";
                Put(head, 20 * s, y, _endRect.width - 40 * s, teamH);
                y += teamH;
                foreach (var c in match.Champions)
                {
                    if (c.Team != team) continue;
                    bool mvp = c == match.BestOf(c.Team);
                    string tag = mvp ? (c.Team == st.Winner ? "  [MVP]" : "  [destaque]") : "";
                    string nick = string.IsNullOrEmpty(c.Nickname) ? "" : c.Nickname + " · ";
                    var t = Label(panel.transform, 15, TextAnchor.MiddleLeft, FontStyle.Normal, false);
                    t.fontSize = Mathf.RoundToInt(15 * s);
                    t.text = nick + c.DisplayName.Split(',')[0] + "  " + c.Kills + "/" + c.Deaths + "/" + c.AssistCount + "  ·  dano " +
                             Mathf.RoundToInt(c.DamageDealtToHeroes) + "  ·  pontos " + match.ScoreOf(c).ToString("0.0") + tag;
                    Put(t, 34 * s, y, _endRect.width - 54 * s, line);
                    y += line;
                }
            }
            var reward = Label(panel.transform, 20, TextAnchor.MiddleCenter, FontStyle.Bold, false);
            reward.fontSize = Mathf.RoundToInt(20 * s);
            reward.text = "+" + ProfileStore.LastReward + " " + ProfileRules.CurrencyName + "  (total " + ProfileStore.Current.Currency + ")";
            Put(reward, 0f, h - 100 * s, _endRect.width, 30 * s);
            var back = TextButton(panel.transform, "Voltar ao menu", () =>
            {
                Time.timeScale = 1f;
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            });
            MenuKit.TextOf(back).fontSize = Mathf.RoundToInt(16 * s);
            Put(back, _endRect.width * 0.5f - 100 * s, h - 60 * s, 200 * s, 44 * s);
        }

        // ---------- utilidades ----------

        private static string Format(float seconds)
        {
            int s = Mathf.CeilToInt(seconds);
            return (s / 60) + ":" + (s % 60).ToString("00");
        }

        /// <summary>Ponto dos toques (origem embaixo à esquerda) para o do layout (origem em cima à esquerda).</summary>
        private static Vector2 Gui(Vector2 bottomLeft) => new Vector2(bottomLeft.x, Screen.height - bottomLeft.y);
    }
}
