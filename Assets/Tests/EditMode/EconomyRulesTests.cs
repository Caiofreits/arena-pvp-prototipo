using Arena.Core;
using NUnit.Framework;

namespace Arena.Core.Tests
{
    /// <summary>Gold do GDD: 500 inicial, 3/s passivo, abate 150 + 10 × nível, multiplicador 1,0x / 1,3x / 1,6x aos 0, 4 e 8 min.</summary>
    public class EconomyRulesTests
    {
        [Test]
        public void ConstantesDeGoldDoGdd()
        {
            Assert.AreEqual(500, GoldRules.StartingGold);
            Assert.AreEqual(3f, GoldRules.PassivePerSecond, 0.0001f);
            Assert.AreEqual(150, GoldRules.KillBase);
            Assert.AreEqual(10, GoldRules.KillPerTargetLevel);
            Assert.AreEqual(0.5f, GoldRules.AssistShare, 0.0001f, "Assistência: 50% do abate, dividido");
        }

        [Test]
        public void MultiplicadorDeGoldNaViradaDoTempo()
        {
            Assert.AreEqual(1.0f, GoldRules.Multiplier(0f), 0.0001f);
            Assert.AreEqual(1.0f, GoldRules.Multiplier(239.9f), 0.0001f);
            Assert.AreEqual(1.3f, GoldRules.Multiplier(240f), 0.0001f, "Aos 4:00 já vale 1,3x");
            Assert.AreEqual(1.3f, GoldRules.Multiplier(479.9f), 0.0001f);
            Assert.AreEqual(1.6f, GoldRules.Multiplier(480f), 0.0001f, "Aos 8:00 já vale 1,6x");
            Assert.AreEqual(1.6f, GoldRules.Multiplier(3600f), 0.0001f, "Morte súbita continua em 1,6x");
        }

        [Test]
        public void GoldDeAbatePorNivelDoAlvo()
        {
            Assert.AreEqual(160, GoldRules.KillGold(1));
            Assert.AreEqual(270, GoldRules.KillGold(12), "150 + 10 × 12");
        }

        [Test]
        public void MultiplicadorAplicadoAoAbate()
        {
            Assert.AreEqual(160, GoldRules.Apply(GoldRules.KillGold(1), 0f));
            Assert.AreEqual(208, GoldRules.Apply(GoldRules.KillGold(1), 240f));
            Assert.AreEqual(256, GoldRules.Apply(GoldRules.KillGold(1), 480f));
            Assert.AreEqual(432, GoldRules.Apply(GoldRules.KillGold(12), 600f), "270 × 1,6");
            Assert.AreEqual(0, GoldRules.Apply(0f, 600f));
        }

        [Test]
        public void CarteiraComecaCom500()
        {
            Assert.AreEqual(500, new Wallet().Gold);
        }

        [Test]
        public void CarteiraSemGoldNaoCompra()
        {
            var w = new Wallet(0);
            Assert.IsFalse(w.CanAfford(1));
            Assert.IsFalse(w.TrySpend(1));
            Assert.IsTrue(w.TrySpend(0), "Preço 0 sempre passa");
            Assert.AreEqual(0, w.Gold);
        }

        [Test]
        public void CarteiraCompraComOValorExato()
        {
            var w = new Wallet(450);
            Assert.IsTrue(w.CanAfford(450));
            Assert.IsFalse(w.CanAfford(451));
            Assert.IsTrue(w.TrySpend(450));
            Assert.AreEqual(0, w.Gold);
            Assert.IsFalse(w.TrySpend(1));
        }

        [Test]
        public void CarteiraRecusaPrecoNegativoEEntradaNegativa()
        {
            var w = new Wallet(100);
            Assert.IsFalse(w.TrySpend(-5), "Preço negativo não pode virar ganho");
            w.Add(-100f);
            w.Add(0f);
            Assert.AreEqual(100, w.Gold);
        }

        [Test]
        public void CarteiraGuardaFracaoDaRendaPassiva()
        {
            var w = new Wallet(0);
            w.Add(0.5f);
            Assert.AreEqual(0, w.Gold, "Meio gold ainda não aparece");
            w.Add(0.5f);
            Assert.AreEqual(1, w.Gold);
            w.Add(0.75f);
            Assert.IsFalse(w.TrySpend(2), "1,75 não paga 2");
            Assert.IsTrue(w.TrySpend(1));
            Assert.AreEqual(0, w.Gold);
        }
    }
}
