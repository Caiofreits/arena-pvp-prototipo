using System.Collections.Generic;

namespace Arena.Core
{
    /// <summary>Uma linha da prévia de compra: o atributo, o valor agora e o valor depois (já com os tetos).</summary>
    public struct StatChange
    {
        public StatType Stat;
        public float Before;
        public float After;
        /// <summary>O item daria mais, mas o teto do atributo segura o valor.</summary>
        public bool HitCap;

        public float Delta => After - Before;
    }

    /// <summary>
    /// Prévia da loja: como ficam os atributos dos itens se o jogador comprar (ou melhorar) um item agora,
    /// com os mesmos tetos que o jogo aplica (GDD, Tetos por atributo).
    /// </summary>
    public static class ItemPreview
    {
        /// <param name="classBaseHealth">Vida da classe no nível atual (base do teto de Vida).</param>
        public static List<StatChange> Changes(Inventory inventory, ItemDefinition item, float classBaseHealth)
        {
            var result = new List<StatChange>();
            if (inventory == null || item == null || item.Stats.Count == 0) return result;
            var check = inventory.CanAdd(item);
            if (check != AddResult.Added && check != AddResult.Upgraded) return result;

            var sumBefore = inventory.SumStats();
            var sumAfter = sumBefore.Clone();
            // Item novo soma o valor cheio; recompra soma +25% do valor base por nível.
            float multiplier = check == AddResult.Added ? 1f : Inventory.UpgradeBonusPerLevel;
            foreach (var s in item.Stats) sumAfter.Add(s.Stat, s.Value * multiplier);

            foreach (var s in item.Stats)
            {
                float before = StatCaps.Cap(s.Stat, sumBefore.Get(s.Stat), classBaseHealth);
                float after = StatCaps.Cap(s.Stat, sumAfter.Get(s.Stat), classBaseHealth);
                result.Add(new StatChange
                {
                    Stat = s.Stat,
                    Before = before,
                    After = after,
                    HitCap = after < sumAfter.Get(s.Stat) - 0.0001f,
                });
            }
            return result;
        }
    }
}
