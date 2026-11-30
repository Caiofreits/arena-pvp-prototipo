using Arena.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Arena.Game
{
    /// <summary>
    /// Voto do mapa antes da seleção de campeões (Caio, 29/11). Cada jogador vota num dos três mapas em 10 s e pode
    /// mudar o voto; ganha o mais votado e o empate é sorteado entre os mais votados (<see cref="MapVoteRules"/>).
    /// Na fase 1 os bots votam sozinhos em momentos diferentes.
    /// </summary>
    public sealed class MapVoteScreen : MenuScreen
    {
        private const float ResultSeconds = 1.6f;

        private readonly Image[] _cards = new Image[3];
        private readonly Text[] _counts = new Text[3];
        private readonly Image[] _marks = new Image[3];
        private Text _timer, _result;
        private float[] _botAt;
        private int[] _botChoice;
        private float _time;
        private int _winner = -1;
        private float _resultTime;
        private int _shownSecond = -1;

        protected override void Build()
        {
            Background(0.94f);
            Header("Vote no mapa", false, null);
            _timer = MenuKit.Label(Root, "", 26, MenuKit.Gold, TextAnchor.MiddleRight, FontStyle.Bold, "Tempo");
            MenuKit.Place(_timer, Anchor.TopRight, 30, 16, 200, 52);

            var maps = MapThemes.All;
            for (int i = 0; i < _cards.Length && i < maps.Length; i++)
            {
                int index = i;
                var theme = maps[i];
                var card = MenuKit.Rounded(Root, MenuKit.Panel, theme.Name);
                card.raycastTarget = true;
                MenuKit.Place(card, Anchor.Center, (i - 1) * 390, 20, 360, 440);
                var button = card.gameObject.AddComponent<Button>();
                button.targetGraphic = card;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.onClick.AddListener(() => Vote(index));
                _cards[i] = card;

                // Faixa com as cores do mapa (chão e névoa) no lugar de uma imagem, até ter arte.
                var ground = MenuKit.Rounded(card.transform, theme.GroundA, "Chão");
                MenuKit.Place(ground, Anchor.Top, 0, 12, 336, 200);
                var fog = MenuKit.Box(ground.transform, MenuKit.Alpha(theme.Fog, 0.55f), "Névoa");
                MenuKit.Place(fog, Anchor.Top, 0, 0, 336, 80);
                var path = MenuKit.Box(ground.transform, theme.Path, "Caminho");
                MenuKit.Place(path, Anchor.Center, 0, 30, 336, 26);

                var name = MenuKit.Label(card.transform, theme.Name, 26, MenuKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
                MenuKit.Place(name, Anchor.Top, 0, 226, 340, 40);
                var tag = MenuKit.Label(card.transform, theme.Tagline, 16, MenuKit.Muted, TextAnchor.UpperCenter);
                MenuKit.Place(tag, Anchor.Top, 0, 270, 320, 70);
                _counts[i] = MenuKit.Label(card.transform, "", 22, MenuKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold, "Votos");
                MenuKit.Place(_counts[i], Anchor.Bottom, 0, 22, 320, 40);
                _marks[i] = MenuKit.Box(card.transform, MenuKit.Gold, "Seu voto", MenuKit.Pill);
                MenuKit.Place(_marks[i], Anchor.Bottom, 0, 70, 150, 8);
            }

            _result = MenuKit.Label(Root, "", 24, MenuKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold, "Resultado");
            MenuKit.Place(_result, Anchor.Bottom, 0, 22, 900, 40);
        }

        protected override void OnShow()
        {
            var pre = M.Pre;
            _time = 0f;
            _winner = -1;
            _shownSecond = -1;
            _result.text = "Toque num mapa para votar. Dá para mudar o voto até o tempo acabar.";
            _botAt = new float[pre.Count];
            _botChoice = new int[pre.Count];
            for (int i = 0; i < pre.Count; i++)
            {
                pre.Votes[i] = MapVoteRules.NoVote;
                _botAt[i] = 1f + (float)pre.Rng.NextDouble() * 6.5f;
                _botChoice[i] = pre.Rng.Next(MapThemes.All.Length);
            }
            Refresh();
        }

        public override bool OnBack()
        {
            M.Toast("A partida já foi aceita: escolha o mapa e o campeão.");
            return true;
        }

        private void Vote(int map)
        {
            if (_winner >= 0) return;
            M.Pre.Votes[PreMatch.PlayerSlot] = map;
            Refresh();
        }

        private void Refresh()
        {
            var votes = M.Pre.Votes;
            int mine = votes[PreMatch.PlayerSlot];
            for (int i = 0; i < _cards.Length; i++)
            {
                if (_cards[i] == null) continue;
                int n = MapVoteRules.Count(votes, i);
                _counts[i].text = n == 0 ? "sem votos" : n == 1 ? "1 voto" : n + " votos";
                _marks[i].gameObject.SetActive(mine == i);
                bool win = _winner == i;
                _cards[i].color = win ? MenuKit.Hex("3A4C74") : mine == i ? MenuKit.Panel2 : MenuKit.Panel;
            }
        }

        public override void Tick(float dt)
        {
            if (_winner >= 0)
            {
                _resultTime += dt;
                if (_resultTime >= ResultSeconds)
                {
                    M.Pre.MapIndex = _winner;
                    M.Replace<ChampionSelectScreen>();
                }
                return;
            }
            _time += dt;
            var pre = M.Pre;
            bool changed = false;
            bool allVoted = true;
            for (int i = 0; i < pre.Count; i++)
            {
                if (i == PreMatch.PlayerSlot)
                {
                    if (pre.Votes[i] == MapVoteRules.NoVote) allVoted = false;
                    continue;
                }
                if (pre.Votes[i] == MapVoteRules.NoVote && _time >= _botAt[i])
                {
                    pre.Votes[i] = _botChoice[i];
                    changed = true;
                }
                if (pre.Votes[i] == MapVoteRules.NoVote) allVoted = false;
            }
            if (changed) Refresh();
            int second = Mathf.CeilToInt(MapVoteRules.VoteSeconds - _time);
            if (second != _shownSecond)
            {
                _shownSecond = second;
                _timer.text = Clock(MapVoteRules.VoteSeconds - _time);
            }
            if (_time >= MapVoteRules.VoteSeconds || allVoted && _time >= 2f) Finish();
        }

        private void Finish()
        {
            _winner = MapVoteRules.Winner(M.Pre.Votes, MapThemes.All.Length, M.Pre.Rng);
            _resultTime = 0f;
            _timer.text = "";
            _result.text = MapThemes.All[_winner].Name + " venceu a votação!";
            Refresh();
        }
    }
}
