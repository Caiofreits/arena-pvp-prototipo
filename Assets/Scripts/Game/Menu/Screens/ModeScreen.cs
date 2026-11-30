using Arena.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Arena.Game
{
    /// <summary>
    /// Escolher modo: três cartões (Casual, Ranqueada e Personalizada) com o tamanho do time embaixo de cada um.
    /// A ranqueada fica trancada até o nível de conta 10 com 3 campeões (Caio, 29/11).
    /// </summary>
    public sealed class ModeScreen : MenuScreen
    {
        private Text _rankedStatus, _casualStatus;
        private Image _rankedLock;
        private Text _rankedLockText;
        private readonly Button[] _casual = new Button[3];
        private readonly Button[] _ranked = new Button[3];

        protected override void Build()
        {
            Background();
            Header("Escolher modo", false);

            _casualStatus = Card(-390, "CASUAL", "Partidas sem pontos. Vagas sem jogador ficam com bots.", MenuKit.Blue, out var casualCard);
            for (int i = 0; i < 3; i++)
            {
                int players = i + 1;
                _casual[i] = SizeButton(casualCard, i, players + "x" + players, () => Pick(QueueKind.Casual, players));
            }

            _rankedStatus = Card(0, "RANQUEADA", "1x1 tem ranking próprio; 2x2 e 3x3 dividem o ranking de equipe.", MenuKit.Gold, out var rankedCard);
            for (int i = 0; i < 3; i++)
            {
                int players = i + 1;
                _ranked[i] = SizeButton(rankedCard, i, players + "x" + players, () => Pick(QueueKind.Ranqueada, players));
            }
            _rankedLock = MenuKit.Rounded(rankedCard, MenuKit.Alpha(MenuKit.Bg, 0.88f), "Trancada");
            MenuKit.Stretch(_rankedLock, 0, 0, 0, 0);
            _rankedLock.raycastTarget = true;
            _rankedLockText = MenuKit.Label(_rankedLock.transform, "", 20, MenuKit.Ink, TextAnchor.MiddleCenter);
            MenuKit.Stretch(_rankedLockText, 24, 24, 24, 24);

            Card(390, "PERSONALIZADA", "Sua sala, suas regras: de 1x1 a 5x5, tempo e meta de abates.", MenuKit.Green, out var customCard);
            var create = MenuKit.Button(customCard, "Criar sala", ButtonKind.Primary, CreateRoom, 21);
            MenuKit.Place(create, Anchor.BottomLeft, 22, 24, 152, 62);
            var join = MenuKit.Button(customCard, "Entrar com código", ButtonKind.Normal,
                () => M.Toast("Entrar com código chega com o servidor."), 17);
            MenuKit.Place(join, Anchor.BottomRight, 22, 24, 152, 62);
        }

        private Text Card(float x, string title, string text, Color accent, out Transform card)
        {
            var bg = MenuKit.Rounded(Root, MenuKit.Panel, title);
            MenuKit.Place(bg, Anchor.Center, x, 30, 360, 440);
            var stripe = MenuKit.Rounded(bg.transform, accent, "Cor");
            MenuKit.Place(stripe, Anchor.Top, 0, 0, 360, 10);
            var t = MenuKit.Label(bg.transform, title, 32, accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            MenuKit.Place(t, Anchor.Top, 0, 46, 320, 50);
            var body = MenuKit.Label(bg.transform, text, 18, MenuKit.Muted, TextAnchor.UpperCenter);
            MenuKit.Place(body, Anchor.Top, 0, 112, 300, 80);
            var status = MenuKit.Label(bg.transform, "", 20, MenuKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold, "Situação");
            MenuKit.Place(status, Anchor.Top, 0, 210, 320, 70);
            card = bg.transform;
            return status;
        }

        private static Button SizeButton(Transform card, int index, string label, System.Action onClick)
        {
            var b = MenuKit.Button(card, label, ButtonKind.Normal, onClick, 22);
            MenuKit.Place(b, Anchor.Bottom, (index - 1) * 108, 24, 98, 62);
            return b;
        }

        protected override void OnShow()
        {
            var a = AccountStore.Current;
            bool unlocked = AccountStore.RankedUnlocked(Db);
            _rankedLock.gameObject.SetActive(!unlocked);
            int owned = AccountStore.OwnedCount(Db);
            _rankedLockText.text = "Ranqueada trancada\n\n<size=17><color=#98A3BA>Nível de conta " + Mathf.Min(a.Level, RankedUnlockRules.RequiredLevel) +
                " de " + RankedUnlockRules.RequiredLevel + "\nCampeões " + Mathf.Min(owned, RankedUnlockRules.RequiredChampions) + " de " +
                RankedUnlockRules.RequiredChampions + "</color></size>";
            _rankedStatus.text = "1x1: " + RankRules.Label(a.solo) + "\nEquipe: " + RankRules.Label(a.team);
            _casualStatus.text = a.matches + (a.matches == 1 ? " partida jogada" : " partidas jogadas");

            var setup = PrototypeBootstrap.Setup;
            for (int i = 0; i < 3; i++)
            {
                bool on = setup.Mode != MatchMode.Personalizada && setup.PlayersPerTeam == i + 1;
                MenuKit.SetKind(_casual[i], on && MenuSession.Queue == QueueKind.Casual ? ButtonKind.Primary : ButtonKind.Normal);
                MenuKit.SetKind(_ranked[i], on && MenuSession.Queue == QueueKind.Ranqueada ? ButtonKind.Primary : ButtonKind.Normal);
            }
        }

        private void Pick(QueueKind queue, int players)
        {
            MenuSession.Queue = queue;
            M.Bootstrap.ApplySetup(MatchSetup.For(players == 1 ? MatchMode.Duelo1x1 : players == 2 ? MatchMode.Dupla2x2 : MatchMode.Trio3x3));
            M.Replace<LobbyScreen>();
        }

        private void CreateRoom()
        {
            MenuSession.Queue = QueueKind.Personalizada;
            if (PrototypeBootstrap.Setup.Mode != MatchMode.Personalizada)
                M.Bootstrap.ApplySetup(MatchSetup.Custom(3, MatchSetup.DefaultMinutes, MatchSetup.DefaultKillTarget(3)));
            M.Replace<CustomRoomScreen>();
        }
    }
}
