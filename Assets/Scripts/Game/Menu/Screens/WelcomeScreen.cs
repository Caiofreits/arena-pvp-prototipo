using Arena.Core;
using Arena.Core.Data;
using UnityEngine;
using UnityEngine.UI;

namespace Arena.Game
{
    /// <summary>
    /// Primeira vez no jogo: escolher o apelido e fazer o treino rápido contra um bot (Caio, 29/11), com opção de pular.
    /// </summary>
    public sealed class WelcomeScreen : MenuScreen
    {
        private InputField _nick;

        protected override void Build()
        {
            Background(0.8f);
            var card = MenuKit.Rounded(Root, MenuKit.Alpha(MenuKit.Panel, 0.97f), "Boas-vindas");
            MenuKit.Place(card, Anchor.Center, 0, 0, 700, 500);
            var title = MenuKit.Label(card.transform, "Bem-vindo à Arena", 40, MenuKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            MenuKit.Place(title, Anchor.Top, 0, 30, 640, 56);
            var ask = MenuKit.Label(card.transform, "Como você quer ser chamado?", 20, MenuKit.Ink, TextAnchor.MiddleCenter);
            MenuKit.Place(ask, Anchor.Top, 0, 104, 640, 30);
            _nick = MenuWidgets.Field(card.transform, "", "Seu apelido", ProfileStore.NicknameMaxLength, v => ProfileStore.Nickname = v, 24);
            MenuKit.Place(_nick, Anchor.Top, 0, 142, 420, 60);
            var text = MenuKit.Label(card.transform,
                "Um treino rápido (uns 3 minutos) com Torvak ensina o básico: analógico, ataque, habilidades, baú e luta contra um bot.",
                18, MenuKit.Muted, TextAnchor.UpperCenter);
            MenuKit.Place(text, Anchor.Top, 0, 226, 600, 80);
            var skip = MenuKit.Button(card.transform, "Pular treino", ButtonKind.Normal, Skip, 21);
            MenuKit.Place(skip, Anchor.BottomLeft, 40, 36, 240, 76);
            var start = MenuKit.Button(card.transform, "COMEÇAR TREINO", ButtonKind.Primary, () =>
            {
                SaveNick();
                StartTutorial(M);
            }, 26);
            MenuKit.Place(start, Anchor.BottomRight, 40, 36, 340, 76);
        }

        protected override void OnShow()
        {
            _nick.text = ProfileStore.Nickname == "Jogador" ? "" : ProfileStore.Nickname;
        }

        public override bool OnBack() => true;

        private void SaveNick()
        {
            if (!string.IsNullOrWhiteSpace(_nick.text)) ProfileStore.Nickname = _nick.text;
        }

        private void Skip()
        {
            SaveNick();
            AccountStore.Current.tutorialDone = true;
            AccountStore.Save();
            M.ShowRoot<HomeScreen>();
        }

        /// <summary>
        /// Treino: 1x1 com o primeiro campeão gratuito contra um bot que só entra no último passo. Não conta no
        /// histórico nem dá Essência.
        /// </summary>
        public static void StartTutorial(MenuController m)
        {
            var db = m.Db;
            ChampionData mine = null, enemy = null;
            foreach (var c in db.ChampionOrder)
            {
                if (mine == null && c.price <= 0) mine = c;
                else if (enemy == null && c.championClass == "Mago" && string.IsNullOrEmpty(c.secondaryClass)) enemy = c;
            }
            if (mine == null) mine = db.ChampionOrder[0];
            if (enemy == null) enemy = db.ChampionOrder[db.ChampionOrder.Count - 1];
            MenuSession.Tutorial = true;
            MenuSession.Queue = QueueKind.Casual;
            m.Bootstrap.ApplySetup(MatchSetup.Custom(1, MatchSetup.DefaultMinutes, MatchSetup.MinKillTarget));
            m.Bootstrap.SetMap(0);
            m.Bootstrap.StartMatch(new MatchLineup
            {
                Blue = new[] { mine }, Red = new[] { enemy },
                BlueNames = new[] { ProfileStore.Nickname }, RedNames = new[] { "Bot de treino" },
            });
        }
    }
}
