using System;
using Arena.Core;
using Arena.Core.Data;
using NUnit.Framework;

namespace Arena.Core.Tests
{
    /// <summary>
    /// Conversão dos dados de conteúdo (GameDatabase, sem ler arquivo), textos dos itens e conta do jogador (Essência).
    /// </summary>
    public class DataAndTextRulesTests
    {
        // ---------- GameDatabase ----------

        private static ItemData RawItem(string id, string slot = "Normal", string rarity = "Comum")
        {
            return new ItemData { id = id, name = id, slot = slot, rarity = rarity, price = 450, stats = new StatEntryData[0] };
        }

        [Test]
        public void ItemDoJsonViraDefinicaoComPrincipalPrimeiro()
        {
            var data = new ItemData
            {
                id = "olho_cataclismo", name = "Olho do Cataclismo", slot = "raro", rarity = "MITICO", price = 4400,
                classRestriction = "Mago", effect = "circulo_duplo",
                stats = new[]
                {
                    new StatEntryData { stat = "MagicPower", value = 110f },
                    new StatEntryData { stat = "magicpenetration", value = 0.20f },
                },
            };
            var def = GameDatabase.ToDefinition(data);
            Assert.AreEqual("olho_cataclismo", def.Id);
            Assert.AreEqual(SlotType.Raro, def.Slot, "Texto do enum não diferencia maiúsculas");
            Assert.AreEqual(Rarity.Mitico, def.Rarity);
            Assert.IsTrue(def.IsMythic);
            Assert.AreEqual(4400, def.Price);
            Assert.AreEqual(ChampionClass.Mago, def.ClassRestriction);
            Assert.AreEqual("circulo_duplo", def.EffectId);
            Assert.AreEqual(2, def.Stats.Count);
            Assert.AreEqual(StatType.MagicPower, def.Stats[0].Stat, "O primeiro atributo é o principal");
            Assert.AreEqual(110f, def.Stats[0].Value, 0.0001f);
            Assert.AreEqual(StatType.MagicPenetration, def.Stats[1].Stat);
        }

        [Test]
        public void CamposOpcionaisVaziosDoItem()
        {
            var data = RawItem("frasco_seiva", "Consumivel");
            data.stats = null;
            data.effect = "";
            data.classRestriction = "";
            var def = GameDatabase.ToDefinition(data);
            Assert.IsNull(def.EffectId);
            Assert.IsFalse(def.ClassRestriction.HasValue, "Sem restrição: todas as classes");
            Assert.AreEqual(0, def.Stats.Count);
        }

        [Test]
        public void ValorInexistenteNoJsonEhErro()
        {
            Assert.Throws<FormatException>(() => GameDatabase.Parse<Rarity>("Lendario"));
            Assert.Throws<FormatException>(() => GameDatabase.Parse<SlotType>(null));
            Assert.Throws<FormatException>(() => GameDatabase.Parse<SlotType>(""));
            Assert.Throws<FormatException>(() => GameDatabase.ToDefinition(RawItem("x", "Bolsa")));
            var badStat = RawItem("y");
            badStat.stats = new[] { new StatEntryData { stat = "Mana", value = 1f } };
            Assert.Throws<FormatException>(() => GameDatabase.ToDefinition(badStat));
        }

        [Test]
        public void NumeroOuListaNoLugarDoNomeDoEnumEhErro()
        {
            // Bug corrigido: Enum.TryParse aceitava "7" (valor que não existe) e "Normal, Raro" sem erro.
            Assert.Throws<FormatException>(() => GameDatabase.Parse<SlotType>("7"));
            Assert.Throws<FormatException>(() => GameDatabase.Parse<Rarity>("-1"));
            Assert.Throws<FormatException>(() => GameDatabase.Parse<SlotType>("Normal, Raro"));
            Assert.AreEqual(DamageType.Magic, GameDatabase.Parse<DamageType>(" Magic "), "Espaços em volta são tolerados");
        }

        [Test]
        public void BancoVazioNaoQuebra()
        {
            var db = GameDatabase.Build(null, null);
            Assert.AreEqual(0, db.Items.Count);
            Assert.AreEqual(0, db.ChampionOrder.Count);
            Assert.IsNull(db.Ability(null));
            Assert.IsNull(db.Ability(""));
            Assert.IsNull(db.Ability("nao_existe"));
        }

        [Test]
        public void BancoGuardaAOrdemEAchaPorId()
        {
            var items = new ItemList { items = new[] { RawItem("b"), RawItem("a"), RawItem("c", "Movimentacao") } };
            var champions = new ChampionList
            {
                champions = new[]
                {
                    new ChampionData { id = "torvak", championClass = "Berserker", special = "esp_onda_sismica" },
                    new ChampionData { id = "nyra", championClass = "Assassino" },
                },
                abilities = new[] { new AbilityData { id = "esp_onda_sismica", isSpecial = true, baseDamage = 420f } },
            };
            var db = GameDatabase.Build(items, champions);
            Assert.AreEqual("b", db.ItemOrder[0].Id, "A loja mostra na ordem do arquivo");
            Assert.AreEqual("c", db.ItemOrder[2].Id);
            Assert.AreEqual(SlotType.Movimentacao, db.Items["c"].Slot);
            Assert.AreEqual("torvak", db.ChampionOrder[0].id);
            Assert.AreSame(db.Champions["nyra"], db.ChampionOrder[1]);
            var special = db.Ability(db.Champions["torvak"].special);
            Assert.IsNotNull(special);
            Assert.IsTrue(special.isSpecial);
            Assert.AreEqual(420f, special.baseDamage, 0.0001f);
        }

        // ---------- Textos ----------

        [Test]
        public void TodoAtributoTemNomeEmPortugues()
        {
            foreach (StatType stat in Enum.GetValues(typeof(StatType)))
                Assert.AreNotEqual(stat.ToString(), ItemText.StatName(stat), "Falta nome para " + stat);
        }

        [Test]
        public void NomesDeRaridadeEEspaco()
        {
            Assert.AreEqual("Comum", ItemText.RarityName(Rarity.Comum));
            Assert.AreEqual("Incomum", ItemText.RarityName(Rarity.Incomum));
            Assert.AreEqual("Épico", ItemText.RarityName(Rarity.Epico));
            Assert.AreEqual("Raro", ItemText.RarityName(Rarity.Raro));
            Assert.AreEqual("Mítico", ItemText.RarityName(Rarity.Mitico));
            Assert.AreEqual("Movimentação", ItemText.SlotName(SlotType.Movimentacao));
            Assert.AreEqual("Raro/mítico", ItemText.SlotName(SlotType.Raro));
            Assert.AreEqual("Consumível", ItemText.SlotName(SlotType.Consumivel));
        }

        [Test]
        public void FormatoDeValoresNegativosZeroEArredondamento()
        {
            Assert.AreEqual("−25%", ItemText.FormatValue(StatType.AntiHeal, -0.25f));
            Assert.AreEqual("+1,5%", ItemText.FormatValue(StatType.MagicArmor, 0.015f));
            Assert.AreEqual("+8", ItemText.FormatValue(StatType.Damage, 7.5f), "Meio arredonda para cima");
            Assert.AreEqual("+0", ItemText.FormatValue(StatType.MaxHealth, 0f));
            Assert.IsTrue(StatTypeInfo.IsFlat(StatType.Damage));
            Assert.IsTrue(StatTypeInfo.IsFlat(StatType.MaxHealth));
            Assert.IsTrue(StatTypeInfo.IsFlat(StatType.MagicPower));
            Assert.IsFalse(StatTypeInfo.IsFlat(StatType.CritChance));
        }

        [Test]
        public void LinhasDoItemNoNivel2EComNivelInvalido()
        {
            var item = new ItemDefinition { Id = "x", Name = "X", Slot = SlotType.Normal, Rarity = Rarity.Comum, Price = 450 };
            item.Stats.Add(new StatEntry(StatType.Damage, 20f));
            Assert.AreEqual("Dano +25 (principal)", ItemText.StatLines(item, 2)[0]);
            Assert.AreEqual("Dano +20 (principal)", ItemText.StatLines(item, 0)[0], "Nível abaixo de 1 mostra o nível 1");
            Assert.AreEqual(0, ItemText.StatLines(new ItemDefinition()).Count);
        }

        // ---------- Conta do jogador (Essência) ----------

        [Test]
        public void ConstantesDaEssencia()
        {
            Assert.AreEqual("Essência", ProfileRules.CurrencyName);
            Assert.AreEqual(500, ProfileRules.StartingCurrency);
            Assert.AreEqual(80, ProfileRules.MatchReward(MatchOutcome.Empate, false));
            Assert.AreEqual(0, ProfileRules.MatchReward(MatchOutcome.Desistencia, false), "Quem desiste não ganha nada");
        }

        [Test]
        public void ContaNaoAceitaSaldoNegativoNemIdVazio()
        {
            var p = new PlayerProfile(-100, new[] { "nyra", null, "", "nyra" });
            Assert.AreEqual(0, p.Currency);
            int count = 0;
            foreach (var id in p.Owned) count++;
            Assert.AreEqual(1, count);
            Assert.IsTrue(p.Owns("nyra", 450));
            p.Earn(-50);
            p.Earn(0);
            Assert.AreEqual(0, p.Currency);
        }

        [Test]
        public void CompraComSaldoExatoEPersonagemGratisNaoSeCompra()
        {
            var p = new PlayerProfile(450);
            Assert.IsFalse(p.CanBuy("torvak", 0), "Preço 0 já vem liberado");
            Assert.IsFalse(p.Buy("torvak", 0));
            Assert.AreEqual(450, p.Currency);
            Assert.IsTrue(p.Buy("art", 450));
            Assert.AreEqual(0, p.Currency);
            Assert.IsFalse(p.CanBuy("nyra", 1));
            p.Earn(ProfileRules.MatchReward(MatchOutcome.Vitoria, true));
            Assert.AreEqual(120, p.Currency);
        }
    }
}
