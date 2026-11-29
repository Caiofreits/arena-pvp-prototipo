using Arena.Core;
using NUnit.Framework;

namespace Arena.Core.Tests
{
    /// <summary>
    /// Classes mistas (decidido com Caio, 29/11): classe principal + secundária entre Berserker, Assassino e Mago;
    /// míticos das duas classes; habilidade mista ("Hybrid") com metade da proporção em cada atributo.
    /// </summary>
    public class ClassesMistasTests
    {
        private static ItemDefinition Mitico(string id, ChampionClass cls)
        {
            return new ItemDefinition { Id = id, Name = id, Slot = SlotType.Raro, Rarity = Rarity.Mitico, Price = 4000, ClassRestriction = cls };
        }

        [Test]
        public void EscalaHibrida_ValeMetadeDeCadaAtributo()
        {
            Assert.AreEqual(0.5f, AbilityDamage.HybridShare, 0.0001f);
            Assert.AreEqual(100f, AbilityDamage.ScalingStat("Hybrid", 80f, 120f), 0.001f);
            Assert.AreEqual(40f, AbilityDamage.ScalingStat("Hybrid", 80f, 0f), 0.001f, "Só itens de dano: metade do Dano");
        }

        [Test]
        public void EscalaDanoOuPoderMagico_ContinuaIgual()
        {
            Assert.AreEqual(80f, AbilityDamage.ScalingStat("Damage", 80f, 120f), 0.001f);
            Assert.AreEqual(120f, AbilityDamage.ScalingStat("MagicPower", 80f, 120f), 0.001f);
            Assert.AreEqual(80f, AbilityDamage.ScalingStat(null, 80f, 120f), 0.001f, "Sem escala definida: Dano, como antes");
        }

        [Test]
        public void MistoNuncaGanhaMaisQueClasseUnica_ComOMesmoGold()
        {
            // Mesmo gasto: 110 de Dano (classe única física) ou 55 de Dano + 72 de PM (misto meio a meio).
            float unico = AbilityDamage.Compute(120f, 0.7f, AbilityDamage.ScalingStat("Damage", 110f, 0f), 8, 0f);
            float misto = AbilityDamage.Compute(120f, 0.7f, AbilityDamage.ScalingStat("Hybrid", 55f, 72f), 8, 0f);
            Assert.Less(misto, unico);
        }

        [Test]
        public void ClasseSecundaria_LiberaItensDasDuasClasses()
        {
            Assert.IsTrue(ChampionClasses.Allows(ChampionClass.Assassino, ChampionClass.Mago, ChampionClass.Assassino));
            Assert.IsTrue(ChampionClasses.Allows(ChampionClass.Assassino, ChampionClass.Mago, ChampionClass.Mago));
            Assert.IsFalse(ChampionClasses.Allows(ChampionClass.Assassino, ChampionClass.Mago, ChampionClass.Berserker));
            Assert.IsFalse(ChampionClasses.Allows(ChampionClass.Assassino, null, ChampionClass.Mago), "Classe única só usa a própria");
        }

        [Test]
        public void InventarioMisto_CompraMiticoDaSecundaria_MasSoUmMitico()
        {
            var inv = new Inventory(ChampionClass.Berserker, ChampionClass.Mago);
            var deMago = Mitico("olho", ChampionClass.Mago);
            var deBerserker = Mitico("machado", ChampionClass.Berserker);
            var deAssassino = Mitico("eclipse", ChampionClass.Assassino);

            Assert.IsTrue(inv.ClassAllows(deMago));
            Assert.IsFalse(inv.ClassAllows(deAssassino));
            Assert.AreEqual(AddResult.WrongClass, inv.CanAdd(deAssassino));
            Assert.AreEqual(AddResult.Added, inv.Add(deMago, 4000));
            Assert.AreEqual(AddResult.MythicLimit, inv.CanAdd(deBerserker), "Continua o limite de 1 mítico");
        }

        [Test]
        public void InventarioClasseUnica_ContinuaRecusandoOutraClasse()
        {
            var inv = new Inventory(ChampionClass.Mago);
            Assert.AreEqual(AddResult.WrongClass, inv.CanAdd(Mitico("machado", ChampionClass.Berserker)));
            Assert.IsTrue(inv.ClassAllows(new ItemDefinition { Id = "comum", Slot = SlotType.Normal, Rarity = Rarity.Comum, Price = 400 }));
        }
    }
}
