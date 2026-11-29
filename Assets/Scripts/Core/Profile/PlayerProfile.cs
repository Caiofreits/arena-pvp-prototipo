using System.Collections.Generic;

namespace Arena.Core
{
    /// <summary>Resultado de uma partida do ponto de vista de um jogador, para calcular a recompensa.</summary>
    public enum MatchOutcome { Vitoria, Empate, Derrota, Desistencia }

    /// <summary>
    /// Moeda da conta (Essência): ganha ao fim de cada partida e gasta na loja de personagens.
    /// Não existe compra com dinheiro real nesta loja (GDD, "Loja de personagens"). Valores de proposta.
    /// </summary>
    public static class ProfileRules
    {
        public const string CurrencyName = "Essência";
        public const int StartingCurrency = 500;

        public const int MatchBase = 60;
        public const int WinBonus = 40;
        public const int DrawBonus = 20;
        /// <summary>MVP do time vencedor.</summary>
        public const int MvpBonus = 20;
        /// <summary>Destaque do time perdedor.</summary>
        public const int HighlightBonus = 10;

        /// <summary>Quem desiste não ganha nada; quem termina ganha a base mais os bônus.</summary>
        public static int MatchReward(MatchOutcome outcome, bool bestOfTeam)
        {
            switch (outcome)
            {
                case MatchOutcome.Vitoria: return MatchBase + WinBonus + (bestOfTeam ? MvpBonus : 0);
                case MatchOutcome.Empate: return MatchBase + DrawBonus + (bestOfTeam ? HighlightBonus : 0);
                case MatchOutcome.Derrota: return MatchBase + (bestOfTeam ? HighlightBonus : 0);
                default: return 0;
            }
        }
    }

    /// <summary>Conta do jogador: saldo de Essência e personagens liberados. Quem salva é a camada do jogo.</summary>
    public sealed class PlayerProfile
    {
        public int Currency { get; private set; }
        private readonly HashSet<string> _owned = new HashSet<string>();

        public PlayerProfile(int currency, IEnumerable<string> owned = null)
        {
            Currency = currency < 0 ? 0 : currency;
            if (owned != null) foreach (var id in owned) if (!string.IsNullOrEmpty(id)) _owned.Add(id);
        }

        public IEnumerable<string> Owned => _owned;

        /// <summary>Personagem de preço 0 já vem liberado.</summary>
        public bool Owns(string championId, int price) => price <= 0 || _owned.Contains(championId);

        public bool CanBuy(string championId, int price) =>
            !string.IsNullOrEmpty(championId) && !Owns(championId, price) && Currency >= price;

        public bool Buy(string championId, int price)
        {
            if (!CanBuy(championId, price)) return false;
            Currency -= price;
            _owned.Add(championId);
            return true;
        }

        public void Earn(int amount)
        {
            if (amount > 0) Currency += amount;
        }
    }
}
