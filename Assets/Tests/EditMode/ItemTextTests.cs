using System;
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

        [Test]
        public void LinhasNoNivel2SomamVinteECincoPorCento()
        {
            var item = Item();
            var nivel2 = ItemText.StatLines(item, 2);
            Assert.AreEqual("Dano +25 (principal)", nivel2[0]);
            Assert.AreEqual("Crítico +2,5% (secundário)", nivel2[1]);
        }

        [Test]
        public void NivelZeroOuNegativoMostraComoNivel1()
        {
            var item = Item();
            Assert.AreEqual("Dano +20 (principal)", ItemText.StatLines(item, 0)[0]);
            Assert.AreEqual("Dano +20 (principal)", ItemText.StatLines(item, -3)[0]);
        }

        [Test]
        public void ItemSemAtributosNaoTemLinhas()
        {
            var item = new ItemDefinition { Id = "c", Name = "Poção", Slot = SlotType.Consumivel, Rarity = Rarity.Comum, Price = 50 };
            Assert.AreEqual(0, ItemText.StatLines(item).Count);
        }

        [Test]
        public void FormataZeroNegativoECasaDecimal()
        {
            Assert.AreEqual("+0", ItemText.FormatValue(StatType.MaxHealth, 0f));
            Assert.AreEqual("−10%", ItemText.FormatValue(StatType.MoveSpeed, -0.1f), "Sinal de menos tipográfico (U+2212)");
            Assert.AreEqual("+33,3%", ItemText.FormatValue(StatType.Lifesteal, 0.333f));
            Assert.AreEqual("+13", ItemText.FormatValue(StatType.MagicPower, 12.5f), "Pontos arredondam para longe do zero");
        }

        [Test]
        public void SoDanoVidaEPoderMagicoSaoPontos()
        {
            foreach (StatType stat in Enum.GetValues(typeof(StatType)))
            {
                bool flat = stat == StatType.Damage || stat == StatType.MaxHealth || stat == StatType.MagicPower;
                Assert.AreEqual(flat, StatTypeInfo.IsFlat(stat), stat.ToString());
                Assert.AreEqual(!flat, ItemText.FormatValue(stat, 0.1f).EndsWith("%"), stat.ToString());
            }
        }

        [Test]
        public void TodoAtributoTemNomeEmPortugues()
        {
            foreach (StatType stat in Enum.GetValues(typeof(StatType)))
            {
                string name = ItemText.StatName(stat);
                Assert.IsFalse(string.IsNullOrEmpty(name), stat.ToString());
                Assert.AreNotEqual(stat.ToString(), name, "Atributo sem tradução: " + stat);
            }
        }

        [Test]
        public void NomesDeRaridadeEEspaco()
        {
            Assert.AreEqual("Comum", ItemText.RarityName(Rarity.Comum));
            Assert.AreEqual("Incomum", ItemText.RarityName(Rarity.Incomum));
            Assert.AreEqual("Épico", ItemText.RarityName(Rarity.Epico));
            Assert.AreEqual("Raro", ItemText.RarityName(Rarity.Raro));
            Assert.AreEqual("Mítico", ItemText.RarityName(Rarity.Mitico));

            Assert.AreEqual("Normal", ItemText.SlotName(SlotType.Normal));
            Assert.AreEqual("Movimentação", ItemText.SlotName(SlotType.Movimentacao));
            Assert.AreEqual("Equipamento", ItemText.SlotName(SlotType.Equipamento));
            Assert.AreEqual("Raro/mítico", ItemText.SlotName(SlotType.Raro));
            Assert.AreEqual("Consumível", ItemText.SlotName(SlotType.Consumivel));
        }

        private static ItemDefinition Item()
        {
            var item = new ItemDefinition { Id = "x", Name = "X", Slot = SlotType.Normal, Rarity = Rarity.Comum, Price = 450 };
            item.Stats.Add(new StatEntry(StatType.Damage, 20f));
            item.Stats.Add(new StatEntry(StatType.CritChance, 0.02f));
            return item;
        }
    }
}
