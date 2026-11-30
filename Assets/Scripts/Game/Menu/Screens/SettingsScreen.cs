using Arena.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Arena.Game
{
    /// <summary>
    /// Configurações por aba: Gráficos (60 ou 120 fps, Leve ou Alto), Controles (Editar HUD, o editor que já existia),
    /// Áudio, Conta e Teste (os atalhos de teste que antes ficavam na tela inicial).
    /// </summary>
    public sealed class SettingsScreen : MenuScreen
    {
        private static readonly string[] Tabs = { "Gráficos", "Controles", "Áudio", "Conta", "Teste" };

        private readonly Button[] _tabs = new Button[5];
        private readonly RectTransform[] _pages = new RectTransform[5];
        private Button _fps60, _fps120, _low, _high, _unlockAll;
        private InputField _nick;
        private int _tab;

        protected override void Build()
        {
            Background();
            Header("Configurações", false);
            for (int i = 0; i < Tabs.Length; i++)
            {
                int index = i;
                _tabs[i] = MenuKit.Button(Root, Tabs[i], ButtonKind.Normal, () => SetTab(index), 21);
                MenuKit.Place(_tabs[i], Anchor.TopLeft, 20, 90 + i * 80, 220, 68);
                _pages[i] = MenuKit.Stretch(MenuKit.Node(Root, Tabs[i]), 264, 90, 20, 20);
            }

            // Gráficos
            var g = _pages[0];
            Title(g, 0, "Taxa de quadros");
            _fps60 = MenuKit.Button(g, "60 fps (padrão)", ButtonKind.Normal, () => SetFps(GameSettings.DefaultFrameRate), 19);
            MenuKit.Place(_fps60, Anchor.TopLeft, 0, 40, 240, 62);
            _fps120 = MenuKit.Button(g, "120 fps", ButtonKind.Normal, () => SetFps(GameSettings.HighFrameRate), 19);
            MenuKit.Place(_fps120, Anchor.TopLeft, 256, 40, 240, 62);
            Note(g, 108, "120 fps só vale em celular com tela de 120 Hz e gasta mais bateria.");
            Title(g, 170, "Qualidade");
            _low = MenuKit.Button(g, "Leve", ButtonKind.Normal, () => SetQuality(false), 19);
            MenuKit.Place(_low, Anchor.TopLeft, 0, 210, 240, 62);
            _high = MenuKit.Button(g, "Alto", ButtonKind.Normal, () => SetQuality(true), 19);
            MenuKit.Place(_high, Anchor.TopLeft, 256, 210, 240, 62);
            Note(g, 278, "Leve: sem sombras, melhor para celular simples. Alto: sombra do sol e bordas suaves.");

            // Controles
            var c = _pages[1];
            Title(c, 0, "HUD da partida");
            var edit = MenuKit.Button(c, "EDITAR HUD", ButtonKind.Primary, () => M.OpenHudEditor(), 24);
            MenuKit.Place(edit, Anchor.TopLeft, 0, 40, 300, 76);
            Note(c, 124, "Arraste cada peça para mover; toque nela para mudar tamanho e opacidade. Salvar guarda no aparelho.");
            Title(c, 200, "Mira");
            Note(c, 238, "Toque rápido no botão usa a mira automática. Arrastar o botão mira à mão. Tocar num inimigo trava a mira nele; " +
                         "Trocar alvo passa para o próximo a até 10 m.");

            // Áudio
            var a = _pages[2];
            Slider(a, 0, "Volume geral", GameSettings.Master, GameSettings.SetMaster);
            Slider(a, 90, "Música", GameSettings.Music, GameSettings.SetMusic);
            Slider(a, 180, "Efeitos", GameSettings.Effects, GameSettings.SetEffects);
            Note(a, 270, "Música e efeitos ficam guardados para quando os sons chegarem. A voz da equipe chega com a rede.");

            // Conta
            var acc = _pages[3];
            Title(acc, 0, "Apelido");
            _nick = MenuWidgets.Field(acc, ProfileStore.Nickname, "Seu apelido", ProfileStore.NicknameMaxLength, v =>
            {
                ProfileStore.Nickname = v;
                _nick.text = ProfileStore.Nickname;
            });
            MenuKit.Place(_nick, Anchor.TopLeft, 0, 40, 360, 56);
            Title(acc, 120, "Treino");
            var tutorial = MenuKit.Button(acc, "Refazer o treino", ButtonKind.Normal, () => WelcomeScreen.StartTutorial(M), 20);
            MenuKit.Place(tutorial, Anchor.TopLeft, 0, 160, 300, 62);
            Title(acc, 246, "Idioma");
            Note(acc, 284, "Português (o único por enquanto).");
            Title(acc, 330, "Conta");
            Note(acc, 368, "Por enquanto tudo fica salvo neste aparelho. Login como convidado e com Google Play ou Game Center chegam com o servidor.");

            // Teste
            var t = _pages[4];
            Note(t, 0, "Atalhos do protótipo; somem quando houver servidor.");
            var give = MenuKit.Button(t, "+500 " + ProfileRules.CurrencyName, ButtonKind.Normal, () =>
            {
                ProfileStore.GiveForTesting(500);
                M.Toast("+500 " + ProfileRules.CurrencyName);
            }, 19);
            MenuKit.Place(give, Anchor.TopLeft, 0, 40, 300, 62);
            var xp = MenuKit.Button(t, "+1.000 de experiência", ButtonKind.Normal, () =>
            {
                AccountStore.GiveXpForTesting(1000);
                M.Toast("Nível " + AccountStore.Current.Level);
            }, 19);
            MenuKit.Place(xp, Anchor.TopLeft, 316, 40, 300, 62);
            _unlockAll = MenuKit.Button(t, "", ButtonKind.Normal, () =>
            {
                ProfileStore.ToggleUnlockAllForTesting();
                RefreshTest();
            }, 19);
            MenuKit.Place(_unlockAll, Anchor.TopLeft, 0, 118, 300, 62);
            var welcome = MenuKit.Button(t, "Ver a tela de boas-vindas", ButtonKind.Normal, () =>
            {
                AccountStore.Current.tutorialDone = false;
                AccountStore.Save();
                M.ShowRoot<WelcomeScreen>();
            }, 19);
            MenuKit.Place(welcome, Anchor.TopLeft, 316, 118, 300, 62);
            var reset = MenuKit.Button(t, "Zerar conta", ButtonKind.Danger, () => M.Confirm("Zerar a conta?",
                "Volta a Essência para " + ProfileRules.StartingCurrency + ", tira os campeões comprados e apaga nível, histórico e rankings.",
                "Zerar", () =>
                {
                    ProfileStore.ResetForTesting();
                    AccountStore.ResetForTesting();
                    AccountStore.Current.tutorialDone = true;
                    AccountStore.Save();
                    M.Toast("Conta zerada.");
                }, true), 19);
            MenuKit.Place(reset, Anchor.TopLeft, 0, 196, 300, 62);
        }

        private static void Title(Transform page, float y, string text)
        {
            var t = MenuKit.Label(page, text, 20, MenuKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuKit.Place(t, Anchor.TopLeft, 0, y, 700, 32);
        }

        private static void Note(Transform page, float y, string text)
        {
            var t = MenuKit.Label(page, text, 16, MenuKit.Muted, TextAnchor.UpperLeft);
            MenuKit.Place(t, Anchor.TopLeft, 0, y, 760, 56);
        }

        private static void Slider(Transform page, float y, string label, float value, System.Action<float> set)
        {
            Title(page, y, label);
            var s = MenuWidgets.Slider(page, value, set);
            MenuKit.Place(s, Anchor.TopLeft, 0, y + 38, 500, 40);
        }

        protected override void OnShow()
        {
            _nick.text = ProfileStore.Nickname;
            SetTab(_tab);
        }

        protected override void OnHide() => GameSettings.Flush();

        private void SetTab(int index)
        {
            _tab = index;
            for (int i = 0; i < _tabs.Length; i++)
            {
                MenuKit.SetKind(_tabs[i], i == index ? ButtonKind.TabOn : ButtonKind.Normal);
                _pages[i].gameObject.SetActive(i == index);
            }
            RefreshGraphics();
            RefreshTest();
        }

        private void SetFps(int fps)
        {
            GameSettings.SetFrameRate(fps);
            RefreshGraphics();
        }

        private void SetQuality(bool high)
        {
            if (RenderProfiles.High != high) RenderProfiles.Toggle();
            RefreshGraphics();
        }

        private void RefreshGraphics()
        {
            bool high = GameSettings.FrameRate == GameSettings.HighFrameRate;
            MenuKit.SetKind(_fps60, high ? ButtonKind.Normal : ButtonKind.TabOn);
            MenuKit.SetKind(_fps120, high ? ButtonKind.TabOn : ButtonKind.Normal);
            MenuKit.SetKind(_low, RenderProfiles.High ? ButtonKind.Normal : ButtonKind.TabOn);
            MenuKit.SetKind(_high, RenderProfiles.High ? ButtonKind.TabOn : ButtonKind.Normal);
        }

        private void RefreshTest()
        {
            MenuKit.TextOf(_unlockAll).text = "Todos liberados: " + (ProfileStore.UnlockAllForTesting ? "Sim" : "Não");
        }
    }
}
