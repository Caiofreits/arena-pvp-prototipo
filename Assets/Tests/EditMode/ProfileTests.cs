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

        [Test]
        public void ValoresDaEssenciaSaoOsDoGdd()
        {
            Assert.AreEqual("Essência", ProfileRules.CurrencyName);
            Assert.AreEqual(500, ProfileRules.StartingCurrency);
            Assert.AreEqual(60, ProfileRules.MatchBase);
            Assert.AreEqual(40, ProfileRules.WinBonus);
            Assert.AreEqual(20, ProfileRules.MvpBonus);
        }

        [Test]
        public void EmpateSemDestaqueDaBaseMaisBonusDeEmpate()
        {
            Assert.AreEqual(80, ProfileRules.MatchReward(MatchOutcome.Empate, false));
        }

        [Test]
        public void DesistenciaNaoDaNadaMesmoSemDestaque()
        {
            Assert.AreEqual(0, ProfileRules.MatchReward(MatchOutcome.Desistencia, false));
        }

        [Test]
        public void ContaNovaComecaCom500EComprarUmPersonagemDe450()
        {
            var p = new PlayerProfile(ProfileRules.StartingCurrency);
            Assert.AreEqual(500, p.Currency);
            Assert.IsTrue(p.CanBuy("art", 450));
            Assert.IsTrue(p.Buy("art", 450));
            Assert.AreEqual(50, p.Currency);
            Assert.IsFalse(p.CanBuy("nyra", 450), "Com 500 só dá para comprar um dos dois de 450");
        }

        [Test]
        public void CompraComSaldoExatoZeraAConta()
        {
            var p = new PlayerProfile(450);
            Assert.IsTrue(p.Buy("nyra", 450));
            Assert.AreEqual(0, p.Currency);
        }

        [Test]
        public void CompraComUmAMenosFalhaENaoDesconta()
        {
            var p = new PlayerProfile(449);
            Assert.IsFalse(p.CanBuy("nyra", 450));
            Assert.IsFalse(p.Buy("nyra", 450));
            Assert.AreEqual(449, p.Currency);
            Assert.IsFalse(p.Owns("nyra", 450));
        }

        [Test]
        public void PersonagemGratisNaoPodeSerCompradoNemCobrado()
        {
            var p = new PlayerProfile(0);
            Assert.IsTrue(p.Owns("torvak", 0), "Torvak (preço 0) já vem liberado, mesmo sem Essência");
            Assert.IsFalse(p.CanBuy("torvak", 0));
            Assert.IsFalse(p.Buy("torvak", 0));
            Assert.AreEqual(0, p.Currency);
        }

        [Test]
        public void SaldoNegativoNaCriacaoViraZero()
        {
            Assert.AreEqual(0, new PlayerProfile(-30).Currency);
        }

        [Test]
        public void ListaSalvaVaziaNaoLiberaNinguem()
        {
            // O ProfileStore salva os ids separados por vírgula; texto vazio vira {""} no Split.
            var p = new PlayerProfile(0, "".Split(','));
            Assert.IsFalse(p.Owns("", 450));
            Assert.IsFalse(p.Owned.GetEnumerator().MoveNext(), "Nenhum id vazio deve entrar na lista");
        }

        [Test]
        public void PersonagensSalvosContinuamLiberados()
        {
            var p = new PlayerProfile(0, "nyra,art".Split(','));
            Assert.IsTrue(p.Owns("nyra", 450));
            Assert.IsTrue(p.Owns("art", 450));
            Assert.IsFalse(p.CanBuy("nyra", 450));
        }

        [Test]
        public void GanhoIgnoraValorZeroOuNegativo()
        {
            var p = new PlayerProfile(100);
            p.Earn(0);
            p.Earn(-50);
            Assert.AreEqual(100, p.Currency);
            p.Earn(ProfileRules.MatchReward(MatchOutcome.Vitoria, true));
            Assert.AreEqual(220, p.Currency);
        }

        [Test]
        public void TresVitoriasComMvpLiberamUmPersonagemPartindoDoZero()
        {
            var p = new PlayerProfile(0);
            for (int i = 0; i < 3; i++) p.Earn(ProfileRules.MatchReward(MatchOutcome.Vitoria, true));
            Assert.AreEqual(360, p.Currency);
            Assert.IsFalse(p.CanBuy("nyra", 450));
            p.Earn(ProfileRules.MatchReward(MatchOutcome.Vitoria, false));
            Assert.AreEqual(460, p.Currency);
            Assert.IsTrue(p.Buy("nyra", 450));
            Assert.AreEqual(10, p.Currency);
        }

        // MVP = 3×abates + 1,5×assistências + dano/1000 − mortes.

        [Test]
        public void MvpZeradoValeZero()
        {
            Assert.AreEqual(0f, MvpScore.Compute(0, 0, 0f, 0), 0.001f);
        }

        [Test]
        public void MvpPodeSerNegativoSoComMortes()
        {
            Assert.AreEqual(-2f, MvpScore.Compute(0, 0, 0f, 2), 0.001f);
        }

        [Test]
        public void MvpContaDanoEmMilhares()
        {
            Assert.AreEqual(1.5f, MvpScore.Compute(0, 0, 1500f, 0), 0.001f);
        }

        [Test]
        public void MvpAbateValeDuasAssistencias()
        {
            Assert.AreEqual(3f, MvpScore.Compute(1, 0, 0f, 0), 0.001f);
            Assert.AreEqual(3f, MvpScore.Compute(0, 2, 0f, 0), 0.001f);
        }
    }
}
