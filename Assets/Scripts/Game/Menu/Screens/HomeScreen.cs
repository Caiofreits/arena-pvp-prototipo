using Arena.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Arena.Game
{
    /// <summary>
    /// Tela inicial: topo com perfil, divisão, Essência, Amigos e Configurações; à esquerda Campeões, Loja, Perfil e
    /// Ranking; no meio o campeão favorito em 3D com as vagas do grupo embaixo; à direita a temporada, o modo e o
    /// botão Jogar, embaixo à direita onde o polegar descansa.
    /// </summary>
    public sealed class HomeScreen : MenuScreen
    {
        private Text _nick, _level, _rank, _champion, _mode;
        private Text _avatarLetter;
        private RawImage _stageImage;
        private StageDragArea _drag;
        private readonly Button[] _slots = new Button[3];
        private ChampionStage _stage;

        protected override void Build()
        {
            Background(0.5f);
            // Faixas escuras nas laterais deixam os botões legíveis com o mapa atrás.
            var left = MenuKit.Box(Root, MenuKit.Alpha(MenuKit.Bg, 0.6f), "Faixa esquerda");
            MenuKit.Place(left, Anchor.TopLeft, 0, 0, 236, MenuKit.RefHeight);
            ((RectTransform)left.transform).anchorMin = new Vector2(0f, 0f);
            ((RectTransform)left.transform).sizeDelta = new Vector2(236f, 0f);

            // Topo
            var avatar = MenuKit.Button(Root, "", ButtonKind.Normal, () => M.Push<ProfileScreen>(), 18, "Perfil");
            MenuKit.Place(avatar, Anchor.TopLeft, 20, 16, 300, 66);
            _avatarLetter = MenuKit.Initial(avatar.transform, "J", MenuKit.Hex("3D6FB8"), 50, true);
            MenuKit.Place((RectTransform)_avatarLetter.transform.parent, Anchor.Left, 9, 0, 50, 50);
            _nick = MenuKit.Label(avatar.transform, "", 22, MenuKit.Ink, TextAnchor.LowerLeft, FontStyle.Bold);
            MenuKit.Place(_nick, Anchor.TopLeft, 70, 6, 220, 30);
            _level = MenuKit.Label(avatar.transform, "", 16, MenuKit.Muted, TextAnchor.UpperLeft);
            MenuKit.Place(_level, Anchor.TopLeft, 70, 36, 220, 24);

            var rank = MenuKit.Button(Root, "", ButtonKind.Tab, () => M.Push<RankingScreen>(), 17, "Divisão");
            MenuKit.Place(rank, Anchor.TopLeft, 334, 24, 230, 50);
            _rank = MenuKit.TextOf(rank);

            var config = MenuKit.Button(Root, "Config.", ButtonKind.Normal, () => M.Push<SettingsScreen>(), 17);
            MenuKit.Place(config, Anchor.TopRight, 20, 18, 96, 60);
            var friends = MenuKit.Button(Root, "Amigos", ButtonKind.Normal, () => M.Push<FriendsPanel>(), 17);
            MenuKit.Place(friends, Anchor.TopRight, 126, 18, 100, 60);
            Essence(Anchor.TopRight, 238, 22, 170, 52);
            var essenceHit = MenuKit.Hit(Root, () => M.Push<ChampionsScreen>().SetFilter(ChampionsScreen.FilterForSale), "Abrir loja");
            MenuKit.Place(essenceHit, Anchor.TopRight, 238, 22, 170, 52);

            // Menu da esquerda
            string[] names = { "Campeões", "Loja", "Perfil", "Ranking" };
            for (int i = 0; i < names.Length; i++)
            {
                int index = i;
                var b = MenuKit.Button(Root, names[i], ButtonKind.Normal, () => OpenSide(index), 22);
                MenuKit.Place(b, Anchor.TopLeft, 20, 112 + i * 88, 196, 74);
            }

            // Centro: campeão favorito
            var stageFrame = MenuKit.Rounded(Root, MenuKit.Alpha(MenuKit.Stage, 0.9f), "Vitrine");
            MenuKit.Place(stageFrame, Anchor.Center, -30, -22, 470, 470);
            _stageImage = MenuKit.Raw(stageFrame.transform, null, "Campeão em 3D");
            _stageImage.raycastTarget = true;
            MenuKit.Stretch(_stageImage, 6, 6, 6, 6);
            _drag = _stageImage.gameObject.AddComponent<StageDragArea>();
            _champion = MenuKit.Label(Root, "", 20, MenuKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold, "Nome do campeão");
            MenuKit.Place(_champion, Anchor.Bottom, -30, 92, 470, 30);

            // Vagas do grupo
            for (int i = 0; i < _slots.Length; i++)
            {
                var slot = MenuKit.Button(Root, i == 0 ? "Você" : "+ Convidar", i == 0 ? ButtonKind.TabOn : ButtonKind.Ghost,
                    i == 0 ? (System.Action)null : () => M.Push<FriendsPanel>(), 18, "Vaga " + i);
                MenuKit.Place(slot, Anchor.Bottom, -30 + (i - 1) * 160, 22, 150, 60);
                _slots[i] = slot;
            }

            // Direita
            var season = MenuKit.Rounded(Root, MenuKit.Alpha(MenuKit.Panel, 0.92f), "Temporada");
            MenuKit.Place(season, Anchor.TopRight, 20, 98, 336, 96);
            var seasonTitle = MenuKit.Label(season.transform, "Temporada 1", 22, MenuKit.Gold, TextAnchor.UpperLeft, FontStyle.Bold);
            MenuKit.Stretch(seasonTitle, 18, 12, 18, 50);
            var seasonText = MenuKit.Label(season.transform, "Ranking salvo no aparelho até ter servidor. Temporadas de cerca de 3 meses.",
                15, MenuKit.Muted, TextAnchor.UpperLeft);
            MenuKit.Stretch(seasonText, 18, 42, 18, 8);

            var news = MenuKit.Rounded(Root, MenuKit.Alpha(MenuKit.Panel, 0.92f), "Novidades");
            MenuKit.Place(news, Anchor.TopRight, 20, 206, 336, 118);
            var newsTitle = MenuKit.Label(news.transform, "Novidades", 20, MenuKit.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            MenuKit.Stretch(newsTitle, 18, 12, 18, 70);
            var newsText = MenuKit.Label(news.transform,
                "Telas novas: grupo, voto do mapa, seleção de campeões, perfil, ranking e a apresentação de cada campeão na loja.",
                15, MenuKit.Muted, TextAnchor.UpperLeft);
            MenuKit.Stretch(newsText, 18, 40, 18, 8);

            var mode = MenuKit.Button(Root, "", ButtonKind.Normal, () => M.Push<ModeScreen>(), 21, "Modo");
            MenuKit.Place(mode, Anchor.BottomRight, 20, 152, 336, 76);
            _mode = MenuKit.TextOf(mode);

            var play = MenuKit.Button(Root, "JOGAR", ButtonKind.Primary, Play, 40);
            MenuKit.Place(play, Anchor.BottomRight, 20, 20, 336, 120);
        }

        private void OpenSide(int index)
        {
            switch (index)
            {
                case 0: M.Push<ChampionsScreen>().SetFilter(ChampionsScreen.FilterAll); break;
                case 1: M.Push<ChampionsScreen>().SetFilter(ChampionsScreen.FilterForSale); break;
                case 2: M.Push<ProfileScreen>(); break;
                default: M.Push<RankingScreen>(); break;
            }
        }

        private void Play()
        {
            var queue = MenuSession.Queue;
            if (queue == QueueKind.Personalizada)
            {
                M.Push<CustomRoomScreen>();
                return;
            }
            if (queue == QueueKind.Ranqueada && !AccountStore.RankedUnlocked(Db))
            {
                M.Toast("A ranqueada libera no nível " + RankedUnlockRules.RequiredLevel + " com " + RankedUnlockRules.RequiredChampions + " campeões.");
                M.Push<ModeScreen>();
                return;
            }
            M.Push<LobbyScreen>();
        }

        protected override void OnShow()
        {
            var a = AccountStore.Current;
            _nick.text = ProfileStore.Nickname;
            _avatarLetter.text = ProfileStore.Nickname.Substring(0, 1).ToUpperInvariant();
            _level.text = "Nível " + a.Level;

            if (!AccountStore.RankedUnlocked(Db)) _rank.text = "Ranqueada: nível " + RankedUnlockRules.RequiredLevel;
            else _rank.text = "1x1 " + RankRules.Label(a.solo) + "  ·  Equipe " + RankRules.Label(a.team);
            if (_rank.text.Length > 34) _rank.text = "Equipe: " + RankRules.Label(a.team);

            var fav = AccountStore.Favorite(Db);
            _stage = M.Stage(0);
            _stage.Show(fav);
            _stage.AutoPoses = true;
            _stage.Acquire();
            _stageImage.texture = _stage.Texture;
            _drag.Stage = _stage;
            _champion.text = fav != null ? fav.name + "  <color=#98A3BA><size=16>" + MenuKit.ClassLabel(fav) + "</size></color>" : "";

            var setup = PrototypeBootstrap.Setup;
            _mode.text = MenuWidgets.ModeText(MenuSession.Queue, setup) + "\n<size=15><color=#98A3BA>toque para trocar o modo</color></size>";
            int per = MenuSession.Queue == QueueKind.Personalizada ? 1 : Mathf.Min(3, setup.PlayersPerTeam);
            for (int i = 0; i < _slots.Length; i++) _slots[i].gameObject.SetActive(i < per);
        }

        protected override void OnHide()
        {
            if (_stage != null) _stage.Release();
        }
    }
}
