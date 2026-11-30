using Arena.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Arena.Game
{
    /// <summary>
    /// Sala personalizada: times azul e vermelho dos lados e as regras no meio (mapa escolhido pelo dono, tamanho de
    /// 1x1 a 5x5, tempo e meta de abates). Na fase 1 a sala é local: as vagas vazias ficam com bots.
    /// </summary>
    public sealed class CustomRoomScreen : MenuScreen
    {
        private const int MaxSlots = MatchSetup.MaxPlayersPerTeam;

        private readonly Text[] _blue = new Text[MaxSlots];
        private readonly Text[] _red = new Text[MaxSlots];
        private readonly Image[] _blueRows = new Image[MaxSlots];
        private readonly Image[] _redRows = new Image[MaxSlots];
        private readonly Button[] _maps = new Button[3];
        private Text _size, _minutes, _target, _code;
        private string _roomCode;

        protected override void Build()
        {
            Background();
            Header("Sala de " + ProfileStore.Nickname, false, "Sair");

            Team(Anchor.TopLeft, "TIME AZUL", MenuKit.Blue, _blue, _blueRows);
            Team(Anchor.TopRight, "TIME VERMELHO", MenuKit.Red, _red, _redRows);

            // Regras no meio
            var mid = MenuKit.Rounded(Root, MenuKit.Alpha(MenuKit.Panel, 0.95f), "Regras");
            MenuKit.Place(mid, Anchor.Top, 0, 84, 440, 500);
            var mapTitle = MenuKit.Label(mid.transform, "Mapa", 18, MenuKit.Muted, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuKit.Place(mapTitle, Anchor.TopLeft, 22, 14, 300, 26);
            var maps = MapThemes.All;
            for (int i = 0; i < maps.Length && i < _maps.Length; i++)
            {
                int index = i;
                _maps[i] = MenuKit.Button(mid.transform, maps[i].Name, ButtonKind.Normal, () => SetMap(index), 16);
                MenuKit.Place(_maps[i], Anchor.TopLeft, 22, 44 + i * 58, 396, 50);
            }
            _size = Stepper(mid.transform, 230, "Tamanho", d => ChangeSize(d));
            _minutes = Stepper(mid.transform, 300, "Tempo", d => ChangeMinutes(d));
            _target = Stepper(mid.transform, 370, "Meta de abates", d => ChangeTarget(d));
            var bots = MenuKit.Label(mid.transform, "Vagas vazias ficam com bots que lutam e farmam de verdade.", 15, MenuKit.Muted, TextAnchor.MiddleCenter);
            MenuKit.Place(bots, Anchor.Bottom, 0, 16, 400, 50);

            // Rodapé
            var codeBg = MenuKit.Box(Root, MenuKit.Alpha(MenuKit.Panel2, 0.95f), "Código", MenuKit.Pill);
            MenuKit.Place(codeBg, Anchor.BottomLeft, 20, 26, 300, 64);
            _code = MenuKit.Label(codeBg.transform, "", 20, MenuKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            MenuKit.Stretch(_code, 10, 0, 10, 0);
            var invite = MenuKit.Button(Root, "Convidar", ButtonKind.Normal, () => M.Push<FriendsPanel>(), 20);
            MenuKit.Place(invite, Anchor.Bottom, -110, 26, 200, 64);
            var swap = MenuKit.Button(Root, "Trocar de time", ButtonKind.Normal,
                () => M.Toast("Trocar de time chega com amigos na sala (precisa do servidor)."), 18);
            MenuKit.Place(swap, Anchor.Bottom, 110, 26, 200, 64);
            var start = MenuKit.Button(Root, "COMEÇAR", ButtonKind.Primary, Begin, 30);
            MenuKit.Place(start, Anchor.BottomRight, 20, 20, 330, 84);
        }

        private void Team(Anchor side, string title, Color color, Text[] names, Image[] rows)
        {
            var panel = MenuKit.Rounded(Root, MenuKit.Alpha(MenuKit.Panel, 0.95f), title);
            MenuKit.Place(panel, side, 20, 84, 330, 500);
            var t = MenuKit.Label(panel.transform, title, 22, color, TextAnchor.MiddleCenter, FontStyle.Bold);
            MenuKit.Place(t, Anchor.Top, 0, 12, 300, 36);
            for (int i = 0; i < MaxSlots; i++)
            {
                rows[i] = MenuKit.Rounded(panel.transform, MenuKit.Panel2, "Vaga " + i);
                MenuKit.Place(rows[i], Anchor.Top, 0, 60 + i * 86, 296, 74);
                var stripe = MenuKit.Box(rows[i].transform, color, "Cor");
                MenuKit.Place(stripe, Anchor.Left, 0, 0, 6, 74);
                names[i] = MenuKit.Label(rows[i].transform, "", 19, MenuKit.Ink, TextAnchor.MiddleLeft);
                MenuKit.Stretch(names[i], 22, 0, 12, 0);
            }
        }

        private Text Stepper(Transform parent, float y, string label, System.Action<int> change)
        {
            var name = MenuKit.Label(parent, label, 18, MenuKit.Muted, TextAnchor.MiddleLeft);
            MenuKit.Place(name, Anchor.TopLeft, 22, y, 160, 56);
            var minus = MenuKit.Button(parent, "-", ButtonKind.Normal, () => change(-1), 28);
            MenuKit.Place(minus, Anchor.TopRight, 168, y, 56, 56);
            var value = MenuKit.Label(parent, "", 20, MenuKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            MenuKit.Place(value, Anchor.TopRight, 80, y, 88, 56);
            var plus = MenuKit.Button(parent, "+", ButtonKind.Normal, () => change(1), 28);
            MenuKit.Place(plus, Anchor.TopRight, 22, y, 56, 56);
            return value;
        }

        protected override void OnShow()
        {
            if (string.IsNullOrEmpty(_roomCode))
            {
                const string letters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
                var rng = new System.Random(System.Environment.TickCount);
                var chars = new char[4];
                for (int i = 0; i < chars.Length; i++) chars[i] = letters[rng.Next(letters.Length)];
                _roomCode = new string(chars);
            }
            _code.text = "Código da sala: " + _roomCode;
            Refresh();
        }

        private void Refresh()
        {
            var s = PrototypeBootstrap.Setup;
            _size.text = s.PlayersPerTeam + "x" + s.PlayersPerTeam;
            _minutes.text = s.Minutes + " min";
            _target.text = s.KillTarget.ToString();
            for (int i = 0; i < MaxSlots; i++)
            {
                bool on = i < s.PlayersPerTeam;
                _blueRows[i].gameObject.SetActive(on);
                _redRows[i].gameObject.SetActive(on);
                _blue[i].text = i == 0 ? ProfileStore.Nickname + "  <size=15><color=#F0AD3C>dono</color></size>" : "Bot aliado " + i;
                _red[i].text = "Bot inimigo " + (i + 1);
            }
            int map = M.Bootstrap.MapIndex;
            for (int i = 0; i < _maps.Length; i++)
                if (_maps[i] != null) MenuKit.SetKind(_maps[i], i == map ? ButtonKind.TabOn : ButtonKind.Normal);
        }

        private void SetMap(int index)
        {
            M.Bootstrap.SetMap(index);
            Refresh();
        }

        private void ChangeSize(int delta)
        {
            var s = PrototypeBootstrap.Setup;
            int players = s.PlayersPerTeam + delta;
            // Ao mudar o tamanho do time, a meta vai junto para o padrão do novo tamanho.
            M.Bootstrap.ApplySetup(MatchSetup.Custom(players, s.Minutes, MatchSetup.DefaultKillTarget(players)));
            Refresh();
        }

        private void ChangeMinutes(int delta)
        {
            var s = PrototypeBootstrap.Setup;
            M.Bootstrap.ApplySetup(MatchSetup.Custom(s.PlayersPerTeam, s.Minutes + delta, s.KillTarget));
            Refresh();
        }

        private void ChangeTarget(int delta)
        {
            var s = PrototypeBootstrap.Setup;
            M.Bootstrap.ApplySetup(MatchSetup.Custom(s.PlayersPerTeam, s.Minutes, s.KillTarget + delta * MatchSetup.KillTargetStep));
            Refresh();
        }

        private void Begin()
        {
            MenuSession.Queue = QueueKind.Personalizada;
            M.Pre.Begin(QueueKind.Personalizada, PrototypeBootstrap.Setup);
            M.Pre.MapIndex = M.Bootstrap.MapIndex;
            M.Push<ChampionSelectScreen>();
        }
    }
}
