using System;
using System.Collections.Generic;

namespace Arena.Core
{
    /// <summary>Tipo de fila do menu (GDD: casual, ranqueada e personalizada).</summary>
    public enum QueueKind { Casual, Ranqueada, Personalizada }

    /// <summary>
    /// Voto do mapa antes da seleção (Caio, 29/11: "por voto entre jogadores"; na personalizada o dono escolhe).
    /// Ganha o mais votado; empate sorteia entre os mais votados; ninguém votou sorteia entre todos.
    /// </summary>
    public static class MapVoteRules
    {
        public const float VoteSeconds = 10f;
        public const int NoVote = -1;

        /// <param name="votes">Mapa votado por cada jogador (<see cref="NoVote"/> = não votou).</param>
        /// <param name="rng">Com semente, para o servidor e os clientes chegarem ao mesmo mapa.</param>
        public static int Winner(IList<int> votes, int mapCount, Random rng)
        {
            if (mapCount <= 0) return 0;
            var counts = new int[mapCount];
            int best = 0;
            if (votes != null)
            {
                foreach (int v in votes)
                {
                    if (v < 0 || v >= mapCount) continue;
                    counts[v]++;
                    if (counts[v] > best) best = counts[v];
                }
            }
            var tied = new List<int>();
            for (int i = 0; i < mapCount; i++) if (counts[i] == best) tied.Add(i);
            return tied.Count == 1 ? tied[0] : tied[rng.Next(tied.Count)];
        }

        /// <summary>Quantos votos cada mapa tem (para a tela mostrar).</summary>
        public static int Count(IList<int> votes, int map)
        {
            int n = 0;
            if (votes != null) foreach (int v in votes) if (v == map) n++;
            return n;
        }
    }

    /// <summary>Escolha de um jogador na seleção de campeões.</summary>
    public struct PickEntry
    {
        public string ChampionId;
        public int Team;

        public PickEntry(string championId, int team)
        {
            ChampionId = championId;
            Team = team;
        }
    }

    /// <summary>
    /// Seleção de campeões: todos escolhem ao mesmo tempo em 30 s, vendo só os aliados. Nunca dois iguais no mesmo time.
    /// Na casual e na personalizada o mesmo campeão pode estar nos dois times (Caio, 29/11); na ranqueada cada campeão
    /// aparece uma vez por partida.
    /// </summary>
    public static class ChampionPickRules
    {
        public const float PickSeconds = 30f;

        public static bool MirrorAcrossTeams(QueueKind queue) => queue != QueueKind.Ranqueada;

        /// <summary>O campeão já foi pego por alguém que impede este jogador de pegar?</summary>
        /// <param name="ignoreIndex">Índice do próprio jogador em <paramref name="picks"/> (trocar de escolha não bloqueia a si mesmo).</param>
        public static bool IsBlocked(string championId, int team, IList<PickEntry> picks, QueueKind queue, int ignoreIndex = -1)
        {
            if (string.IsNullOrEmpty(championId) || picks == null) return false;
            bool mirror = MirrorAcrossTeams(queue);
            for (int i = 0; i < picks.Count; i++)
            {
                if (i == ignoreIndex || picks[i].ChampionId != championId) continue;
                if (picks[i].Team == team || !mirror) return true;
            }
            return false;
        }

        /// <summary>
        /// Escolha automática quando o tempo acaba ou para os bots: o primeiro da lista de preferência que estiver livre.
        /// Para o jogador a lista começa pelo último campeão usado; para os bots, uma ordem embaralhada.
        /// </summary>
        public static string AutoPick(IList<string> preference, int team, IList<PickEntry> picks, QueueKind queue, int ignoreIndex = -1)
        {
            if (preference == null) return null;
            foreach (var id in preference)
                if (!string.IsNullOrEmpty(id) && !IsBlocked(id, team, picks, queue, ignoreIndex)) return id;
            return null;
        }
    }
}
