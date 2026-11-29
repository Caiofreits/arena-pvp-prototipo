using Arena.Core;
using NUnit.Framework;

namespace Arena.Core.Tests
{
    /// <summary>Limites e casos de erro das fórmulas de dano (GDD: crítico 175%, armadura até 30%, especial 85%/40%).</summary>
    public class DamageRulesTests
    {
        private const float MaxHp = 2000f;

        private static DamageResult Hit(StatBlock attacker, StatBlock target, DamageRequest request, double roll = 1.0)
        {
            return DamageCalculator.Compute(attacker ?? new StatBlock(), target ?? new StatBlock(), MaxHp, request, roll);
        }

        private static StatBlock With(StatType type, float value)
        {
            var s = new StatBlock();
            s.Set(type, value);
            return s;
        }

        [Test]
        public void ConstantesDoGddNoDano()
        {
            Assert.AreEqual(1.75f, DamageCalculator.CritMultiplier, 0.0001f);
            Assert.AreEqual(0.85f, DamageCalculator.SpecialCapOfMaxHealth, 0.0001f);
            Assert.AreEqual(0.5f, DamageCalculator.LifestealVsMobs, 0.0001f);
            Assert.AreEqual(3f, DamageCalculator.BleedDuration, 0.0001f);
            Assert.AreEqual(1f, SpecialFalloff.CenterRadius, 0.0001f);
            Assert.AreEqual(0.4f, SpecialFalloff.EdgeMultiplier, 0.0001f);
        }

        [Test]
        public void HabilidadeNaoCritaPorSorteio()
        {
            var attacker = With(StatType.CritChance, 1f);
            var request = DamageRequest.Create(100f, DamageType.True, DamageKind.Ability);
            var result = Hit(attacker, null, request, 0.0);
            Assert.IsFalse(result.Crit, "Só o ataque básico sorteia crítico");
            Assert.AreEqual(100f, result.Damage, 0.01f);
        }

        [Test]
        public void CriticoForcadoValeMesmoSemSorteio()
        {
            var request = DamageRequest.Create(100f, DamageType.True, DamageKind.Ability);
            request.ForceCrit = true;
            var result = Hit(null, null, request, 1.0);
            Assert.IsTrue(result.Crit);
            Assert.AreEqual(175f, result.Damage, 0.01f);
        }

        [Test]
        public void CriticoNaViradaDoSorteio()
        {
            var attacker = With(StatType.CritChance, 0.5f);
            var request = DamageRequest.Create(100f, DamageType.True, DamageKind.BasicAttack);
            Assert.IsFalse(Hit(attacker, null, request, 0.5).Crit, "Sorteio igual à chance não crita (estritamente menor)");
            Assert.IsTrue(Hit(attacker, null, request, 0.4999).Crit);
            Assert.IsFalse(Hit(null, null, request, 0.0).Crit, "Sem chance de crítico nunca crita");
        }

        [Test]
        public void AntiCriticoReduzSoOExtraDoCritico()
        {
            var request = DamageRequest.Create(100f, DamageType.True, DamageKind.BasicAttack);
            request.ForceCrit = true;
            // GDD: anti-crítico −20% reduz o bônus de 75% para 60%.
            Assert.AreEqual(160f, Hit(null, With(StatType.AntiCrit, 0.20f), request).Damage, 0.01f);
            // No limite (100%), o crítico vira golpe normal, mas nunca menos que isso.
            var full = Hit(null, With(StatType.AntiCrit, 1.5f), request);
            Assert.IsTrue(full.Crit);
            Assert.AreEqual(100f, full.Damage, 0.01f);
        }

        [Test]
        public void ArmaduraTemTetoDe30PorCento()
        {
            var request = DamageRequest.Create(100f, DamageType.Physical, DamageKind.Ability);
            Assert.AreEqual(70f, Hit(null, With(StatType.PhysicalArmor, 0.30f), request).Damage, 0.01f, "Exatamente no teto");
            Assert.AreEqual(70f, Hit(null, With(StatType.PhysicalArmor, 0.90f), request).Damage, 0.01f, "Acima do teto vale 30%");
            Assert.AreEqual(100f, Hit(null, With(StatType.PhysicalArmor, 0f), request).Damage, 0.01f);
        }

        [Test]
        public void CadaArmaduraSoProtegeDoSeuTipo()
        {
            var target = new StatBlock();
            target.Set(StatType.PhysicalArmor, 0.30f);
            target.Set(StatType.MagicArmor, 0.20f);
            Assert.AreEqual(70f, Hit(null, target, DamageRequest.Create(100f, DamageType.Physical, DamageKind.Ability)).Damage, 0.01f);
            Assert.AreEqual(80f, Hit(null, target, DamageRequest.Create(100f, DamageType.Magic, DamageKind.Ability)).Damage, 0.01f);
            Assert.AreEqual(100f, Hit(null, target, DamageRequest.Create(100f, DamageType.True, DamageKind.Ability)).Damage, 0.01f, "Dano verdadeiro ignora armadura");
        }

        [Test]
        public void PenetracaoSoAfetaSeuTipoENaoPassaDe100PorCento()
        {
            var target = new StatBlock();
            target.Set(StatType.PhysicalArmor, 0.30f);
            target.Set(StatType.MagicArmor, 0.30f);
            var attacker = new StatBlock();
            attacker.Set(StatType.MagicPenetration, 1.5f);
            Assert.AreEqual(100f, Hit(attacker, target, DamageRequest.Create(100f, DamageType.Magic, DamageKind.Ability)).Damage, 0.01f);
            Assert.AreEqual(70f, Hit(attacker, target, DamageRequest.Create(100f, DamageType.Physical, DamageKind.Ability)).Damage, 0.01f,
                "Penetração mágica não fura armadura física");
        }

        [Test]
        public void DanoPelaVidaMaximaSoNoBasicoContraCampeao()
        {
            // GDD (Coração do Colosso): golpes causam 4% da vida máxima do alvo.
            var attacker = With(StatType.MaxHealthDamage, 0.04f);
            Assert.AreEqual(180f, Hit(attacker, null, DamageRequest.Create(100f, DamageType.True, DamageKind.BasicAttack)).Damage, 0.01f);
            Assert.AreEqual(100f, Hit(attacker, null, DamageRequest.Create(100f, DamageType.True, DamageKind.Ability)).Damage, 0.01f);

            var vsMob = DamageRequest.Create(100f, DamageType.True, DamageKind.BasicAttack);
            vsMob.TargetIsMob = true;
            Assert.AreEqual(100f, Hit(attacker, null, vsMob).Damage, 0.01f);
        }

        [Test]
        public void DanoNegativoViraZero()
        {
            var attacker = new StatBlock();
            attacker.Set(StatType.Bleed, 0.5f);
            attacker.Set(StatType.Lifesteal, 0.5f);
            var result = Hit(attacker, null, DamageRequest.Create(-50f, DamageType.True, DamageKind.Ability));
            Assert.AreEqual(0f, result.Damage, 0.0001f);
            Assert.AreEqual(0f, result.BleedTotal, 0.0001f);
            Assert.AreEqual(0f, result.LifestealHeal, 0.0001f);
        }

        [Test]
        public void SangramentoSomaHabilidadeMultiplicaECaiComAntiSangramento()
        {
            var attacker = With(StatType.Bleed, 0.2f);
            var request = DamageRequest.Create(100f, DamageType.True, DamageKind.Ability);
            request.ExtraBleed = 0.1f;
            request.BleedMultiplier = 2f;
            // (20% + 10%) × 2 = 60% do golpe; com anti-sangramento −35%: 39.
            Assert.AreEqual(39f, Hit(attacker, With(StatType.AntiBleed, 0.35f), request).BleedTotal, 0.01f);

            request.BleedMultiplier = 0f;
            Assert.AreEqual(30f, Hit(attacker, null, request).BleedTotal, 0.01f, "Multiplicador 0 (não preenchido) vale 1");
        }

        [Test]
        public void SangramentoEGolpeDeMobNaoGeramSangramento()
        {
            var attacker = With(StatType.Bleed, 0.5f);
            Assert.AreEqual(0f, Hit(attacker, null, DamageRequest.Create(100f, DamageType.True, DamageKind.Bleed)).BleedTotal, 0.0001f);
            Assert.AreEqual(0f, Hit(attacker, null, DamageRequest.Create(100f, DamageType.True, DamageKind.Mob)).BleedTotal, 0.0001f);
        }

        [Test]
        public void VampirismoRendeMetadeContraMobs()
        {
            var attacker = With(StatType.Lifesteal, 0.10f);
            var request = DamageRequest.Create(100f, DamageType.True, DamageKind.Ability);
            Assert.AreEqual(10f, Hit(attacker, null, request).LifestealHeal, 0.01f);
            request.TargetIsMob = true;
            Assert.AreEqual(5f, Hit(attacker, null, request).LifestealHeal, 0.01f);
        }

        [Test]
        public void AntiCuraReduzACuraSemPassarDosLimites()
        {
            Assert.AreEqual(75f, DamageCalculator.ApplyAntiHeal(100f, 0.25f), 0.01f);
            Assert.AreEqual(50f, DamageCalculator.ApplyAntiHeal(100f, 0.50f), 0.01f);
            Assert.AreEqual(0f, DamageCalculator.ApplyAntiHeal(100f, 1.5f), 0.01f);
            Assert.AreEqual(100f, DamageCalculator.ApplyAntiHeal(100f, -0.5f), 0.01f);
            Assert.AreEqual(0f, DamageCalculator.ApplyAntiHeal(-10f, 0f), 0.01f);
        }

        [Test]
        public void TetoDaEspecialContaDepoisDaArmadura()
        {
            var target = With(StatType.PhysicalArmor, 0.30f);
            // 3000 × 0,7 = 2100, acima de 85% de 2000 (1700): fica no teto.
            Assert.AreEqual(1700f, Hit(null, target, DamageRequest.Create(3000f, DamageType.Physical, DamageKind.Special)).Damage, 0.01f);
            // 2000 × 0,7 = 1400, abaixo do teto: passa inteiro.
            Assert.AreEqual(1400f, Hit(null, target, DamageRequest.Create(2000f, DamageType.Physical, DamageKind.Special)).Damage, 0.01f);
        }

        [Test]
        public void TetoDaEspecialEsgotadoNaoCausaMaisDano()
        {
            var request = DamageRequest.Create(500f, DamageType.True, DamageKind.Special);
            request.SpecialCapUsed = 1700f;
            Assert.AreEqual(0f, Hit(null, null, request).Damage, 0.0001f);
            request.SpecialCapUsed = 5000f;
            Assert.AreEqual(0f, Hit(null, null, request).Damage, 0.0001f, "Nunca negativo");
        }

        [Test]
        public void EspecialContraMobNaoTemTeto()
        {
            var request = DamageRequest.Create(5000f, DamageType.True, DamageKind.Special);
            request.TargetIsMob = true;
            Assert.AreEqual(5000f, Hit(null, null, request).Damage, 0.01f);
        }

        [Test]
        public void QuedaForaDaFaixaEhLimitada()
        {
            var request = DamageRequest.Create(100f, DamageType.True, DamageKind.Special);
            request.Falloff = 1.5f;
            Assert.AreEqual(100f, Hit(null, null, request).Damage, 0.01f, "Queda acima de 1 vale 1");
            request.Falloff = 0f;
            Assert.AreEqual(0f, Hit(null, null, request).Damage, 0.0001f);
            request.Falloff = -1f;
            Assert.AreEqual(0f, Hit(null, null, request).Damage, 0.0001f);
        }

        [Test]
        public void NaBordaATetoQuemPegaSoABordaPerdeAte34PorCento()
        {
            // GDD: 85% × 40% = 34% da vida máxima.
            var request = DamageRequest.Create(99999f, DamageType.True, DamageKind.Special);
            request.Falloff = SpecialFalloff.Multiplier(4f, 4f);
            var result = DamageCalculator.Compute(new StatBlock(), new StatBlock(), 1400f, request, 1.0);
            Assert.AreEqual(476f, result.Damage, 0.01f);
        }

        [Test]
        public void QuedaDaEspecialNosLimites()
        {
            Assert.AreEqual(1f, SpecialFalloff.Multiplier(1f, 4f), 0.0001f, "Exatamente a 1 m ainda é centro");
            Assert.AreEqual(1f, SpecialFalloff.Multiplier(-2f, 4f), 0.0001f);
            Assert.AreEqual(0.7f, SpecialFalloff.Multiplier(3.5f, 6f), 0.0001f, "Meio do caminho no cone de 6 m");
            Assert.AreEqual(0.4f, SpecialFalloff.Multiplier(6f, 6f), 0.0001f);
            Assert.AreEqual(1f, SpecialFalloff.Multiplier(0.5f, 0.8f), 0.0001f, "Área menor que o centro: tudo é centro");
            Assert.AreEqual(0f, SpecialFalloff.Multiplier(0.9f, 0.8f), 0.0001f);
        }

        [Test]
        public void DanoDeHabilidadeCresceComNivelAtributoEItens()
        {
            // Investida Rasgante (GDD): 140 + 70% do Dano.
            Assert.AreEqual(140f, AbilityDamage.Compute(140f, 0.7f, 0f, 1, 0f), 0.01f);
            Assert.AreEqual(210f, AbilityDamage.Compute(140f, 0.7f, 100f, 1, 0f), 0.01f);
            // Nível 12 (×1,33) com +80% de itens: (186,2 + 70) × 1,8.
            Assert.AreEqual(461.16f, AbilityDamage.Compute(140f, 0.7f, 100f, 12, 0.8f), 0.01f);
            Assert.AreEqual(140f, AbilityDamage.Compute(140f, 0.7f, 0f, 1, -0.5f), 0.01f, "Bônus negativo vale 0");
        }

        [Test]
        public void PontuacaoDeDestaqueNosLimites()
        {
            Assert.AreEqual(0f, MvpScore.Compute(0, 0, 0f, 0), 0.0001f);
            Assert.AreEqual(-3f, MvpScore.Compute(0, 0, 0f, 3), 0.0001f, "Só mortes dá negativo");
            Assert.AreEqual(1.5f, MvpScore.Compute(0, 1, 0f, 0), 0.0001f);
            Assert.AreEqual(1.5f, MvpScore.Compute(0, 0, 1500f, 0), 0.0001f);
            Assert.AreEqual(3f, MvpScore.Compute(1, 0, 0f, 0), 0.0001f);
        }
    }
}
