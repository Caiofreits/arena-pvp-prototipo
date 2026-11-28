using System;
using Arena.Core;
using Arena.Core.Data;
using NUnit.Framework;

namespace Arena.Core.Tests
{
    /// <summary>
    /// Conversão dos JSON de Resources/Conteudo (Itens/itens.json e um arquivo por personagem) para os tipos do núcleo.
    /// A leitura dos arquivos fica na camada Game (GameData); aqui só o que é C# puro.
    /// </summary>
    public class GameDatabaseTests
    {
        [Test]
        public void ItemDoJsonViraDefinicaoComEnumsSemDiferenciarMaiusculas()
        {
            var data = new ItemData
            {
                id = "cajado_mitico",
                name = "Cajado",
                slot = "raro",
                rarity = "MITICO",
                price = 3200,
                classRestriction = "mago",
                effect = "",
                description = "desc",
                stats = new[] { new StatEntryData { stat = "specialdamage", value = 0.3f } },
            };

            var def = GameDatabase.ToDefinition(data);
            Assert.AreEqual("cajado_mitico", def.Id);
            Assert.AreEqual("Cajado", def.Name);
            Assert.AreEqual(SlotType.Raro, def.Slot);
            Assert.AreEqual(Rarity.Mitico, def.Rarity);
            Assert.IsTrue(def.IsMythic);
            Assert.AreEqual(3200, def.Price);
            Assert.AreEqual(ChampionClass.Mago, def.ClassRestriction.Value);
            Assert.IsNull(def.EffectId, "Efeito vazio vira nulo");
            Assert.AreEqual("desc", def.Description);
            Assert.AreEqual(1, def.Stats.Count);
            Assert.AreEqual(StatType.SpecialDamage, def.Stats[0].Stat);
            Assert.AreEqual(0.3f, def.Stats[0].Value, 0.0001f);
        }

        [Test]
        public void ItemSemClasseNemAtributosServeParaTodos()
        {
            var def = GameDatabase.ToDefinition(new ItemData
            {
                id = "botas", name = "Botas", slot = "Movimentacao", rarity = "Comum", price = 300, effect = "escudo_automatico",
            });
            Assert.IsFalse(def.ClassRestriction.HasValue);
            Assert.AreEqual(0, def.Stats.Count);
            Assert.AreEqual("escudo_automatico", def.EffectId);
            Assert.AreEqual(SlotType.Movimentacao, def.Slot);
        }

        [Test]
        public void ValorInvalidoNoJsonDaErroClaro()
        {
            Assert.Throws<FormatException>(() => GameDatabase.Parse<SlotType>("Bolso"));
            Assert.Throws<FormatException>(() => GameDatabase.Parse<SlotType>(null));
            Assert.Throws<FormatException>(() => GameDatabase.Parse<SlotType>("Movimentação"),
                "Nos JSON o nome do enum vai sem acento");
            Assert.Throws<FormatException>(() => GameDatabase.ToDefinition(new ItemData
            {
                id = "x", name = "X", slot = "Normal", rarity = "Lendario", price = 1,
            }));
        }

        [Test]
        public void BancoVazioNaoQuebra()
        {
            var db = GameDatabase.Build(null, null);
            Assert.AreEqual(0, db.Items.Count);
            Assert.AreEqual(0, db.ChampionOrder.Count);
            Assert.IsNull(db.Ability("qualquer"));
            Assert.IsNull(db.Ability(null));
            Assert.IsNull(db.Ability(""));
        }

        [Test]
        public void BancoGuardaOrdemEIndicePorId()
        {
            var items = new ItemList
            {
                items = new[]
                {
                    new ItemData { id = "b", name = "B", slot = "Normal", rarity = "Comum", price = 400 },
                    new ItemData { id = "a", name = "A", slot = "Equipamento", rarity = "Epico", price = 900 },
                },
            };
            var champions = new ChampionList
            {
                champions = new[] { Champion("torvak", 0), Champion("nyra", 450), Champion("art", 450) },
                abilities = new[] { new AbilityData { id = "torvak_giro", isSpecial = false } },
            };

            var db = GameDatabase.Build(items, champions);
            Assert.AreEqual("b", db.ItemOrder[0].Id);
            Assert.AreEqual("a", db.ItemOrder[1].Id);
            Assert.AreEqual(Rarity.Epico, db.Items["a"].Rarity);
            Assert.AreEqual(3, db.ChampionOrder.Count);
            Assert.AreEqual("torvak", db.ChampionOrder[0].id);
            Assert.AreEqual("art", db.ChampionOrder[2].id);
            Assert.AreEqual("torvak_giro", db.Ability("torvak_giro").id);
            Assert.IsNull(db.Ability("nao_existe"));
        }

        [Test]
        public void LojaDePersonagensTorvakGratisNyraEArt450()
        {
            var db = GameDatabase.Build(null, new ChampionList
            {
                champions = new[] { Champion("torvak", 0), Champion("nyra", 450), Champion("art", 450) },
            });
            var conta = new PlayerProfile(ProfileRules.StartingCurrency);

            var torvak = db.Champions["torvak"];
            var nyra = db.Champions["nyra"];
            Assert.IsTrue(conta.Owns(torvak.id, torvak.price));
            Assert.IsFalse(conta.Owns(nyra.id, nyra.price));
            Assert.IsTrue(conta.Buy(nyra.id, nyra.price));
            Assert.AreEqual(50, conta.Currency);
        }

        [Test]
        public void PersonagemSemPrecoNoJsonVemLiberado()
        {
            // JsonUtility deixa o campo ausente em 0: arquivo antigo sem "price" continua jogável.
            var semPreco = new ChampionData { id = "novo" };
            Assert.AreEqual(0, semPreco.price);
            Assert.IsTrue(new PlayerProfile(0).Owns(semPreco.id, semPreco.price));
        }

        private static ChampionData Champion(string id, int price)
        {
            return new ChampionData { id = id, name = id, championClass = "Berserker", healthLevel1 = 2200f, price = price };
        }
    }
}
