using Arena.Core;
using NUnit.Framework;

namespace Arena.Core.Tests
{
    /// <summary>Limites das regras do GDD: viradas de tempo, nível 1 e 12, tetos exatos e acima, falta de gold e de espaço.</summary>
    public class GddLimitsTests
    {
        // Gold: 1,0x (0 a 4 min), 1,3x (4 a 8 min), 1,6x (8 min em diante).

        [Test]
        public void MultiplicadorDeGoldViraAos4EAos8Minutos()
        {
            Assert.AreEqual(1.0f, GoldRules.Multiplier(0f), 0.0001f);
            Assert.AreEqual(1.0f, GoldRules.Multiplier(239.9f), 0.0001f);
            Assert.AreEqual(1.3f, GoldRules.Multiplier(240f), 0.0001f);
            Assert.AreEqual(1.3f, GoldRules.Multiplier(479.9f), 0.0001f);
            Assert.AreEqual(1.6f, GoldRules.Multiplier(480f), 0.0001f);
            Assert.AreEqual(1.6f, GoldRules.Multiplier(3600f), 0.0001f);
        }

        [Test]
        public void GoldAplicaOMultiplicadorEArredonda()
        {
            Assert.AreEqual(100, GoldRules.Apply(100f, 100f));
            Assert.AreEqual(130, GoldRules.Apply(100f, 300f));
            Assert.AreEqual(256, GoldRules.Apply(GoldRules.KillGold(1), 600f));
            Assert.AreEqual(160, GoldRules.KillGold(1));
            Assert.AreEqual(270, GoldRules.KillGold(12));
        }

        [Test]
        public void CarteiraSemGoldNaoCompra()
        {
            var wallet = new Wallet(0);
            Assert.AreEqual(0, wallet.Gold);
            Assert.IsTrue(wallet.CanAfford(0));
            Assert.IsFalse(wallet.CanAfford(1));
            Assert.IsFalse(wallet.TrySpend(1));
            Assert.IsFalse(wallet.TrySpend(-5), "Preço negativo não dá gold");
            Assert.AreEqual(0, wallet.Gold);
        }

        [Test]
        public void CompraSemGoldSuficienteNaoDesconta()
        {
            var wallet = new Wallet(400);
            Assert.IsFalse(wallet.TrySpend(450));
            Assert.AreEqual(400, wallet.Gold);
            Assert.IsTrue(wallet.TrySpend(400));
            Assert.AreEqual(0, wallet.Gold);
        }

        [Test]
        public void CarteiraComeca500ESomaFracoes()
        {
            Assert.AreEqual(500, new Wallet().Gold);
            var wallet = new Wallet(0);
            wallet.Add(0.5f);
            Assert.AreEqual(0, wallet.Gold);
            wallet.Add(0.5f);
            Assert.AreEqual(1, wallet.Gold);
            wallet.Add(-10f);
            Assert.AreEqual(1, wallet.Gold);
        }

        // Nível: vida +4%/nível, dano +3%/nível, recarga −10% nos níveis 3/6/9, XP 200 + 60×(n−1).

        [Test]
        public void NivelForaDe1A12EhLimitado()
        {
            Assert.AreEqual(2200f, LevelGrowth.HealthAt(2200f, 0), 0.01f);
            Assert.AreEqual(3168f, LevelGrowth.HealthAt(2200f, 13), 0.01f);
            Assert.AreEqual(1f, LevelGrowth.DamageScaleAt(1), 0.0001f);
            Assert.AreEqual(1.33f, LevelGrowth.DamageScaleAt(99), 0.0001f);
            Assert.AreEqual(12, LevelGrowth.MaxLevel);
        }

        [Test]
        public void RecargaSoCaiNosNiveis3_6_9()
        {
            Assert.AreEqual(1f, LevelGrowth.CooldownScaleAt(1), 0.0001f);
            Assert.AreEqual(0.9f, LevelGrowth.CooldownScaleAt(5), 0.0001f);
            Assert.AreEqual(0.81f, LevelGrowth.CooldownScaleAt(6), 0.0001f);
            Assert.AreEqual(0.81f, LevelGrowth.CooldownScaleAt(8), 0.0001f);
            Assert.AreEqual(0.729f, LevelGrowth.CooldownScaleAt(9), 0.0001f);
        }

        [Test]
        public void ExperienciaNosLimites()
        {
            Assert.AreEqual(0, LevelCurve.TotalXpForLevel(1));
            Assert.AreEqual(260, LevelCurve.XpToNext(2));
            Assert.AreEqual(800, LevelCurve.XpToNext(11));
            Assert.AreEqual(0, LevelCurve.XpToNext(12), "Nível 12 é o último");
            Assert.AreEqual(11, LevelCurve.LevelForTotalXp(5499));
            Assert.AreEqual(12, LevelCurve.LevelForTotalXp(5500));
        }

        [Test]
        public void ExperienciaSobeUmNivelExatoEParaNo12()
        {
            var xp = new Experience();
            Assert.AreEqual(0, xp.Add(0));
            Assert.AreEqual(0, xp.Add(-10));
            Assert.AreEqual(0, xp.Add(199));
            Assert.AreEqual(1, xp.Level);
            Assert.AreEqual(1, xp.Add(1));
            Assert.AreEqual(2, xp.Level);

            var max = new Experience();
            Assert.AreEqual(11, max.Add(100000));
            Assert.AreEqual(12, max.Level);
            Assert.AreEqual(5500, max.TotalXp);
            Assert.AreEqual(0, max.Add(10));
            Assert.AreEqual(5500, max.TotalXp);
        }

        // Tetos de itens: mov. +40%, ataque +50%, vida +70% da base, armadura 30%, especial +170%,
        // habilidades normais +80%, básico sem teto, demais até 100%.

        [Test]
        public void TetosExatamenteNoLimiteEAcima()
        {
            Assert.AreEqual(0.40f, StatCaps.Cap(StatType.MoveSpeed, 0.40f, 2000f), 0.0001f);
            Assert.AreEqual(0.40f, StatCaps.Cap(StatType.MoveSpeed, 0.41f, 2000f), 0.0001f);
            Assert.AreEqual(0.50f, StatCaps.Cap(StatType.AttackSpeed, 0.50f, 2000f), 0.0001f);
            Assert.AreEqual(0.50f, StatCaps.Cap(StatType.AttackSpeed, 0.90f, 2000f), 0.0001f);
            Assert.AreEqual(0.30f, StatCaps.Cap(StatType.MagicArmor, 0.30f, 2000f), 0.0001f);
            Assert.AreEqual(0.30f, StatCaps.Cap(StatType.MagicArmor, 0.50f, 2000f), 0.0001f);
            Assert.AreEqual(1.70f, StatCaps.Cap(StatType.SpecialDamage, 1.70f, 2000f), 0.0001f);
            Assert.AreEqual(0.80f, StatCaps.Cap(StatType.AbilityDamage, 0.80f, 2000f), 0.0001f);
            Assert.AreEqual(0.80f, StatCaps.Cap(StatType.AbilityDamage, 1.00f, 2000f), 0.0001f);
            Assert.AreEqual(1.00f, StatCaps.Cap(StatType.CritChance, 1.00f, 2000f), 0.0001f);
            Assert.AreEqual(1.00f, StatCaps.Cap(StatType.AntiHeal, 1.20f, 2000f), 0.0001f);
            Assert.AreEqual(1400f, StatCaps.Cap(StatType.MaxHealth, 1400f, 2000f), 0.01f);
            Assert.AreEqual(1400f, StatCaps.Cap(StatType.MaxHealth, 1400.5f, 2000f), 0.01f);
        }

        [Test]
        public void TetoDeVidaUsaAVidaDaClasseNoNivelAtual()
        {
            float baseNivel12 = LevelGrowth.HealthAt(2200f, 12);
            Assert.AreEqual(2217.6f, StatCaps.Cap(StatType.MaxHealth, 9999f, baseNivel12), 0.01f);
        }

        [Test]
        public void DanoEPoderMagicoNaoTemTetoMasNaoFicamNegativos()
        {
            Assert.AreEqual(5000f, StatCaps.Cap(StatType.Damage, 5000f, 2000f), 0.01f);
            Assert.AreEqual(900f, StatCaps.Cap(StatType.MagicPower, 900f, 2000f), 0.01f);
            Assert.AreEqual(0f, StatCaps.Cap(StatType.Damage, -10f, 2000f), 0.0001f);
            Assert.AreEqual(0f, StatCaps.Cap(StatType.MoveSpeed, -0.2f, 2000f), 0.0001f);
        }

        [Test]
        public void TetosAplicadosNaSomaDosItens()
        {
            var soma = new StatBlock();
            soma.Set(StatType.MoveSpeed, 0.6f);
            soma.Set(StatType.Damage, 300f);
            soma.Set(StatType.MaxHealth, 2000f);
            var capped = StatCaps.ApplyToItemBonus(soma, 1600f);
            Assert.AreEqual(0.40f, capped.Get(StatType.MoveSpeed), 0.0001f);
            Assert.AreEqual(300f, capped.Get(StatType.Damage), 0.01f);
            Assert.AreEqual(1120f, capped.Get(StatType.MaxHealth), 0.01f);
        }

        [Test]
        public void ArmaduraAcimaDe30PorCentoNaoReduzMais()
        {
            var target = new StatBlock();
            target.Set(StatType.PhysicalArmor, 0.50f);
            var request = DamageRequest.Create(100f, DamageType.Physical, DamageKind.Ability);
            Assert.AreEqual(70f, DamageCalculator.Compute(new StatBlock(), target, 2000f, request, 1.0).Damage, 0.01f);

            var verdadeiro = DamageRequest.Create(100f, DamageType.True, DamageKind.Ability);
            Assert.AreEqual(100f, DamageCalculator.Compute(new StatBlock(), target, 2000f, verdadeiro, 1.0).Damage, 0.01f);
        }

        // Especial: teto de 85% da vida máxima no epicentro, caindo até 40% disso na borda.

        [Test]
        public void EspecialExatamenteNoTetoEAbaixoDele()
        {
            Assert.AreEqual(0.85f, DamageCalculator.SpecialCapOfMaxHealth, 0.0001f);
            var noTeto = DamageRequest.Create(1700f, DamageType.True, DamageKind.Special);
            Assert.AreEqual(1700f, DamageCalculator.Compute(null, null, 2000f, noTeto, 1.0).Damage, 0.01f);
            var abaixo = DamageRequest.Create(1000f, DamageType.True, DamageKind.Special);
            Assert.AreEqual(1000f, DamageCalculator.Compute(null, null, 2000f, abaixo, 1.0).Damage, 0.01f);
            var acima = DamageRequest.Create(1701f, DamageType.True, DamageKind.Special);
            Assert.AreEqual(1700f, DamageCalculator.Compute(null, null, 2000f, acima, 1.0).Damage, 0.01f);
        }

        [Test]
        public void TetoDaEspecialEsgotadoNaoCausaMaisDano()
        {
            var request = DamageRequest.Create(500f, DamageType.True, DamageKind.Special);
            request.SpecialCapUsed = 1700f;
            Assert.AreEqual(0f, DamageCalculator.Compute(null, null, 2000f, request, 1.0).Damage, 0.01f);
        }

        [Test]
        public void QuedaDaEspecialNoRaioCentralENaBordaExata()
        {
            Assert.AreEqual(0.4f, SpecialFalloff.EdgeMultiplier, 0.0001f);
            Assert.AreEqual(1f, SpecialFalloff.Multiplier(0f, 4f), 0.0001f);
            Assert.AreEqual(1f, SpecialFalloff.Multiplier(1f, 4f), 0.0001f);
            Assert.AreEqual(0.4f, SpecialFalloff.Multiplier(4f, 4f), 0.0001f);
        }

        // Inventário: 7 espaços (3 normais, 1 movimentação, 1 equipamento, 2 especiais), máx. 1 mítico.

        [Test]
        public void SeteEspacosDistribuidosPorTipo()
        {
            Assert.AreEqual(3, Inventory.Capacity(SlotType.Normal));
            Assert.AreEqual(1, Inventory.Capacity(SlotType.Movimentacao));
            Assert.AreEqual(1, Inventory.Capacity(SlotType.Equipamento));
            Assert.AreEqual(2, Inventory.Capacity(SlotType.Raro));
            Assert.AreEqual(7, Inventory.Capacity(SlotType.Normal) + Inventory.Capacity(SlotType.Movimentacao) +
                               Inventory.Capacity(SlotType.Equipamento) + Inventory.Capacity(SlotType.Raro));
            Assert.AreEqual(1, Inventory.MaxMythics);
        }

        [Test]
        public void QuartoItemNormalNaoCabe()
        {
            var inv = new Inventory(ChampionClass.Berserker);
            Assert.AreEqual(AddResult.Added, inv.Add(Item("n1", SlotType.Normal, Rarity.Comum), 400));
            Assert.AreEqual(AddResult.Added, inv.Add(Item("n2", SlotType.Normal, Rarity.Comum), 400));
            Assert.AreEqual(AddResult.Added, inv.Add(Item("n3", SlotType.Normal, Rarity.Comum), 400));
            Assert.AreEqual(AddResult.NoFreeSlot, inv.Add(Item("n4", SlotType.Normal, Rarity.Comum), 400));
            Assert.AreEqual(3, inv.Items.Count);
        }

        [Test]
        public void SoUmItemDeMovimentacaoEUmDeEquipamento()
        {
            var inv = new Inventory(ChampionClass.Assassino);
            Assert.AreEqual(AddResult.Added, inv.Add(Item("m1", SlotType.Movimentacao, Rarity.Comum), 300));
            Assert.AreEqual(AddResult.NoFreeSlot, inv.CanAdd(Item("m2", SlotType.Movimentacao, Rarity.Comum)));
            Assert.AreEqual(AddResult.Added, inv.Add(Item("e1", SlotType.Equipamento, Rarity.Epico), 900));
            Assert.AreEqual(AddResult.NoFreeSlot, inv.CanAdd(Item("e2", SlotType.Equipamento, Rarity.Epico)));
        }

        [Test]
        public void DoisRarosOcupamOsEspacosEspeciais()
        {
            var inv = new Inventory(ChampionClass.Mago);
            inv.Add(Item("r1", SlotType.Raro, Rarity.Raro), 3000);
            inv.Add(Item("r2", SlotType.Raro, Rarity.Raro), 3000);
            Assert.AreEqual(AddResult.NoFreeSlot, inv.CanAdd(Item("m", SlotType.Raro, Rarity.Mitico)));
            Assert.AreEqual(0, inv.MythicCount());
        }

        [Test]
        public void MiticoSemClasseServeParaQualquerUm()
        {
            var inv = new Inventory(ChampionClass.Assassino);
            Assert.AreEqual(AddResult.Added, inv.Add(Item("m", SlotType.Raro, Rarity.Mitico), 4000));
            Assert.AreEqual(1, inv.MythicCount());
        }

        [Test]
        public void RecompraNoNivelMaximoNaoMudaNada()
        {
            var inv = new Inventory(ChampionClass.Berserker);
            var item = Item("a", SlotType.Normal, Rarity.Comum);
            inv.Add(item, 400);
            inv.Add(item, 200);
            inv.Add(item, 200);
            Assert.AreEqual(3, inv.Find("a").Level);
            Assert.AreEqual(AddResult.MaxLevel, inv.Add(item, 200));
            Assert.AreEqual(3, inv.Find("a").Level);
            Assert.AreEqual(800, inv.Find("a").GoldInvested);
            Assert.AreEqual(1.5f, inv.Find("a").StatMultiplier, 0.0001f);
        }

        [Test]
        public void ConsumiveisAte3EUsoSemEstoqueFalha()
        {
            var inv = new Inventory(ChampionClass.Mago);
            Assert.IsFalse(inv.UseConsumable());
            var pocao = Item("p", SlotType.Consumivel, Rarity.Comum);
            for (int i = 0; i < 3; i++) Assert.AreEqual(AddResult.Added, inv.Add(pocao, 50));
            Assert.AreEqual(AddResult.NoFreeSlot, inv.Add(pocao, 50));
            Assert.AreEqual(3, inv.Consumables);
            Assert.AreEqual(1000, inv.PriceFor(pocao), "Consumível sempre cobra o preço cheio, sem desconto de recompra");
            Assert.IsTrue(inv.UseConsumable());
            Assert.AreEqual(2, inv.Consumables);
        }

        [Test]
        public void VenderItemQueNaoTemDevolveZero()
        {
            Assert.AreEqual(0, new Inventory(ChampionClass.Mago).Sell("nada"));
        }

        private static ItemDefinition Item(string id, SlotType slot, Rarity rarity)
        {
            return new ItemDefinition { Id = id, Name = id, Slot = slot, Rarity = rarity, Price = 1000 };
        }
    }
}
