using System.Collections.Generic;
using Arena.Core;
using Arena.Core.Data;
using UnityEngine;
using UnityEngine.UI;

namespace Arena.Game
{
    /// <summary>
    /// Perfil: apelido (editável), nível da conta, divisão em cada ranking, estatísticas e o histórico das últimas 20
    /// partidas. Na fase 1 tudo fica salvo no aparelho (<see cref="AccountStore"/>).
    /// </summary>
    public sealed class ProfileScreen : MenuScreen
    {
        private InputField _nick;
        private Text _avatar, _level, _xp, _solo, _team, _stats, _empty;
        private RectTransform _xpFill, _history;
        private readonly RawImage[] _top = new RawImage[3];
        private readonly Text[] _topText = new Text[3];
        private readonly List<ChampionPlays> _plays = new List<ChampionPlays>();

        protected override void Build()
        {
            Background();
            Header("Perfil", true);

            var card = MenuKit.Rounded(Root, MenuKit.Alpha(MenuKit.Panel, 0.95f), "Conta");
            MenuKit.Place(card, Anchor.TopLeft, 20, 80, 560, 156);
            _avatar = MenuKit.Initial(card.transform, "J", MenuKit.Hex("3D6FB8"), 100, true);
            MenuKit.Place((RectTransform)_avatar.transform.parent, Anchor.Left, 20, 0, 100, 100);
            _nick = MenuWidgets.Field(card.transform, ProfileStore.Nickname, "Seu apelido", ProfileStore.NicknameMaxLength, v =>
            {
                ProfileStore.Nickname = v;
                _nick.text = ProfileStore.Nickname;
                _avatar.text = ProfileStore.Nickname.Substring(0, 1).ToUpperInvariant();
            }, 22);
            MenuKit.Place(_nick, Anchor.TopLeft, 140, 18, 300, 48);
            var edit = MenuKit.Label(card.transform, "toque para editar", 13, MenuKit.Muted, TextAnchor.MiddleLeft);
            MenuKit.Place(edit, Anchor.TopLeft, 448, 18, 110, 48);
            _level = MenuKit.Label(card.transform, "", 20, MenuKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuKit.Place(_level, Anchor.TopLeft, 140, 74, 200, 28);
            _xp = MenuKit.Label(card.transform, "", 14, MenuKit.Muted, TextAnchor.MiddleRight);
            MenuKit.Place(_xp, Anchor.TopRight, 20, 74, 200, 28);
            _xpFill = MenuKit.Bar(card.transform, MenuKit.Blue, out var xpBack);
            MenuKit.Place(xpBack, Anchor.TopLeft, 140, 106, 400, 12);
            var code = MenuKit.Label(card.transform, "Código de amigo: chega com o servidor", 14, MenuKit.Muted, TextAnchor.MiddleLeft);
            MenuKit.Place(code, Anchor.TopLeft, 140, 124, 400, 22);

            _solo = RankCard(600, "RANKING 1x1");
            _team = RankCard(920, "RANKING DE EQUIPE");

            var stats = MenuKit.Rounded(Root, MenuKit.Alpha(MenuKit.Panel, 0.95f), "Estatísticas");
            MenuKit.Place(stats, Anchor.TopLeft, 20, 252, 560, 448);
            var statsTitle = MenuKit.Label(stats.transform, "Estatísticas", 20, MenuKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuKit.Place(statsTitle, Anchor.TopLeft, 20, 14, 400, 30);
            _stats = MenuKit.Label(stats.transform, "", 18, MenuKit.Ink, TextAnchor.UpperLeft);
            _stats.lineSpacing = 1.2f;
            MenuKit.Place(_stats, Anchor.TopLeft, 20, 52, 520, 210);
            var topTitle = MenuKit.Label(stats.transform, "Mais jogados", 18, MenuKit.Muted, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuKit.Place(topTitle, Anchor.TopLeft, 20, 270, 400, 26);
            for (int i = 0; i < _top.Length; i++)
            {
                _top[i] = MenuWidgets.Portrait(stats.transform, null);
                MenuKit.Place((RectTransform)_top[i].transform.parent, Anchor.TopLeft, 20 + i * 176, 304, 84, 84);
                _topText[i] = MenuKit.Label(stats.transform, "", 14, MenuKit.Ink, TextAnchor.UpperLeft);
                MenuKit.Place(_topText[i], Anchor.TopLeft, 110 + i * 176, 306, 80, 120);
            }

            var historyTitle = MenuKit.Label(Root, "Últimas partidas", 20, MenuKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuKit.Stretch(historyTitle, 600, 252, 20, 438);
            var scroll = MenuKit.Scroll(Root, out _history, Vector2.zero, 8f, 2f);
            MenuKit.Stretch(scroll, 600, 288, 20, 20);
            _empty = MenuKit.Label(Root, "Nenhuma partida ainda. Jogue uma para ver o histórico aqui.", 17, MenuKit.Muted, TextAnchor.UpperCenter);
            MenuKit.Stretch(_empty, 600, 320, 20, 20);
        }

        private Text RankCard(float x, string title)
        {
            var card = MenuKit.Rounded(Root, MenuKit.Alpha(MenuKit.Panel, 0.95f), title);
            MenuKit.Place(card, Anchor.TopLeft, x, 80, 300, 156);
            var t = MenuKit.Label(card.transform, title, 15, MenuKit.Muted, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuKit.Place(t, Anchor.TopLeft, 20, 14, 260, 24);
            var value = MenuKit.Label(card.transform, "", 22, MenuKit.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            MenuKit.Place(value, Anchor.TopLeft, 20, 46, 260, 100);
            return value;
        }

        protected override void OnShow()
        {
            var a = AccountStore.Current;
            _nick.text = ProfileStore.Nickname;
            _avatar.text = ProfileStore.Nickname.Substring(0, 1).ToUpperInvariant();
            int level = a.Level;
            _level.text = "Nível " + level;
            int into = AccountLevelRules.XpIntoLevel(a.xp), need = AccountLevelRules.XpToNext(level);
            _xp.text = into + " / " + need + " de experiência";
            MenuKit.SetBar(_xpFill, (float)into / need);

            bool unlocked = AccountStore.RankedUnlocked(Db);
            _solo.text = RankText(a.solo, unlocked);
            _team.text = RankText(a.team, unlocked);

            float kda = a.deaths > 0 ? (float)(a.kills + a.assists) / a.deaths : a.kills + a.assists;
            _stats.text =
                "Partidas: <b>" + a.matches + "</b>\n" +
                "Vitórias: <b>" + a.wins + "</b>  <color=#98A3BA>(" + Mathf.RoundToInt(a.WinRate * 100f) + "%)</color>   Empates: <b>" + a.draws + "</b>\n" +
                "Média por partida: <b>" + MenuWidgets.Num(a.AverageKills) + " / " + MenuWidgets.Num(a.AverageDeaths) + " / " +
                MenuWidgets.Num(a.AverageAssists) + "</b>  <color=#98A3BA>(A/M/A)</color>\n" +
                "Abates + assistências por morte: <b>" + MenuWidgets.Num(kda) + "</b>\n" +
                "MVP ou destaque do time: <b>" + a.bestOfTeam + "</b>\n" +
                "Campeões liberados: <b>" + AccountStore.OwnedCount(Db) + " de " + Db.ChampionOrder.Count + "</b>";

            a.MostPlayed(_top.Length, _plays);
            for (int i = 0; i < _top.Length; i++)
            {
                bool on = i < _plays.Count && Db.Champions.ContainsKey(_plays[i].id);
                _top[i].transform.parent.gameObject.SetActive(on);
                _topText[i].gameObject.SetActive(on);
                if (!on) continue;
                var c = Db.Champions[_plays[i].id];
                _top[i].texture = ChampionPortraits.Get(c);
                _top[i].enabled = true;
                _topText[i].text = "<b>" + c.name.Split(',')[0] + "</b>\n" + _plays[i].matches + (_plays[i].matches == 1 ? " partida" : " partidas") +
                                   "\n" + _plays[i].wins + (_plays[i].wins == 1 ? " vitória" : " vitórias");
            }
            FillHistory(a);
        }

        private static string RankText(RankData r, bool unlocked)
        {
            if (!unlocked) return "Trancado\n<size=15><color=#98A3BA>Nível " + RankedUnlockRules.RequiredLevel + " e " + RankedUnlockRules.RequiredChampions + " campeões</color></size>";
            if (RankRules.InPlacement(r)) return RankRules.Label(r) + "\n<size=15><color=#98A3BA>" + r.placementWins + " vitórias até agora</color></size>";
            var tier = RankRules.TierOf(r.points);
            return "<color=#" + ColorUtility.ToHtmlStringRGB(MenuWidgets.TierColor(tier)) + ">" + RankRules.Label(r) + "</color>\n<size=15><color=#98A3BA>" +
                   RankRules.PointsInDivision(r.points) + (tier == RankTier.Mestre ? " pontos" : " / " + RankRules.PointsPerDivision + " pontos") + "</color></size>";
        }

        private void FillHistory(AccountRecord a)
        {
            MenuKit.Clear(_history);
            _empty.gameObject.SetActive(a.history.Count == 0);
            foreach (var r in a.history)
            {
                var row = MenuKit.Row(_history, 70, MenuKit.Alpha(MenuKit.Panel, 0.95f), "Partida");
                var stripe = MenuKit.Box(row.transform, MenuWidgets.OutcomeColor(r.outcome), "Resultado");
                MenuKit.Place(stripe, Anchor.Left, 0, 0, 6, 70);
                Db.Champions.TryGetValue(r.champion ?? "", out var c);
                var portrait = MenuWidgets.Portrait(row.transform, c);
                MenuKit.Place((RectTransform)portrait.transform.parent, Anchor.Left, 16, 0, 52, 52);
                var line1 = MenuKit.Label(row.transform, "<b><color=#" + ColorUtility.ToHtmlStringRGB(MenuWidgets.OutcomeColor(r.outcome)) + ">" +
                                                         MenuWidgets.OutcomeName(r.outcome) + "</color></b>  " + r.queue + " " + r.mode +
                                                         "  <color=#98A3BA>· " + r.map + "</color>", 16, MenuKit.Ink, TextAnchor.LowerLeft);
                MenuKit.Stretch(line1, 80, 6, 170, 36);
                string champ = c != null ? c.name.Split(',')[0] : r.champion;
                var line2 = MenuKit.Label(row.transform, champ + "  ·  " + r.kills + "/" + r.deaths + "/" + r.assists + "  ·  " +
                                                         MenuWidgets.Thousands(r.damage) + " de dano  ·  placar " + r.teamKills + " x " + r.enemyKills +
                                                         (r.bestOfTeam ? "  ·  <color=#F0AD3C>MVP</color>" : ""), 14, MenuKit.Muted, TextAnchor.UpperLeft);
                MenuKit.Stretch(line2, 80, 36, 170, 6);
                string right = "<color=#F0AD3C>+" + r.reward + "</color>";
                if (r.queue == "Ranqueada" && r.rankDelta != 0) right += "\n" + (r.rankDelta > 0 ? "<color=#5CCB8A>+" : "<color=#FF6363>") + r.rankDelta + " pts</color>";
                var reward = MenuKit.Label(row.transform, right, 16, MenuKit.Ink, TextAnchor.MiddleRight, FontStyle.Bold);
                MenuKit.Place(reward, Anchor.Right, 16, 0, 150, 60);
            }
        }
    }
}
