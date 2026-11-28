using Arena.Core;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>
    /// Guarda a conta do jogador no aparelho (PlayerPrefs) enquanto não há servidor.
    /// Na versão online o saldo e os personagens liberados passam a vir do servidor, para ninguém editar.
    /// </summary>
    public static class ProfileStore
    {
        private const string CurrencyKey = "arena.essencia";
        private const string OwnedKey = "arena.personagens";

        private static PlayerProfile _profile;

        public static PlayerProfile Current => _profile ??= Load();

        /// <summary>Recompensa da última partida, para a tela de fim mostrar.</summary>
        public static int LastReward { get; private set; }

        private static PlayerProfile Load()
        {
            int currency = PlayerPrefs.GetInt(CurrencyKey, ProfileRules.StartingCurrency);
            string owned = PlayerPrefs.GetString(OwnedKey, "");
            return new PlayerProfile(currency, owned.Split(','));
        }

        public static void Save()
        {
            var p = Current;
            PlayerPrefs.SetInt(CurrencyKey, p.Currency);
            PlayerPrefs.SetString(OwnedKey, string.Join(",", p.Owned));
            PlayerPrefs.Save();
        }

        public static bool Buy(string championId, int price)
        {
            if (!Current.Buy(championId, price)) return false;
            Save();
            return true;
        }

        public static void Reward(MatchOutcome outcome, bool bestOfTeam)
        {
            LastReward = ProfileRules.MatchReward(outcome, bestOfTeam);
            Current.Earn(LastReward);
            Save();
        }

        /// <summary>Só para testes: volta a conta ao começo.</summary>
        public static void ResetForTesting()
        {
            PlayerPrefs.DeleteKey(CurrencyKey);
            PlayerPrefs.DeleteKey(OwnedKey);
            _profile = null;
            LastReward = 0;
        }

        /// <summary>Só para testes: adiciona moeda sem jogar.</summary>
        public static void GiveForTesting(int amount)
        {
            Current.Earn(amount);
            Save();
        }
    }
}
