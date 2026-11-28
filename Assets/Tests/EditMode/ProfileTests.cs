using Arena.Core;
using NUnit.Framework;

namespace Arena.Core.Tests
{
    public class ProfileTests
    {
        [Test]
        public void RecompensaPorResultado()
        {
            Assert.AreEqual(120, ProfileRules.MatchReward(MatchOutcome.Vitoria, true));
            Assert.AreEqual(100, ProfileRules.MatchReward(MatchOutcome.Vitoria, false));
            Assert.AreEqual(90, ProfileRules.MatchReward(MatchOutcome.Empate, true));
            Assert.AreEqual(70, ProfileRules.MatchReward(MatchOutcome.Derrota, true));
            Assert.AreEqual(60, ProfileRules.MatchReward(MatchOutcome.Derrota, false));
            Assert.AreEqual(0, ProfileRules.MatchReward(MatchOutcome.Desistencia, true));
        }

        [Test]
        public void CompraDescontaELibera()
        {
            var p = new PlayerProfile(500);
            Assert.IsTrue(p.Owns("torvak", 0));
            Assert.IsFalse(p.Owns("nyra", 450));
            Assert.IsTrue(p.Buy("nyra", 450));
            Assert.AreEqual(50, p.Currency);
            Assert.IsTrue(p.Owns("nyra", 450));
            Assert.IsFalse(p.Buy("nyra", 450), "não compra duas vezes");
            Assert.IsFalse(p.Buy("art", 450), "sem saldo");
            Assert.AreEqual(50, p.Currency);
        }
    }
}
