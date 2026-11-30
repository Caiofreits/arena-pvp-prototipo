using System;
using System.Collections.Generic;

namespace Arena.Core
{
    /// <summary>
    /// Nível da conta (Caio, 29/11): sobe com as partidas, aparece no perfil e no carregamento e não dá vantagem
    /// nenhuma dentro da partida. Serve de trava para a ranqueada. Valores de proposta: cerca de 15 partidas até o nível 10.
    /// </summary>
    public static class AccountLevelRules
    {
        public const int MatchXp = 80;
        public const int WinXp = 40;
        public const int DrawXp = 20;
        /// <summary>MVP do time vencedor ou destaque do perdedor.</summary>
        public const int BestOfTeamXp = 20;
        /// <summary>Experiência do nível 1 para o 2; cada nível pede mais <see cref="LevelXpStep"/>.</summary>
        public const int FirstLevelXp = 100;
        public const int LevelXpStep = 20;
        public const int MaxLevel = 100;

        /// <summary>Quem desiste não ganha experiência, como na Essência.</summary>
        public static int XpForMatch(MatchOutcome outcome, bool bestOfTeam)
        {
            switch (outcome)
            {
                case MatchOutcome.Vitoria: return MatchXp + WinXp + (bestOfTeam ? BestOfTeamXp : 0);
                case MatchOutcome.Empate: return MatchXp + DrawXp + (bestOfTeam ? BestOfTeamXp : 0);
                case MatchOutcome.Derrota: return MatchXp + (bestOfTeam ? BestOfTeamXp : 0);
                default: return 0;
            }
        }

        /// <summary>Experiência para sair de <paramref name="level"/> e chegar ao seguinte.</summary>
        public static int XpToNext(int level) => FirstLevelXp + LevelXpStep * (Math.Max(1, level) - 1);

        /// <summary>Experiência total para chegar a <paramref name="level"/> partindo do nível 1.</summary>
        public static int TotalXpFor(int level)
        {
            int total = 0;
            for (int l = 1; l < level && l < MaxLevel; l++) total += XpToNext(l);
            return total;
        }

        public static int LevelFor(int totalXp)
        {
            int level = 1;
            int left = Math.Max(0, totalXp);
            while (level < MaxLevel && left >= XpToNext(level))
            {
                left -= XpToNext(level);
                level++;
            }
            return level;
        }

        /// <summary>Quanto já tem dentro do nível atual (para a barra do perfil).</summary>
        public static int XpIntoLevel(int totalXp) => Math.Max(0, totalXp) - TotalXpFor(LevelFor(totalXp));
    }

    /// <summary>Requisito da ranqueada (aprovado por Caio, 29/11): nível de conta 10 e pelo menos 3 campeões.</summary>
    public static class RankedUnlockRules
    {
        public const int RequiredLevel = 10;
        public const int RequiredChampions = 3;

        public static bool IsUnlocked(int accountLevel, int ownedChampions) =>
            accountLevel >= RequiredLevel && ownedChampions >= RequiredChampions;
    }

    /// <summary>Os dois rankings do GDD: o 1x1 separado; 2x2 e 3x3 dividem o de equipe.</summary>
    public enum RankedQueue { Solo, Equipe }

    public enum RankTier { Bronze, Prata, Ouro, Platina, Diamante, Mestre }

    /// <summary>Situação do jogador num ranking. Quem salva é a camada do jogo.</summary>
    [Serializable]
    public sealed class RankData
    {
        /// <summary>Pontos na escada inteira: 0 é Bronze III, cada divisão tem 100.</summary>
        public int points;
        public int placementPlayed;
        public int placementWins;
    }

    /// <summary>
    /// Divisões da ranqueada (Caio, 29/11: "seguir assim por enquanto"): Bronze, Prata, Ouro, Platina e Diamante com
    /// subdivisões III, II e I de 100 pontos; Mestre só mostra os pontos. As 5 primeiras partidas são de classificação.
    /// Pontos por partida são proposta; o ajuste do MVP é do GDD (MVP vencedor ganha 3 a mais, MVP perdedor perde 3 a menos).
    /// </summary>
    public static class RankRules
    {
        public const int PointsPerDivision = 100;
        public const int DivisionsPerTier = 3;
        public const int PlacementMatches = 5;
        public const int WinPoints = 20;
        public const int LossPoints = 20;
        public const int MvpAdjustment = 3;
        /// <summary>Onde a classificação coloca o jogador: Bronze II sem vitórias, até Ouro III com 5.</summary>
        public const int PlacementBase = 100;
        public const int PlacementPerWin = 100;

        public static int MasterPoints => PointsPerDivision * DivisionsPerTier * (int)RankTier.Mestre;

        public static RankedQueue QueueFor(int playersPerTeam) => playersPerTeam <= 1 ? RankedQueue.Solo : RankedQueue.Equipe;

        public static bool InPlacement(RankData r) => r.placementPlayed < PlacementMatches;

        public static RankTier TierOf(int points)
        {
            int tier = Math.Max(0, points) / (PointsPerDivision * DivisionsPerTier);
            return tier >= (int)RankTier.Mestre ? RankTier.Mestre : (RankTier)tier;
        }

        /// <summary>3, 2 ou 1 (III, II, I); 0 no Mestre.</summary>
        public static int DivisionOf(int points)
        {
            if (TierOf(points) == RankTier.Mestre) return 0;
            int inTier = Math.Max(0, points) % (PointsPerDivision * DivisionsPerTier);
            return DivisionsPerTier - inTier / PointsPerDivision;
        }

        /// <summary>Pontos dentro da divisão (0 a 99); no Mestre, os pontos acima do início do Mestre.</summary>
        public static int PointsInDivision(int points)
        {
            points = Math.Max(0, points);
            return TierOf(points) == RankTier.Mestre ? points - MasterPoints : points % PointsPerDivision;
        }

        public static string TierName(RankTier tier)
        {
            switch (tier)
            {
                case RankTier.Bronze: return "Bronze";
                case RankTier.Prata: return "Prata";
                case RankTier.Ouro: return "Ouro";
                case RankTier.Platina: return "Platina";
                case RankTier.Diamante: return "Diamante";
                default: return "Mestre";
            }
        }

        public static string DivisionName(int division) => division == 3 ? "III" : division == 2 ? "II" : division == 1 ? "I" : "";

        /// <summary>"Prata II", "Mestre" ou "Classificação 3/5".</summary>
        public static string Label(RankData r)
        {
            if (InPlacement(r)) return "Classificação " + r.placementPlayed + "/" + PlacementMatches;
            var tier = TierOf(r.points);
            return tier == RankTier.Mestre ? TierName(tier) : TierName(tier) + " " + DivisionName(DivisionOf(r.points));
        }

        public static int PlacementPoints(int wins) => PlacementBase + PlacementPerWin * Math.Max(0, Math.Min(PlacementMatches, wins));

        /// <summary>Pontos ganhos (positivo) ou perdidos (negativo) numa partida já classificada.</summary>
        public static int PointsChange(MatchOutcome outcome, bool bestOfTeam)
        {
            switch (outcome)
            {
                case MatchOutcome.Vitoria: return WinPoints + (bestOfTeam ? MvpAdjustment : 0);
                case MatchOutcome.Derrota: return -LossPoints + (bestOfTeam ? MvpAdjustment : 0);
                case MatchOutcome.Desistencia: return -LossPoints;
                default: return 0;
            }
        }

        /// <summary>
        /// Aplica o resultado: na classificação só conta partidas e vitórias e, na quinta, coloca o jogador na escada.
        /// Depois disso soma ou tira pontos, sem passar de 0. Devolve a mudança de pontos (0 durante a classificação).
        /// </summary>
        public static int Apply(RankData r, MatchOutcome outcome, bool bestOfTeam)
        {
            if (InPlacement(r))
            {
                r.placementPlayed++;
                if (outcome == MatchOutcome.Vitoria) r.placementWins++;
                if (!InPlacement(r)) r.points = PlacementPoints(r.placementWins);
                return 0;
            }
            int before = r.points;
            r.points = Math.Max(0, r.points + PointsChange(outcome, bestOfTeam));
            return r.points - before;
        }
    }

    /// <summary>Uma partida no histórico do perfil.</summary>
    [Serializable]
    public sealed class MatchRecord
    {
        /// <summary>"Casual", "Ranqueada" ou "Personalizada".</summary>
        public string queue;
        /// <summary>"3x3", "Personalizada 4x4"...</summary>
        public string mode;
        public string champion;
        public string map;
        public MatchOutcome outcome;
        public int kills;
        public int deaths;
        public int assists;
        public int damage;
        public int teamKills;
        public int enemyKills;
        public bool bestOfTeam;
        public int reward;
        public int xp;
        /// <summary>Mudança de pontos na ranqueada (0 fora dela e na classificação).</summary>
        public int rankDelta;
        /// <summary>Esta partida foi a última da classificação (o jogador acabou de ganhar a divisão).</summary>
        public bool placed;
    }

    [Serializable]
    public sealed class ChampionPlays
    {
        public string id;
        public int matches;
        public int wins;
    }

    /// <summary>
    /// Tudo que o perfil guarda além da Essência e dos personagens: experiência, estatísticas acumuladas, histórico das
    /// últimas partidas, rankings, favorito e se já fez o treino. Na fase 1 fica no aparelho; com o servidor, vem dele.
    /// </summary>
    [Serializable]
    public sealed class AccountRecord
    {
        public const int HistorySize = 20;

        public int xp;
        public int matches;
        public int wins;
        public int draws;
        public int kills;
        public int deaths;
        public int assists;
        public int bestOfTeam;
        public string favorite;
        public string lastChampion;
        public bool tutorialDone;
        public RankData solo = new RankData();
        public RankData team = new RankData();
        public List<ChampionPlays> champions = new List<ChampionPlays>();
        /// <summary>Mais recente primeiro.</summary>
        public List<MatchRecord> history = new List<MatchRecord>();

        public int Level => AccountLevelRules.LevelFor(xp);

        public RankData Rank(RankedQueue queue)
        {
            if (queue == RankedQueue.Solo) return solo ??= new RankData();
            return team ??= new RankData();
        }

        /// <summary>Taxa de vitória de 0 a 1 (0 sem partidas).</summary>
        public float WinRate => matches > 0 ? (float)wins / matches : 0f;

        public float AverageKills => matches > 0 ? (float)kills / matches : 0f;
        public float AverageDeaths => matches > 0 ? (float)deaths / matches : 0f;
        public float AverageAssists => matches > 0 ? (float)assists / matches : 0f;

        /// <summary>Guarda a partida: soma nas estatísticas, no campeão e no histórico (que guarda só as últimas 20).</summary>
        public void Record(MatchRecord r)
        {
            if (r == null) return;
            matches++;
            if (r.outcome == MatchOutcome.Vitoria) wins++;
            else if (r.outcome == MatchOutcome.Empate) draws++;
            kills += r.kills;
            deaths += r.deaths;
            assists += r.assists;
            if (r.bestOfTeam) bestOfTeam++;
            xp += r.xp;
            if (!string.IsNullOrEmpty(r.champion))
            {
                lastChampion = r.champion;
                var plays = Plays(r.champion, true);
                plays.matches++;
                if (r.outcome == MatchOutcome.Vitoria) plays.wins++;
            }
            history ??= new List<MatchRecord>();
            history.Insert(0, r);
            if (history.Count > HistorySize) history.RemoveRange(HistorySize, history.Count - HistorySize);
        }

        public ChampionPlays Plays(string id, bool create = false)
        {
            champions ??= new List<ChampionPlays>();
            foreach (var p in champions) if (p.id == id) return p;
            if (!create) return null;
            var added = new ChampionPlays { id = id };
            champions.Add(added);
            return added;
        }

        /// <summary>Campeões mais jogados, do mais para o menos (empate: mais vitórias).</summary>
        public void MostPlayed(int count, List<ChampionPlays> into)
        {
            into.Clear();
            if (champions == null) return;
            into.AddRange(champions);
            into.Sort((a, b) => a.matches != b.matches ? b.matches.CompareTo(a.matches) : b.wins.CompareTo(a.wins));
            if (into.Count > count) into.RemoveRange(count, into.Count - count);
        }
    }
}
