namespace Arena.Core
{
    /// <summary>
    /// Trava de mira (Caio, 29/11): tocar num campeão inimigo trava nele; o ataque básico e as habilidades com alvo
    /// automático vão nele enquanto ele estiver vivo, à vista do time e perto. Arrastar o botão continua mirando à mão.
    /// Sem trava, a mira automática prefere campeão a mob e, entre eles, o mais perto.
    /// O botão Trocar alvo passa para o próximo campeão inimigo, do mais perto para o mais longe, e volta ao começo.
    /// </summary>
    public static class TargetLockRules
    {
        /// <summary>A trava solta quando o alvo passa desta distância (m).</summary>
        public const float MaxDistance = 10f;

        /// <summary>A trava continua valendo?</summary>
        public static bool Keeps(bool targetAlive, bool visibleToTeam, float distance)
        {
            return targetAlive && visibleToTeam && distance <= MaxDistance;
        }

        /// <summary>
        /// Próximo alvo do botão Trocar alvo. <paramref name="distances"/> traz a distância de cada candidato válido
        /// (os primeiros <paramref name="count"/>); <paramref name="current"/> é o índice do alvo atual ou -1.
        /// Devolve o candidato seguinte em ordem de distância (o mais perto se não havia alvo, ou depois do mais longe),
        /// ou -1 sem candidatos. Empate de distância é decidido pelo índice, para a ordem não pular ninguém.
        /// </summary>
        public static int Next(float[] distances, int count, int current)
        {
            if (distances == null || count <= 0) return -1;
            if (count > distances.Length) count = distances.Length;
            int best = -1, first = -1;
            bool hasCurrent = current >= 0 && current < count;
            for (int i = 0; i < count; i++)
            {
                if (first < 0 || Before(distances, i, first)) first = i;
                if (!hasCurrent || i == current || !Before(distances, current, i)) continue;
                if (best < 0 || Before(distances, i, best)) best = i;
            }
            return best >= 0 ? best : first;
        }

        private static bool Before(float[] d, int a, int b)
        {
            return d[a] < d[b] || (d[a] == d[b] && a < b);
        }
    }
}
