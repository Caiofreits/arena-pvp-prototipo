using System;

namespace Arena.Core
{
    public enum ChampionClass
    {
        Berserker,
        Assassino,
        Mago,
    }

    /// <summary>
    /// Classes mistas (decidido com Caio, 29/11): um campeão pode ter uma classe principal e uma secundária,
    /// sempre entre Berserker, Assassino e Mago. Itens restritos a uma classe (míticos) servem para as duas.
    /// </summary>
    public static class ChampionClasses
    {
        /// <summary>True se um campeão com essas classes pode usar algo restrito a <paramref name="required"/>.</summary>
        public static bool Allows(ChampionClass main, ChampionClass? secondary, ChampionClass required)
        {
            return main == required || (secondary.HasValue && secondary.Value == required);
        }
    }

    /// <summary>
    /// Crescimento por nível (GDD, decidido: gradual). Vida +4% da vida do nível 1 por nível,
    /// dano/valor base +3% por nível, recarga −10% nos níveis 3, 6 e 9.
    /// </summary>
    public static class LevelGrowth
    {
        public const int MaxLevel = 12;
        public const float HealthPerLevel = 0.04f;
        public const float DamagePerLevel = 0.03f;
        public const float CooldownStep = 0.10f;
        public const float LevelUpHealFraction = 0.15f;
        public const int SpecialUnlockLevel = 4;

        public static float HealthAt(float healthAtLevel1, int level)
        {
            return healthAtLevel1 * (1f + HealthPerLevel * (ClampLevel(level) - 1));
        }

        /// <summary>Multiplicador do dano base (ataque básico e valor base das habilidades).</summary>
        public static float DamageScaleAt(int level)
        {
            return 1f + DamagePerLevel * (ClampLevel(level) - 1);
        }

        /// <summary>Multiplicador da recarga das habilidades 1 e 2.</summary>
        public static float CooldownScaleAt(int level)
        {
            int steps = 0;
            if (level >= 3) steps++;
            if (level >= 6) steps++;
            if (level >= 9) steps++;
            return (float)Math.Pow(1f - CooldownStep, steps);
        }

        public static int ClampLevel(int level)
        {
            return level < 1 ? 1 : (level > MaxLevel ? MaxLevel : level);
        }
    }

    /// <summary>Experiência: subir do nível n para n+1 custa 200 + 60 × (n − 1). Total até o 12: 5.500.</summary>
    public static class LevelCurve
    {
        public static int XpToNext(int level)
        {
            if (level >= LevelGrowth.MaxLevel) return 0;
            return 200 + 60 * (level - 1);
        }

        public static int TotalXpForLevel(int level)
        {
            int total = 0;
            for (int l = 1; l < LevelGrowth.ClampLevel(level); l++) total += XpToNext(l);
            return total;
        }

        public static int LevelForTotalXp(int totalXp)
        {
            int level = 1;
            while (level < LevelGrowth.MaxLevel && totalXp >= TotalXpForLevel(level + 1)) level++;
            return level;
        }
    }

    /// <summary>Acumula experiência e informa quantos níveis subiu.</summary>
    public sealed class Experience
    {
        public int TotalXp { get; private set; }
        public int Level { get; private set; } = 1;

        public int XpIntoLevel => TotalXp - LevelCurve.TotalXpForLevel(Level);
        public int XpNeededThisLevel => LevelCurve.XpToNext(Level);

        /// <returns>Número de níveis ganhos.</returns>
        public int Add(int xp)
        {
            if (xp <= 0 || Level >= LevelGrowth.MaxLevel) return 0;
            TotalXp += xp;
            int newLevel = LevelCurve.LevelForTotalXp(TotalXp);
            int gained = newLevel - Level;
            Level = newLevel;
            if (Level >= LevelGrowth.MaxLevel) TotalXp = LevelCurve.TotalXpForLevel(LevelGrowth.MaxLevel);
            return gained;
        }
    }
}
