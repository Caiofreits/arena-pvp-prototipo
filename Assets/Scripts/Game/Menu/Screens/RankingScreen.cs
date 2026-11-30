using Arena.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Arena.Game
{
    /// <summary>
    /// Ranking e temporada: sua divisão em destaque (emblema, pontos e barra até a próxima), a classificação e, ao lado,
    /// a lista dos melhores. Abas 1x1 e Equipe (2x2 e 3x3). Sem servidor, a lista dos melhores é de exemplo e só a sua
    /// linha é de verdade.
    /// </summary>
    public sealed class RankingScreen : MenuScreen
    {
        private static readonly string[] SampleNames =
        {
            "Lumen", "Kairo_77", "Vespera", "TitãDoNorte", "Mirai", "Corvo", "Brisa", "Zé Raiz", "Alana", "Okami", "Tupã", "Nix",
        };
        private static readonly int[] SamplePoints = { 1840, 1765, 1690, 1610, 1540, 1460, 1380, 1290, 1180, 1060, 940, 820 };

        private RankedQueue _queue = RankedQueue.Solo;
        private Button _soloTab, _teamTab;
        private Image _emblem;
        private Text _tier, _points, _placement, _lockNote;
        private RectTransform _fill, _list;

        protected override void Build()
        {
            Background();
            Header("Ranking · Temporada 1", false);

            _soloTab = MenuKit.Button(Root, "1x1", ButtonKind.Tab, () => SetQueue(RankedQueue.Solo), 18);
            MenuKit.Place(_soloTab, Anchor.TopLeft, 20, 84, 180, 46);
            _teamTab = MenuKit.Button(Root, "Equipe (2x2 e 3x3)", ButtonKind.Tab, () => SetQueue(RankedQueue.Equipe), 18);
            MenuKit.Place(_teamTab, Anchor.TopLeft, 210, 84, 190, 46);

            var card = MenuKit.Rounded(Root, MenuKit.Alpha(MenuKit.Panel, 0.95f), "Sua divisão");
            MenuKit.Place(card, Anchor.TopLeft, 20, 144, 380, 330);
            var emblemHolder = MenuKit.Node(card.transform, "Emblema");
            MenuKit.Place(emblemHolder, Anchor.Top, 0, 26, 150, 150);
            _emblem = MenuKit.Rounded(emblemHolder, MenuKit.Muted, "Losango");
            var er = (RectTransform)_emblem.transform;
            er.anchorMin = er.anchorMax = er.pivot = new Vector2(0.5f, 0.5f);
            er.sizeDelta = new Vector2(104f, 104f);
            er.localRotation = Quaternion.Euler(0f, 0f, 45f);
            _tier = MenuKit.Label(card.transform, "", 30, MenuKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            MenuKit.Place(_tier, Anchor.Top, 0, 190, 360, 40);
            _points = MenuKit.Label(card.transform, "", 17, MenuKit.Muted, TextAnchor.MiddleCenter);
            MenuKit.Place(_points, Anchor.Top, 0, 232, 360, 26);
            _fill = MenuKit.Bar(card.transform, MenuKit.Gold, out var back);
            MenuKit.Place(back, Anchor.Top, 0, 268, 320, 12);
            _lockNote = MenuKit.Label(card.transform, "", 15, MenuKit.Gold, TextAnchor.MiddleCenter);
            MenuKit.Place(_lockNote, Anchor.Bottom, 0, 10, 360, 36);

            var placement = MenuKit.Rounded(Root, MenuKit.Alpha(MenuKit.Panel, 0.95f), "Classificação");
            MenuKit.Place(placement, Anchor.TopLeft, 20, 486, 380, 96);
            _placement = MenuKit.Label(placement.transform, "", 17, MenuKit.Ink, TextAnchor.MiddleLeft);
            MenuKit.Stretch(_placement, 20, 8, 20, 8);

            var season = MenuKit.Rounded(Root, MenuKit.Alpha(MenuKit.Panel, 0.95f), "Temporada");
            MenuKit.Place(season, Anchor.TopLeft, 20, 594, 380, 106);
            var seasonText = MenuKit.Label(season.transform,
                "<b>Temporada 1</b>  <color=#98A3BA>· cerca de 3 meses</color>\n<size=15><color=#98A3BA>Com o servidor: data de fim e recompensa por divisão. " +
                "Ganhar dá 20 pontos e perder tira 20; o MVP ganha 3 a mais ou perde 3 a menos.</color></size>", 17, MenuKit.Ink, TextAnchor.UpperLeft);
            MenuKit.Stretch(seasonText, 20, 12, 20, 8);

            var listTitle = MenuKit.Label(Root, "Melhores da temporada  <size=15><color=#F0AD3C>(exemplo até ter servidor; só a sua linha é real)</color></size>",
                19, MenuKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuKit.Stretch(listTitle, 420, 84, 20, 590);
            var scroll = MenuKit.Scroll(Root, out _list, Vector2.zero, 6f, 2f);
            MenuKit.Stretch(scroll, 420, 144, 20, 20);
        }

        protected override void OnShow() => SetQueue(_queue);

        private void SetQueue(RankedQueue q)
        {
            _queue = q;
            MenuKit.SetKind(_soloTab, q == RankedQueue.Solo ? ButtonKind.TabOn : ButtonKind.Tab);
            MenuKit.SetKind(_teamTab, q == RankedQueue.Equipe ? ButtonKind.TabOn : ButtonKind.Tab);
            var a = AccountStore.Current;
            var r = a.Rank(q);
            bool placing = RankRules.InPlacement(r);
            var tier = RankRules.TierOf(r.points);
            _emblem.color = placing ? MenuKit.Line : MenuWidgets.TierColor(tier);
            _tier.text = placing ? "Sem divisão" : RankRules.Label(r);
            if (placing)
            {
                _points.text = "Jogue as " + RankRules.PlacementMatches + " partidas de classificação";
                MenuKit.SetBar(_fill, (float)r.placementPlayed / RankRules.PlacementMatches);
            }
            else if (tier == RankTier.Mestre)
            {
                _points.text = RankRules.PointsInDivision(r.points) + " pontos no Mestre";
                MenuKit.SetBar(_fill, 1f);
            }
            else
            {
                int pts = RankRules.PointsInDivision(r.points);
                _points.text = pts + " / " + RankRules.PointsPerDivision + " pontos até a próxima divisão";
                MenuKit.SetBar(_fill, pts / (float)RankRules.PointsPerDivision);
            }
            bool unlocked = AccountStore.RankedUnlocked(Db);
            _lockNote.text = unlocked ? "" : "A ranqueada libera no nível " + RankedUnlockRules.RequiredLevel + " com " + RankedUnlockRules.RequiredChampions + " campeões";
            _placement.text = placing
                ? "<b>Classificação: " + r.placementPlayed + " de " + RankRules.PlacementMatches + "</b>\n<size=15><color=#98A3BA>" + r.placementWins +
                  " vitórias. Com 5 vitórias você começa no Ouro III; sem vitórias, no Bronze II.</color></size>"
                : "<b>Classificado</b>\n<size=15><color=#98A3BA>" + r.placementWins + " vitórias em " + RankRules.PlacementMatches + " partidas de classificação.</color></size>";
            FillList(r, placing);
        }

        private void FillList(RankData mine, bool placing)
        {
            MenuKit.Clear(_list);
            bool placed = false;
            int position = 1;
            for (int i = 0; i < SampleNames.Length; i++)
            {
                // Na aba de equipe os exemplos têm outros pontos, para as listas não ficarem iguais.
                int pts = _queue == RankedQueue.Solo ? SamplePoints[i] : SamplePoints[i] - 35 * (i % 3);
                if (!placed && !placing && mine.points >= pts)
                {
                    Row(position++, ProfileStore.Nickname + " (você)", mine.points, true);
                    placed = true;
                }
                Row(position++, SampleNames[(i + (_queue == RankedQueue.Solo ? 0 : 5)) % SampleNames.Length], pts, false);
            }
            if (!placed)
            {
                if (placing) PlacementRow();
                else Row(position, ProfileStore.Nickname + " (você)", mine.points, true);
            }
        }

        private void Row(int position, string name, int points, bool me)
        {
            var row = MenuKit.Row(_list, 52, me ? MenuKit.Hex("26365A") : MenuKit.Alpha(MenuKit.Panel, 0.95f), name);
            var pos = MenuKit.Label(row.transform, "#" + position, 18, me ? MenuKit.Gold : MenuKit.Muted, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuKit.Place(pos, Anchor.Left, 16, 0, 60, 40);
            var nm = MenuKit.Label(row.transform, name, 18, MenuKit.Ink, TextAnchor.MiddleLeft, me ? FontStyle.Bold : FontStyle.Normal);
            MenuKit.Stretch(nm, 84, 0, 330, 0);
            var tier = RankRules.TierOf(points);
            var div = new RankData { points = points, placementPlayed = RankRules.PlacementMatches };
            var label = MenuKit.Label(row.transform, RankRules.Label(div), 17, MenuWidgets.TierColor(tier), TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuKit.Place(label, Anchor.Right, 170, 0, 150, 40);
            var pts = MenuKit.Label(row.transform, MenuWidgets.Thousands(points) + " pts", 17, MenuKit.Muted, TextAnchor.MiddleRight);
            MenuKit.Place(pts, Anchor.Right, 16, 0, 140, 40);
        }

        private void PlacementRow()
        {
            var row = MenuKit.Row(_list, 52, MenuKit.Hex("26365A"), "Você");
            var nm = MenuKit.Label(row.transform, ProfileStore.Nickname + " (você)  <color=#98A3BA>· em classificação</color>", 18, MenuKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuKit.Stretch(nm, 84, 0, 16, 0);
        }
    }
}
