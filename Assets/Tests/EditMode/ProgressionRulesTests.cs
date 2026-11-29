using Arena.Core;
using NUnit.Framework;

namespace Arena.Core.Tests
{
    /// <summary>Níveis 1 a 12, crescimento gradual e curva de experiência (GDD: 200 + 60 × (n − 1), 5.500 até o 12).</summary>
    public class ProgressionRulesTests
    {
        [Test]
        public void ConstantesDeNivelDoGdd()
        {
            Assert.AreEqual(12, LevelGrowth.MaxLevel);
            Assert.AreEqual(0.04f, LevelGrowth.HealthPerLevel, 0.0001f);
            Assert.AreEqual(0.03f, LevelGrowth.DamagePerLevel, 0.0001f);
            Assert.AreEqual(0.10f, LevelGrowth.CooldownStep, 0.0001f);
            Assert.AreEqual(0.15f, LevelGrowth.LevelUpHealFraction, 0.0001f, "Sobe de nível e recupera 15% da vida máxima");
            Assert.AreEqual(4, LevelGrowth.SpecialUnlockLevel);
        }

        [Test]
        public void NivelForaDaFaixaFicaEntre1e12()
        {
            Assert.AreEqual(1, LevelGrowth.ClampLevel(0));
            Assert.AreEqual(1, LevelGrowth.ClampLevel(-5));
            Assert.AreEqual(12, LevelGrowth.ClampLevel(12));
            Assert.AreEqual(12, LevelGrowth.ClampLevel(13));
            Assert.AreEqual(2200f, LevelGrowth.HealthAt(2200f, 0), 0.01f);
            Assert.AreEqual(3168f, LevelGrowth.HealthAt(2200f, 20), 0.01f);
            Assert.AreEqual(1f, LevelGrowth.DamageScaleAt(0), 0.0001f);
            Assert.AreEqual(1.33f, LevelGrowth.DamageScaleAt(99), 0.0001f);
        }

        [Test]
        public void VidaGanha44PorCentoAteONivel12()
        {
            // Nyra: 1.600 no nível 1.
            Assert.AreEqual(1664f, LevelGrowth.HealthAt(1600f, 2), 0.01f);
            Assert.AreEqual(2304f, LevelGrowth.HealthAt(1600f, 12), 0.01f);
        }

        [Test]
        public void RecargaCaiSoNaViradaDos3_6_9()
        {
            Assert.AreEqual(1f, LevelGrowth.CooldownScaleAt(1), 0.0001f);
            Assert.AreEqual(0.9f, LevelGrowth.CooldownScaleAt(5), 0.0001f);
            Assert.AreEqual(0.81f, LevelGrowth.CooldownScaleAt(6), 0.0001f);
            Assert.AreEqual(0.81f, LevelGrowth.CooldownScaleAt(8), 0.0001f);
            Assert.AreEqual(0.729f, LevelGrowth.CooldownScaleAt(9), 0.0001f, "GDD: cerca de −27% no total");
            Assert.AreEqual(0.729f, LevelGrowth.CooldownScaleAt(50), 0.0001f);
        }

        [Test]
        public void TabelaDeExperienciaNosLimites()
        {
            Assert.AreEqual(260, LevelCurve.XpToNext(2));
            Assert.AreEqual(800, LevelCurve.XpToNext(11));
            Assert.AreEqual(0, LevelCurve.XpToNext(12), "No nível máximo não há próximo nível");
            Assert.AreEqual(0, LevelCurve.XpToNext(15));
            Assert.AreEqual(0, LevelCurve.TotalXpForLevel(1));
            Assert.AreEqual(200, LevelCurve.TotalXpForLevel(2));
            Assert.AreEqual(460, LevelCurve.TotalXpForLevel(3));
            Assert.AreEqual(5500, LevelCurve.TotalXpForLevel(30));
        }

        [Test]
        public void NivelPelaExperienciaTotalNaVirada()
        {
            Assert.AreEqual(1, LevelCurve.LevelForTotalXp(0));
            Assert.AreEqual(1, LevelCurve.LevelForTotalXp(199));
            Assert.AreEqual(2, LevelCurve.LevelForTotalXp(200));
            Assert.AreEqual(11, LevelCurve.LevelForTotalXp(5499));
            Assert.AreEqual(12, LevelCurve.LevelForTotalXp(5500));
            Assert.AreEqual(12, LevelCurve.LevelForTotalXp(99999));
            Assert.AreEqual(1, LevelCurve.LevelForTotalXp(-100));
        }

        [Test]
        public void ExperienciaIgnoraValorZeroOuNegativo()
        {
            var xp = new Experience();
            Assert.AreEqual(0, xp.Add(0));
            Assert.AreEqual(0, xp.Add(-50));
            Assert.AreEqual(0, xp.TotalXp);
            Assert.AreEqual(1, xp.Level);
        }

        [Test]
        public void ExperienciaSobeNaViradaEGuardaASobra()
        {
            var xp = new Experience();
            Assert.AreEqual(0, xp.Add(199));
            Assert.AreEqual(199, xp.XpIntoLevel);
            Assert.AreEqual(200, xp.XpNeededThisLevel);
            Assert.AreEqual(1, xp.Add(1));
            Assert.AreEqual(2, xp.Level);
            Assert.AreEqual(0, xp.XpIntoLevel);
            Assert.AreEqual(260, xp.XpNeededThisLevel);

            var jump = new Experience();
            Assert.AreEqual(2, jump.Add(500), "500 de XP: passa do 2 (200) e do 3 (460)");
            Assert.AreEqual(3, jump.Level);
            Assert.AreEqual(40, jump.XpIntoLevel);
        }

        [Test]
        public void ExperienciaParaNoNivel12()
        {
            var xp = new Experience();
            Assert.AreEqual(11, xp.Add(100000));
            Assert.AreEqual(12, xp.Level);
            Assert.AreEqual(5500, xp.TotalXp, "Sobra acima do nível máximo é descartada");
            Assert.AreEqual(0, xp.XpIntoLevel);
            Assert.AreEqual(0, xp.XpNeededThisLevel);
            Assert.AreEqual(0, xp.Add(100));
            Assert.AreEqual(5500, xp.TotalXp);
        }

        [Test]
        public void AbateDaXpSuficienteParaDoisNiveisNoComeco()
        {
            // GDD: abate dá 100 de XP; 2 abates levam do nível 1 ao 2.
            Assert.AreEqual(100, GoldRules.KillXp);
            var xp = new Experience();
            xp.Add(GoldRules.KillXp);
            Assert.AreEqual(1, xp.Level);
            xp.Add(GoldRules.KillXp);
            Assert.AreEqual(2, xp.Level);
        }
    }
}
