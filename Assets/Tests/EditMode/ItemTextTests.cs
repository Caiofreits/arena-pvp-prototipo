using Arena.Core;
using NUnit.Framework;

namespace Arena.Core.Tests
{
    public class ItemTextTests
    {
        [Test]
        public void FormataPontosEPorcentagens()
        {
            Assert.AreEqual("+15", ItemText.FormatValue(StatType.Damage, 15f));
            Assert.AreEqual("+2,5%", ItemText.FormatValue(StatType.AttackSpeed, 0.025f));
            Assert.AreEqual("+25%", ItemText.FormatValue(StatType.PhysicalPenetration, 0.25f));
        }

        [Test]
        public void LinhasMostramPrincipalESecundariosNoNivelDoItem()
        {
            var item = new ItemDefinition { Id = "x", Name = "X", Slot = SlotType.Normal, Rarity = Rarity.Comum, Price = 450 };
            item.Stats.Add(new StatEntry(StatType.Damage, 20f));
            item.Stats.Add(new StatEntry(StatType.CritChance, 0.02f));

            var nivel1 = ItemText.StatLines(item);
            Assert.AreEqual("Dano +20 (principal)", nivel1[0]);
            Assert.AreEqual("Crítico +2% (secundário)", nivel1[1]);

            var nivel3 = ItemText.StatLines(item, 3);
            Assert.AreEqual("Dano +30 (principal)", nivel3[0]);
            Assert.AreEqual("Crítico +3% (secundário)", nivel3[1]);
        }
    }
}
