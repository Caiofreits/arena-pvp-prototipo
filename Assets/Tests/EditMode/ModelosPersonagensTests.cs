using System.Collections.Generic;
using System.IO;
using Arena.Core.Data;
using NUnit.Framework;
using UnityEngine;

namespace Arena.Core.Tests
{
    /// <summary>Modelo 3D por peças ("model") de cada personagem: formas, partes do corpo e cores válidas.</summary>
    public class ModelosPersonagensTests
    {
        private static readonly HashSet<string> Shapes = new HashSet<string> { "cube", "sphere", "capsule", "cylinder" };
        private static readonly HashSet<string> Bones = new HashSet<string> { "raiz", "tronco", "cabeca", "bracoD", "bracoE", "arma" };

        private static List<ChampionData> LoadChampions()
        {
            string folder = Path.Combine(Directory.GetCurrentDirectory(), "Assets", "Resources", "Conteudo", "Personagens");
            var list = new List<ChampionData>();
            foreach (var path in Directory.GetFiles(folder, "*.json"))
            {
                var file = JsonUtility.FromJson<ChampionFile>(File.ReadAllText(path));
                if (file != null && file.champion != null && !string.IsNullOrEmpty(file.champion.id)) list.Add(file.champion);
            }
            return list;
        }

        [Test]
        public void TodosOsPersonagensTemModeloPorPecas()
        {
            var champions = LoadChampions();
            Assert.AreEqual(30, champions.Count);
            foreach (var c in champions)
            {
                Assert.IsNotNull(c.model, c.id + " sem modelo");
                Assert.IsNotNull(c.model.parts, c.id + " sem peças");
                Assert.GreaterOrEqual(c.model.parts.Length, 10, c.id + " com modelo pobre demais");
                Assert.That(c.model.height, Is.InRange(1.5f, 2.5f), c.id + " com altura fora do padrão");
            }
        }

        [Test]
        public void PecasUsamFormasPartesECoresValidas()
        {
            foreach (var c in LoadChampions())
            {
                var names = new HashSet<string>();
                foreach (var p in c.model.parts)
                {
                    string where = c.id + "/" + p.name;
                    Assert.IsTrue(names.Add(p.name), where + " repetida");
                    Assert.IsTrue(Shapes.Contains(p.shape), where + ": forma " + p.shape);
                    Assert.IsTrue(Bones.Contains(p.bone), where + ": parte do corpo " + p.bone);
                    Assert.IsTrue(ColorUtility.TryParseHtmlString(p.color, out _), where + ": cor " + p.color);
                    Assert.AreEqual(3, p.pos.Length, where + ": posição");
                    Assert.AreEqual(3, p.scale.Length, where + ": escala");
                    Assert.That(p.pos[1], Is.InRange(-0.1f, 2.6f), where + ": altura da peça");
                }
            }
        }

        [Test]
        public void CadaPersonagemTemCabecaTroncoEArma()
        {
            foreach (var c in LoadChampions())
            {
                bool head = false, torso = false, weapon = false;
                foreach (var p in c.model.parts)
                {
                    head |= p.bone == "cabeca";
                    torso |= p.bone == "tronco";
                    weapon |= p.bone == "arma";
                }
                Assert.IsTrue(head && torso && weapon, c.id + " sem cabeça, tronco ou arma");
            }
        }
    }
}
