using System;
using System.Collections.Generic;
using Arena.Core;
using Arena.Core.Data;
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
    /// Telas fora da partida (plano aprovado por Caio, 29/11): monta o Canvas, guarda a pilha de telas (Voltar volta
    /// para a anterior; no Android o botão de voltar faz o mesmo), mostra avisos curtos e confirmações, e cuida da
    /// vitrine 3D. Some durante a partida e volta com a tela de fim de partida.
    /// </summary>
    public sealed class MenuController : MonoBehaviour
    {
        public static MenuController Instance { get; private set; }

        public PrototypeBootstrap Bootstrap { get; private set; }
        public GameDatabase Db { get; private set; }
        public RectTransform Root { get; private set; }

        /// <summary>Escolhas da partida que está sendo montada (fila, vagas, votos e campeões).</summary>
        public readonly PreMatch Pre = new PreMatch();

        private Canvas _canvas;
        private readonly Dictionary<Type, MenuScreen> _screens = new Dictionary<Type, MenuScreen>();
        private readonly List<MenuScreen> _stack = new List<MenuScreen>();
        private readonly List<ChampionStage> _stages = new List<ChampionStage>();
        private RectTransform _screenLayer, _overlayLayer;
        private Text _toast;
        private Image _toastBg;
        private float _toastLeft;
        private bool _hudEditing;
        private bool _inMatch;

        /// <summary>
        /// A tela de fim de partida está aberta. O minimapa e os números de dano são desenhados em OnGUI, que fica por
        /// cima do Canvas; eles consultam isto para não aparecer sobre o resultado.
        /// </summary>
        public static bool EndScreenOpen;

        // Confirmação dentro da própria tela (o celular não tem janela de diálogo).
        private Image _confirm;
        private Text _confirmTitle, _confirmBody;
        private Button _confirmOk;
        private Action _confirmAction;

        public static MenuController Create(PrototypeBootstrap bootstrap, GameDatabase db)
        {
            var go = new GameObject("Telas fora da partida", typeof(RectTransform));
            var m = go.AddComponent<MenuController>();
            m.Bootstrap = bootstrap;
            m.Db = db;
            m.Build();
            return m;
        }

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Build()
        {
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem").AddComponent<EventSystem>();
#if ARENA_INPUT_SYSTEM
                es.gameObject.AddComponent<InputSystemUIInputModule>();
#else
                es.gameObject.AddComponent<StandaloneInputModule>();
#endif
            }

            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 10;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(MenuKit.RefWidth, MenuKit.RefHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            // Celular deitado: a altura manda. Em tela mais quadrada (tablet), a largura passa a mandar.
            scaler.matchWidthOrHeight = (float)Screen.width / Mathf.Max(1, Screen.height) >= MenuKit.RefWidth / MenuKit.RefHeight ? 1f : 0f;
            gameObject.AddComponent<GraphicRaycaster>();
            Root = (RectTransform)transform;

            _screenLayer = MenuKit.Stretch(MenuKit.Node(Root, "Telas"), 0, 0, 0, 0);
            _overlayLayer = MenuKit.Stretch(MenuKit.Node(Root, "Por cima"), 0, 0, 0, 0);
            BuildConfirm();
            BuildToast();
        }

        // ---------- telas ----------

        public T Get<T>() where T : MenuScreen, new()
        {
            if (_screens.TryGetValue(typeof(T), out var s)) return (T)s;
            var screen = new T();
            screen.Create(this, screen.Overlay ? _overlayLayer : _screenLayer);
            _screens[typeof(T)] = screen;
            if (screen.Overlay) _confirm.transform.SetAsLastSibling();
            return screen;
        }

        public MenuScreen Current => _stack.Count > 0 ? _stack[_stack.Count - 1] : null;

        /// <summary>Abre a tela por cima da atual (Voltar retorna).</summary>
        public T Push<T>() where T : MenuScreen, new()
        {
            var next = Get<T>();
            var cur = Current;
            if (cur == next) return next;
            if (cur != null && !next.Overlay) cur.Hide();
            _stack.Remove(next);
            _stack.Add(next);
            next.Show();
            return next;
        }

        /// <summary>Troca a tela atual por outra (Voltar não volta para a trocada).</summary>
        public T Replace<T>() where T : MenuScreen, new()
        {
            var cur = Current;
            if (cur != null)
            {
                cur.Hide();
                _stack.RemoveAt(_stack.Count - 1);
            }
            return Push<T>();
        }

        /// <summary>Fecha tudo e abre a tela como a primeira da pilha.</summary>
        public T ShowRoot<T>() where T : MenuScreen, new()
        {
            for (int i = _stack.Count - 1; i >= 0; i--) _stack[i].Hide();
            _stack.Clear();
            return Push<T>();
        }

        public void Back()
        {
            if (_confirm.gameObject.activeSelf)
            {
                CloseConfirm();
                return;
            }
            var cur = Current;
            if (cur == null || cur.OnBack()) return;
            if (_stack.Count <= 1) return;
            cur.Hide();
            _stack.RemoveAt(_stack.Count - 1);
            var prev = Current;
            if (prev != null && !cur.Overlay) prev.Show();
        }

        /// <summary>Primeira tela ao abrir o jogo ou ao voltar de uma partida.</summary>
        public void ShowStart()
        {
            if (MenuSession.ReturnToLobby)
            {
                MenuSession.ReturnToLobby = false;
                ShowRoot<HomeScreen>();
                if (MenuSession.Queue == QueueKind.Personalizada) Push<CustomRoomScreen>();
                else Push<LobbyScreen>();
                return;
            }
            if (!AccountStore.Current.tutorialDone) ShowRoot<WelcomeScreen>();
            else ShowRoot<HomeScreen>();
        }

        // ---------- partida ----------

        /// <summary>A partida começou: as telas somem (a vitrine para de filmar).</summary>
        public void EnterMatch()
        {
            _inMatch = true;
            EndScreenOpen = false;
            for (int i = _stack.Count - 1; i >= 0; i--) _stack[i].Hide();
            _stack.Clear();
            _canvas.enabled = false;
        }

        /// <summary>Chamado pela partida ao terminar: mostra a tela de fim de partida.</summary>
        public void ShowEnd()
        {
            if (MenuSession.Tutorial) return;
            EndScreenOpen = true;
            _canvas.enabled = true;
            ShowRoot<EndScreen>();
        }

        /// <summary>Volta para as telas recarregando a cena (a partida inteira é desmontada).</summary>
        public void LeaveMatch(bool toLobby)
        {
            MenuSession.ReturnToLobby = toLobby;
            MenuSession.Tutorial = false;
            EndScreenOpen = false;
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        // ---------- vitrine ----------

        /// <summary>Vitrine número <paramref name="index"/> (criada na primeira vez). A 0 é a grande; as outras, do grupo.</summary>
        public ChampionStage Stage(int index)
        {
            while (_stages.Count <= index)
            {
                bool big = _stages.Count == 0;
                _stages.Add(new ChampionStage(Db, _stages.Count, big ? 640 : 320, big ? 640 : 400));
            }
            return _stages[index];
        }

        // ---------- avisos e confirmação ----------

        public void Toast(string message, float seconds = 2.6f)
        {
            _toast.text = message;
            _toastBg.gameObject.SetActive(true);
            _toastBg.transform.SetAsLastSibling();
            _toastLeft = seconds;
        }

        private void BuildToast()
        {
            _toastBg = MenuKit.Box(Root, MenuKit.Alpha(MenuKit.Bg, 0.94f), "Aviso", MenuKit.Pill);
            MenuKit.Place(_toastBg, Anchor.Bottom, 0, 34, 640, 54);
            _toast = MenuKit.Label(_toastBg.transform, "", 19, MenuKit.Ink, TextAnchor.MiddleCenter);
            MenuKit.Stretch(_toast, 24, 0, 24, 0);
            _toastBg.gameObject.SetActive(false);
        }

        public void Confirm(string title, string body, string ok, Action onOk, bool danger = false)
        {
            _confirmTitle.text = title;
            _confirmBody.text = body;
            MenuKit.TextOf(_confirmOk).text = ok;
            MenuKit.SetKind(_confirmOk, danger ? ButtonKind.Danger : ButtonKind.Primary);
            _confirmAction = onOk;
            _confirm.gameObject.SetActive(true);
            _confirm.transform.SetAsLastSibling();
        }

        private void CloseConfirm()
        {
            _confirm.gameObject.SetActive(false);
            _confirmAction = null;
        }

        private void BuildConfirm()
        {
            _confirm = MenuKit.Box(Root, MenuKit.Alpha(Color.black, 0.62f), "Confirmação");
            _confirm.raycastTarget = true;
            MenuKit.Stretch(_confirm, 0, 0, 0, 0);
            var card = MenuKit.Rounded(_confirm.transform, MenuKit.Panel, "Cartão");
            MenuKit.Place(card, Anchor.Center, 0, 0, 560, 280);
            _confirmTitle = MenuKit.Label(card.transform, "", 28, MenuKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            MenuKit.Place(_confirmTitle, Anchor.Top, 0, 24, 500, 44);
            _confirmBody = MenuKit.Label(card.transform, "", 19, MenuKit.Muted, TextAnchor.UpperCenter);
            MenuKit.Place(_confirmBody, Anchor.Top, 0, 78, 500, 100);
            var cancel = MenuKit.Button(card.transform, "Cancelar", ButtonKind.Normal, CloseConfirm, 20);
            MenuKit.Place(cancel, Anchor.BottomLeft, 30, 26, 235, 60);
            _confirmOk = MenuKit.Button(card.transform, "OK", ButtonKind.Primary, () =>
            {
                var action = _confirmAction;
                CloseConfirm();
                if (action != null) action();
            }, 20);
            MenuKit.Place(_confirmOk, Anchor.BottomRight, 30, 26, 235, 60);
            _confirm.gameObject.SetActive(false);
        }

        // ---------- quadro a quadro ----------

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            // Na partida quem desmonta os retratos já filmados é o HUD (dois Tick no mesmo quadro desmontariam cedo demais).
            if (!_inMatch) ChampionPortraits.Tick();
            for (int i = 0; i < _stages.Count; i++) _stages[i].Tick(dt);

            // Editar HUD continua sendo a tela antiga (OnGUI): as telas novas somem enquanto ela está aberta.
            if (_hudEditing && !HudEditor.IsOpen)
            {
                _hudEditing = false;
                _canvas.enabled = true;
            }
            if (!_canvas.enabled) return;

            var cur = Current;
            if (cur != null) cur.Tick(dt);
            if (_toastLeft > 0f)
            {
                _toastLeft -= dt;
                if (_toastLeft <= 0f) _toastBg.gameObject.SetActive(false);
            }
            if (BackPressed()) Back();
        }

        private static bool BackPressed()
        {
#if ARENA_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Escape);
#endif
        }

        public void OpenHudEditor()
        {
            _hudEditing = true;
            _canvas.enabled = false;
            HudEditor.Open();
        }

        private void OnGUI()
        {
            if (_hudEditing && HudEditor.IsOpen && !_inMatch) HudEditor.Draw();
        }
    }

    /// <summary>
    /// Base de cada tela: monta as peças uma vez (<see cref="Build"/>) e atualiza os números ao aparecer
    /// (<see cref="OnShow"/>).
    /// </summary>
    public abstract class MenuScreen
    {
        public RectTransform Root { get; private set; }
        protected MenuController M { get; private set; }
        protected GameDatabase Db => M.Db;
        /// <summary>Tela por cima da anterior (a de baixo continua visível), como o painel de amigos.</summary>
        public virtual bool Overlay => false;
        public bool Visible => Root != null && Root.gameObject.activeSelf;

        private Text _essence;

        public void Create(MenuController m, RectTransform parent)
        {
            M = m;
            Root = MenuKit.Stretch(MenuKit.Node(parent, GetType().Name), 0, 0, 0, 0);
            Build();
            Root.gameObject.SetActive(false);
        }

        public void Show()
        {
            Root.gameObject.SetActive(true);
            Root.SetAsLastSibling();
            RefreshEssence();
            OnShow();
        }

        public void Hide()
        {
            if (!Root.gameObject.activeSelf) return;
            OnHide();
            Root.gameObject.SetActive(false);
        }

        protected abstract void Build();
        protected virtual void OnShow() { }
        protected virtual void OnHide() { }
        public virtual void Tick(float dt) { }
        /// <summary>true = a tela tratou o Voltar sozinha.</summary>
        public virtual bool OnBack() => false;

        protected void RefreshEssence()
        {
            if (_essence != null) _essence.text = MenuWidgets.Thousands(ProfileStore.Current.Currency);
        }

        /// <summary>Chip com o saldo de Essência desta tela (atualizado sempre que a tela aparece).</summary>
        protected Text Essence(Anchor a, float x, float y, float w, float h)
        {
            _essence = MenuKit.EssenceChip(Root, a, x, y, w, h);
            return _essence;
        }

        /// <summary>Fundo escuro que deixa o mapa aparecer um pouco atrás.</summary>
        protected Image Background(float alpha = 0.86f)
        {
            var bg = MenuKit.Box(Root, MenuKit.Alpha(MenuKit.Bg, alpha), "Fundo");
            bg.raycastTarget = true;
            MenuKit.Stretch(bg, 0, 0, 0, 0);
            return bg;
        }

        /// <summary>Cabeçalho padrão: Voltar, título no meio e (opcional) a Essência à direita.</summary>
        protected Text Header(string title, bool essence, string backLabel = "Voltar")
        {
            if (backLabel != null)
            {
                var back = MenuKit.Button(Root, "‹  " + backLabel, ButtonKind.Normal, () => M.Back(), 19);
                MenuKit.Place(back, Anchor.TopLeft, 20, 16, 170, 52);
            }
            var t = MenuKit.Label(Root, title, 30, MenuKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold, "Título");
            MenuKit.Place(t, Anchor.Top, 0, 16, 640, 52);
            if (essence) Essence(Anchor.TopRight, 20, 18, 170, 48);
            return t;
        }

        protected static string Pad2(int v) => v < 10 ? "0" + v : v.ToString();

        protected static string Clock(float seconds)
        {
            int s = Mathf.Max(0, Mathf.CeilToInt(seconds));
            return (s / 60) + ":" + Pad2(s % 60);
        }
    }

    /// <summary>
    /// A partida que está sendo montada nas telas: fila, tamanho, vagas (o jogador é a primeira do time azul, o resto
    /// são bots na fase 1), votos do mapa e escolhas de campeão.
    /// </summary>
    public sealed class PreMatch
    {
        public QueueKind Queue;
        public MatchSetup Setup;
        public readonly List<PickEntry> Picks = new List<PickEntry>();
        public readonly List<bool> Locked = new List<bool>();
        public readonly List<string> Names = new List<string>();
        public readonly List<int> Votes = new List<int>();
        public int MapIndex;
        public const int PlayerSlot = 0;
        private System.Random _rng;

        public int Count => Picks.Count;

        /// <summary>Começa uma partida nova: vagas vazias, ninguém votou, ninguém escolheu.</summary>
        public void Begin(QueueKind queue, MatchSetup setup)
        {
            Queue = queue;
            Setup = setup;
            _rng = new System.Random(Environment.TickCount);
            Picks.Clear();
            Locked.Clear();
            Names.Clear();
            Votes.Clear();
            int per = setup.PlayersPerTeam;
            for (int team = 0; team < MatchSetup.TeamCount; team++)
            {
                for (int i = 0; i < per; i++)
                {
                    Picks.Add(new PickEntry(null, team));
                    Locked.Add(false);
                    Votes.Add(MapVoteRules.NoVote);
                    bool local = team == 0 && i == 0;
                    Names.Add(local ? ProfileStore.Nickname : per == 1 ? "Bot" : (team == 0 ? "Bot aliado " + i : "Bot inimigo " + (i + 1)));
                }
            }
        }

        public System.Random Rng => _rng ??= new System.Random(Environment.TickCount);

        public int TeamOf(int slot) => Picks[slot].Team;

        public void SetPick(int slot, string championId)
        {
            Picks[slot] = new PickEntry(championId, Picks[slot].Team);
        }

        /// <summary>Lista de preferência embaralhada para um bot (todos os campeões; bots não precisam comprar).</summary>
        public List<string> ShuffledChampions(GameDatabase db)
        {
            var list = new List<string>(db.ChampionOrder.Count);
            foreach (var c in db.ChampionOrder) list.Add(c.id);
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Rng.Next(i + 1);
                var tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
            return list;
        }

        /// <summary>Monta a escalação para o <see cref="PrototypeBootstrap"/> começar a partida.</summary>
        public MatchLineup ToLineup(GameDatabase db)
        {
            int per = Setup.PlayersPerTeam;
            var lineup = new MatchLineup
            {
                Blue = new ChampionData[per], Red = new ChampionData[per],
                BlueNames = new string[per], RedNames = new string[per],
            };
            for (int slot = 0; slot < Picks.Count; slot++)
            {
                db.Champions.TryGetValue(Picks[slot].ChampionId ?? "", out var data);
                if (data == null) data = db.ChampionOrder[0];
                int team = Picks[slot].Team;
                int i = team == 0 ? slot : slot - per;
                if (team == 0)
                {
                    lineup.Blue[i] = data;
                    lineup.BlueNames[i] = Names[slot];
                }
                else
                {
                    lineup.Red[i] = data;
                    lineup.RedNames[i] = Names[slot];
                }
            }
            return lineup;
        }
    }

    /// <summary>Campeões e apelidos de cada vaga, do jeito que a seleção deixou.</summary>
    public sealed class MatchLineup
    {
        public ChampionData[] Blue;
        public ChampionData[] Red;
        public string[] BlueNames;
        public string[] RedNames;
    }
}
