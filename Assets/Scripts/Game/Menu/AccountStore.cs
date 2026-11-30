using Arena.Core;
using Arena.Core.Data;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>
    /// Guarda no aparelho o resto da conta (experiência, estatísticas, histórico, rankings, favorito e treino), ao lado
    /// da Essência e dos personagens do <see cref="ProfileStore"/>. Com o servidor, tudo isso passa a vir dele.
    /// </summary>
    public static class AccountStore
    {
        private const string Key = "arena.conta.registro";

        private static AccountRecord _current;

        public static AccountRecord Current => _current ??= Load();

        /// <summary>Última partida guardada, para a tela de fim de partida.</summary>
        public static MatchRecord LastMatch { get; private set; }
        public static int LevelBeforeLastMatch { get; private set; }

        private static AccountRecord Load()
        {
            AccountRecord r = null;
            string json = PlayerPrefs.GetString(Key, "");
            if (!string.IsNullOrEmpty(json))
            {
                try { r = JsonUtility.FromJson<AccountRecord>(json); }
                catch (System.Exception e)
                {
                    Debug.LogWarning("Conta salva ilegível, começando outra: " + e.Message);
                    r = null;
                }
            }
            r ??= new AccountRecord();
            r.solo ??= new RankData();
            r.team ??= new RankData();
            r.champions ??= new System.Collections.Generic.List<ChampionPlays>();
            r.history ??= new System.Collections.Generic.List<MatchRecord>();
            return r;
        }

        public static void Save()
        {
            if (_sample) return;
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(Current));
            PlayerPrefs.Save();
        }

        public static bool Owns(ChampionData c) =>
            c != null && (ProfileStore.UnlockAllForTesting || ProfileStore.Current.Owns(c.id, c.price));

        public static int OwnedCount(GameDatabase db)
        {
            int n = 0;
            foreach (var c in db.ChampionOrder) if (Owns(c)) n++;
            return n;
        }

        public static bool RankedUnlocked(GameDatabase db) => RankedUnlockRules.IsUnlocked(Current.Level, OwnedCount(db));

        /// <summary>Campeão da tela inicial: o favorito, senão o último usado, senão o primeiro liberado.</summary>
        public static ChampionData Favorite(GameDatabase db)
        {
            var a = Current;
            if (!string.IsNullOrEmpty(a.favorite) && db.Champions.TryGetValue(a.favorite, out var fav) && Owns(fav)) return fav;
            if (!string.IsNullOrEmpty(a.lastChampion) && db.Champions.TryGetValue(a.lastChampion, out var last) && Owns(last)) return last;
            foreach (var c in db.ChampionOrder) if (Owns(c)) return c;
            return db.ChampionOrder.Count > 0 ? db.ChampionOrder[0] : null;
        }

        public static void SetFavorite(string id)
        {
            Current.favorite = id;
            Save();
        }

        /// <summary>Guarda a partida do jogador local: experiência, estatísticas, histórico e pontos da ranqueada.</summary>
        public static MatchRecord RecordMatch(Champion player, MatchManager match, MatchOutcome outcome, bool bestOfTeam, int reward)
        {
            var a = Current;
            LevelBeforeLastMatch = a.Level;
            var st = match.State;
            int enemyTeam = 1 - player.Team;
            var r = new MatchRecord
            {
                queue = QueueName(MenuSession.Queue),
                mode = match.ModeLabel,
                champion = player.Data != null ? player.Data.id : "",
                map = MapThemes.All[Mathf.Clamp(MenuSession.MapIndex, 0, MapThemes.All.Length - 1)].Name,
                outcome = outcome,
                kills = player.Kills,
                deaths = player.Deaths,
                assists = player.AssistCount,
                damage = Mathf.RoundToInt(player.DamageDealtToHeroes),
                teamKills = st.Kills(player.Team),
                enemyKills = st.Kills(enemyTeam),
                bestOfTeam = bestOfTeam,
                reward = reward,
                xp = AccountLevelRules.XpForMatch(outcome, bestOfTeam),
            };
            if (MenuSession.Queue == QueueKind.Ranqueada)
            {
                var rank = a.Rank(RankRules.QueueFor(match.TeamSize(player.Team)));
                bool placement = RankRules.InPlacement(rank);
                r.rankDelta = RankRules.Apply(rank, outcome, bestOfTeam);
                r.placed = placement && !RankRules.InPlacement(rank);
            }
            a.Record(r);
            Save();
            LastMatch = r;
            return r;
        }

        public static string QueueName(QueueKind q)
        {
            switch (q)
            {
                case QueueKind.Ranqueada: return "Ranqueada";
                case QueueKind.Personalizada: return "Personalizada";
                default: return "Casual";
            }
        }

        // ---------- só para testes ----------

        private static bool _sample;

        /// <summary>Capturas das telas pelo editor: conta de exemplo só na memória (nada é salvo).</summary>
        public static void UseSampleForCaptures(AccountRecord sample)
        {
            _sample = true;
            _current = sample;
        }

        public static void GiveXpForTesting(int xp)
        {
            Current.xp += xp;
            Save();
        }

        public static void ResetForTesting()
        {
            _current = new AccountRecord();
            LastMatch = null;
            Save();
        }
    }

    /// <summary>
    /// Configurações do aparelho: taxa de quadros (60 por padrão, 120 como opção, GDD) e volumes. Os gráficos
    /// Leve/Alto ficam em <see cref="RenderProfiles"/>.
    /// </summary>
    public static class GameSettings
    {
        private const string FpsKey = "arena.config.fps";
        private const string MasterKey = "arena.config.volume";
        private const string MusicKey = "arena.config.musica";
        private const string EffectsKey = "arena.config.efeitos";

        public const int DefaultFrameRate = 60;
        public const int HighFrameRate = 120;

        public static int FrameRate { get; private set; } = DefaultFrameRate;
        public static float Master { get; private set; } = 1f;
        public static float Music { get; private set; } = 0.7f;
        public static float Effects { get; private set; } = 1f;

        public static void ApplySaved()
        {
            FrameRate = PlayerPrefs.GetInt(FpsKey, DefaultFrameRate) == HighFrameRate ? HighFrameRate : DefaultFrameRate;
            Master = PlayerPrefs.GetFloat(MasterKey, 1f);
            Music = PlayerPrefs.GetFloat(MusicKey, 0.7f);
            Effects = PlayerPrefs.GetFloat(EffectsKey, 1f);
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = FrameRate;
            AudioListener.volume = Master;
        }

        public static void SetFrameRate(int fps)
        {
            FrameRate = fps == HighFrameRate ? HighFrameRate : DefaultFrameRate;
            Application.targetFrameRate = FrameRate;
            PlayerPrefs.SetInt(FpsKey, FrameRate);
            PlayerPrefs.Save();
        }

        public static void SetMaster(float v)
        {
            Master = Mathf.Clamp01(v);
            AudioListener.volume = Master;
            PlayerPrefs.SetFloat(MasterKey, Master);
        }

        public static void SetMusic(float v)
        {
            Music = Mathf.Clamp01(v);
            PlayerPrefs.SetFloat(MusicKey, Music);
        }

        public static void SetEffects(float v)
        {
            Effects = Mathf.Clamp01(v);
            PlayerPrefs.SetFloat(EffectsKey, Effects);
        }

        public static void Flush() => PlayerPrefs.Save();
    }

    /// <summary>
    /// O que as telas precisam lembrar quando a cena recarrega depois da partida: fila escolhida, mapa, se volta ao
    /// grupo e se a partida era o treino. O modo (1x1, 2x2...) fica em <see cref="PrototypeBootstrap.Setup"/>.
    /// </summary>
    public static class MenuSession
    {
        public static QueueKind Queue = QueueKind.Casual;
        public static int MapIndex;
        public static bool ReturnToLobby;
        public static bool Tutorial;
    }
}
