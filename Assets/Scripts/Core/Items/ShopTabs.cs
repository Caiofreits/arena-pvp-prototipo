namespace Arena.Core
{
    /// <summary>Abas da loja do baú. A Geral vem primeiro e mostra tudo.</summary>
    public enum ShopTab
    {
        Geral,
        Fisico,
        Magico,
        Defesa,
        Movimento,
        RarosEMiticos,
        Consumiveis,
    }

    /// <summary>
    /// Em que aba cada item aparece. Físico, Mágico e Defesa seguem o atributo principal (o primeiro da lista);
    /// Movimento, Consumíveis e Raros/Míticos seguem o espaço e a raridade. Um item pode estar em mais de uma aba
    /// (um raro de dano aparece em Físico e em Raros e míticos).
    /// </summary>
    public static class ShopTabs
    {
        public static readonly ShopTab[] All =
        {
            ShopTab.Geral, ShopTab.Fisico, ShopTab.Magico, ShopTab.Defesa,
            ShopTab.Movimento, ShopTab.RarosEMiticos, ShopTab.Consumiveis,
        };

        public static string Name(ShopTab tab)
        {
            switch (tab)
            {
                case ShopTab.Geral: return "Geral";
                case ShopTab.Fisico: return "Físico";
                case ShopTab.Magico: return "Mágico";
                case ShopTab.Defesa: return "Defesa";
                case ShopTab.Movimento: return "Movimento";
                case ShopTab.RarosEMiticos: return "Raros e míticos";
                default: return "Consumíveis";
            }
        }

        public static bool Contains(ShopTab tab, ItemDefinition item)
        {
            if (item == null) return false;
            switch (tab)
            {
                case ShopTab.Geral: return true;
                case ShopTab.Movimento: return item.Slot == SlotType.Movimentacao;
                case ShopTab.Consumiveis: return item.Slot == SlotType.Consumivel;
                case ShopTab.RarosEMiticos: return item.Rarity == Rarity.Raro || item.Rarity == Rarity.Mitico;
            }
            // Movimento e consumíveis ficam só nas abas deles, mesmo que o atributo principal seja de outro tipo.
            if (item.Slot == SlotType.Movimentacao || item.Slot == SlotType.Consumivel || item.Stats.Count == 0) return false;
            var main = item.Stats[0].Stat;
            switch (tab)
            {
                case ShopTab.Fisico: return IsPhysical(main);
                case ShopTab.Magico: return IsMagic(main);
                case ShopTab.Defesa: return IsDefensive(main);
                default: return false;
            }
        }

        public static bool IsPhysical(StatType s) =>
            s == StatType.Damage || s == StatType.CritChance || s == StatType.Bleed || s == StatType.Lifesteal ||
            s == StatType.AttackSpeed || s == StatType.PhysicalPenetration || s == StatType.MaxHealthDamage ||
            s == StatType.SlowOnHit || s == StatType.AntiHeal;

        public static bool IsMagic(StatType s) =>
            s == StatType.MagicPower || s == StatType.MagicPenetration || s == StatType.AbilityDamage || s == StatType.SpecialDamage;

        public static bool IsDefensive(StatType s) =>
            s == StatType.MaxHealth || s == StatType.PhysicalArmor || s == StatType.MagicArmor ||
            s == StatType.AntiCrit || s == StatType.AntiBleed;
    }
}
