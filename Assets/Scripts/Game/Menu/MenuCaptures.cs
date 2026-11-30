using System.Collections;
using System.IO;
using Arena.Core;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>
    /// Capturas das telas fora da partida para docs/renderizacoes/telas (menu Arena > Capturar telas fora da partida).
    /// Usa uma conta de exemplo só na memória (nada do PC é alterado), passa por cada tela, tira uma imagem e, no fim,
    /// joga uma partida curta só para mostrar a tela de fim de partida. Só liga quando o editor deixa o pedido em
    /// Temp/arena-telas.txt; o jogo normal não muda.
    /// </summary>
    public sealed class MenuCaptures : MonoBehaviour
    {
        public static string DoneFileName => "pronto.txt";
        private static string RequestPath => Path.Combine(Application.dataPath, "..", "Temp", "arena-telas.txt");

        /// <summary>Enquanto as capturas rodam, o carregamento espera em vez de começar a partida sozinho.</summary>
        public static bool HoldLoading { get; private set; }

        private MenuController _menu;
        private string _folder;

        public static bool Requested(MenuController menu)
        {
#if UNITY_EDITOR
            if (!File.Exists(RequestPath)) return false;
            string folder = File.ReadAllText(RequestPath).Trim();
            if (folder.Length == 0 || File.Exists(Path.Combine(folder, DoneFileName))) return false;
            var c = menu.gameObject.AddComponent<MenuCaptures>();
            c._menu = menu;
            c._folder = folder;
            c.StartCoroutine(c.Run());
            return true;
#else
            return false;
#endif
        }

        private static AccountRecord Sample()
        {
            var a = new AccountRecord { xp = 2140, tutorialDone = true, favorite = "nyra" };
            string[] champs = { "nyra", "torvak", "art", "nyra", "nyra", "torvak", "art", "nyra" };
            string[] maps = { "Bosque do Véu", "Ruínas da Brasa Fria", "Cidadela Partida" };
            for (int i = 0; i < 18; i++)
            {
                bool win = i % 3 != 1;
                bool ranked = i % 4 == 0;
                a.Record(new MatchRecord
                {
                    queue = ranked ? "Ranqueada" : "Casual", mode = i % 2 == 0 ? "3x3" : "1x1", champion = champs[i % champs.Length],
                    map = maps[i % maps.Length], outcome = win ? MatchOutcome.Vitoria : MatchOutcome.Derrota,
                    kills = 3 + i % 5, deaths = 1 + i % 4, assists = 2 + i % 6, damage = 8000 + 731 * i, teamKills = win ? 20 : 14,
                    enemyKills = win ? 13 : 20, bestOfTeam = i % 5 == 0, reward = win ? 100 : 60, xp = 0, rankDelta = ranked ? (win ? 20 : -20) : 0,
                });
            }
            a.lastChampion = "nyra";
            a.solo = new RankData { points = 446, placementPlayed = 5, placementWins = 4 };
            a.team = new RankData { points = 0, placementPlayed = 3, placementWins = 2 };
            return a;
        }

        private IEnumerator Run()
        {
            HoldLoading = true;
            Directory.CreateDirectory(_folder);
            ProfileStore.UseSampleForCaptures(1240, new[] { "nyra", "art" }, "Caio");
            AccountStore.UseSampleForCaptures(Sample());
            var boot = _menu.Bootstrap;

            MenuSession.Queue = QueueKind.Casual;
            boot.ApplySetup(MatchSetup.For(MatchMode.Trio3x3));
            _menu.ShowRoot<WelcomeScreen>();
            yield return Shot("01-boas-vindas", 1.2f);

            _menu.ShowRoot<HomeScreen>();
            yield return Shot("02-tela-inicial", 2.5f);

            _menu.Push<ModeScreen>();
            yield return Shot("03-escolher-modo", 0.8f);

            _menu.ShowRoot<HomeScreen>();
            var lobby = _menu.Push<LobbyScreen>();
            yield return Shot("04-grupo", 1.5f);
            lobby.StartSearchForCaptures();
            yield return Shot("05-buscando", 1.6f);
            yield return Shot("06-partida-encontrada", 2.4f);

            MenuSession.Queue = QueueKind.Personalizada;
            boot.ApplySetup(MatchSetup.Custom(3, 12, 20));
            _menu.ShowRoot<HomeScreen>();
            _menu.Push<CustomRoomScreen>();
            yield return Shot("07-sala-personalizada", 1f);

            MenuSession.Queue = QueueKind.Casual;
            boot.ApplySetup(MatchSetup.For(MatchMode.Trio3x3));
            _menu.Pre.Begin(QueueKind.Casual, PrototypeBootstrap.Setup);
            _menu.ShowRoot<HomeScreen>();
            _menu.Push<MapVoteScreen>();
            yield return Shot("08-voto-do-mapa", 5f);
            _menu.Pre.MapIndex = 1;
            _menu.Replace<ChampionSelectScreen>();
            yield return Shot("09-selecao-de-campeoes", 7f);

            _menu.ShowRoot<HomeScreen>();
            _menu.Push<ChampionsScreen>().SetFilter(ChampionsScreen.FilterAll);
            yield return Shot("10-campeoes", 1.5f);
            var art = boot.Database.Champions.TryGetValue("art", out var a) ? a : boot.Database.ChampionOrder[0];
            _menu.Push<ChampionDetailScreen>().Open(art);
            yield return Shot("11-apresentacao-do-campeao", 2f);

            _menu.ShowRoot<HomeScreen>();
            _menu.Push<ProfileScreen>();
            yield return Shot("12-perfil", 1.5f);
            _menu.Push<RankingScreen>();
            yield return Shot("13-ranking", 1f);
            _menu.Push<SettingsScreen>();
            yield return Shot("14-configuracoes", 1f);
            _menu.ShowRoot<HomeScreen>();
            _menu.Push<FriendsPanel>();
            yield return Shot("15-amigos", 1.5f);

            // Carregamento e uma partida curta para a tela de fim.
            _menu.Pre.Begin(QueueKind.Ranqueada, PrototypeBootstrap.Setup);
            MenuSession.Queue = QueueKind.Ranqueada;
            var picks = new[] { "nyra", "torvak", "art", "borun", "kesh", "fenn" };
            for (int i = 0; i < _menu.Pre.Count; i++)
            {
                string id = i < picks.Length && boot.Database.Champions.ContainsKey(picks[i]) ? picks[i] : boot.Database.ChampionOrder[i].id;
                _menu.Pre.SetPick(i, id);
                _menu.Pre.Locked[i] = true;
            }
            _menu.Pre.MapIndex = 2;
            _menu.ShowRoot<LoadingScreen>();
            yield return Shot("16-carregamento", 1.4f);
            HoldLoading = false;
            yield return new WaitForSecondsRealtime(4f);

            var match = MatchManager.Instance;
            if (match != null && match.State != null)
            {
                // Números de mentira só para fechar a partida e mostrar o fim com um placar plausível.
                for (int i = 0; i < match.Champions.Count; i++)
                {
                    var c = match.Champions[i];
                    if (c == null) continue;
                    bool blue = c.Team == 0;
                    c.Kills = blue ? 6 - i % 3 * 2 : 2 + i % 3;
                    c.Deaths = blue ? 2 + i % 2 : 5 - i % 3;
                    c.AssistCount = 3 + (i * 2) % 5;
                    c.DamageDealtToHeroes = (blue ? 9000f : 6500f) + i * 850f;
                }
                for (int i = 0; i < 60 && match.State.Phase != MatchPhase.Ended; i++) match.State.RegisterKill(i % 4 == 3 ? 1 : 0);
                // Reparte o placar de cada time entre os jogadores, para a tabela fechar com o total.
                for (int team = 0; team < 2; team++)
                {
                    int left = match.State.Kills(team), n = match.TeamSize(team), seen = 0;
                    for (int i = 0; i < match.Champions.Count && n > 0; i++)
                    {
                        var c = match.Champions[i];
                        if (c == null || c.Team != team) continue;
                        seen++;
                        int share = seen == n ? left : Mathf.CeilToInt(left / (float)(n - seen + 1));
                        c.Kills = share;
                        left -= share;
                    }
                }
                yield return Shot("17-fim-de-partida", 2.5f);
            }
            File.WriteAllText(Path.Combine(_folder, DoneFileName), "ok");
        }

        private IEnumerator Shot(string name, float wait)
        {
            yield return new WaitForSecondsRealtime(wait);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(_folder, name + ".png"));
            yield return null;
            yield return null;
        }
    }
}
