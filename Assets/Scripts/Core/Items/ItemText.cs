using System;
using System.Collections.Generic;
using System.Globalization;

namespace Arena.Core
{
    /// <summary>Textos dos itens em português, usados pelo painel de detalhes da loja e do inventário.</summary>
    public static class ItemText
    {
        public static string RarityName(Rarity rarity)
        {
            switch (rarity)
            {
                case Rarity.Comum: return "Comum";
                case Rarity.Incomum: return "Incomum";
                case Rarity.Epico: return "Épico";
                case Rarity.Raro: return "Raro";
                default: return "Mítico";
            }
        }

        public static string SlotName(SlotType slot)
        {
            switch (slot)
            {
                case SlotType.Normal: return "Normal";
                case SlotType.Movimentacao: return "Movimentação";
                case SlotType.Equipamento: return "Equipamento";
                case SlotType.Raro: return "Raro/mítico";
                default: return "Consumível";
            }
        }

        public static string StatName(StatType stat)
        {
            switch (stat)
            {
                case StatType.Damage: return "Dano";
                case StatType.MaxHealth: return "Vida";
                case StatType.MagicPower: return "Poder mágico";
                case StatType.CritChance: return "Crítico";
                case StatType.Bleed: return "Sangramento";
                case StatType.Lifesteal: return "Vampirismo";
                case StatType.PhysicalArmor: return "Armadura física";
                case StatType.MagicArmor: return "Armadura mágica";
                case StatType.MoveSpeed: return "Velocidade de movimento";
                case StatType.AttackSpeed: return "Velocidade de ataque";
                case StatType.PhysicalPenetration: return "Penetração física";
                case StatType.MagicPenetration: return "Penetração mágica";
                case StatType.AntiHeal: return "Anti-cura";
                case StatType.AntiCrit: return "Anti-crítico";
                case StatType.AntiBleed: return "Anti-sangramento";
                case StatType.MaxHealthDamage: return "Dano pela vida máxima do alvo";
                case StatType.SlowOnHit: return "Lentidão no golpe";
                case StatType.SpecialDamage: return "Dano da especial";
                case StatType.AbilityDamage: return "Dano das habilidades";
                default: return stat.ToString();
            }
        }

        /// <summary>Valor formatado: pontos como "+15", porcentagens como "+2,5%".</summary>
        public static string FormatValue(StatType stat, float value)
        {
            string sign = value >= 0f ? "+" : "−";
            float abs = Math.Abs(value);
            if (StatTypeInfo.IsFlat(stat)) return sign + Round(abs, 0);
            return sign + Round(abs * 100f, 1) + "%";
        }

        /// <summary>Uma linha por atributo, com o valor no nível do item (recompra dá +25% por nível).</summary>
        public static List<string> StatLines(ItemDefinition item, int level = 1)
        {
            var lines = new List<string>();
            float multiplier = 1f + Inventory.UpgradeBonusPerLevel * (Math.Max(1, level) - 1);
            for (int i = 0; i < item.Stats.Count; i++)
            {
                var s = item.Stats[i];
                string role = i == 0 ? "principal" : "secundário";
                lines.Add(StatName(s.Stat) + " " + FormatValue(s.Stat, s.Value * multiplier) + " (" + role + ")");
            }
            return lines;
        }

        /// <summary>Quanto cada atributo ganha ao melhorar o item um nível (+25% do valor base), ex.: "Dano +4, Crítico +1,3%".</summary>
        public static string UpgradeGainText(ItemDefinition item)
        {
            var parts = new List<string>();
            foreach (var s in item.Stats)
                parts.Add(StatName(s.Stat) + " " + FormatValue(s.Stat, s.Value * Inventory.UpgradeBonusPerLevel));
            return string.Join(", ", parts);
        }

        private static string Round(float value, int decimals)
        {
            double rounded = Math.Round(value, decimals, MidpointRounding.AwayFromZero);
            string text = decimals == 0 ? rounded.ToString("0", CultureInfo.InvariantCulture) : rounded.ToString("0.#", CultureInfo.InvariantCulture);
            return text.Replace('.', ',');
        }
    }
}
