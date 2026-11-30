using Arena.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Arena.Game
{
    /// <summary>
    /// Fim de partida: resultado e placar de abates no topo, tabela de cada time (A/M/A, dano e pontos, MVP e destaque
    /// marcados), o MVP, a Essência ganha parte por parte, a experiência da conta e os pontos da ranqueada.
    /// Voltar ao grupo mantém o grupo junto para jogar de novo.
    /// </summary>
    public sealed class EndScreen : MenuScreen
    {
        private const float RowHeight = 38f;

        private Text _title, _subtitle, _mvpTitle, _mvpName, _reward, _level, _rank;
        private RawImage _mvpPortrait;
        private RectTransform _xpFill;
        private Image _rankPanel;
        private RectTransform _table;

        protected override void Build()
        {
            Background(0.9f);
            _title = MenuKit.Label(Root, "", 46, MenuKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold, "Resultado");
            MenuKit.Place(_title, Anchor.Top, 0, 14, 700, 58);
            _subtitle = MenuKit.Label(Root, "", 19, MenuKit.Muted, TextAnchor.MiddleCenter);
            MenuKit.Place(_subtitle, Anchor.Top, 0, 70, 900, 28);

            var tableBg = MenuKit.Rounded(Root, MenuKit.Alpha(MenuKit.Panel, 0.95f), "Placar");
            MenuKit.Stretch(tableBg, 20, 108, 420, 106);
            _table = (RectTransform)tableBg.transform;

            var mvp = MenuKit.Rounded(Root, MenuKit.Alpha(MenuKit.Panel, 0.95f), "MVP");
            MenuKit.Place(mvp, Anchor.TopRight, 20, 108, 380, 124);
            _mvpPortrait = MenuWidgets.Portrait(mvp.transform, null);
            MenuKit.Place((RectTransform)_mvpPortrait.transform.parent, Anchor.Left, 14, 0, 96, 96);
            _mvpTitle = MenuKit.Label(mvp.transform, "", 17, MenuKit.Gold, TextAnchor.LowerLeft, FontStyle.Bold);
            MenuKit.Place(_mvpTitle, Anchor.TopLeft, 124, 18, 240, 30);
            _mvpName = MenuKit.Label(mvp.transform, "", 21, MenuKit.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            MenuKit.Place(_mvpName, Anchor.TopLeft, 124, 50, 240, 60);

            var reward = MenuKit.Rounded(Root, MenuKit.Alpha(MenuKit.Panel, 0.95f), "Recompensa");
            MenuKit.Place(reward, Anchor.TopRight, 20, 244, 380, 168);
            _reward = MenuKit.Label(reward.transform, "", 19, MenuKit.Ink, TextAnchor.UpperLeft);
            _reward.lineSpacing = 1.15f;
            MenuKit.Stretch(_reward, 20, 14, 20, 10);

            var level = MenuKit.Rounded(Root, MenuKit.Alpha(MenuKit.Panel, 0.95f), "Nível da conta");
            MenuKit.Place(level, Anchor.TopRight, 20, 424, 380, 86);
            _level = MenuKit.Label(level.transform, "", 18, MenuKit.Ink, TextAnchor.UpperLeft);
            MenuKit.Stretch(_level, 20, 12, 20, 34);
            _xpFill = MenuKit.Bar(level.transform, MenuKit.Blue, out var xpBack);
            MenuKit.Place(xpBack, Anchor.Bottom, 0, 14, 340, 12);

            _rankPanel = MenuKit.Rounded(Root, MenuKit.Alpha(MenuKit.Panel, 0.95f), "Ranqueada");
            MenuKit.Place(_rankPanel, Anchor.TopRight, 20, 522, 380, 70);
            _rank = MenuKit.Label(_rankPanel.transform, "", 18, MenuKit.Ink, TextAnchor.MiddleLeft);
            MenuKit.Stretch(_rank, 20, 0, 20, 0);

            var home = MenuKit.Button(Root, "Tela inicial", ButtonKind.Normal, () => M.LeaveMatch(false), 21);
            MenuKit.Place(home, Anchor.BottomLeft, 20, 22, 240, 70);
            var again = MenuKit.Button(Root, "VOLTAR AO GRUPO", ButtonKind.Primary, () => M.LeaveMatch(true), 26);
            MenuKit.Place(again, Anchor.BottomRight, 20, 20, 380, 80);
        }

        public override bool OnBack()
        {
            M.LeaveMatch(true);
            return true;
        }

        protected override void OnShow()
        {
            var match = MatchManager.Instance;
            var r = AccountStore.LastMatch;
            if (match == null || match.State == null) return;
            var st = match.State;
            int local = MatchManager.LocalTeam;
            var outcome = r != null ? r.outcome
                : st.Winner == MatchState.Draw ? MatchOutcome.Empate : st.Winner == local ? MatchOutcome.Vitoria : MatchOutcome.Derrota;
            _title.text = outcome == MatchOutcome.Vitoria ? "Vitória!" : outcome == MatchOutcome.Empate ? "Empate" : "Derrota";
            _title.color = outcome == MatchOutcome.Vitoria ? MenuKit.Gold : outcome == MatchOutcome.Empate ? MenuKit.Ink : MenuKit.Red;
            var theme = MapThemes.All[Mathf.Clamp(MenuSession.MapIndex, 0, MapThemes.All.Length - 1)];
            _subtitle.text = "<color=#4FA3FF>Azul " + st.Kills(0) + "</color>  x  <color=#FF6363>" + st.Kills(1) + " Vermelho</color>   ·   " +
                             AccountStore.QueueName(MenuSession.Queue) + " " + match.ModeLabel + "   ·   " + theme.Name;

            BuildTable(match);

            // MVP do jogo: o destaque do time vencedor (no empate, o maior dos dois).
            int mvpTeam = st.Winner == MatchState.Draw ? -1 : st.Winner;
            Champion mvp = null;
            for (int team = 0; team < MatchSetup.TeamCount; team++)
            {
                if (mvpTeam >= 0 && team != mvpTeam) continue;
                var best = match.BestOf(team);
                if (best != null && (mvp == null || match.ScoreOf(best) > match.ScoreOf(mvp))) mvp = best;
            }
            _mvpTitle.text = mvpTeam >= 0 ? "MVP DA PARTIDA" : "DESTAQUE DA PARTIDA";
            _mvpName.text = mvp != null ? (string.IsNullOrEmpty(mvp.Nickname) ? "" : mvp.Nickname + "\n") +
                                          "<size=16><color=#98A3BA>" + mvp.DisplayName.Split(',')[0] + "</color></size>" : "";
            _mvpPortrait.texture = mvp != null ? ChampionPortraits.Get(mvp.Data) : null;
            _mvpPortrait.enabled = mvp != null;

            bool best0 = r != null && r.bestOfTeam;
            var sb = new System.Text.StringBuilder();
            sb.Append("Partida terminada  <color=#F0AD3C>+").Append(ProfileRules.MatchBase).Append("</color>\n");
            if (outcome == MatchOutcome.Vitoria) sb.Append("Vitória  <color=#F0AD3C>+").Append(ProfileRules.WinBonus).Append("</color>\n");
            else if (outcome == MatchOutcome.Empate) sb.Append("Empate  <color=#F0AD3C>+").Append(ProfileRules.DrawBonus).Append("</color>\n");
            if (best0)
            {
                bool win = outcome == MatchOutcome.Vitoria;
                sb.Append(win ? "MVP" : "Destaque do time").Append("  <color=#F0AD3C>+")
                    .Append(win ? ProfileRules.MvpBonus : ProfileRules.HighlightBonus).Append("</color>\n");
            }
            sb.Append("<b>Total  <color=#F0AD3C>+").Append(ProfileStore.LastReward).Append(" ").Append(ProfileRules.CurrencyName)
                .Append("</color></b>\n<size=15><color=#98A3BA>Saldo: ").Append(MenuWidgets.Thousands(ProfileStore.Current.Currency)).Append("</color></size>");
            _reward.text = sb.ToString();

            var a = AccountStore.Current;
            int level = a.Level;
            int xp = r != null ? r.xp : 0;
            bool up = level > AccountStore.LevelBeforeLastMatch && AccountStore.LevelBeforeLastMatch > 0;
            _level.text = (up ? "<color=#5CCB8A><b>Subiu para o nível " + level + "!</b></color>" : "Nível " + level) +
                          "  <color=#98A3BA>+" + xp + " de experiência</color>";
            MenuKit.SetBar(_xpFill, (float)AccountLevelRules.XpIntoLevel(a.xp) / AccountLevelRules.XpToNext(level));

            bool ranked = MenuSession.Queue == QueueKind.Ranqueada && r != null;
            _rankPanel.gameObject.SetActive(ranked);
            if (ranked)
            {
                var rank = a.Rank(RankRules.QueueFor(match.TeamSize(local)));
                if (RankRules.InPlacement(rank)) _rank.text = "Classificação: " + rank.placementPlayed + " de " + RankRules.PlacementMatches;
                else if (r.placed)
                    _rank.text = "Classificado: <b>" + RankRules.Label(rank) + "</b>";
                else
                    _rank.text = (r.rankDelta >= 0 ? "<color=#5CCB8A>+" : "<color=#FF6363>") + r.rankDelta + " pontos</color>  ·  " +
                                 RankRules.Label(rank) + " (" + RankRules.PointsInDivision(rank.points) + "/" + RankRules.PointsPerDivision + ")";
            }
        }

        private void BuildTable(MatchManager match)
        {
            MenuKit.Clear(_table);
            var st = match.State;
            float y = 14f;
            TableHeader(y);
            y += 30f;
            for (int team = 0; team < MatchSetup.TeamCount; team++)
            {
                bool won = st.Winner == team;
                var title = MenuKit.Label(_table, (team == 0 ? "<color=#4FA3FF>TIME AZUL</color>" : "<color=#FF6363>TIME VERMELHO</color>") +
                                                  "  ·  " + st.Kills(team) + " abates" + (won ? "  ·  venceu" : "") +
                                                  (team == MatchManager.LocalTeam ? "  <color=#98A3BA>(seu time)</color>" : ""), 17, MenuKit.Ink,
                    TextAnchor.MiddleLeft, FontStyle.Bold);
                MenuKit.Place(title, Anchor.TopLeft, 18, y, 700, 28);
                y += 30f;
                foreach (var c in match.Champions)
                {
                    if (c.Team != team) continue;
                    PlayerRow(match, c, y);
                    y += RowHeight;
                }
                y += 8f;
            }
        }

        private void TableHeader(float y)
        {
            Column("Jogador", 58, y, 300, MenuKit.Muted, TextAnchor.MiddleLeft);
            Column("A/M/A", 370, y, 100, MenuKit.Muted, TextAnchor.MiddleCenter);
            Column("Dano", 470, y, 100, MenuKit.Muted, TextAnchor.MiddleCenter);
            Column("Pontos", 570, y, 90, MenuKit.Muted, TextAnchor.MiddleCenter);
        }

        private void PlayerRow(MatchManager match, Champion c, float y)
        {
            if (c.IsLocalPlayer)
            {
                var mine = MenuKit.Rounded(_table, MenuKit.Alpha(MenuKit.Hex("26365A"), 0.9f), "Você");
                MenuKit.Place(mine, Anchor.TopLeft, 10, y, 760, RowHeight - 4);
            }
            var portrait = MenuWidgets.Portrait(_table, c.Data);
            MenuKit.Place((RectTransform)portrait.transform.parent, Anchor.TopLeft, 18, y + 1, 32, 32);
            string nick = string.IsNullOrEmpty(c.Nickname) ? "" : c.Nickname + "  ";
            Column(nick + "<color=#98A3BA>" + c.DisplayName.Split(',')[0] + "</color>", 58, y, 310, MenuKit.Ink, TextAnchor.MiddleLeft);
            Column(c.Kills + "/" + c.Deaths + "/" + c.AssistCount, 370, y, 100, MenuKit.Ink, TextAnchor.MiddleCenter);
            Column(MenuWidgets.Thousands(Mathf.RoundToInt(c.DamageDealtToHeroes)), 470, y, 100, MenuKit.Ink, TextAnchor.MiddleCenter);
            Column(match.ScoreOf(c).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ','), 570, y, 90, MenuKit.Ink,
                TextAnchor.MiddleCenter);
            if (c == match.BestOf(c.Team))
            {
                bool winner = c.Team == match.State.Winner;
                var tag = MenuKit.Box(_table, winner ? MenuKit.Gold : MenuKit.Panel2, "Selo", MenuKit.Pill);
                MenuKit.Place(tag, Anchor.TopLeft, 668, y + 6, 96, 24);
                var t = MenuKit.Label(tag.transform, winner ? "MVP" : "destaque", 14, winner ? MenuKit.GoldDark : MenuKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
                MenuKit.Stretch(t, 0, 0, 0, 0);
            }
        }

        private void Column(string text, float x, float y, float w, Color color, TextAnchor align)
        {
            var t = MenuKit.Label(_table, text, 17, color, align);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            MenuKit.Place(t, Anchor.TopLeft, x, y, w, RowHeight - 4);
        }
    }
}
