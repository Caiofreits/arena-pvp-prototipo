using Arena.Core;
using NUnit.Framework;

namespace Arena.Core.Tests
{
    /// <summary>Trava de mira e botão Trocar alvo (Caio, 29/11).</summary>
    public class TravaDeMiraTests
    {
        [Test]
        public void Trava_SoltaAoMorrerSumirOuPassarDe10m()
        {
            Assert.AreEqual(10f, TargetLockRules.MaxDistance);
            Assert.IsTrue(TargetLockRules.Keeps(true, true, 10f));
            Assert.IsFalse(TargetLockRules.Keeps(false, true, 3f), "Alvo morto");
            Assert.IsFalse(TargetLockRules.Keeps(true, false, 3f), "Alvo sumiu na névoa ou ficou invisível");
            Assert.IsFalse(TargetLockRules.Keeps(true, true, 10.1f), "Alvo longe demais");
        }

        [Test]
        public void TrocarAlvo_SemAlvo_PegaOMaisPerto()
        {
            var d = new[] { 7f, 2f, 5f };
            Assert.AreEqual(1, TargetLockRules.Next(d, 3, -1));
        }

        [Test]
        public void TrocarAlvo_PassaParaOProximoEVoltaAoComeco()
        {
            var d = new[] { 7f, 2f, 5f };
            Assert.AreEqual(2, TargetLockRules.Next(d, 3, 1));
            Assert.AreEqual(0, TargetLockRules.Next(d, 3, 2));
            Assert.AreEqual(1, TargetLockRules.Next(d, 3, 0), "Depois do mais longe volta ao mais perto");
        }

        [Test]
        public void TrocarAlvo_EmpateNaoPulaNinguem()
        {
            var d = new[] { 4f, 4f, 4f };
            Assert.AreEqual(1, TargetLockRules.Next(d, 3, 0));
            Assert.AreEqual(2, TargetLockRules.Next(d, 3, 1));
            Assert.AreEqual(0, TargetLockRules.Next(d, 3, 2));
        }

        [Test]
        public void TrocarAlvo_SemCandidatos_OuSoUm()
        {
            Assert.AreEqual(-1, TargetLockRules.Next(new float[4], 0, -1));
            Assert.AreEqual(-1, TargetLockRules.Next(null, 3, -1));
            Assert.AreEqual(0, TargetLockRules.Next(new[] { 3f }, 1, 0), "Só um inimigo: continua nele");
        }
    }
}
