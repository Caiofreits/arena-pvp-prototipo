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
        private const string UnlockAllKey = "arena.teste.todos";
        private const string NicknameKey = "arena.apelido";
        public const int NicknameMaxLength = 16;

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
            if (_sample) return;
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

        /// <summary>
        /// Só para testes: todos os personagens jogáveis sem gastar Essência. Não compra nada; desligar volta ao que a
        /// conta realmente tem.
        /// </summary>
        public static bool UnlockAllForTesting => _unlockAll ??= PlayerPrefs.GetInt(UnlockAllKey, 0) == 1;
        private static bool? _unlockAll;

        public static void ToggleUnlockAllForTesting()
        {
            _unlockAll = !UnlockAllForTesting;
            PlayerPrefs.SetInt(UnlockAllKey, _unlockAll.Value ? 1 : 0);
            PlayerPrefs.Save();
        }

        /// <summary>Apelido do jogador, mostrado no placar. Fica salvo no aparelho.</summary>
        public static string Nickname
        {
            get => _nickname ??= PlayerPrefs.GetString(NicknameKey, "Jogador");
            set
            {
                string clean = string.IsNullOrWhiteSpace(value) ? "Jogador" : value.Trim();
                if (clean.Length > NicknameMaxLength) clean = clean.Substring(0, NicknameMaxLength);
                if (clean == Nickname) return;
                _nickname = clean;
                if (_sample) return;
                PlayerPrefs.SetString(NicknameKey, clean);
                PlayerPrefs.Save();
            }
        }
        private static string _nickname;

        private static bool _sample;

        /// <summary>
        /// Capturas das telas pelo editor: conta de exemplo só na memória, para as imagens não dependerem do que está
        /// salvo no PC. Nada é gravado no aparelho enquanto ela estiver em uso.
        /// </summary>
        public static void UseSampleForCaptures(int currency, string[] owned, string nickname)
        {
            _sample = true;
            _profile = new PlayerProfile(currency, owned);
            _unlockAll = false;
            _nickname = nickname;
        }

        /// <summary>Só para testes: volta a conta ao começo.</summary>
        public static void ResetForTesting()
        {
            PlayerPrefs.DeleteKey(CurrencyKey);
            PlayerPrefs.DeleteKey(OwnedKey);
            PlayerPrefs.DeleteKey(UnlockAllKey);
            _unlockAll = null;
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
