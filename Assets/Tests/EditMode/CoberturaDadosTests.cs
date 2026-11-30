using System.Collections.Generic;
using System.IO;
using Arena.Core.Data;
using NUnit.Framework;
using UnityEngine;

namespace Arena.Core.Tests
{
    /// <summary>
    /// Consistência dos dados que o Core converte (itens e personagens em Assets/Resources/Conteudo), lidos como os
    /// outros testes de dados fazem (JsonUtility, a partir da pasta do projeto).
    /// </summary>
    public class CoberturaDadosTests
    {
        private static readonly HashSet<string> ScalesWith = new HashSet<string> { "Damage", "MagicPower", "Hybrid" };

        private static string Content(params string[] parts)
        {
            var all = new List<string> { Directory.GetCurrentDirectory(), "Assets", "Resources", "Conteudo" };
            all.AddRange(parts);
            return Path.Combine(all.ToArray());
        }

        private static ItemList LoadItems()
        {
            string path = Content("Itens", "itens.json");
            Assert.IsTrue(File.Exists(path), "itens.json não encontrado em " + path);
            return JsonUtility.FromJson<ItemList>(File.ReadAllText(path));
        }

        private static List<ChampionFile> LoadChampionFiles()
        {
            var list = new List<ChampionFile>();
            foreach (var path in Directory.GetFiles(Content("Personagens"), "*.json"))
            {
                var file = JsonUtility.FromJson<ChampionFile>(File.ReadAllText(path));
                if (file != null && file.champion != null && !string.IsNullOrEmpty(file.champion.id)) list.Add(file);
            }
            return list;
        }

        // ---------- Itens ----------

        [Test]
        public void ItensConvertemSemErroEComIdUnico()
        {
            var items = LoadItems();
            Assert.IsNotNull(items.items);
            var ids = new HashSet<string>();
            foreach (var data in items.items)
            {
                Assert.IsFalse(string.IsNullOrEmpty(data.id), "Item sem id");
                Assert.IsTrue(ids.Add(data.id), "Id de item repetido: " + data.id);
                Assert.DoesNotThrow(() => GameDatabase.ToDefinition(data), data.id);
                Assert.Greater(data.price, 0, data.id + " sem preço");
                Assert.IsFalse(string.IsNullOrEmpty(data.name), data.id + " sem nome");
            }
            var db = GameDatabase.Build(items, null);
            Assert.AreEqual(db.Items.Count, db.ItemOrder.Count);
        }

        [Test]
        public void MiticosFicamNoEspacoEspecialEComClasse()
        {
            foreach (var data in LoadItems().items)
            {
                var def = GameDatabase.ToDefinition(data);
                if (def.IsMythic)
                {
                    Assert.AreEqual(SlotType.Raro, def.Slot, def.Id + ": mítico fora do espaço especial escapa do limite de 2");
                    Assert.IsTrue(def.ClassRestriction.HasValue, def.Id + ": mítico sem classe");
                }
                else
                {
                    Assert.IsFalse(def.ClassRestriction.HasValue, def.Id + ": só míticos são de uma classe");
                }
                if (def.Rarity == Rarity.Raro) Assert.AreEqual(SlotType.Raro, def.Slot, def.Id + ": raro fora do espaço especial");
            }
        }

        [Test]
        public void ConsumiveisSemAtributosEItensComAtributoPositivo()
        {
            foreach (var data in LoadItems().items)
            {
                var def = GameDatabase.ToDefinition(data);
                if (def.Slot == SlotType.Consumivel)
                {
                    Assert.AreEqual(0, def.Stats.Count, def.Id + ": consumível não dá atributo");
                    continue;
                }
                Assert.Greater(def.Stats.Count, 0, def.Id + " sem atributos");
                foreach (var s in def.Stats) Assert.Greater(s.Value, 0f, def.Id + " com " + s.Stat + " negativo ou zero");
            }
        }

        [Test]
        public void NenhumItemNoNivel3PassaSozinhoDoTeto()
        {
            // Um item sozinho no nível 3 (+50%) não deveria passar do teto do atributo: senão o nível 3 não rende nada.
            foreach (var data in LoadItems().items)
            {
                var def = GameDatabase.ToDefinition(data);
                foreach (var s in def.Stats)
                {
                    if (StatTypeInfo.IsFlat(s.Stat)) continue;
                    float level3 = s.Value * 1.5f;
                    Assert.LessOrEqual(level3, StatCaps.Cap(s.Stat, level3, 1400f) + 0.0001f, def.Id + " " + s.Stat);
                }
            }
        }

        [Test]
        public void MiticoDeCadaClasse()
        {
            var classes = new HashSet<ChampionClass>();
            foreach (var data in LoadItems().items)
            {
                var def = GameDatabase.ToDefinition(data);
                if (def.IsMythic) Assert.IsTrue(classes.Add(def.ClassRestriction.Value), "Dois míticos para " + def.ClassRestriction);
            }
            Assert.AreEqual(3, classes.Count, "Um mítico para cada classe (Berserker, Assassino e Mago)");
        }

        // ---------- Personagens ----------

        [Test]
        public void PersonagensComIdEOrdemUnicosEClassesValidas()
        {
            var ids = new HashSet<string>();
            var orders = new HashSet<int>();
            foreach (var f in LoadChampionFiles())
            {
                var c = f.champion;
                Assert.IsTrue(ids.Add(c.id), "Id repetido: " + c.id);
                Assert.IsTrue(orders.Add(f.order), c.id + ": posição na tela de escolha repetida (" + f.order + ")");
                var main = GameDatabase.Parse<ChampionClass>(c.championClass);
                if (!string.IsNullOrEmpty(c.secondaryClass))
                    Assert.AreNotEqual(main, GameDatabase.Parse<ChampionClass>(c.secondaryClass), c.id + ": secundária igual à principal");
                Assert.Greater(c.healthLevel1, 0f, c.id);
                Assert.Greater(c.moveSpeed, 0f, c.id);
                Assert.Greater(c.price, -1, c.id);
                Assert.IsNotNull(c.basicAttack, c.id + " sem ataque básico");
                Assert.Greater(c.basicAttack.damage, 0f, c.id);
                Assert.Greater(c.basicAttack.interval, 0f, c.id);
                Assert.Greater(c.basicAttack.range, 0f, c.id);
                Assert.DoesNotThrow(() => GameDatabase.Parse<DamageType>(c.basicAttack.damageType), c.id);
            }
            Assert.AreEqual(30, ids.Count);
        }

        [Test]
        public void HabilidadesDeCadaPersonagemEstaoNoProprioArquivo()
        {
            var globalIds = new HashSet<string>();
            foreach (var f in LoadChampionFiles())
            {
                var c = f.champion;
                var own = new Dictionary<string, AbilityData>();
                foreach (var a in f.abilities)
                {
                    Assert.IsTrue(globalIds.Add(a.id), "Id de habilidade repetido entre arquivos: " + a.id);
                    own[a.id] = a;
                }
                Assert.AreEqual(2, c.abilities.Length, c.id + ": duas habilidades");
                foreach (var id in c.abilities)
                {
                    Assert.IsTrue(own.ContainsKey(id), c.id + ": habilidade " + id + " não está no arquivo");
                    Assert.IsFalse(own[id].isSpecial, c.id + ": " + id + " marcada como especial no botão normal");
                }
                Assert.IsTrue(own.ContainsKey(c.special), c.id + ": especial " + c.special + " não está no arquivo");
                Assert.IsTrue(own[c.special].isSpecial, c.id + ": " + c.special + " sem isSpecial");
            }
        }

        [Test]
        public void HabilidadesComEscalaTipoERecargaValidos()
        {
            foreach (var f in LoadChampionFiles())
            {
                bool mixed = !string.IsNullOrEmpty(f.champion.secondaryClass);
                foreach (var a in f.abilities)
                {
                    Assert.IsTrue(ScalesWith.Contains(a.scalesWith), a.id + ": scalesWith inválido (" + a.scalesWith + ")");
                    if (a.scalesWith == "Hybrid") Assert.IsTrue(mixed, a.id + ": escala mista num campeão de classe única");
                    if (!string.IsNullOrEmpty(a.damageType))
                        Assert.DoesNotThrow(() => GameDatabase.Parse<DamageType>(a.damageType), a.id);
                    Assert.Greater(a.cooldown, 0f, a.id + " sem recarga");
                    Assert.GreaterOrEqual(a.baseDamage, 0f, a.id);
                    Assert.GreaterOrEqual(a.slow, 0f, a.id);
                    Assert.LessOrEqual(a.slow, 1f, a.id + ": lentidão acima de 100%");
                    if (!a.isSpecial)
                        Assert.Less(a.cooldown, 30f, a.id + ": habilidade normal com recarga de especial");
                }
            }
        }

        [Test]
        public void SoUmPersonagemVemLiberado()
        {
            int free = 0;
            foreach (var f in LoadChampionFiles()) if (f.champion.price <= 0) free++;
            Assert.AreEqual(1, free, "README: um campeão vem liberado, os outros custam 450");
        }
    }
}
