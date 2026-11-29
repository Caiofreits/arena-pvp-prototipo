using Arena.Core;
using NUnit.Framework;

namespace Arena.Core.Tests
{
    /// <summary>
    /// Inventário de 7 espaços (3 normais, 1 movimentação, 1 equipamento, 2 raros/míticos), no máximo 1 mítico,
    /// recompra até o nível 3 (+25% por nível, 50% do preço), venda por 60%, tetos de atributos e compra com risco.
    /// </summary>
    public class InventoryShopRulesTests
    {
        private static ItemDefinition Item(string id, SlotType slot, Rarity rarity, int price = 1000, ChampionClass? cls = null)
        {
            return new ItemDefinition { Id = id, Name = id, Slot = slot, Rarity = rarity, Price = price, ClassRestriction = cls };
        }

        // ---------- Inventário ----------

        [Test]
        public void ConstantesDoInventarioDoGdd()
        {
            Assert.AreEqual(3, Inventory.MaxItemLevel);
            Assert.AreEqual(0.25f, Inventory.UpgradeBonusPerLevel, 0.0001f);
            Assert.AreEqual(0.5f, Inventory.UpgradeCostFraction, 0.0001f);
            Assert.AreEqual(0.6f, Inventory.SellFraction, 0.0001f);
            Assert.AreEqual(1, Inventory.MaxMythics);
            Assert.AreEqual(3, Inventory.MaxConsumables, "Frasco de Seiva: máximo de 3");
        }

        [Test]
        public void SeteEspacosDeItem()
        {
            Assert.AreEqual(3, Inventory.Capacity(SlotType.Normal));
            Assert.AreEqual(1, Inventory.Capacity(SlotType.Movimentacao));
            Assert.AreEqual(1, Inventory.Capacity(SlotType.Equipamento));
            Assert.AreEqual(2, Inventory.Capacity(SlotType.Raro));
            Assert.AreEqual(7, Inventory.Capacity(SlotType.Normal) + Inventory.Capacity(SlotType.Movimentacao) +
                               Inventory.Capacity(SlotType.Equipamento) + Inventory.Capacity(SlotType.Raro));
        }

        [Test]
        public void EspacoCheioRecusaItemNovo()
        {
            var inv = new Inventory(ChampionClass.Berserker);
            Assert.AreEqual(AddResult.Added, inv.Add(Item("n1", SlotType.Normal, Rarity.Comum), 400));
            Assert.AreEqual(AddResult.Added, inv.Add(Item("n2", SlotType.Normal, Rarity.Comum), 400));
            Assert.AreEqual(AddResult.Added, inv.Add(Item("n3", SlotType.Normal, Rarity.Comum), 400));
            Assert.AreEqual(AddResult.NoFreeSlot, inv.Add(Item("n4", SlotType.Normal, Rarity.Comum), 400));
            Assert.AreEqual(3, inv.Items.Count, "Item recusado não entra");

            Assert.AreEqual(AddResult.Added, inv.Add(Item("b1", SlotType.Movimentacao, Rarity.Comum), 500));
            Assert.AreEqual(AddResult.NoFreeSlot, inv.CanAdd(Item("b2", SlotType.Movimentacao, Rarity.Comum)));
            Assert.AreEqual(AddResult.Added, inv.Add(Item("e1", SlotType.Equipamento, Rarity.Epico), 1800));
            Assert.AreEqual(AddResult.NoFreeSlot, inv.CanAdd(Item("e2", SlotType.Equipamento, Rarity.Epico)));
        }

        [Test]
        public void RecompraNaoPrecisaDeEspacoLivre()
        {
            var inv = new Inventory(ChampionClass.Berserker);
            var n1 = Item("n1", SlotType.Normal, Rarity.Comum, 400);
            inv.Add(n1, 400);
            inv.Add(Item("n2", SlotType.Normal, Rarity.Comum), 400);
            inv.Add(Item("n3", SlotType.Normal, Rarity.Comum), 400);
            Assert.AreEqual(AddResult.Upgraded, inv.Add(n1, 200), "Melhora no mesmo espaço");
            Assert.AreEqual(3, inv.Items.Count);
            Assert.AreEqual(2, inv.Find("n1").Level);
        }

        [Test]
        public void ItemNoNivelMaximoNaoMudaAoRecomprar()
        {
            var inv = new Inventory(ChampionClass.Berserker);
            var item = Item("a", SlotType.Normal, Rarity.Comum, 400);
            inv.Add(item, 400);
            inv.Add(item, 200);
            inv.Add(item, 200);
            Assert.AreEqual(AddResult.MaxLevel, inv.Add(item, 200));
            Assert.AreEqual(3, inv.Find("a").Level);
            Assert.AreEqual(800, inv.Find("a").GoldInvested, "Recompra recusada não soma gold investido");
        }

        [Test]
        public void MiticoDeOutraClasseEhRecusadoAntesDeQualquerOutraRegra()
        {
            var inv = new Inventory(ChampionClass.Assassino);
            inv.Add(Item("r1", SlotType.Raro, Rarity.Raro), 3200);
            inv.Add(Item("r2", SlotType.Raro, Rarity.Raro), 3200);
            var deMago = Item("m", SlotType.Raro, Rarity.Mitico, 4400, ChampionClass.Mago);
            Assert.AreEqual(AddResult.WrongClass, inv.CanAdd(deMago));
            Assert.AreEqual(AddResult.WrongClass, inv.Add(deMago, 4400));
            Assert.AreEqual(2, inv.Items.Count);
        }

        [Test]
        public void MiticoComDoisRarosNaoTemEspaco()
        {
            var inv = new Inventory(ChampionClass.Mago);
            inv.Add(Item("r1", SlotType.Raro, Rarity.Raro), 3200);
            inv.Add(Item("r2", SlotType.Raro, Rarity.Raro), 3200);
            Assert.AreEqual(AddResult.NoFreeSlot, inv.CanAdd(Item("m", SlotType.Raro, Rarity.Mitico, 4400, ChampionClass.Mago)));
        }

        [Test]
        public void SegundoMiticoRecusadoAteVenderOPrimeiro()
        {
            var inv = new Inventory(ChampionClass.Mago);
            var m1 = Item("m1", SlotType.Raro, Rarity.Mitico, 4400, ChampionClass.Mago);
            var m2 = Item("m2", SlotType.Raro, Rarity.Mitico, 4300);
            inv.Add(m1, 4400);
            Assert.AreEqual(AddResult.MythicLimit, inv.Add(m2, 4300));
            Assert.AreEqual(1, inv.MythicCount());
            Assert.AreEqual(2640, inv.Sell("m1"), "60% de 4.400");
            Assert.AreEqual(0, inv.MythicCount());
            Assert.AreEqual(AddResult.Added, inv.Add(m2, 4300), "Mítico sem restrição de classe serve para todos");
        }

        [Test]
        public void ConsumiveisNaoOcupamEspacoDeItemEVaoAte3()
        {
            var inv = new Inventory(ChampionClass.Mago);
            var frasco = Item("frasco", SlotType.Consumivel, Rarity.Comum, 50);
            Assert.AreEqual(AddResult.Added, inv.Add(frasco, 50));
            Assert.AreEqual(AddResult.Added, inv.Add(frasco, 50));
            Assert.AreEqual(AddResult.Added, inv.Add(frasco, 50));
            Assert.AreEqual(AddResult.NoFreeSlot, inv.Add(frasco, 50), "Máximo de 3");
            Assert.AreEqual(3, inv.Consumables);
            Assert.AreEqual(3, inv.CountIn(SlotType.Consumivel));
            Assert.AreEqual(0, inv.Items.Count);
            Assert.AreEqual(50, inv.PriceFor(frasco), "Consumível não tem preço de recompra");
        }

        [Test]
        public void UsarConsumivelSemTerFalha()
        {
            var inv = new Inventory(ChampionClass.Mago);
            Assert.IsFalse(inv.UseConsumable());
            inv.Add(Item("frasco", SlotType.Consumivel, Rarity.Comum, 50), 50);
            Assert.IsTrue(inv.UseConsumable());
            Assert.AreEqual(0, inv.Consumables);
            Assert.IsFalse(inv.UseConsumable());
        }

        [Test]
        public void PrecoDeRecompraEhMetadeDoOriginal()
        {
            var inv = new Inventory(ChampionClass.Berserker);
            var mitico = Item("m", SlotType.Raro, Rarity.Mitico, 4300, ChampionClass.Berserker);
            Assert.AreEqual(4300, inv.PriceFor(mitico), "Item novo: preço cheio");
            inv.Add(mitico, 4300);
            Assert.AreEqual(2150, inv.PriceFor(mitico));
        }

        [Test]
        public void VendaDevolve60PorCentoDoInvestidoELiberaOEspaco()
        {
            var inv = new Inventory(ChampionClass.Berserker);
            var item = Item("a", SlotType.Normal, Rarity.Comum, 450);
            Assert.AreEqual(0, inv.Sell("a"), "Vender o que não tem devolve 0");
            inv.Add(item, 450);
            Assert.AreEqual(270, inv.Sell("a"));
            Assert.IsNull(inv.Find("a"));
            Assert.AreEqual(0, inv.CountIn(SlotType.Normal));
            Assert.AreEqual(AddResult.Added, inv.CanAdd(item), "Depois de vender, comprar de novo é item novo");
            Assert.AreEqual(450, inv.PriceFor(item));
        }

        [Test]
        public void RecompraDa25PorCentoPorNivel()
        {
            Assert.AreEqual(1f, new OwnedItem { Level = 1 }.StatMultiplier, 0.0001f);
            Assert.AreEqual(1.25f, new OwnedItem { Level = 2 }.StatMultiplier, 0.0001f);
            Assert.AreEqual(1.5f, new OwnedItem { Level = 3 }.StatMultiplier, 0.0001f);
        }

        [Test]
        public void SomaDosAtributosJuntaItensEEfeitos()
        {
            var inv = new Inventory(ChampionClass.Berserker);
            var a = Item("a", SlotType.Normal, Rarity.Comum);
            a.Stats.Add(new StatEntry(StatType.Damage, 15f));
            a.Stats.Add(new StatEntry(StatType.MaxHealth, 80f));
            var b = Item("b", SlotType.Equipamento, Rarity.Epico);
            b.Stats.Add(new StatEntry(StatType.MaxHealth, 500f));
            b.EffectId = "escudo_automatico";
            inv.Add(a, 1000);
            inv.Add(a, 500);
            inv.Add(b, 1800);
            var sum = inv.SumStats();
            Assert.AreEqual(18.75f, sum.Get(StatType.Damage), 0.01f, "15 × 1,25 no nível 2");
            Assert.AreEqual(600f, sum.Get(StatType.MaxHealth), 0.01f, "80 × 1,25 + 500");
            Assert.IsTrue(inv.HasEffect("escudo_automatico"));
            Assert.IsFalse(inv.HasEffect("furtividade"));
        }

        // ---------- Tetos de atributos ----------

        [Test]
        public void TetosExatamenteNoLimiteEAcima()
        {
            Assert.AreEqual(0.40f, StatCaps.Cap(StatType.MoveSpeed, 0.40f, 2000f), 0.0001f);
            Assert.AreEqual(0.50f, StatCaps.Cap(StatType.AttackSpeed, 0.50f, 2000f), 0.0001f);
            Assert.AreEqual(0.50f, StatCaps.Cap(StatType.AttackSpeed, 0.60f, 2000f), 0.0001f);
            Assert.AreEqual(0.30f, StatCaps.Cap(StatType.MagicArmor, 0.30f, 2000f), 0.0001f);
            Assert.AreEqual(0.30f, StatCaps.Cap(StatType.MagicArmor, 0.31f, 2000f), 0.0001f);
            Assert.AreEqual(0.80f, StatCaps.Cap(StatType.AbilityDamage, 0.80f, 2000f), 0.0001f);
            Assert.AreEqual(0.80f, StatCaps.Cap(StatType.AbilityDamage, 0.90f, 2000f), 0.0001f);
            Assert.AreEqual(1.70f, StatCaps.Cap(StatType.SpecialDamage, 1.70f, 2000f), 0.0001f);
            Assert.AreEqual(1.00f, StatCaps.Cap(StatType.CritChance, 1.00f, 2000f), 0.0001f);
            Assert.AreEqual(1.00f, StatCaps.Cap(StatType.AntiHeal, 1.20f, 2000f), 0.0001f);
            Assert.AreEqual(1540f, StatCaps.Cap(StatType.MaxHealth, 1540f, 2200f), 0.01f, "70% de 2.200");
            Assert.AreEqual(1540f, StatCaps.Cap(StatType.MaxHealth, 1541f, 2200f), 0.01f);
            Assert.AreEqual(5000f, StatCaps.Cap(StatType.MagicPower, 5000f, 2000f), 0.01f, "Poder mágico não tem teto");
        }

        [Test]
        public void ValorNegativoDeItemViraZero()
        {
            Assert.AreEqual(0f, StatCaps.Cap(StatType.MoveSpeed, -0.1f, 2000f), 0.0001f);
            Assert.AreEqual(0f, StatCaps.Cap(StatType.Damage, -10f, 2000f), 0.0001f);
            Assert.AreEqual(0f, StatCaps.Cap(StatType.MaxHealth, -100f, 2000f), 0.0001f);
        }

        [Test]
        public void TetoDeVidaAcompanhaONivelDaClasse()
        {
            // Torvak: 2.200 no nível 1 e 3.168 no 12; o teto de +70% acompanha.
            Assert.AreEqual(1540f, StatCaps.Cap(StatType.MaxHealth, 5000f, LevelGrowth.HealthAt(2200f, 1)), 0.01f);
            Assert.AreEqual(2217.6f, StatCaps.Cap(StatType.MaxHealth, 5000f, LevelGrowth.HealthAt(2200f, 12)), 0.01f);
        }

        [Test]
        public void TetosAplicadosASomaDoInventario()
        {
            var inv = new Inventory(ChampionClass.Assassino);
            for (int i = 0; i < 3; i++)
            {
                var it = Item("n" + i, SlotType.Normal, Rarity.Epico);
                it.Stats.Add(new StatEntry(StatType.AttackSpeed, 0.20f));
                it.Stats.Add(new StatEntry(StatType.Damage, 25f));
                inv.Add(it, 1000);
            }
            var capped = StatCaps.ApplyToItemBonus(inv.SumStats(), 1600f);
            Assert.AreEqual(0.50f, capped.Get(StatType.AttackSpeed), 0.0001f, "60% de velocidade de ataque fica em 50%");
            Assert.AreEqual(75f, capped.Get(StatType.Damage), 0.01f);
            Assert.AreEqual(0f, capped.Get(StatType.MoveSpeed), 0.0001f, "Atributo ausente continua 0");
        }

        // ---------- Lojas ----------

        [Test]
        public void ConstantesDasLojasDoGdd()
        {
            Assert.AreEqual(360f, ShopRules.MythicOpensAtSeconds, 0.0001f, "Míticos a partir dos 6 min");
            Assert.AreEqual(20f, ShopRules.ClaimWindowSeconds, 0.0001f);
        }

        [Test]
        public void MiticoSoNaLojaMiticaNaViradaDos6Minutos()
        {
            var mitico = Item("m", SlotType.Raro, Rarity.Mitico);
            Assert.IsFalse(ShopRules.Sells(ShopKind.Mitica, mitico, 359.9f));
            Assert.IsTrue(ShopRules.Sells(ShopKind.Mitica, mitico, 360f));
            Assert.IsFalse(ShopRules.Sells(ShopKind.Comum, mitico, 360f));
            Assert.IsTrue(ShopRules.Sells(ShopKind.Comum, Item("c", SlotType.Consumivel, Rarity.Comum), 0f));
        }

        [Test]
        public void TempoDeEntregaPorRaridade()
        {
            Assert.AreEqual(1f, ShopRules.DeliverySeconds(Rarity.Comum), 0.0001f);
            Assert.AreEqual(1.5f, ShopRules.DeliverySeconds(Rarity.Incomum), 0.0001f);
            Assert.AreEqual(2f, ShopRules.DeliverySeconds(Rarity.Epico), 0.0001f);
            Assert.AreEqual(3f, ShopRules.DeliverySeconds(Rarity.Raro), 0.0001f);
            Assert.AreEqual(4f, ShopRules.DeliverySeconds(Rarity.Mitico), 0.0001f);
        }

        [Test]
        public void EntregaAvisaUmaVezSo()
        {
            var order = new PurchaseOrder(Item("c", SlotType.Normal, Rarity.Comum, 450), 1, 450);
            Assert.IsFalse(order.Tick(0.5f));
            Assert.AreEqual(0.5f, order.Progress, 0.0001f);
            Assert.IsTrue(order.Tick(0.5f), "Termina exatamente em 1 s");
            Assert.AreEqual(PurchaseState.Delivered, order.State);
            Assert.AreEqual(1f, order.Progress, 0.0001f);
            Assert.IsFalse(order.Tick(1f), "Não entrega de novo");
        }

        [Test]
        public void MorrerDepoisDaEntregaNaoDevolveOItemALoja()
        {
            var order = new PurchaseOrder(Item("c", SlotType.Normal, Rarity.Comum, 450), 1, 450);
            order.Tick(1f);
            order.OnBuyerDied();
            Assert.AreEqual(PurchaseState.Delivered, order.State);
            Assert.IsFalse(order.TryClaim(2, new Inventory(ChampionClass.Mago)));
            Assert.IsFalse(order.TryDestroy());
        }

        [Test]
        public void EntregaEmAndamentoNaoPodeSerResgatadaNemDestruida()
        {
            var order = new PurchaseOrder(Item("r", SlotType.Raro, Rarity.Raro, 3200), 1, 3200);
            Assert.IsFalse(order.TryClaim(2, new Inventory(ChampionClass.Mago)));
            Assert.IsFalse(order.TryDestroy());
            Assert.AreEqual(PurchaseState.Delivering, order.State);
        }

        [Test]
        public void JanelaDeResgateDe20Segundos()
        {
            var order = new PurchaseOrder(Item("r", SlotType.Raro, Rarity.Raro, 3200), 1, 3200);
            order.Tick(1f);
            order.OnBuyerDied();
            Assert.AreEqual(20f, order.ClaimTimeLeft, 0.0001f);
            order.Tick(19.9f);
            Assert.AreEqual(PurchaseState.Claimable, order.State);
            Assert.AreEqual(1f, order.Elapsed, 0.0001f, "A entrega para de andar quando o comprador morre");
            order.Tick(0.2f);
            Assert.AreEqual(PurchaseState.Expired, order.State);
            Assert.IsFalse(order.TryClaim(2, new Inventory(ChampionClass.Mago)));

            var exact = new PurchaseOrder(Item("r", SlotType.Raro, Rarity.Raro, 3200), 1, 3200);
            exact.OnBuyerDied();
            exact.Tick(20f);
            Assert.AreEqual(PurchaseState.Expired, exact.State, "Exatamente aos 20 s expira");
        }

        [Test]
        public void MiticoDeOutraClasseSoPodeSerDestruido()
        {
            var order = new PurchaseOrder(Item("m", SlotType.Raro, Rarity.Mitico, 4400, ChampionClass.Mago), 1, 4400);
            order.OnBuyerDied();
            var berserker = new Inventory(ChampionClass.Berserker);
            Assert.IsFalse(order.TryClaim(2, berserker));
            Assert.AreEqual(PurchaseState.Claimable, order.State);
            Assert.AreEqual(0, berserker.Items.Count);
            Assert.IsTrue(order.TryDestroy());
            Assert.AreEqual(PurchaseState.Destroyed, order.State);
            Assert.IsFalse(order.TryDestroy());
            Assert.IsFalse(order.TryClaim(3, new Inventory(ChampionClass.Mago)), "Destruído não volta");
        }

        [Test]
        public void ResgateSemEspacoOuSemInventarioFalhaEOItemContinuaNaLoja()
        {
            var order = new PurchaseOrder(Item("r3", SlotType.Raro, Rarity.Raro, 3200), 1, 3200);
            order.OnBuyerDied();
            var full = new Inventory(ChampionClass.Mago);
            full.Add(Item("r1", SlotType.Raro, Rarity.Raro), 3200);
            full.Add(Item("r2", SlotType.Raro, Rarity.Raro), 3200);
            Assert.IsFalse(order.TryClaim(2, full));
            Assert.IsFalse(order.TryClaim(2, null));
            Assert.AreEqual(PurchaseState.Claimable, order.State);
            Assert.AreEqual(1, order.BuyerId);
        }

        [Test]
        public void ItemResgatadoMudaDeDonoESaiDeGraca()
        {
            var order = new PurchaseOrder(Item("r", SlotType.Raro, Rarity.Raro, 3200), 1, 3200);
            order.OnBuyerDied();
            var inv = new Inventory(ChampionClass.Assassino);
            Assert.IsTrue(order.TryClaim(7, inv));
            Assert.AreEqual(7, order.BuyerId);
            Assert.AreEqual(3200, order.GoldPaid, "O gold pago continua registrado como do comprador original");
            Assert.AreEqual(0, inv.Find("r").GoldInvested);
            Assert.AreEqual(0, inv.Sell("r"), "Quem resgatou não lucra vendendo");
        }
    }
}
