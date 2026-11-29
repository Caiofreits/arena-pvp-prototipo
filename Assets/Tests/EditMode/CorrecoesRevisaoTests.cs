using Arena.Core;
using NUnit.Framework;

namespace Arena.Core.Tests
{
    /// <summary>Testes dos bugs de regra corrigidos depois da revisão de 28/11.</summary>
    public class CorrecoesRevisaoTests
    {
        private static ItemDefinition Item(string id, SlotType slot, Rarity rarity, int price = 1000)
        {
            return new ItemDefinition { Id = id, Name = id, Slot = slot, Rarity = rarity, Price = price };
        }

        [Test]
        public void EntregaQueCabeVaiParaOInventario()
        {
            var inv = new Inventory(ChampionClass.Berserker);
            var order = new PurchaseOrder(Item("a", SlotType.Normal, Rarity.Comum), 1, 1000);
            Assert.IsTrue(order.Tick(1f));
            Assert.AreEqual(AddResult.Added, order.Deliver(inv));
            Assert.AreEqual(PurchaseState.Delivered, order.State);
            Assert.IsNotNull(inv.Find("a"));
        }

        [Test]
        public void EntregaQueNaoCabeMaisViraDevolucao()
        {
            // Espaços normais lotados durante a entrega (ex.: resgatou outro item no baú).
            var inv = new Inventory(ChampionClass.Berserker);
            var order = new PurchaseOrder(Item("novo", SlotType.Normal, Rarity.Comum), 1, 1000);
            inv.Add(Item("x", SlotType.Normal, Rarity.Comum), 0);
            inv.Add(Item("y", SlotType.Normal, Rarity.Comum), 0);
            inv.Add(Item("z", SlotType.Normal, Rarity.Comum), 0);
            Assert.IsTrue(order.Tick(1f));
            Assert.AreEqual(AddResult.NoFreeSlot, order.Deliver(inv));
            Assert.AreEqual(PurchaseState.Refunded, order.State, "Quem chama devolve os 1000 de gold");
            Assert.IsNull(inv.Find("novo"));
        }

        [Test]
        public void EntregaDeRecompraNoNivel3ViraDevolucao()
        {
            var inv = new Inventory(ChampionClass.Berserker);
            var item = Item("a", SlotType.Normal, Rarity.Comum);
            inv.Add(item, 1000);
            inv.Add(item, 500);
            inv.Add(item, 500);
            var order = new PurchaseOrder(item, 1, 500);
            order.Tick(1f);
            Assert.AreEqual(AddResult.MaxLevel, order.Deliver(inv));
            Assert.AreEqual(PurchaseState.Refunded, order.State);
        }

        [Test]
        public void EntregaAntesDoFimNaoFazNada()
        {
            var inv = new Inventory(ChampionClass.Berserker);
            var order = new PurchaseOrder(Item("a", SlotType.Normal, Rarity.Comum), 1, 1000);
            order.Tick(0.5f);
            order.Deliver(inv);
            Assert.AreEqual(PurchaseState.Delivering, order.State);
            Assert.IsNull(inv.Find("a"));
        }

        [Test]
        public void SangramentoNaoPassaDoTetoDe85DaEspecial()
        {
            // Nyra com 22,5% de sangramento acertando a especial no centro: golpe + sangramento ≤ 85% da vida.
            var attacker = new StatBlock();
            attacker.Add(StatType.Bleed, 0.225f);
            var request = DamageRequest.Create(100000f, DamageType.True, DamageKind.Special);
            var result = DamageCalculator.Compute(attacker, new StatBlock(), 2000f, request, 1.0);
            Assert.AreEqual(1700f, result.Damage, 0.01f);
            Assert.AreEqual(0f, result.BleedTotal, 0.01f, "O golpe já usou o teto inteiro");
            Assert.LessOrEqual(result.Damage + result.BleedTotal, 2000f * DamageCalculator.SpecialCapOfMaxHealth + 0.01f);
        }

        [Test]
        public void SangramentoDaEspecialCabeQuandoOGolpeNaoChegaAoTeto()
        {
            var attacker = new StatBlock();
            attacker.Add(StatType.Bleed, 0.5f);
            var request = DamageRequest.Create(1000f, DamageType.True, DamageKind.Special);
            var result = DamageCalculator.Compute(attacker, new StatBlock(), 2000f, request, 1.0);
            Assert.AreEqual(1000f, result.Damage, 0.01f);
            Assert.AreEqual(500f, result.BleedTotal, 0.01f, "1000 + 500 = 1500, abaixo dos 1700 do teto");
            var big = DamageCalculator.Compute(attacker, new StatBlock(), 2000f, DamageRequest.Create(1500f, DamageType.True, DamageKind.Special), 1.0);
            Assert.AreEqual(200f, big.BleedTotal, 0.01f, "Só cabem 200 até os 1700");
        }

        [Test]
        public void SangramentoDeHabilidadeNormalNaoTemTeto()
        {
            var attacker = new StatBlock();
            attacker.Add(StatType.Bleed, 0.5f);
            var result = DamageCalculator.Compute(attacker, new StatBlock(), 2000f,
                DamageRequest.Create(1800f, DamageType.True, DamageKind.Ability), 1.0);
            Assert.AreEqual(900f, result.BleedTotal, 0.01f);
        }

        [Test]
        public void EspecialNoNivel4DaOValorDoGdd()
        {
            // O valor base da especial no JSON já é o do nível 4: sem os 9% dos níveis 1 a 3.
            Assert.AreEqual(1000f, AbilityDamage.ComputeSpecial(1000f, 0f, 0f, 4, 0f), 0.01f);
            Assert.AreEqual(1000f * 1.24f / 1.09f, AbilityDamage.ComputeSpecial(1000f, 0f, 0f, 9, 0f), 0.01f, "+3% por nível a partir do 4");
            Assert.AreEqual(1500f * 2f, AbilityDamage.ComputeSpecial(1000f, 0.5f, 1000f, 4, 1f), 0.01f, "Parte do atributo e bônus de itens");
            Assert.AreEqual(1090f, AbilityDamage.Compute(1000f, 0f, 0f, 4, 0f), 0.01f, "Habilidades normais seguem crescendo desde o nível 1");
        }

        [Test]
        public void GolpeRevelaPorDoisSegundos()
        {
            Assert.AreEqual(2f, VisionRules.HitRevealSeconds, 0.001f);
        }

        [Test]
        public void GanhoAoMelhorarMostraOAumentoDeCadaAtributo()
        {
            var item = Item("lamina", SlotType.Normal, Rarity.Comum);
            item.Stats.Add(new StatEntry(StatType.Damage, 16f));
            item.Stats.Add(new StatEntry(StatType.CritChance, 0.05f));
            Assert.AreEqual("Dano +4, Crítico +1,3%", ItemText.UpgradeGainText(item));
        }
    }
}
