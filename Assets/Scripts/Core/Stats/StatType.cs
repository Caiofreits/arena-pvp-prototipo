namespace Arena.Core
{
    /// <summary>
    /// Atributos do jogo (GDD, seção Itens). Valores fixos (Dano, Vida, Poder mágico) são pontos;
    /// os demais são frações (0,18 = 18%).
    /// </summary>
    public enum StatType
    {
        Damage,
        MaxHealth,
        MagicPower,
        CritChance,
        Bleed,
        Lifesteal,
        PhysicalArmor,
        MagicArmor,
        MoveSpeed,
        AttackSpeed,
        PhysicalPenetration,
        MagicPenetration,
        AntiHeal,
        AntiCrit,
        AntiBleed,
        MaxHealthDamage,
        SlowOnHit,
        SpecialDamage,
        AbilityDamage,
    }

    public static class StatTypeInfo
    {
        /// <summary>True para atributos medidos em pontos (não em %).</summary>
        public static bool IsFlat(StatType type)
        {
            return type == StatType.Damage || type == StatType.MaxHealth || type == StatType.MagicPower;
        }
    }
}
