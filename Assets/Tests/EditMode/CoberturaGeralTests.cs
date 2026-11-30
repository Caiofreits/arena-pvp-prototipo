using System;
using System.Collections.Generic;
using Arena.Core;
using Arena.Core.Data;
using Arena.Core.Mobs;
using NUnit.Framework;

namespace Arena.Core.Tests
{
    /// <summary>
    /// Cobertura geral do Core (revisão de 30/11): limites e casos de erro que os outros arquivos não conferiam.
    /// Só System e NUnit. Os testes marcados com "Bug corrigido" reproduzem bugs achados nesta revisão; se voltarem a falhar,
    /// é a regra que está diferente, não o teste.
    /// </summary>
    public class CoberturaGeralTests
    {
        private static ItemDefinition Item(string id, SlotType slot, Rarity rarity, int price = 100,
            ChampionClass? restriction = null, params StatEntry[] stats)
        {
            var def = new ItemDefinition { Id = id, Name = id, Slot = slot, Rarity = rarity, Price = price, ClassRestriction = restriction };
            foreach (var s in stats) def.Stats.Add(s);
            return def;
        }

        // ---------- Atributos ----------

        [Test]
        public void StatBlock_CopiaNaoCompartilhaValoresComOOriginal()
        {
            var original = new StatBlock();
            original.Set(StatType.Damage, 30f);
            var copy = original.Clone();
            copy.Add(StatType.Damage, 20f);
            copy.Set(StatType.CritChance, 0.1f);
            Assert.AreEqual(30f, original.Get(StatType.Damage), 0.0001f);
            Assert.AreEqual(0f, original.Get(StatType.CritChance), 0.0001f);
            Assert.AreEqual(50f, copy.Get(StatType.Damage), 0.0001f);
        }

        [Test]
        public void StatBlock_SomaOutroComMultiplicadorEIgnoraNulo()
        {
            var sum = new StatBlock();
            var item = new StatBlock();
            item.Set(StatType.Damage, 40f);
            item.Set(StatType.AttackSpeed, 0.05f);
            sum.Add(item, 1.5f);
            sum.Add((StatBlock)null);
            Assert.AreEqual(60f, sum.Get(StatType.Damage), 0.0001f);
            Assert.AreEqual(0.075f, sum.Get(StatType.AttackSpeed), 0.0001f);
            Assert.AreEqual(0f, sum.Get(StatType.Lifesteal), 0.0001f, "Atributo ausente vale 0");
        }

        [Test]
        public void TetoDeVidaNoNivel12DoBerserker_ExatoEAcima()
        {
            // Berserker 2.200 no nível 1 vira 3.168 no 12 (+44%); o teto dos itens é 70% disso: 2.217,6.
            float baseAt12 = LevelGrowth.HealthAt(2200f, 12);
            Assert.AreEqual(3168f, baseAt12, 0.01f);
            Assert.AreEqual(2217.6f, StatCaps.Cap(StatType.MaxHealth, 2217.6f, baseAt12), 0.01f);
            Assert.AreEqual(2217.6f, StatCaps.Cap(StatType.MaxHealth, 2300f, baseAt12), 0.01f);
            Assert.AreEqual(0f, StatCaps.Cap(StatType.MaxHealth, 500f, 0f), 0.0001f, "Sem vida de classe não há bônus de vida");
        }

        [Test]
        public void TetosAplicadosNaoAlteramASomaOriginalNemODanoDoBasico()
        {
            var sum = new StatBlock();
            sum.Set(StatType.Damage, 999f);
            sum.Set(StatType.AttackSpeed, 0.9f);
            sum.Set(StatType.SpecialDamage, 2.5f);
            sum.Set(StatType.PhysicalPenetration, 1.3f);
            var capped = StatCaps.ApplyToItemBonus(sum, 2000f);
            Assert.AreEqual(999f, capped.Get(StatType.Damage), 0.0001f, "Ataque básico (Dano) não tem teto");
            Assert.AreEqual(0.50f, capped.Get(StatType.AttackSpeed), 0.0001f);
            Assert.AreEqual(1.70f, capped.Get(StatType.SpecialDamage), 0.0001f);
            Assert.AreEqual(1.00f, capped.Get(StatType.PhysicalPenetration), 0.0001f, "Demais % até 100%");
            Assert.AreEqual(0.9f, sum.Get(StatType.AttackSpeed), 0.0001f, "A soma dos itens continua sem teto");
        }

        [Test]
        public void SoDanoVidaEPoderMagicoSaoPontos()
        {
            foreach (StatType s in Enum.GetValues(typeof(StatType)))
            {
                bool flat = s == StatType.Damage || s == StatType.MaxHealth || s == StatType.MagicPower;
                Assert.AreEqual(flat, StatTypeInfo.IsFlat(s), s.ToString());
            }
        }

        // ---------- Progressão ----------

        [Test]
        public void VidaNoNivel12DasTresClasses_ArredondaParaOsNumerosDoGdd()
        {
            // GDD: Berserker 2.200 → 3.170, Assassino 1.600 → 2.300, Mago 1.400 → 2.020 (números arredondados).
            Assert.AreEqual(3170f, LevelGrowth.HealthAt(2200f, 12), 5f);
            Assert.AreEqual(2300f, LevelGrowth.HealthAt(1600f, 12), 5f);
            Assert.AreEqual(2020f, LevelGrowth.HealthAt(1400f, 12), 5f);
            Assert.AreEqual(1400f, LevelGrowth.HealthAt(1400f, 0), 0.01f, "Nível 0 conta como 1");
            Assert.AreEqual(2016f, LevelGrowth.HealthAt(1400f, 99), 0.01f, "Acima do 12 conta como 12");
        }

        [Test]
        public void RecargaForaDaFaixaDeNivel()
        {
            Assert.AreEqual(1f, LevelGrowth.CooldownScaleAt(0), 0.0001f);
            Assert.AreEqual(1f, LevelGrowth.CooldownScaleAt(1), 0.0001f);
            Assert.AreEqual(0.81f, LevelGrowth.CooldownScaleAt(8), 0.0001f);
            Assert.AreEqual(0.729f, LevelGrowth.CooldownScaleAt(9), 0.0001f);
            Assert.AreEqual(0.729f, LevelGrowth.CooldownScaleAt(50), 0.0001f, "Só três cortes de 10%");
            Assert.AreEqual(1.33f, LevelGrowth.DamageScaleAt(13), 0.0001f, "Dano para no nível 12");
        }

        [Test]
        public void CurvaDeExperienciaNivelANivel()
        {
            for (int n = 1; n < 12; n++)
                Assert.AreEqual(200 + 60 * (n - 1), LevelCurve.XpToNext(n), "Nível " + n);
            Assert.AreEqual(0, LevelCurve.XpToNext(12));
            Assert.AreEqual(0, LevelCurve.TotalXpForLevel(1));
            Assert.AreEqual(200, LevelCurve.TotalXpForLevel(2));
            Assert.AreEqual(1, LevelCurve.LevelForTotalXp(-50));
            Assert.AreEqual(1, LevelCurve.LevelForTotalXp(199));
            Assert.AreEqual(2, LevelCurve.LevelForTotalXp(200));
            Assert.AreEqual(11, LevelCurve.LevelForTotalXp(5499));
            Assert.AreEqual(12, LevelCurve.LevelForTotalXp(5500));
            Assert.AreEqual(12, LevelCurve.LevelForTotalXp(int.MaxValue));
        }

        [Test]
        public void ExperienciaNoNivel12NaoMostraBarraNemSobe()
        {
            var xp = new Experience();
            Assert.AreEqual(11, xp.Add(99999));
            Assert.AreEqual(12, xp.Level);
            Assert.AreEqual(5500, xp.TotalXp);
            Assert.AreEqual(0, xp.XpIntoLevel);
            Assert.AreEqual(0, xp.XpNeededThisLevel);
            Assert.AreEqual(0, xp.Add(100));
            Assert.AreEqual(5500, xp.TotalXp);
        }

        [Test]
        public void ClasseUnicaNaoUsaItemDeOutraClasse()
        {
            Assert.IsFalse(ChampionClasses.Allows(ChampionClass.Mago, null, ChampionClass.Berserker));
            Assert.IsTrue(ChampionClasses.Allows(ChampionClass.Mago, null, ChampionClass.Mago));
            Assert.IsTrue(ChampionClasses.Allows(ChampionClass.Mago, ChampionClass.Assassino, ChampionClass.Assassino));
        }

        // ---------- Gold ----------

        [Test]
        public void GoldDeAbateDoNivel1Ao12NasTresFases()
        {
            Assert.AreEqual(160, GoldRules.KillGold(1));
            Assert.AreEqual(270, GoldRules.KillGold(12));
            Assert.AreEqual(270, GoldRules.Apply(GoldRules.KillGold(12), 239.99f));
            Assert.AreEqual(351, GoldRules.Apply(GoldRules.KillGold(12), 240f), "270 × 1,3");
            Assert.AreEqual(432, GoldRules.Apply(GoldRules.KillGold(12), 480f), "270 × 1,6");
            Assert.AreEqual(0, GoldRules.Apply(0f, 600f), "0 de gold continua 0 em qualquer fase");
        }

        [Test]
        public void RendaPassivaDeUmMinutoNaoPerdeGoldPorArredondamento()
        {
            // 3 de gold por segundo: 180 por minuto em 1,0x. A partida soma um pedaço por quadro (60 fps).
            var wallet = new Wallet(0);
            float dt = 1f / 60f;
            for (int i = 0; i < 3600; i++) wallet.Add(GoldRules.PassivePerSecond * GoldRules.Multiplier(0f) * dt);
            Assert.AreEqual(180, wallet.Gold);

            var late = new Wallet(0);
            for (int i = 0; i < 3600; i++) late.Add(GoldRules.PassivePerSecond * GoldRules.Multiplier(600f) * dt);
            // Bug corrigido em 30/11. Antes: a carteira soma em float; 3.600 pedaços de 0,08 ficam um pouco abaixo de 288 e o
            // Floor de Wallet.Gold mostra 287. Somar em double (ou guardar centésimos em int) resolve.
            Assert.AreEqual(288, late.Gold, "3 × 1,6 × 60");
        }

        [Test]
        public void CarteiraZerada()
        {
            var wallet = new Wallet(0);
            Assert.AreEqual(0, wallet.Gold);
            Assert.IsTrue(wallet.CanAfford(0));
            Assert.IsTrue(wallet.TrySpend(0), "Preço 0 sempre passa");
            Assert.IsFalse(wallet.TrySpend(1));
            wallet.Add(0f);
            wallet.Add(-10f);
            Assert.AreEqual(0, wallet.Gold);
            wallet.Add(0.999f);
            Assert.AreEqual(0, wallet.Gold, "Fração não conta até completar 1");
            Assert.IsFalse(wallet.TrySpend(1));
        }

        // ---------- Dano ----------

        [Test]
        public void ArmaduraEfetivaPorTipo()
        {
            var attacker = new StatBlock();
            attacker.Set(StatType.PhysicalPenetration, 0.5f);
            var target = new StatBlock();
            target.Set(StatType.PhysicalArmor, 0.5f);
            target.Set(StatType.MagicArmor, 0.2f);
            Assert.AreEqual(0.15f, DamageCalculator.EffectiveArmor(attacker, target, DamageType.Physical), 0.0001f, "Teto de 30%, metade penetrada");
            Assert.AreEqual(0.20f, DamageCalculator.EffectiveArmor(attacker, target, DamageType.Magic), 0.0001f, "Penetração física não fura armadura mágica");
            Assert.AreEqual(0f, DamageCalculator.EffectiveArmor(attacker, target, DamageType.True), 0.0001f);
        }

        [Test]
        public void EspecialExatamenteNoTetoEUmPoucoAcima()
        {
            var at = DamageRequest.Create(1700f, DamageType.True, DamageKind.Special);
            Assert.AreEqual(1700f, DamageCalculator.Compute(null, null, 2000f, at, 1.0).Damage, 0.01f);
            var above = DamageRequest.Create(1700.5f, DamageType.True, DamageKind.Special);
            Assert.AreEqual(1700f, DamageCalculator.Compute(null, null, 2000f, above, 1.0).Damage, 0.01f);
        }

        [Test]
        public void EspecialForaDoRaioNaoCausaDanoNemSangramento()
        {
            var attacker = new StatBlock();
            attacker.Set(StatType.Bleed, 0.2f);
            var request = DamageRequest.Create(400f, DamageType.Physical, DamageKind.Special);
            request.Falloff = SpecialFalloff.Multiplier(5.01f, 5f);
            var result = DamageCalculator.Compute(attacker, null, 2000f, request, 1.0);
            Assert.AreEqual(0f, result.Damage, 0.0001f);
            Assert.AreEqual(0f, result.BleedTotal, 0.0001f);
            Assert.AreEqual(0f, result.LifestealHeal, 0.0001f);
        }

        [Test]
        public void VampirismoDaEspecialContaSoODanoDepoisDoTeto()
        {
            var attacker = new StatBlock();
            attacker.Set(StatType.Lifesteal, 0.1f);
            var request = DamageRequest.Create(5000f, DamageType.True, DamageKind.Special);
            var result = DamageCalculator.Compute(attacker, null, 2000f, request, 1.0);
            Assert.AreEqual(1700f, result.Damage, 0.01f);
            Assert.AreEqual(170f, result.LifestealHeal, 0.01f, "10% de 1.700, não de 5.000");
        }

        [Test]
        public void DanoPelaVidaMaximaEntraAntesDoCritico()
        {
            // 100 do golpe + 5% de 2.000 = 200; crítico (175%) multiplica tudo: 350.
            var attacker = new StatBlock();
            attacker.Set(StatType.MaxHealthDamage, 0.05f);
            var request = DamageRequest.Create(100f, DamageType.True, DamageKind.BasicAttack);
            request.ForceCrit = true;
            var result = DamageCalculator.Compute(attacker, null, 2000f, request, 1.0);
            Assert.IsTrue(result.Crit);
            Assert.AreEqual(350f, result.Damage, 0.01f);
        }

        [Test]
        public void ReducaoDeArmaduraEAntiCriticoNoLimite()
        {
            var target = new StatBlock();
            target.Set(StatType.AntiCrit, 1.5f);
            var request = DamageRequest.Create(100f, DamageType.True, DamageKind.BasicAttack);
            request.ForceCrit = true;
            var result = DamageCalculator.Compute(null, target, 2000f, request, 1.0);
            Assert.IsTrue(result.Crit, "Ainda conta como crítico");
            Assert.AreEqual(100f, result.Damage, 0.01f, "Anti-crítico acima de 100% só zera o extra");
        }

        [Test]
        public void EspecialCresceSoDepoisDoNivel4()
        {
            Assert.AreEqual(400f, AbilityDamage.ComputeSpecial(400f, 0f, 0f, 4, 0f), 0.01f);
            Assert.AreEqual(400f * 1.33f / 1.09f, AbilityDamage.ComputeSpecial(400f, 0f, 0f, 12, 0f), 0.01f);
            Assert.AreEqual(488.07f, AbilityDamage.ComputeSpecial(400f, 0f, 0f, 12, 0f), 0.01f);
            // +170% dos itens no teto: 400 × 2,7 no nível 4.
            Assert.AreEqual(1080f, AbilityDamage.ComputeSpecial(400f, 0f, 0f, 4, StatCaps.SpecialDamage), 0.01f);
            Assert.AreEqual(400f, AbilityDamage.ComputeSpecial(400f, 0f, 0f, 4, -0.5f), 0.01f, "Bônus negativo vira 0");
        }

        [Test]
        public void HabilidadeNormalNoNivel1E12ComTetoDeItens()
        {
            // 100 de base + 50% de 60 de Dano = 130 no nível 1; +80% dos itens no teto.
            Assert.AreEqual(130f, AbilityDamage.Compute(100f, 0.5f, 60f, 1, 0f), 0.01f);
            Assert.AreEqual(234f, AbilityDamage.Compute(100f, 0.5f, 60f, 1, StatCaps.AbilityDamage), 0.01f);
            Assert.AreEqual(163f, AbilityDamage.Compute(100f, 0.5f, 60f, 12, 0f), 0.01f, "100 × 1,33 + 30");
        }

        [Test]
        public void EscalaDesconhecidaOuVaziaUsaODano()
        {
            Assert.AreEqual(50f, AbilityDamage.ScalingStat(null, 50f, 80f), 0.0001f);
            Assert.AreEqual(50f, AbilityDamage.ScalingStat("", 50f, 80f), 0.0001f);
            Assert.AreEqual(50f, AbilityDamage.ScalingStat("Damage", 50f, 80f), 0.0001f);
            Assert.AreEqual(80f, AbilityDamage.ScalingStat("MagicPower", 50f, 80f), 0.0001f);
            Assert.AreEqual(65f, AbilityDamage.ScalingStat("Hybrid", 50f, 80f), 0.0001f);
        }

        [Test]
        public void QuedaDaEspecialComRaioMenorQue1Metro()
        {
            Assert.AreEqual(1f, SpecialFalloff.Multiplier(0.5f, 0.8f), 0.0001f, "Área pequena: tudo é epicentro");
            Assert.AreEqual(0f, SpecialFalloff.Multiplier(0.9f, 0.8f), 0.0001f, "Fora da área");
            Assert.AreEqual(1f, SpecialFalloff.Multiplier(1f, 4f), 0.0001f, "Exatamente 1 m ainda é centro");
            Assert.AreEqual(0.7f, SpecialFalloff.Multiplier(2.5f, 4f), 0.0001f, "Meio caminho entre 1 m e a borda");
        }

        [Test]
        public void PontuacaoDeDestaqueComValoresDoGdd()
        {
            Assert.AreEqual(0f, MvpScore.Compute(0, 0, 0f, 0), 0.0001f);
            Assert.AreEqual(-3f, MvpScore.Compute(0, 0, 0f, 3), 0.0001f);
            Assert.AreEqual(3f * 5 + 1.5f * 4 + 12.5f - 2f, MvpScore.Compute(5, 4, 12500f, 2), 0.0001f);
        }

        // ---------- Especiais, suporte e velocidade de ataque ----------

        [Test]
        public void LimitesDoSuporteEDoControle()
        {
            Assert.AreEqual(0.30f, SupportSpecial.ClampAttackSpeed(0.5f), 0.0001f);
            Assert.AreEqual(0f, SupportSpecial.ClampAttackSpeed(-0.1f), 0.0001f);
            Assert.AreEqual(0.40f, SupportSpecial.ClampCooldownRate(0.40f), 0.0001f);
            Assert.AreEqual(0.40f, SupportSpecial.ClampCooldownRate(0.41f), 0.0001f);
            Assert.AreEqual(0.15f, SupportSpecial.ClampHeal(1f), 0.0001f);
            Assert.AreEqual(0.20f, SupportSpecial.ClampDamageReduction(0.21f), 0.0001f);
            Assert.AreEqual(2f, ControlSpecial.ClampSlowSeconds(3f), 0.0001f);
            Assert.AreEqual(0.5f, ControlSpecial.ClampSlow(0.5f), 0.0001f);
            Assert.AreEqual(1.5f, ControlSpecial.ClampDisable(1.5f), 0.0001f);
            Assert.AreEqual(1f, SupportSpecial.Strength(0), 0.0001f, "Sem efeito conta como 1");
            Assert.AreEqual(0.6f, SupportSpecial.Strength(3), 0.0001f);
        }

        [Test]
        public void ReducaoDeDanoExatamenteNoTeto()
        {
            Assert.AreEqual(0.35f, DamageReductionRules.Total(0.35f), 0.0001f);
            Assert.AreEqual(0.35f, DamageReductionRules.Total(0.36f), 0.0001f);
            Assert.AreEqual(0f, DamageReductionRules.Total(-0.1f), 0.0001f);
        }

        [Test]
        public void IntervaloDoBasicoComItensEAceleracao()
        {
            Assert.AreEqual(1f / 1.8f, AttackSpeedRules.Interval(1f, 0.5f, 0.3f), 0.0001f);
            Assert.AreEqual(1f, AttackSpeedRules.Interval(1f, -0.2f, -0.3f), 0.0001f, "Bônus negativo não deixa mais lento");
            Assert.AreEqual(0.1f, AttackSpeedRules.CooldownStep(0.1f, -1f), 0.0001f);
        }

        // ---------- Mira ----------

        [Test]
        public void MiraNaZonaMortaExataESemArraste()
        {
            Assert.IsTrue(AimRules.DragToAim(25f, 0f, 100f, out float x, out float y), "Exatamente 25% já mira");
            Assert.AreEqual(0.25f, x, 0.0001f);
            Assert.IsFalse(AimRules.DragToAim(24.9f, 0f, 100f, out _, out _));
            Assert.IsFalse(AimRules.DragToAim(50f, 50f, 0f, out x, out y), "Botão sem tamanho não mira");
            Assert.AreEqual(0f, x, 0.0001f);
            Assert.AreEqual(2f, AimRules.PointDistance(10f, 0f), 0.0001f, "Mínimo de 20% do alcance");
            Assert.AreEqual(10f, AimRules.PointDistance(10f, 3f), 0.0001f);
        }

        [Test]
        public void TravaDeMiraNoLimiteDe10Metros()
        {
            Assert.IsTrue(TargetLockRules.Keeps(true, true, 10f));
            Assert.IsFalse(TargetLockRules.Keeps(true, true, 10.01f));
            Assert.AreEqual(0, TargetLockRules.Next(new[] { 3f }, 5, -1), "Contagem maior que a lista usa a lista");
            Assert.AreEqual(-1, TargetLockRules.Next(null, 2, -1));
            Assert.AreEqual(0, TargetLockRules.Next(new[] { 3f, 5f }, 2, 7), "Índice atual inválido começa pelo mais perto");
        }

        // ---------- Inventário ----------

        [Test]
        public void CadaTipoDeEspacoEnchePorSi()
        {
            var inv = new Inventory(ChampionClass.Berserker);
            for (int i = 0; i < 3; i++) Assert.AreEqual(AddResult.Added, inv.Add(Item("n" + i, SlotType.Normal, Rarity.Comum), 100));
            Assert.AreEqual(AddResult.NoFreeSlot, inv.CanAdd(Item("n3", SlotType.Normal, Rarity.Comum)));
            Assert.AreEqual(AddResult.Added, inv.Add(Item("mov", SlotType.Movimentacao, Rarity.Comum), 100));
            Assert.AreEqual(AddResult.NoFreeSlot, inv.CanAdd(Item("mov2", SlotType.Movimentacao, Rarity.Comum)));
            Assert.AreEqual(AddResult.Added, inv.Add(Item("eq", SlotType.Equipamento, Rarity.Epico), 100));
            Assert.AreEqual(AddResult.NoFreeSlot, inv.CanAdd(Item("eq2", SlotType.Equipamento, Rarity.Epico)));
            Assert.AreEqual(AddResult.Added, inv.Add(Item("r1", SlotType.Raro, Rarity.Raro), 100));
            Assert.AreEqual(AddResult.Added, inv.Add(Item("m1", SlotType.Raro, Rarity.Mitico, 100, ChampionClass.Berserker), 100));
            Assert.AreEqual(7, inv.Items.Count, "Os 7 espaços cheios");
            Assert.AreEqual(AddResult.NoFreeSlot, inv.CanAdd(Item("r2", SlotType.Raro, Rarity.Raro)));
            Assert.AreEqual(AddResult.Added, inv.CanAdd(Item("frasco", SlotType.Consumivel, Rarity.Comum)), "Consumível não usa espaço de item");
        }

        [Test]
        public void MiticoComEspacoErradoAindaContaComoEspecial()
        {
            // Bug corrigido em 30/11 (estava em docs/BUGS-ENCONTRADOS.md). Antes: um mítico com "slot": "Normal" no JSON
            // entra nos espaços normais e passa dos 2 espaços especiais (1 raro + 1 mítico ou 2 raros).
            var inv = new Inventory(ChampionClass.Berserker);
            inv.Add(Item("r1", SlotType.Raro, Rarity.Raro), 100);
            inv.Add(Item("r2", SlotType.Raro, Rarity.Raro), 100);
            var wrongSlotMythic = Item("m", SlotType.Normal, Rarity.Mitico, 4000, ChampionClass.Berserker);
            Assert.AreEqual(AddResult.NoFreeSlot, inv.CanAdd(wrongSlotMythic));
        }

        [Test]
        public void VendaDeItemNoNivel3DevolveSessentaPorCentoDeTudo()
        {
            var inv = new Inventory(ChampionClass.Berserker);
            var item = Item("mitico", SlotType.Raro, Rarity.Mitico, 4300, ChampionClass.Berserker);
            inv.Add(item, inv.PriceFor(item));
            inv.Add(item, inv.PriceFor(item));
            inv.Add(item, inv.PriceFor(item));
            Assert.AreEqual(3, inv.Find("mitico").Level);
            Assert.AreEqual(8600, inv.Find("mitico").GoldInvested, "4.300 + 2.150 + 2.150");
            Assert.AreEqual(1.5f, inv.Find("mitico").StatMultiplier, 0.0001f);
            Assert.AreEqual(5160, inv.Sell("mitico"));
            Assert.AreEqual(0, inv.MythicCount());
            Assert.AreEqual(AddResult.Added, inv.CanAdd(Item("outro", SlotType.Raro, Rarity.Mitico, 4000, ChampionClass.Berserker)),
                "Vendido o mítico, cabe outro");
        }

        [Test]
        public void ConsumivelSemprePrecoCheioENaoSeVende()
        {
            var inv = new Inventory(ChampionClass.Mago);
            var flask = Item("frasco", SlotType.Consumivel, Rarity.Comum, 50);
            inv.Add(flask, 50);
            Assert.AreEqual(50, inv.PriceFor(flask), "Consumível não tem preço de recompra");
            Assert.AreEqual(0, inv.Sell("frasco"), "Consumível não fica na lista de itens");
            Assert.AreEqual(1, inv.Consumables);
        }

        [Test]
        public void EfeitoSaiDoInventarioAoVender()
        {
            var inv = new Inventory(ChampionClass.Berserker);
            var item = Item("couraca", SlotType.Equipamento, Rarity.Epico, 1800);
            item.EffectId = "escudo_automatico";
            inv.Add(item, 1800);
            Assert.IsTrue(inv.HasEffect("escudo_automatico"));
            Assert.AreEqual(1080, inv.Sell("couraca"));
            Assert.IsFalse(inv.HasEffect("escudo_automatico"));
            Assert.AreEqual(0, inv.Sell("couraca"), "Vender de novo não devolve nada");
        }

        // ---------- Compra com risco ----------

        [Test]
        public void EntregaFeitaNaoEntraDuasVezes()
        {
            // Bug corrigido em 30/11. Antes: depois de entregue, a compra continua em Delivered e um segundo Deliver põe o item de novo
            // (vira recompra de graça). Hoje a ShopStation só chama uma vez, mas a regra não se protege.
            var order = new PurchaseOrder(Item("lamina", SlotType.Normal, Rarity.Comum, 450), 1, 450);
            var inv = new Inventory(ChampionClass.Berserker);
            Assert.IsTrue(order.Tick(1f));
            Assert.AreEqual(AddResult.Added, order.Deliver(inv));
            order.Deliver(inv);
            Assert.AreEqual(1, inv.Find("lamina").Level, "A mesma compra não pode dar dois níveis");
        }

        [Test]
        public void ProgressoDaEntregaDoComecoAoFim()
        {
            var order = new PurchaseOrder(Item("raro", SlotType.Raro, Rarity.Raro, 3200), 1, 3200);
            Assert.AreEqual(0f, order.Progress, 0.0001f);
            Assert.AreEqual(3f, order.Duration, 0.0001f);
            Assert.IsFalse(order.Tick(1.5f));
            Assert.AreEqual(0.5f, order.Progress, 0.0001f);
            Assert.IsTrue(order.Tick(1.5f), "Exatamente 3 s entrega");
            Assert.AreEqual(1f, order.Progress, 0.0001f);
            Assert.IsFalse(order.TryDestroy(), "Entregue não pode ser destruída");
            order.OnBuyerDied();
            Assert.AreEqual(PurchaseState.Delivered, order.State, "Morrer depois da entrega não muda nada");
        }

        [Test]
        public void EntregaSemInventarioViraDevolucao()
        {
            var order = new PurchaseOrder(Item("lamina", SlotType.Normal, Rarity.Comum, 450), 1, 450);
            order.Tick(1f);
            Assert.AreEqual(AddResult.NoFreeSlot, order.Deliver(null));
            Assert.AreEqual(PurchaseState.Refunded, order.State);
            Assert.AreEqual(450, order.GoldPaid);
        }

        [Test]
        public void MiticoNaLojaComumNuncaENaMiticaSoDepoisDos6Minutos()
        {
            var mythic = Item("m", SlotType.Raro, Rarity.Mitico, 4300, ChampionClass.Mago);
            var rare = Item("r", SlotType.Raro, Rarity.Raro, 3200);
            Assert.IsFalse(ShopRules.Sells(ShopKind.Comum, mythic, 9999f));
            Assert.IsTrue(ShopRules.Sells(ShopKind.Mitica, mythic, 360f));
            Assert.IsTrue(ShopRules.Sells(ShopKind.Comum, rare, 0f), "Raro em qualquer loja desde o início");
        }

        // ---------- Abas e prévia da loja ----------

        [Test]
        public void CadaAtributoTemUmaAbaSoMenosVelocidadeDeMovimento()
        {
            foreach (StatType s in Enum.GetValues(typeof(StatType)))
            {
                int tabs = (ShopTabs.IsPhysical(s) ? 1 : 0) + (ShopTabs.IsMagic(s) ? 1 : 0) + (ShopTabs.IsDefensive(s) ? 1 : 0);
                // Velocidade de movimento só existe nos itens de movimentação, que têm a aba Movimento.
                Assert.AreEqual(s == StatType.MoveSpeed ? 0 : 1, tabs, s.ToString());
            }
        }

        [Test]
        public void NomesDasAbasSaoUnicos()
        {
            var names = new HashSet<string>();
            foreach (var tab in ShopTabs.All)
            {
                string n = ShopTabs.Name(tab);
                Assert.IsFalse(string.IsNullOrEmpty(n));
                Assert.IsTrue(names.Add(n), "Nome repetido: " + n);
            }
            Assert.AreEqual(Enum.GetValues(typeof(ShopTab)).Length, ShopTabs.All.Length, "Toda aba está na lista");
        }

        [Test]
        public void ItemSemAtributosSoApareceNaGeralENaDeRaros()
        {
            var plain = Item("nada", SlotType.Normal, Rarity.Comum);
            var rare = Item("raro", SlotType.Raro, Rarity.Raro);
            foreach (var tab in ShopTabs.All)
            {
                Assert.AreEqual(tab == ShopTab.Geral, ShopTabs.Contains(tab, plain), "Comum sem atributo na aba " + tab);
                Assert.AreEqual(tab == ShopTab.Geral || tab == ShopTab.RarosEMiticos, ShopTabs.Contains(tab, rare), "Raro sem atributo na aba " + tab);
            }
            Assert.IsFalse(ShopTabs.Contains(ShopTab.Geral, null));
        }

        [Test]
        public void PreviaNoTetoMostraQueOItemNaoRendeMais()
        {
            var inv = new Inventory(ChampionClass.Assassino);
            inv.Add(Item("botas", SlotType.Movimentacao, Rarity.Comum, 500, null, new StatEntry(StatType.MoveSpeed, 0.40f)), 500);
            var more = Item("mais", SlotType.Normal, Rarity.Comum, 100, null, new StatEntry(StatType.MoveSpeed, 0.05f));
            var changes = ItemPreview.Changes(inv, more, 1600f);
            Assert.AreEqual(1, changes.Count);
            Assert.AreEqual(0.40f, changes[0].Before, 0.0001f);
            Assert.AreEqual(0.40f, changes[0].After, 0.0001f);
            Assert.AreEqual(0f, changes[0].Delta, 0.0001f);
            Assert.IsTrue(changes[0].HitCap);
            Assert.AreEqual(0, ItemPreview.Changes(null, more, 1600f).Count);
            Assert.AreEqual(0, ItemPreview.Changes(inv, null, 1600f).Count);
        }

        [Test]
        public void LinhasDoItemNoNivel3()
        {
            var item = Item("lamina", SlotType.Normal, Rarity.Comum, 450, null,
                new StatEntry(StatType.Damage, 15f), new StatEntry(StatType.AttackSpeed, 0.025f));
            var lines = ItemText.StatLines(item, 3);
            Assert.AreEqual("Dano +23 (principal)", lines[0], "15 × 1,5 = 22,5 arredonda para cima");
            Assert.AreEqual("Velocidade de ataque +3,8% (secundário)", lines[1], "2,5% × 1,5 = 3,75%");
            Assert.AreEqual(ItemText.StatLines(item, 1)[0], ItemText.StatLines(item, 0)[0], "Nível 0 mostra como nível 1");
        }

        // ---------- Partida ----------

        [Test]
        public void TempoRestanteNuncaFicaNegativoEAMorteSubitaConta()
        {
            var state = new MatchState(MatchRules.Prototype1v1());
            state.Tick(600f);
            Assert.AreEqual(MatchPhase.SuddenDeath, state.Phase, "0 × 0 no fim do tempo");
            Assert.AreEqual(0f, state.TimeLeft, 0.0001f);
            state.Tick(60f);
            Assert.AreEqual(60f, state.SuddenDeathElapsed, 0.0001f);
            Assert.AreEqual(0f, state.TimeLeft, 0.0001f);
            Assert.AreEqual(MatchState.NoWinner, state.Winner);
            state.RegisterKill(1);
            Assert.AreEqual(1, state.Winner, "Primeiro abate da morte súbita vence");
            state.Tick(500f);
            Assert.AreEqual(60f, state.SuddenDeathElapsed, 0.0001f, "Encerrada, o relógio para");
        }

        [Test]
        public void MetaPadraoFicaDentroDaFaixaDeJogadores()
        {
            // Valores atuais: 10, 15, 20, 25, 30 (o Caio decidiu 15 no 1x1 e 25 nos times; ainda não está na main).
            // Aqui só a regra de limite: abaixo de 1 conta como 1, acima de 5 conta como 5.
            Assert.AreEqual(MatchSetup.DefaultKillTarget(1), MatchSetup.DefaultKillTarget(0));
            Assert.AreEqual(MatchSetup.DefaultKillTarget(5), MatchSetup.DefaultKillTarget(9));
            Assert.Less(MatchSetup.DefaultKillTarget(1), MatchSetup.DefaultKillTarget(5));
            Assert.AreEqual(1, MatchSetup.PlayersFor(MatchMode.Duelo1x1));
            Assert.AreEqual(2, MatchSetup.PlayersFor(MatchMode.Dupla2x2));
            Assert.AreEqual(3, MatchSetup.PlayersFor(MatchMode.Trio3x3));
            Assert.AreEqual(5, MatchSetup.PlayersFor(MatchMode.Personalizada));
        }

        [Test]
        public void PersonalizadaNosLimitesViraRegras()
        {
            var setup = MatchSetup.Custom(5, 20, 60);
            Assert.AreEqual("Personalizada 5x5", setup.Label);
            Assert.AreEqual(10, setup.TotalPlayers);
            var rules = setup.ToRules();
            Assert.AreEqual(1200f, rules.DurationSeconds, 0.0001f);
            Assert.AreEqual(60, rules.KillTarget);
            Assert.AreEqual(9f, rules.RespawnSeconds(1200f), 0.0001f, "Renascimento acompanha a duração escolhida");
            Assert.AreEqual(7f, rules.RespawnSeconds(600f), 0.0001f, "Meio da partida de 20 min");
            Assert.AreEqual("3x3", MatchSetup.For(MatchMode.Trio3x3).Label);
        }

        [Test]
        public void VagasDeNascimentoForaDaFaixa()
        {
            var center = new ArenaPoint(-52f, 0f);
            var one = MatchSetup.SpawnSlots(center, 0);
            Assert.AreEqual(1, one.Length, "Nenhum jogador vira 1 vaga");
            Assert.AreEqual(-52f, one[0].X, 0.0001f);
            var many = MatchSetup.SpawnSlots(center, 9, 2f);
            Assert.AreEqual(5, many.Length, "No máximo 5 por time");
            foreach (var p in many) Assert.AreEqual(2f, ArenaPoint.Distance(center, p), 0.001f);
        }

        [Test]
        public void JogadorCaiNoLimiteDe20Segundos()
        {
            var seat = new PlayerSeat();
            Assert.AreEqual(0f, seat.SecondsUntilBot, 0.0001f, "Conectado não conta prazo");
            seat.Disconnect();
            Assert.IsFalse(seat.Tick(10f));
            Assert.AreEqual(10f, seat.SecondsUntilBot, 0.0001f);
            Assert.IsTrue(seat.Tick(10f), "Exatamente 20 s o bot entra");
            Assert.AreEqual(SeatControl.Bot, seat.Control);
            Assert.IsFalse(seat.Tick(5f), "O bot só entra uma vez");
            seat.Disconnect();
            Assert.AreEqual(SeatControl.Bot, seat.Control, "Cair de novo com o bot no lugar não muda nada");
            seat.Reconnect();
            Assert.AreEqual(SeatControl.Jogador, seat.Control);
            Assert.AreEqual(0f, seat.AwaySeconds, 0.0001f);
        }

        [Test]
        public void BotSubstitutoNaViradaDos2Minutos()
        {
            Assert.IsTrue(ReplacementBotRules.IsEarly(119.99f));
            Assert.IsFalse(ReplacementBotRules.IsEarly(120f));
            Assert.AreEqual(500, ReplacementBotRules.Gold(119.99f));
            Assert.AreEqual(200, ReplacementBotRules.Gold(120f));
            Assert.AreEqual(3, ReplacementBotRules.ItemCount(120f, new[] { 2, 3 }, 7), "Média 2,5 arredonda para 3");
            Assert.AreEqual(7, ReplacementBotRules.ItemCount(300f, new[] { 7, 7, 7 }, 7));
            Assert.AreEqual(12, ReplacementBotRules.Level(new[] { 12, 12, 20 }), "Nunca passa do 12");
            Assert.AreEqual(7, ReplacementBotRules.Level(new[] { 6, 7 }), "6,5 arredonda para 7");
        }

        [Test]
        public void BotSubstitutoNuncaGanhaMaisItensQueOLimite()
        {
            // Bug corrigido em 30/11. Antes: com maxItems 0 no fim da partida a regra devolve 1 (o mínimo de EarlyItems ganha do limite).
            Assert.AreEqual(0, ReplacementBotRules.ItemCount(300f, new[] { 4, 4 }, 0));
            Assert.AreEqual(0, ReplacementBotRules.ItemCount(10f, new[] { 4, 4 }, 0));
        }

        [Test]
        public void VotoDoMapaIgnoraVotoInvalidoESemEmpateNaoSorteia()
        {
            var votes = new List<int> { 1, 1, 7, -3, MapVoteRules.NoVote, 0 };
            Assert.AreEqual(1, MapVoteRules.Winner(votes, 3, null), "Sem empate não precisa do sorteio");
            Assert.AreEqual(2, MapVoteRules.Count(votes, 1));
            Assert.AreEqual(0, MapVoteRules.Count(null, 1));
            Assert.AreEqual(0, MapVoteRules.Winner(votes, 0, new Random(1)), "Sem mapas devolve 0");
            int a = MapVoteRules.Winner(new List<int> { 0, 2 }, 3, new Random(42));
            int b = MapVoteRules.Winner(new List<int> { 0, 2 }, 3, new Random(42));
            Assert.AreEqual(a, b, "Mesma semente, mesmo mapa no servidor e nos clientes");
            Assert.That(a == 0 || a == 2, "Empate só entre os mais votados");
        }

        [Test]
        public void EscolhaAutomaticaSemNadaLivre()
        {
            var picks = new List<PickEntry> { new PickEntry("torvak", 0), new PickEntry("nyra", 1) };
            Assert.IsNull(ChampionPickRules.AutoPick(new[] { "torvak" }, 0, picks, QueueKind.Casual));
            Assert.AreEqual("torvak", ChampionPickRules.AutoPick(new[] { "torvak" }, 1, picks, QueueKind.Casual), "Espelho na casual");
            Assert.IsNull(ChampionPickRules.AutoPick(new[] { "torvak", null, "" }, 1, picks, QueueKind.Ranqueada));
            Assert.AreEqual("torvak", ChampionPickRules.AutoPick(new[] { "torvak" }, 0, picks, QueueKind.Ranqueada, 0),
                "Trocar a própria escolha não bloqueia a si mesmo");
            Assert.IsNull(ChampionPickRules.AutoPick(null, 0, picks, QueueKind.Casual));
            Assert.IsFalse(ChampionPickRules.IsBlocked("nyra", 0, null, QueueKind.Ranqueada));
        }

        // ---------- Mobs ----------

        [Test]
        public void PapelDoMobNumericoNoJsonViraCombatente()
        {
            // Bug corrigido em 30/11. Antes: Enum.TryParse aceita número; "2" vira Elite e "99" vira um papel inexistente.
            // É o mesmo problema já corrigido em GameDatabase.Parse; aqui o padrão é Combatente.
            Assert.AreEqual(MobRole.Combatente, MobCampRules.ParseRole("99"));
            Assert.AreEqual(MobRole.Combatente, MobCampRules.ParseRole("2"));
            Assert.AreEqual(MobRole.Combatente, MobCampRules.ParseRole(null));
            Assert.AreEqual(MobRole.Chefe, MobCampRules.ParseRole("chefe"));
        }

        [Test]
        public void EfeitoDoMobNumericoNoJsonViraNenhum()
        {
            // Bug corrigido em 30/11. Antes: mesmo caso do papel; "99" vira um efeito inexistente em vez de None.
            Assert.AreEqual(MobEffect.None, MobCampRules.ParseEffect("99"));
            Assert.AreEqual(MobEffect.None, MobCampRules.ParseEffect(""));
            Assert.AreEqual(MobEffect.FrostFire, MobCampRules.ParseEffect("frostfire"));
        }

        [Test]
        public void AgroDosMobsNosLimites()
        {
            Assert.IsFalse(MobAggroRules.ShouldDrop(2.99f, 20f), "Exatamente 20 m de casa ainda persegue");
            Assert.IsTrue(MobAggroRules.ShouldDrop(0f, 20.01f));
            Assert.IsTrue(MobAggroRules.ShouldDrop(3f, 0f), "Exatamente 3 s sem contato desiste");
            Assert.IsFalse(MobAggroRules.ShouldSwitch(5f, 4f), "Exatamente 1 m mais perto não troca");
            Assert.IsTrue(MobAggroRules.ShouldSwitch(7.01f, 6f), "Exatamente 6 m ainda é da luta");
            Assert.IsFalse(MobAggroRules.ShouldSwitch(9f, 6.01f));
            Assert.IsTrue(MobPatrolRules.IsInside(4.5f, 0f, 1.5f, MobPatrolRules.CampAggroRadius), "Exatamente 4,5 m e 1,5 m de altura");
            Assert.IsFalse(MobPatrolRules.IsInside(4.5f, 0f, -1.51f, MobPatrolRules.CampAggroRadius));
            Assert.IsFalse(MobPatrolRules.IsInside(4.51f, 0f, 0f, MobPatrolRules.CampAggroRadius));
        }

        [Test]
        public void ChefeNaHoraExataEValoresNegativos()
        {
            var boss = new BossSchedule(-10f, -5f);
            Assert.AreEqual(0f, boss.FirstSpawn, 0.0001f);
            Assert.AreEqual(0f, boss.Respawn, 0.0001f);
            var schedule = new BossSchedule(300f, 180f);
            Assert.IsFalse(schedule.ShouldSpawn(299.99f));
            Assert.IsTrue(schedule.ShouldSpawn(300f));
            Assert.AreEqual(BossSchedule.NorthCamp, schedule.Spawn());
            Assert.IsFalse(schedule.ShouldSpawn(9999f), "Vivo não nasce de novo");
            schedule.Killed(400f);
            Assert.IsTrue(schedule.ShouldSpawn(580f), "Exatamente 3 min depois");
            Assert.AreEqual(BossSchedule.SouthCamp, schedule.Spawn());
            schedule.Killed(600f);
            Assert.AreEqual(BossSchedule.NorthCamp, schedule.Spawn());
            Assert.AreEqual(3, schedule.SpawnCount);
        }

        [Test]
        public void GolpeEspecialDoMobComMultiplicadorNegativo()
        {
            Assert.AreEqual(0f, MobCampRules.SpecialDamage(100f, -2f, false), 0.0001f);
            Assert.AreEqual(450f, MobCampRules.SpecialDamage(100f, 3f, true), 0.0001f, "Fogo do Varkhûn: ×1,5");
            Assert.IsFalse(MobCampRules.IsFireCast(MobEffect.Slow, 1), "Só o FrostFire alterna");
            Assert.AreEqual(0f, BossRewardRules.GoldPerMember(new BossData { teamGold = -100f }), 0.0001f);
            Assert.AreEqual(0f, BossRewardRules.GoldPerMember(null), 0.0001f);
        }

        [Test]
        public void GoldDosAcampamentosSemRenascimento()
        {
            var rates = CampGoldRates.From(15f, 15f, 0f, 50f, 0f, 120f, 0f);
            Assert.AreEqual(0f, rates.SmallCamp, 0.0001f);
            Assert.AreEqual(0f, rates.LargeCamp, 0.0001f);
            Assert.AreEqual(1f, ArenaSizeRules.MobGoldMultiplier(ArenaSize.Grande, 3, rates), 0.0001f, "Sem renda não divide por zero");
            Assert.AreEqual(1f, ArenaSizeRules.MobGoldMultiplier(ArenaSize.Pequena, 0, rates), 0.0001f, "0 jogadores conta como 1x1");
            Assert.Throws<ArgumentOutOfRangeException>(() => ArenaSizeRules.ForPlayersPerTeam(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => ArenaSizeRules.ForPlayersPerTeam(6));
        }

        // ---------- Névoa ----------

        [Test]
        public void GradeDaNevoaNasBordas()
        {
            var grid = new FogOfWarGrid(-60f, -30f, 120.5f, 60f, 0f);
            Assert.AreEqual(1f, grid.CellSize, 0.0001f, "Célula de 0 m usa o padrão de 1 m");
            Assert.AreEqual(121, grid.Columns, "120,5 m arredonda para cima");
            Assert.AreEqual(60, grid.Rows);
            Assert.AreEqual(0, grid.IndexAt(-60f, -30f));
            Assert.AreEqual(-1, grid.IndexAt(-60.01f, 0f));
            Assert.AreEqual(-1, grid.IndexAt(0f, 30f), "Borda de cima já está fora");
            grid.CellCenter(0, out float x, out float z);
            Assert.AreEqual(-59.5f, x, 0.0001f);
            Assert.AreEqual(-29.5f, z, 0.0001f);
            grid.Reveal(500f, 500f, 0f);
            for (int i = 0; i < grid.CellCount; i++) Assert.IsFalse(grid.IsVisible(i), "Aliado fora do mapa não revela nada");
        }

        [Test]
        public void TransicaoDaNevoaSempreAndaPeloMenosUmPasso()
        {
            var grid = new FogOfWarGrid(0f, 0f, 4f, 4f);
            grid.Reveal(2f, 2f, 0f, 3f);
            var values = new byte[grid.CellCount];
            int center = grid.IndexAt(2f, 2f);
            Assert.IsTrue(grid.StepFade(values, 0f), "Fração 0 ainda anda 1 (a borda nunca trava)");
            Assert.AreEqual(1, values[center]);
            Assert.IsTrue(grid.StepFade(values, 5f));
            Assert.AreEqual(FogOfWarGrid.Seen, values[center], "Fração acima de 1 chega de uma vez");
            Assert.IsFalse(grid.StepFade(values, 1f), "Nada mudou");
        }

        [Test]
        public void ArbustoNaoEscondeQuemNaoTemFurtividadeNemDoMesmoArbusto()
        {
            Assert.IsTrue(VisionRules.CanSee(new VisionQuery { Distance = 10f, TargetInBush = true }));
            Assert.IsTrue(VisionRules.CanSee(new VisionQuery { Distance = 10f, TargetInBush = true, TargetStealthy = true, SameBush = true }));
            Assert.IsFalse(VisionRules.CanSee(new VisionQuery { Distance = 12.01f }));
            Assert.IsTrue(VisionRules.CanSee(new VisionQuery { Distance = 11f, HeightAboveViewer = -5f }), "De cima vê quem está embaixo");
        }

        // ---------- Conta e ranqueada ----------

        [Test]
        public void MestreComecaEm1500Pontos()
        {
            Assert.AreEqual(1500, RankRules.MasterPoints);
            Assert.AreEqual(RankTier.Diamante, RankRules.TierOf(1499));
            Assert.AreEqual(1, RankRules.DivisionOf(1499));
            Assert.AreEqual(99, RankRules.PointsInDivision(1499));
            Assert.AreEqual(RankTier.Mestre, RankRules.TierOf(1500));
            Assert.AreEqual(0, RankRules.DivisionOf(1500));
            Assert.AreEqual(150, RankRules.PointsInDivision(1650));
            Assert.AreEqual("", RankRules.DivisionName(0));
            Assert.AreEqual("Mestre", RankRules.Label(new RankData { points = 9000, placementPlayed = 5 }));
            Assert.AreEqual("Bronze III", RankRules.Label(new RankData { points = -40, placementPlayed = 5 }));
        }

        [Test]
        public void ClassificacaoComDesistenciaEMvpDoPerdedor()
        {
            var r = new RankData();
            for (int i = 0; i < 4; i++) Assert.AreEqual(0, RankRules.Apply(r, MatchOutcome.Desistencia, false));
            Assert.AreEqual(0, RankRules.Apply(r, MatchOutcome.Vitoria, true));
            Assert.AreEqual(200, r.points, "1 vitória em 5: Bronze I");
            Assert.AreEqual("Bronze I", RankRules.Label(r));
            Assert.AreEqual(-17, RankRules.Apply(r, MatchOutcome.Derrota, true), "MVP perdedor perde 3 a menos");
            Assert.AreEqual(-20, RankRules.Apply(r, MatchOutcome.Desistencia, true), "Desistência não tem ajuste de MVP");
            Assert.AreEqual(0, RankRules.Apply(r, MatchOutcome.Empate, true));
            var low = new RankData { points = 5, placementPlayed = 5 };
            Assert.AreEqual(-5, RankRules.Apply(low, MatchOutcome.Derrota, false), "Nunca abaixo de 0");
            Assert.AreEqual(0, low.points);
        }

        [Test]
        public void NivelDaContaNosLimites()
        {
            Assert.AreEqual(0, AccountLevelRules.XpForMatch(MatchOutcome.Desistencia, true));
            Assert.AreEqual(140, AccountLevelRules.XpForMatch(MatchOutcome.Vitoria, true));
            Assert.AreEqual(100, AccountLevelRules.XpToNext(0), "Nível 0 conta como 1");
            Assert.AreEqual(1, AccountLevelRules.LevelFor(99));
            Assert.AreEqual(2, AccountLevelRules.LevelFor(100));
            Assert.AreEqual(1, AccountLevelRules.LevelFor(-500));
            Assert.AreEqual(100, AccountLevelRules.LevelFor(int.MaxValue / 2));
            Assert.AreEqual(0, AccountLevelRules.XpIntoLevel(-10));
            Assert.AreEqual(20, AccountLevelRules.XpIntoLevel(120));
            Assert.IsFalse(RankedUnlockRules.IsUnlocked(10, 2));
            Assert.IsFalse(RankedUnlockRules.IsUnlocked(9, 30));
            Assert.IsTrue(RankedUnlockRules.IsUnlocked(10, 3));
        }

        [Test]
        public void PerfilContaPartidasPorCampeao()
        {
            var a = new AccountRecord { champions = null, history = null, solo = null };
            Assert.AreEqual(0f, a.WinRate, 0.0001f);
            Assert.AreEqual(0f, a.AverageKills, 0.0001f);
            Assert.IsNull(a.Plays("torvak"));
            Assert.IsNotNull(a.Rank(RankedQueue.Solo), "Ranking nulo (conta antiga) é criado");
            a.Record(new MatchRecord { champion = "torvak", outcome = MatchOutcome.Vitoria, kills = 4 });
            a.Record(new MatchRecord { champion = "nyra", outcome = MatchOutcome.Derrota });
            a.Record(new MatchRecord { champion = "nyra", outcome = MatchOutcome.Empate });
            a.Record(new MatchRecord { champion = "", outcome = MatchOutcome.Vitoria });
            a.Record(null);
            Assert.AreEqual(4, a.matches);
            Assert.AreEqual(2, a.wins);
            Assert.AreEqual(1, a.draws);
            Assert.AreEqual(0.5f, a.WinRate, 0.0001f);
            Assert.AreEqual("nyra", a.lastChampion, "Partida sem campeão não muda o último");
            var top = new List<ChampionPlays>();
            a.MostPlayed(1, top);
            Assert.AreEqual(1, top.Count);
            Assert.AreEqual("nyra", top[0].id);
            a.MostPlayed(0, top);
            Assert.AreEqual(0, top.Count);
        }

        [Test]
        public void MaisJogadosEmpatadosDesempataPelasVitorias()
        {
            var a = new AccountRecord();
            a.Record(new MatchRecord { champion = "nyra", outcome = MatchOutcome.Derrota });
            a.Record(new MatchRecord { champion = "art", outcome = MatchOutcome.Vitoria });
            var top = new List<ChampionPlays>();
            a.MostPlayed(5, top);
            Assert.AreEqual("art", top[0].id);
            Assert.AreEqual(2, top.Count);
        }

        [Test]
        public void CompraDePersonagemComPrecoNegativoOuSemSaldo()
        {
            var p = new PlayerProfile(100);
            Assert.IsFalse(p.Buy("nyra", -50), "Preço negativo conta como grátis: nada a comprar");
            Assert.AreEqual(100, p.Currency);
            Assert.IsTrue(p.Owns("nyra", -50));
            Assert.IsFalse(p.Buy("art", 101));
            Assert.AreEqual(100, p.Currency);
            Assert.IsTrue(p.Buy("art", 100));
            Assert.AreEqual(0, p.Currency);
            Assert.AreEqual(90, ProfileRules.MatchReward(MatchOutcome.Empate, true), "Empate com destaque: 60 + 20 + 10");
            Assert.AreEqual(0, ProfileRules.MatchReward(MatchOutcome.Desistencia, true));
        }

        // ---------- Banco de dados ----------

        [Test]
        public void IdDeItemRepetidoNoJsonNaoDuplicaALoja()
        {
            // Bug corrigido em 30/11 (estava em docs/BUGS-ENCONTRADOS.md). Antes: com dois itens de mesmo id,
            // o dicionário fica com o último e a ordem da loja mostra os dois.
            var items = new ItemList
            {
                items = new[]
                {
                    new ItemData { id = "lamina", name = "A", slot = "Normal", rarity = "Comum", price = 100 },
                    new ItemData { id = "lamina", name = "B", slot = "Normal", rarity = "Comum", price = 200 },
                },
            };
            var db = GameDatabase.Build(items, null);
            Assert.AreEqual(db.Items.Count, db.ItemOrder.Count, "A loja não pode mostrar o mesmo id duas vezes");
        }

        [Test]
        public void CatalogoDePassivasSemIdRepetidoETextoDeIdDesconhecido()
        {
            var ids = new HashSet<string>();
            for (int i = 0; i < PassiveCatalog.Count; i++) Assert.IsTrue(ids.Add(PassiveCatalog.IdAt(i)), PassiveCatalog.IdAt(i));
            Assert.AreEqual("xyz", PassiveCatalog.Name("xyz"), "Id desconhecido mostra o próprio id");
            Assert.AreEqual("", PassiveCatalog.Description("xyz"));
            Assert.IsFalse(PassiveCatalog.Exists(null));
        }

        [Test]
        public void TextoDoMetalRubroBateComONumero()
        {
            // O texto diz "a cada 5º golpe básico"; o número no Core tem que ser o mesmo.
            Assert.AreEqual(5, PassiveRules.Gorvan.MetalRubroHits);
            StringAssert.Contains(PassiveRules.Gorvan.MetalRubroHits + "º golpe", PassiveCatalog.Description("metal_rubro"));
        }
    }
}
