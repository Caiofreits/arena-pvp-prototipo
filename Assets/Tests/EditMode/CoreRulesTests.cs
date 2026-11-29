using Arena.Core;
using NUnit.Framework;

namespace Arena.Core.Tests
{
    /// <summary>Confere que as regras do GDD estão como decidido. Rode em Window > General > Test Runner.</summary>
    public class CoreRulesTests
    {
        [Test]
        public void VidaCresceDeFormaGradual()
        {
            Assert.AreEqual(2200f, LevelGrowth.HealthAt(2200f, 1), 0.01f);
            Assert.AreEqual(3168f, LevelGrowth.HealthAt(2200f, 12), 0.01f);
            Assert.AreEqual(2016f, LevelGrowth.HealthAt(1400f, 12), 0.01f);
        }

        [Test]
        public void DanoCresce3PorCentoPorNivel()
        {
            Assert.AreEqual(1.33f, LevelGrowth.DamageScaleAt(12), 0.001f);
            Assert.AreEqual(120f, 90f * LevelGrowth.DamageScaleAt(12), 0.5f);
        }

        [Test]
        public void RecargaCaiNosNiveis3_6_9()
        {
            Assert.AreEqual(1f, LevelGrowth.CooldownScaleAt(2), 0.0001f);
            Assert.AreEqual(0.9f, LevelGrowth.CooldownScaleAt(3), 0.0001f);
            Assert.AreEqual(0.729f, LevelGrowth.CooldownScaleAt(12), 0.0001f);
        }

        [Test]
        public void CurvaDeExperiencia()
        {
            Assert.AreEqual(200, LevelCurve.XpToNext(1));
            Assert.AreEqual(780, LevelCurve.TotalXpForLevel(4));
            Assert.AreEqual(5500, LevelCurve.TotalXpForLevel(12));
            var xp = new Experience();
            Assert.AreEqual(3, xp.Add(780));
            Assert.AreEqual(4, xp.Level);
        }

        [Test]
        public void GoldCresceComOTempo()
        {
            Assert.AreEqual(1.0f, GoldRules.Multiplier(100f));
            Assert.AreEqual(1.3f, GoldRules.Multiplier(300f));
            Assert.AreEqual(1.6f, GoldRules.Multiplier(600f));
            Assert.AreEqual(190, GoldRules.KillGold(4));
        }

        [Test]
        public void TetosDosItens()
        {
            Assert.AreEqual(0.40f, StatCaps.Cap(StatType.MoveSpeed, 0.9f, 2000f), 0.0001f);
            Assert.AreEqual(0.30f, StatCaps.Cap(StatType.PhysicalArmor, 0.5f, 2000f), 0.0001f);
            Assert.AreEqual(1400f, StatCaps.Cap(StatType.MaxHealth, 5000f, 2000f), 0.01f);
            Assert.AreEqual(1.70f, StatCaps.Cap(StatType.SpecialDamage, 3f, 2000f), 0.0001f);
            Assert.AreEqual(500f, StatCaps.Cap(StatType.Damage, 500f, 2000f), 0.0001f);
            Assert.AreEqual(1.00f, StatCaps.Cap(StatType.Lifesteal, 1.4f, 2000f), 0.0001f);
        }

        [Test]
        public void EspecialNuncaPassaDe85PorCentoDaVida()
        {
            var request = DamageRequest.Create(99999f, DamageType.Magic, DamageKind.Special);
            var result = DamageCalculator.Compute(new StatBlock(), new StatBlock(), 2000f, request, 1.0);
            Assert.AreEqual(1700f, result.Damage, 0.01f);

            request.Falloff = SpecialFalloff.Multiplier(4f, 4f);
            result = DamageCalculator.Compute(new StatBlock(), new StatBlock(), 2000f, request, 1.0);
            Assert.AreEqual(680f, result.Damage, 0.01f, "Na borda: 40% do teto");
        }

        [Test]
        public void TetoDaEspecialValePorLancamento()
        {
            var request = DamageRequest.Create(1000f, DamageType.True, DamageKind.Special);
            request.SpecialCapUsed = 1500f;
            var result = DamageCalculator.Compute(new StatBlock(), new StatBlock(), 2000f, request, 1.0);
            Assert.AreEqual(200f, result.Damage, 0.01f);
        }

        [Test]
        public void QuedaDeDanoDasEspeciais()
        {
            Assert.AreEqual(1f, SpecialFalloff.Multiplier(0.5f, 4f), 0.0001f);
            Assert.AreEqual(0.7f, SpecialFalloff.Multiplier(2.5f, 4f), 0.0001f);
            Assert.AreEqual(0.4f, SpecialFalloff.Multiplier(4f, 4f), 0.0001f);
            Assert.AreEqual(0f, SpecialFalloff.Multiplier(4.1f, 4f), 0.0001f);
        }

        [Test]
        public void ArmaduraEPenetracao()
        {
            var attacker = new StatBlock();
            var target = new StatBlock();
            target.Set(StatType.PhysicalArmor, 0.30f);
            var request = DamageRequest.Create(100f, DamageType.Physical, DamageKind.Ability);
            Assert.AreEqual(70f, DamageCalculator.Compute(attacker, target, 2000f, request, 1.0).Damage, 0.01f);
            attacker.Set(StatType.PhysicalPenetration, 0.5f);
            Assert.AreEqual(85f, DamageCalculator.Compute(attacker, target, 2000f, request, 1.0).Damage, 0.01f);
        }

        [Test]
        public void CriticoESangramento()
        {
            var attacker = new StatBlock();
            attacker.Set(StatType.CritChance, 0.5f);
            attacker.Set(StatType.Bleed, 0.2f);
            var request = DamageRequest.Create(100f, DamageType.True, DamageKind.BasicAttack);
            var crit = DamageCalculator.Compute(attacker, new StatBlock(), 2000f, request, 0.1);
            Assert.IsTrue(crit.Crit);
            Assert.AreEqual(175f, crit.Damage, 0.01f);
            Assert.AreEqual(35f, crit.BleedTotal, 0.01f);
            var normal = DamageCalculator.Compute(attacker, new StatBlock(), 2000f, request, 0.9);
            Assert.IsFalse(normal.Crit);
        }

        [Test]
        public void InventarioRespeitaEspacos()
        {
            var inv = new Inventory(ChampionClass.Mago);
            var raro1 = Item("r1", SlotType.Raro, Rarity.Raro);
            var raro2 = Item("r2", SlotType.Raro, Rarity.Raro);
            var mitico1 = Item("m1", SlotType.Raro, Rarity.Mitico, ChampionClass.Mago);
            var mitico2 = Item("m2", SlotType.Raro, Rarity.Mitico, ChampionClass.Mago);
            var outraClasse = Item("m3", SlotType.Raro, Rarity.Mitico, ChampionClass.Berserker);

            Assert.AreEqual(AddResult.WrongClass, inv.CanAdd(outraClasse));
            Assert.AreEqual(AddResult.Added, inv.Add(mitico1, 4000));
            Assert.AreEqual(AddResult.MythicLimit, inv.CanAdd(mitico2), "No máximo 1 mítico");
            Assert.AreEqual(AddResult.Added, inv.Add(raro1, 3000));
            Assert.AreEqual(AddResult.NoFreeSlot, inv.CanAdd(raro2), "1 raro + 1 mítico ocupam os 2 espaços");

            var inv2 = new Inventory(ChampionClass.Mago);
            inv2.Add(raro1, 3000);
            Assert.AreEqual(AddResult.Added, inv2.Add(raro2, 3000), "2 raros se a build pedir");
        }

        [Test]
        public void RecompraMelhoraAteNivel3()
        {
            var inv = new Inventory(ChampionClass.Berserker);
            var item = Item("a", SlotType.Normal, Rarity.Comum);
            item.Price = 400;
            item.Stats.Add(new StatEntry(StatType.Damage, 20f));
            inv.Add(item, 400);
            Assert.AreEqual(200, inv.PriceFor(item));
            Assert.AreEqual(AddResult.Upgraded, inv.Add(item, 200));
            Assert.AreEqual(AddResult.Upgraded, inv.Add(item, 200));
            Assert.AreEqual(AddResult.MaxLevel, inv.CanAdd(item));
            Assert.AreEqual(30f, inv.SumStats().Get(StatType.Damage), 0.01f);
            Assert.AreEqual(480, inv.Sell("a"));
        }

        [Test]
        public void CompraComRisco()
        {
            var item = Item("r", SlotType.Raro, Rarity.Raro);
            var order = new PurchaseOrder(item, 1, 3000);
            Assert.AreEqual(3f, order.Duration);
            order.Tick(1f);
            order.OnBuyerDied();
            Assert.AreEqual(PurchaseState.Claimable, order.State);

            var enemyInventory = new Inventory(ChampionClass.Assassino);
            Assert.IsTrue(order.TryClaim(2, enemyInventory));
            Assert.AreEqual(1, enemyInventory.Items.Count);

            var expired = new PurchaseOrder(item, 1, 3000);
            expired.OnBuyerDied();
            expired.Tick(ShopRules.ClaimWindowSeconds + 0.1f);
            Assert.AreEqual(PurchaseState.Expired, expired.State);
        }

        [Test]
        public void LojasVendemConformeOTipo()
        {
            var raro = Item("r", SlotType.Raro, Rarity.Raro);
            var mitico = Item("m", SlotType.Raro, Rarity.Mitico);
            Assert.IsTrue(ShopRules.Sells(ShopKind.Comum, raro, 10f));
            Assert.IsFalse(ShopRules.Sells(ShopKind.Comum, mitico, 999f));
            Assert.IsFalse(ShopRules.Sells(ShopKind.Mitica, mitico, 300f));
            Assert.IsTrue(ShopRules.Sells(ShopKind.Mitica, mitico, 360f));
            Assert.IsTrue(ShopRules.Sells(ShopKind.Mitica, raro, 0f));
        }

        [Test]
        public void VitoriaPorAbatesTempoEMorteSubita()
        {
            var match = new MatchState(new MatchRules { KillTarget = 2, DurationSeconds = 10f });
            match.RegisterKill(0);
            match.RegisterKill(0);
            Assert.AreEqual(MatchPhase.Ended, match.Phase);
            Assert.AreEqual(0, match.Winner);

            var tied = new MatchState(new MatchRules { KillTarget = 10, DurationSeconds = 10f });
            tied.Tick(11f);
            Assert.AreEqual(MatchPhase.SuddenDeath, tied.Phase);
            tied.RegisterKill(1);
            Assert.AreEqual(1, tied.Winner);

            var draw = new MatchState(new MatchRules { DurationSeconds = 1f, SuddenDeathSeconds = 1f });
            draw.Tick(1.5f);
            draw.Tick(1.5f);
            Assert.AreEqual(MatchState.Draw, draw.Winner);
        }

        [Test]
        public void RenascimentoVariavel()
        {
            var rules = new MatchRules();
            Assert.AreEqual(5f, rules.RespawnSeconds(0f), 0.001f, "Começo da partida");
            Assert.AreEqual(7f, rules.RespawnSeconds(300f), 0.001f, "Metade do tempo normal");
            Assert.AreEqual(9f, rules.RespawnSeconds(600f), 0.001f, "Fim do tempo normal");
        }

        [Test]
        public void PontuacaoDeDestaque()
        {
            Assert.AreEqual(35.5f, MvpScore.Compute(10, 3, 10000f, 9), 0.001f);
            Assert.AreEqual(17.5f, MvpScore.Compute(5, 3, 9000f, 11), 0.001f);
        }

        private static ItemDefinition Item(string id, SlotType slot, Rarity rarity, ChampionClass? cls = null)
        {
            return new ItemDefinition { Id = id, Name = id, Slot = slot, Rarity = rarity, Price = 1000, ClassRestriction = cls };
        }

        [Test]
        public void VisaoRespeitaParedesArbustosETerrenoAlto()
        {
            var aberto = new VisionQuery { Distance = 8f };
            Assert.IsTrue(VisionRules.CanSee(aberto));
            Assert.IsFalse(VisionRules.CanSee(new VisionQuery { Distance = VisionRules.Radius + 0.1f }));
            Assert.IsFalse(VisionRules.CanSee(new VisionQuery { Distance = 5f, LineBlocked = true }));

            // Arbusto só esconde quem tem furtividade, e não de perto nem de quem está no mesmo arbusto.
            Assert.IsTrue(VisionRules.CanSee(new VisionQuery { Distance = 6f, TargetInBush = true }));
            Assert.IsFalse(VisionRules.CanSee(new VisionQuery { Distance = 6f, TargetInBush = true, TargetStealthy = true }));
            Assert.IsTrue(VisionRules.CanSee(new VisionQuery { Distance = 2f, TargetInBush = true, TargetStealthy = true }));
            Assert.IsTrue(VisionRules.CanSee(new VisionQuery { Distance = 6f, TargetInBush = true, TargetStealthy = true, SameBush = true }));

            // De baixo não se vê quem está no platô, a não ser bem de perto; de cima se vê normalmente.
            Assert.IsFalse(VisionRules.CanSee(new VisionQuery { Distance = 6f, HeightAboveViewer = 0.9f }));
            Assert.IsTrue(VisionRules.CanSee(new VisionQuery { Distance = 2.5f, HeightAboveViewer = 0.9f }));
            Assert.IsTrue(VisionRules.CanSee(new VisionQuery { Distance = 6f, HeightAboveViewer = -0.9f }));
        }

        [Test]
        public void GoldViraExatamenteNos4ENos8Minutos()
        {
            Assert.AreEqual(1.0f, GoldRules.Multiplier(0f), 0.0001f);
            Assert.AreEqual(1.0f, GoldRules.Multiplier(239.9f), 0.0001f);
            Assert.AreEqual(1.3f, GoldRules.Multiplier(240f), 0.0001f, "4 min já é 1,3x");
            Assert.AreEqual(1.3f, GoldRules.Multiplier(479.9f), 0.0001f);
            Assert.AreEqual(1.6f, GoldRules.Multiplier(480f), 0.0001f, "8 min já é 1,6x");
            Assert.AreEqual(130, GoldRules.Apply(100f, 240f));
            Assert.AreEqual(240, GoldRules.Apply(150f, 480f));
        }

        [Test]
        public void NumerosDeGoldDoGdd()
        {
            Assert.AreEqual(500, GoldRules.StartingGold);
            Assert.AreEqual(3f, GoldRules.PassivePerSecond, 0.0001f);
            Assert.AreEqual(100, GoldRules.KillXp);
            Assert.AreEqual(0.5f, GoldRules.AssistShare, 0.0001f);
            Assert.AreEqual(160, GoldRules.KillGold(1));
            Assert.AreEqual(270, GoldRules.KillGold(12));
        }

        [Test]
        public void CarteiraNaoGastaSemGold()
        {
            Assert.AreEqual(500, new Wallet().Gold);

            var vazia = new Wallet(0);
            Assert.IsFalse(vazia.CanAfford(1));
            Assert.IsFalse(vazia.TrySpend(1));
            Assert.IsTrue(vazia.TrySpend(0));
            Assert.IsFalse(vazia.TrySpend(-5), "Preço negativo não dá gold");
            vazia.Add(-10f);
            Assert.AreEqual(0, vazia.Gold);

            // Renda passiva fracionada soma certo: 1,5 + 1,5 = 3.
            vazia.Add(1.5f);
            Assert.AreEqual(1, vazia.Gold);
            vazia.Add(1.5f);
            Assert.AreEqual(3, vazia.Gold);
            Assert.IsTrue(vazia.CanAfford(3));
            Assert.IsTrue(vazia.TrySpend(3), "Gasta com o valor exato");
            Assert.AreEqual(0, vazia.Gold);
        }

        [Test]
        public void NivelFicaEntre1E12()
        {
            Assert.AreEqual(12, LevelGrowth.MaxLevel);
            Assert.AreEqual(0.15f, LevelGrowth.LevelUpHealFraction, 0.0001f);
            Assert.AreEqual(4, LevelGrowth.SpecialUnlockLevel);
            Assert.AreEqual(2200f, LevelGrowth.HealthAt(2200f, 0), 0.01f);
            Assert.AreEqual(3168f, LevelGrowth.HealthAt(2200f, 13), 0.01f);
            Assert.AreEqual(1f, LevelGrowth.DamageScaleAt(1), 0.0001f);
            Assert.AreEqual(1.33f, LevelGrowth.DamageScaleAt(20), 0.0001f);
            Assert.AreEqual(0.9f, LevelGrowth.CooldownScaleAt(5), 0.0001f);
            Assert.AreEqual(0.81f, LevelGrowth.CooldownScaleAt(6), 0.0001f);
            Assert.AreEqual(0.729f, LevelGrowth.CooldownScaleAt(9), 0.0001f);
        }

        [Test]
        public void ExperienciaParaNoNivel12()
        {
            Assert.AreEqual(800, LevelCurve.XpToNext(11));
            Assert.AreEqual(0, LevelCurve.XpToNext(12));

            var xp = new Experience();
            Assert.AreEqual(0, xp.Add(0));
            Assert.AreEqual(0, xp.Add(-50));
            Assert.AreEqual(11, xp.Add(10000));
            Assert.AreEqual(12, xp.Level);
            Assert.AreEqual(5500, xp.TotalXp, "Sobra além do 12 é descartada");
            Assert.AreEqual(0, xp.Add(100));
        }

        [Test]
        public void TetosExatamenteNoLimiteEAcima()
        {
            Assert.AreEqual(0.40f, StatCaps.Cap(StatType.MoveSpeed, 0.40f, 2000f), 0.0001f);
            Assert.AreEqual(0.50f, StatCaps.Cap(StatType.AttackSpeed, 0.50f, 2000f), 0.0001f);
            Assert.AreEqual(0.50f, StatCaps.Cap(StatType.AttackSpeed, 0.60f, 2000f), 0.0001f);
            Assert.AreEqual(0.80f, StatCaps.Cap(StatType.AbilityDamage, 1.0f, 2000f), 0.0001f);
            Assert.AreEqual(0.30f, StatCaps.Cap(StatType.MagicArmor, 0.31f, 2000f), 0.0001f);
            Assert.AreEqual(1400f, StatCaps.Cap(StatType.MaxHealth, 1400f, 2000f), 0.01f, "70% da vida da classe");
            Assert.AreEqual(0f, StatCaps.Cap(StatType.MoveSpeed, -0.1f, 2000f), 0.0001f);
            Assert.AreEqual(0f, StatCaps.Cap(StatType.Damage, -5f, 2000f), 0.0001f);
        }

        [Test]
        public void EntregaDaCompraComRiscoPorRaridade()
        {
            Assert.AreEqual(1f, ShopRules.DeliverySeconds(Rarity.Comum), 0.0001f);
            Assert.AreEqual(1.5f, ShopRules.DeliverySeconds(Rarity.Incomum), 0.0001f);
            Assert.AreEqual(2f, ShopRules.DeliverySeconds(Rarity.Epico), 0.0001f);
            Assert.AreEqual(3f, ShopRules.DeliverySeconds(Rarity.Raro), 0.0001f);
            Assert.AreEqual(4f, ShopRules.DeliverySeconds(Rarity.Mitico), 0.0001f);
            Assert.AreEqual(20f, ShopRules.ClaimWindowSeconds, 0.0001f);
            Assert.AreEqual(360f, ShopRules.MythicOpensAtSeconds, 0.0001f);
            Assert.IsFalse(ShopRules.Sells(ShopKind.Mitica, Item("m", SlotType.Raro, Rarity.Mitico), 359.9f));
        }

        [Test]
        public void PartidaPadraoDoPrototipo()
        {
            var rules = MatchRules.Prototype1v1();
            Assert.AreEqual(600f, rules.DurationSeconds, 0.001f);
            Assert.AreEqual(10, rules.KillTarget);
            Assert.AreEqual(120f, rules.SuddenDeathSeconds, 0.001f);
            Assert.AreEqual(3f, rules.SpawnProtectionSeconds, 0.001f);
            Assert.AreEqual(5f, rules.RespawnSeconds(0f), 0.001f);
            Assert.AreEqual(9f, rules.RespawnSeconds(720f), 0.001f, "Morte súbita fica em 9 s");
        }
    }
}
