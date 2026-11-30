using System;

namespace Arena.Core
{
    public enum MatchPhase
    {
        Running,
        SuddenDeath,
        Ended,
    }

    public sealed class MatchRules
    {
        public float DurationSeconds = 600f;
        public int KillTarget = MatchSetup.DuelKillTarget;
        public float SuddenDeathSeconds = 120f;
        public float SpawnProtectionSeconds = 3f;
        public float RespawnMin = 5f;
        public float RespawnMax = 9f;

        /// <summary>Protótipo 1x1: 10 min ou 15 abates.</summary>
        public static MatchRules Prototype1v1() => new MatchRules();

        /// <summary>
        /// Renascimento pelo tempo de partida (GDD): cresce em linha reta de 5 s no começo a 9 s no fim do
        /// tempo normal, e fica em 9 s na morte súbita.
        /// </summary>
        public float RespawnSeconds(float matchSeconds)
        {
            float t = DurationSeconds <= 0f ? 1f : Math.Max(0f, Math.Min(1f, matchSeconds / DurationSeconds));
            return RespawnMin + (RespawnMax - RespawnMin) * t;
        }
    }

    /// <summary>Placar e vitória por abates (sem Núcleo nem torres).</summary>
    public sealed class MatchState
    {
        public const int Draw = -1;
        public const int NoWinner = -2;

        private readonly int[] _kills;

        public MatchState(MatchRules rules, int teamCount = 2)
        {
            Rules = rules ?? new MatchRules();
            _kills = new int[teamCount];
        }

        public MatchRules Rules { get; }
        public MatchPhase Phase { get; private set; } = MatchPhase.Running;
        public float Elapsed { get; private set; }
        public float SuddenDeathElapsed { get; private set; }
        public int Winner { get; private set; } = NoWinner;

        public int Kills(int team) => _kills[team];
        public float TimeLeft => Math.Max(0f, Rules.DurationSeconds - Elapsed);

        public void Tick(float dt)
        {
            if (Phase == MatchPhase.Ended) return;
            Elapsed += dt;
            if (Phase == MatchPhase.Running && Elapsed >= Rules.DurationSeconds)
            {
                int leader = Leader();
                if (leader >= 0) End(leader);
                else Phase = MatchPhase.SuddenDeath;
            }
            else if (Phase == MatchPhase.SuddenDeath)
            {
                SuddenDeathElapsed += dt;
                if (SuddenDeathElapsed >= Rules.SuddenDeathSeconds) End(Draw);
            }
        }

        public void RegisterKill(int team)
        {
            if (Phase == MatchPhase.Ended || team < 0 || team >= _kills.Length) return;
            _kills[team]++;
            if (Phase == MatchPhase.SuddenDeath) End(team);
            else if (_kills[team] >= Rules.KillTarget) End(team);
        }

        /// <returns>Time com mais abates, ou −1 se houver empate.</returns>
        public int Leader()
        {
            int best = -1, bestKills = -1;
            bool tie = false;
            for (int i = 0; i < _kills.Length; i++)
            {
                if (_kills[i] > bestKills)
                {
                    best = i;
                    bestKills = _kills[i];
                    tie = false;
                }
                else if (_kills[i] == bestKills) tie = true;
            }
            return tie ? -1 : best;
        }

        private void End(int winner)
        {
            Winner = winner;
            Phase = MatchPhase.Ended;
        }
    }
}
