using System;

namespace Arena.Core
{
    /// <summary>Modos do menu: os fixos do GDD (1x1, 2x2, 3x3) e a personalizada (1 a 5 por time, tempo e meta à escolha).</summary>
    public enum MatchMode
    {
        Duelo1x1,
        Dupla2x2,
        Trio3x3,
        Personalizada,
    }

    /// <summary>
    /// Configuração de uma partida antes de começar: jogadores por time, duração e meta de abates.
    /// As vagas que não têm jogador são preenchidas por bots (aliados e inimigos).
    /// </summary>
    public sealed class MatchSetup
    {
        public const int MinPlayersPerTeam = 1;
        public const int MaxPlayersPerTeam = ArenaSizeRules.MaxPlayersPerTeam;
        public const int MinMinutes = 5;
        public const int MaxMinutes = 20;
        public const int MinKillTarget = 5;
        /// <summary>Teto da meta que o líder escolhe na personalizada (Caio, 30/11).</summary>
        public const int MaxKillTarget = 30;
        public const int KillTargetStep = 5;
        public const int DefaultMinutes = 10;

        public MatchMode Mode { get; private set; }
        public int PlayersPerTeam { get; private set; }
        public int Minutes { get; private set; }
        public int KillTarget { get; private set; }

        public const int TeamCount = 2;
        public int TotalPlayers => PlayersPerTeam * TeamCount;
        public ArenaSize ArenaSize => ArenaSizeRules.ForPlayersPerTeam(PlayersPerTeam);

        /// <summary>Meta padrão de abates no 1x1 (Caio, 30/11).</summary>
        public const int DuelKillTarget = 15;
        /// <summary>Meta padrão de abates do time nos modos em times: 2x2, 3x3 e personalizada (Caio, 30/11).</summary>
        public const int TeamKillTarget = 25;

        /// <summary>
        /// Meta padrão de abates do time (decidida pelo Caio em 30/11, por enquanto): 15 no 1x1 e 25 em qualquer modo em
        /// times. Na personalizada o jogador ainda pode mudar a meta.
        /// </summary>
        public static int DefaultKillTarget(int playersPerTeam) =>
            Clamp(playersPerTeam, MinPlayersPerTeam, MaxPlayersPerTeam) <= 1 ? DuelKillTarget : TeamKillTarget;

        public static int PlayersFor(MatchMode mode)
        {
            switch (mode)
            {
                case MatchMode.Dupla2x2: return 2;
                case MatchMode.Trio3x3: return 3;
                case MatchMode.Personalizada: return 5;
                default: return 1;
            }
        }

        public static MatchSetup For(MatchMode mode) => new MatchSetup(mode, PlayersFor(mode), DefaultMinutes, DefaultKillTarget(PlayersFor(mode)));

        /// <summary>Personalizada: valores fora dos limites são trazidos para dentro.</summary>
        public static MatchSetup Custom(int playersPerTeam, int minutes, int killTarget) =>
            new MatchSetup(MatchMode.Personalizada, playersPerTeam, minutes, killTarget);

        private MatchSetup(MatchMode mode, int players, int minutes, int killTarget)
        {
            Mode = mode;
            PlayersPerTeam = Clamp(players, MinPlayersPerTeam, MaxPlayersPerTeam);
            Minutes = Clamp(minutes, MinMinutes, MaxMinutes);
            KillTarget = Clamp(killTarget, MinKillTarget, MaxKillTarget);
        }

        /// <summary>Nome curto para o menu e o placar: "3x3" ou "Personalizada 4x4".</summary>
        public string Label => (Mode == MatchMode.Personalizada ? "Personalizada " : "") + PlayersPerTeam + "x" + PlayersPerTeam;

        public MatchRules ToRules()
        {
            var rules = new MatchRules { DurationSeconds = Minutes * 60f, KillTarget = KillTarget };
            return rules;
        }

        /// <summary>
        /// Posições de nascimento de cada vaga do time em volta do centro da base: 1 jogador no centro;
        /// 2 a 5 num círculo de <paramref name="radius"/> m, o primeiro virado para o meio do mapa (eixo x).
        /// </summary>
        public static ArenaPoint[] SpawnSlots(ArenaPoint center, int count, float radius = 2f)
        {
            count = Clamp(count, 1, MaxPlayersPerTeam);
            var result = new ArenaPoint[count];
            if (count == 1)
            {
                result[0] = center;
                return result;
            }
            // O lado vermelho (x > 0) olha para −x: o primeiro fica do lado do meio do mapa nos dois times.
            float facing = center.X > 0f ? (float)Math.PI : 0f;
            for (int i = 0; i < count; i++)
            {
                double a = facing + 2.0 * Math.PI * i / count;
                result[i] = new ArenaPoint((float)(center.X + Math.Cos(a) * radius), (float)(center.Z + Math.Sin(a) * radius));
            }
            return result;
        }

        private static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;
    }
}
