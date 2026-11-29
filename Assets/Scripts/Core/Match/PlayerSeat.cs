namespace Arena.Core
{
    /// <summary>Quem controla a vaga de um jogador na partida.</summary>
    public enum SeatControl
    {
        Jogador,
        /// <summary>Caiu e ainda está no prazo para voltar: o personagem fica parado.</summary>
        Desconectado,
        /// <summary>Não voltou no prazo: um bot joga no lugar (mesmo personagem, itens, nível e placar).</summary>
        Bot,
    }

    /// <summary>
    /// Regra do Caio (29/11): quando um jogador cai e não volta, entra um bot para completar o time.
    /// Espera <see cref="ReplaceAfterSeconds"/> antes de pôr o bot; se o jogador voltar depois, retoma a vaga.
    /// </summary>
    public sealed class PlayerSeat
    {
        /// <summary>Prazo para voltar antes de o bot assumir (proposta; ajustar com o servidor online).</summary>
        public const float ReplaceAfterSeconds = 20f;

        public SeatControl Control { get; private set; } = SeatControl.Jogador;
        public float AwaySeconds { get; private set; }
        public float SecondsUntilBot => Control == SeatControl.Desconectado ? System.Math.Max(0f, ReplaceAfterSeconds - AwaySeconds) : 0f;

        public void Disconnect()
        {
            if (Control != SeatControl.Jogador) return;
            Control = SeatControl.Desconectado;
            AwaySeconds = 0f;
        }

        /// <summary>O jogador voltou: retoma a vaga, com ou sem bot no lugar.</summary>
        public void Reconnect()
        {
            Control = SeatControl.Jogador;
            AwaySeconds = 0f;
        }

        /// <returns>true no momento em que o bot assume.</returns>
        public bool Tick(float dt)
        {
            if (Control != SeatControl.Desconectado) return false;
            AwaySeconds += dt;
            if (AwaySeconds < ReplaceAfterSeconds) return false;
            Control = SeatControl.Bot;
            return true;
        }
    }

    /// <summary>
    /// O que o bot substituto ganha ao entrar (Caio, 29/11): no início da partida, 1 item; do meio ao fim, a média
    /// de itens dos jogadores (arredondada) e 200 de gold. Em qualquer momento, o nível médio dos jogadores, para
    /// o time com um jogador a menos continuar equilibrado.
    /// </summary>
    public static class ReplacementBotRules
    {
        /// <summary>Até aqui (s) conta como início da partida (proposta: antes da 1ª compra grande da maioria).</summary>
        public const float EarlySeconds = 120f;
        public const int EarlyItems = 1;
        public const int LateGold = 200;

        public static bool IsEarly(float matchSeconds) => matchSeconds < EarlySeconds;

        /// <param name="playerItemCounts">Itens de cada jogador que ficou na partida (os dois times).</param>
        public static int ItemCount(float matchSeconds, int[] playerItemCounts, int maxItems)
        {
            if (IsEarly(matchSeconds) || playerItemCounts == null || playerItemCounts.Length == 0) return System.Math.Min(EarlyItems, maxItems);
            float sum = 0f;
            foreach (var n in playerItemCounts) sum += n;
            int average = (int)System.Math.Round(sum / playerItemCounts.Length, System.MidpointRounding.AwayFromZero);
            return System.Math.Max(EarlyItems, System.Math.Min(maxItems, average));
        }

        /// <param name="playerLevels">Nível de cada jogador que ficou na partida (os dois times).</param>
        public static int Level(int[] playerLevels)
        {
            if (playerLevels == null || playerLevels.Length == 0) return 1;
            float sum = 0f;
            foreach (var n in playerLevels) sum += n;
            return LevelGrowth.ClampLevel((int)System.Math.Round(sum / playerLevels.Length, System.MidpointRounding.AwayFromZero));
        }

        /// <summary>Gold ao entrar: 200 do meio ao fim; no início o normal de quem começa (GoldRules.StartingGold).</summary>
        public static int Gold(float matchSeconds) => IsEarly(matchSeconds) ? GoldRules.StartingGold : LateGold;
    }
}
