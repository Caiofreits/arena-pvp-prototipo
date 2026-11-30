using Arena.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Arena.Game
{
    /// <summary>
    /// Grupo e fila: as vagas do grupo (você e convites), o chat do grupo e Buscar partida. Grupos enfrentam grupos
    /// (GDD). Na fase 1 não há servidor: a busca é simulada em poucos segundos e as vagas vazias viram bots.
    /// </summary>
    public sealed class LobbyScreen : MenuScreen
    {
        private const float SearchSeconds = 3.2f;
        private const float EstimatedSeconds = 5f;
        private const float AcceptSeconds = 10f;

        private enum State { Idle, Searching, Found, Waiting }

        private Text _title, _info, _status;
        private Button _search;
        private Text _searchText;
        private readonly RectTransform[] _slots = new RectTransform[3];
        private readonly RawImage[] _slotImages = new RawImage[3];
        private readonly Text[] _slotNames = new Text[3];
        private readonly GameObject[] _invites = new GameObject[3];
        private Image _found;
        private Text _foundMode;
        private Button _accept;
        private Text _acceptText;
        private State _state;
        private float _timer;
        private int _shownSecond = -1;
        private ChampionStage _stage;

        protected override void Build()
        {
            Background();
            _title = Header("", false, "Sair do grupo");
            _info = MenuKit.Label(Root, "", 17, MenuKit.Muted, TextAnchor.MiddleCenter);
            MenuKit.Place(_info, Anchor.Top, 0, 66, 760, 28);

            for (int i = 0; i < _slots.Length; i++)
            {
                var frame = MenuKit.Rounded(Root, MenuKit.Alpha(MenuKit.Stage, 0.95f), "Vaga " + i);
                _slots[i] = (RectTransform)frame.transform;
                _slotImages[i] = MenuKit.Raw(frame.transform, null, "Campeão");
                MenuKit.Stretch(_slotImages[i], 6, 6, 6, 48);
                _slotNames[i] = MenuKit.Label(frame.transform, "", 19, MenuKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
                MenuKit.Place(_slotNames[i], Anchor.Bottom, 0, 8, 280, 34);
                var invite = MenuKit.Button(frame.transform, "+ Convidar amigo", ButtonKind.Ghost, () => M.Push<FriendsPanel>(), 20);
                MenuKit.Stretch(invite, 0, 0, 0, 0);
                _invites[i] = invite.gameObject;
            }

            var chat = MenuKit.Rounded(Root, MenuKit.Alpha(MenuKit.Panel, 0.95f), "Chat do grupo");
            MenuKit.Place(chat, Anchor.BottomLeft, 20, 20, 470, 110);
            var chatTitle = MenuKit.Label(chat.transform, "Chat do grupo", 19, MenuKit.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            MenuKit.Stretch(chatTitle, 18, 12, 18, 60);
            var chatText = MenuKit.Label(chat.transform, "Com amigos no grupo, as mensagens aparecem aqui (precisa do servidor).", 15, MenuKit.Muted, TextAnchor.UpperLeft);
            MenuKit.Stretch(chatText, 18, 42, 18, 8);

            _status = MenuKit.Label(Root, "", 19, MenuKit.Ink, TextAnchor.MiddleRight, FontStyle.Bold, "Situação da busca");
            MenuKit.Place(_status, Anchor.BottomRight, 20, 136, 420, 30);
            _search = MenuKit.Button(Root, "BUSCAR PARTIDA", ButtonKind.Primary, ToggleSearch, 30);
            MenuKit.Place(_search, Anchor.BottomRight, 20, 20, 360, 110);
            _searchText = MenuKit.TextOf(_search);

            // Aviso de partida encontrada, por cima de tudo.
            _found = MenuKit.Box(Root, MenuKit.Alpha(Color.black, 0.6f), "Partida encontrada");
            _found.raycastTarget = true;
            MenuKit.Stretch(_found, 0, 0, 0, 0);
            var card = MenuKit.Rounded(_found.transform, MenuKit.Panel, "Cartão");
            MenuKit.Place(card, Anchor.Center, 0, 0, 540, 300);
            var foundTitle = MenuKit.Label(card.transform, "Partida encontrada!", 34, MenuKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            MenuKit.Place(foundTitle, Anchor.Top, 0, 28, 500, 50);
            _foundMode = MenuKit.Label(card.transform, "", 20, MenuKit.Muted, TextAnchor.MiddleCenter);
            MenuKit.Place(_foundMode, Anchor.Top, 0, 86, 500, 60);
            var decline = MenuKit.Button(card.transform, "Recusar", ButtonKind.Normal, Decline, 21);
            MenuKit.Place(decline, Anchor.BottomLeft, 30, 28, 200, 70);
            _accept = MenuKit.Button(card.transform, "ACEITAR", ButtonKind.Primary, Accept, 26);
            MenuKit.Place(_accept, Anchor.BottomRight, 30, 28, 260, 70);
            _acceptText = MenuKit.TextOf(_accept);
            _found.gameObject.SetActive(false);
        }

        protected override void OnShow()
        {
            var setup = PrototypeBootstrap.Setup;
            var queue = MenuSession.Queue;
            _title.text = MenuWidgets.ModeText(queue, setup);
            var a = AccountStore.Current;
            if (queue == QueueKind.Ranqueada)
            {
                var rank = a.Rank(RankRules.QueueFor(setup.PlayersPerTeam));
                _info.text = (setup.PlayersPerTeam == 1 ? "Ranking 1x1: " : "Ranking de equipe (2x2 e 3x3): ") + RankRules.Label(rank) +
                             (RankRules.InPlacement(rank) ? "" : " · " + RankRules.PointsInDivision(rank.points) + " pontos");
            }
            else _info.text = "Partida sem pontos · vagas sem jogador ficam com bots";

            int per = Mathf.Min(3, setup.PlayersPerTeam);
            const float w = 300f, h = 390f, gap = 30f;
            float total = per * w + (per - 1) * gap;
            for (int i = 0; i < _slots.Length; i++)
            {
                bool on = i < per;
                _slots[i].gameObject.SetActive(on);
                if (!on) continue;
                MenuKit.Place(_slots[i], Anchor.Center, -total / 2f + w / 2f + i * (w + gap), -20, w, h);
                bool me = i == 0;
                _invites[i].SetActive(!me);
                _slotImages[i].gameObject.SetActive(me);
                _slotNames[i].text = me ? ProfileStore.Nickname + "  <size=15><color=#F0AD3C>líder</color></size>" : "";
            }
            _stage = M.Stage(1);
            _stage.Show(AccountStore.Favorite(Db));
            _stage.Acquire();
            _slotImages[0].texture = _stage.Texture;
            SetState(State.Idle);
        }

        protected override void OnHide()
        {
            if (_stage != null) _stage.Release();
            _found.gameObject.SetActive(false);
        }

        public override bool OnBack()
        {
            if (_state == State.Idle) return false;
            if (_state == State.Found) Decline();
            else SetState(State.Idle);
            return true;
        }

        /// <summary>Capturas do editor: começa a busca como se o botão tivesse sido tocado.</summary>
        public void StartSearchForCaptures() => SetState(State.Searching);

        private void ToggleSearch()
        {
            SetState(_state == State.Idle ? State.Searching : State.Idle);
        }

        private void SetState(State s)
        {
            _state = s;
            _timer = 0f;
            _shownSecond = -1;
            _found.gameObject.SetActive(s == State.Found);
            switch (s)
            {
                case State.Idle:
                    _searchText.text = "BUSCAR PARTIDA";
                    MenuKit.SetKind(_search, ButtonKind.Primary);
                    _status.text = "";
                    break;
                case State.Searching:
                    _searchText.text = "CANCELAR BUSCA";
                    MenuKit.SetKind(_search, ButtonKind.Normal);
                    break;
                case State.Found:
                    _foundMode.text = MenuWidgets.ModeText(MenuSession.Queue, PrototypeBootstrap.Setup) + "\n<size=16>Busca simulada: no online, os outros jogadores também aceitam.</size>";
                    break;
                case State.Waiting:
                    _status.text = "Aguardando os outros jogadores...";
                    break;
            }
        }

        public override void Tick(float dt)
        {
            if (_state == State.Idle) return;
            _timer += dt;
            int second = Mathf.FloorToInt(_timer);
            switch (_state)
            {
                case State.Searching:
                    if (second != _shownSecond)
                    {
                        _shownSecond = second;
                        _status.text = "Buscando " + Clock(_timer) + "  ·  estimado " + Clock(EstimatedSeconds);
                    }
                    if (_timer >= SearchSeconds) SetState(State.Found);
                    break;
                case State.Found:
                    if (second != _shownSecond)
                    {
                        _shownSecond = second;
                        _acceptText.text = "ACEITAR (" + Mathf.CeilToInt(AcceptSeconds - _timer) + ")";
                    }
                    if (_timer >= AcceptSeconds) Decline();
                    break;
                case State.Waiting:
                    if (_timer >= 1f) GoToVote();
                    break;
            }
        }

        private void Accept()
        {
            M.Pre.Begin(MenuSession.Queue, PrototypeBootstrap.Setup);
            SetState(State.Waiting);
        }

        private void Decline()
        {
            SetState(State.Idle);
            M.Toast("Partida recusada. Você pode buscar de novo.");
        }

        private void GoToVote()
        {
            _state = State.Idle;
            M.Push<MapVoteScreen>();
        }
    }
}
