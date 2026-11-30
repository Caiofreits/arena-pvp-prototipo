using System;

namespace Arena.Core
{
    /// <summary>
    /// Gold (GDD, Economia). Toda fonte de gold é multiplicada pela fase da partida:
    /// 1,0x (0 a 4 min), 1,3x (4 a 8 min), 1,6x (8 min em diante).
    /// </summary>
    public static class GoldRules
    {
        public const int StartingGold = 500;
        public const float PassivePerSecond = 3f;
        public const int KillBase = 150;
        public const int KillPerTargetLevel = 10;
        public const int KillXp = 100;
        public const float AssistShare = 0.5f;

        public static float Multiplier(float matchSeconds)
        {
            if (matchSeconds < 240f) return 1.0f;
            if (matchSeconds < 480f) return 1.3f;
            return 1.6f;
        }

        public static int KillGold(int targetLevel)
        {
            return KillBase + KillPerTargetLevel * targetLevel;
        }

        public static int Apply(float baseGold, float matchSeconds)
        {
            return (int)Math.Round(baseGold * Multiplier(matchSeconds));
        }
    }

    public sealed class Wallet
    {
        /// <summary>Gold guardado com fração, em double: em float, milhares de pedacinhos da renda passiva perdem 1 de gold.</summary>
        private double _gold;

        public Wallet(int startingGold = GoldRules.StartingGold)
        {
            _gold = startingGold;
        }

        public int Gold => (int)Math.Floor(_gold);

        public void Add(float amount)
        {
            if (amount > 0f) _gold += amount;
        }

        public bool CanAfford(int price) => Gold >= price;

        public bool TrySpend(int price)
        {
            if (price < 0 || Gold < price) return false;
            _gold -= price;
            return true;
        }
    }
}
