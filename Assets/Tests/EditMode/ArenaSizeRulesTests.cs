using System;
using System.Collections.Generic;
using Arena.Core;
using NUnit.Framework;

namespace Arena.Core.Tests
{
    /// <summary>Tamanho da arena por modo, quantidades, posições (simetria e distâncias) e gold dos mobs por tamanho.</summary>
    public class ArenaSizeRulesTests
    {
        private static readonly ArenaSize[] Sizes = { ArenaSize.Pequena, ArenaSize.Grande };

        // Números de mobs.json: combatente e conjurador 15 de gold (45 s), elite 50 (60 s), elite reforçado 120 (90 s).
        private static CampGoldRates JsonRates() => CampGoldRates.From(15f, 15f, 45f, 50f, 60f, 120f, 90f);

        [Test]
        public void TamanhoPorJogadoresPorTime()
        {
            Assert.AreEqual(ArenaSize.Pequena, ArenaSizeRules.ForPlayersPerTeam(1));
            Assert.AreEqual(ArenaSize.Pequena, ArenaSizeRules.ForPlayersPerTeam(2));
            Assert.AreEqual(ArenaSize.Grande, ArenaSizeRules.ForPlayersPerTeam(3));
            Assert.AreEqual(ArenaSize.Grande, ArenaSizeRules.ForPlayersPerTeam(4));
            Assert.AreEqual(ArenaSize.Grande, ArenaSizeRules.ForPlayersPerTeam(5));
            Assert.Throws<ArgumentOutOfRangeException>(() => ArenaSizeRules.ForPlayersPerTeam(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => ArenaSizeRules.ForPlayersPerTeam(6));
        }

        [Test]
        public void MedidasDecididasPeloCaio()
        {
            Assert.AreEqual(120f, ArenaSizeRules.Length(ArenaSize.Pequena), 0.001f);
            Assert.AreEqual(60f, ArenaSizeRules.Width(ArenaSize.Pequena), 0.001f);
            Assert.AreEqual(160f, ArenaSizeRules.Length(ArenaSize.Grande), 0.001f);
            Assert.AreEqual(80f, ArenaSizeRules.Width(ArenaSize.Grande), 0.001f);
        }

        [Test]
        public void QuantidadesPorTamanho()
        {
            Assert.AreEqual(8, ArenaSizeRules.CommonShops(ArenaSize.Pequena));
            Assert.AreEqual(1, ArenaSizeRules.MythicShops(ArenaSize.Pequena));
            Assert.AreEqual(6, ArenaSizeRules.Camps(ArenaSize.Pequena, CampKind.Pequeno));
            Assert.AreEqual(4, ArenaSizeRules.Camps(ArenaSize.Pequena, CampKind.Medio));
            Assert.AreEqual(2, ArenaSizeRules.Camps(ArenaSize.Pequena, CampKind.Grande));
            Assert.AreEqual(10, ArenaSizeRules.RoamingGroups(ArenaSize.Pequena));

            Assert.AreEqual(12, ArenaSizeRules.CommonShops(ArenaSize.Grande));
            Assert.AreEqual(2, ArenaSizeRules.MythicShops(ArenaSize.Grande));
            Assert.AreEqual(8, ArenaSizeRules.Camps(ArenaSize.Grande, CampKind.Pequeno));
            Assert.AreEqual(8, ArenaSizeRules.Camps(ArenaSize.Grande, CampKind.Medio));
            Assert.AreEqual(4, ArenaSizeRules.Camps(ArenaSize.Grande, CampKind.Grande));
            Assert.AreEqual(16, ArenaSizeRules.RoamingGroups(ArenaSize.Grande));
        }

        [Test]
        public void LayoutTemAsQuantidadesDasRegras()
        {
            foreach (var size in Sizes)
            {
                var l = ArenaSizeRules.Build(size);
                Assert.AreEqual(ArenaSizeRules.CommonShops(size), l.CommonShops.Length, size + ": lojas comuns");
                Assert.AreEqual(ArenaSizeRules.MythicShops(size), l.MythicShops.Length, size + ": lojas míticas");
                Assert.AreEqual(ArenaSizeRules.RoamingGroups(size), l.RoamingGroups.Length, size + ": grupos soltos");
                foreach (CampKind kind in Enum.GetValues(typeof(CampKind)))
                    Assert.AreEqual(ArenaSizeRules.Camps(size, kind), l.CampCount(kind), size + ": acampamentos " + kind);
                Assert.AreEqual(ArenaSizeRules.Length(size), l.Length, 0.001f);
                Assert.AreEqual(ArenaSizeRules.Width(size), l.Width, 0.001f);
            }
        }

        [Test]
        public void ChefeTemDoisAcampamentosNoEixoCentral()
        {
            foreach (var size in Sizes)
            {
                var l = ArenaSizeRules.Build(size);
                int north = 0, south = 0;
                foreach (var c in l.Camps)
                {
                    if (!c.BossCamp) continue;
                    Assert.AreEqual(CampKind.Grande, c.Kind);
                    Assert.AreEqual(0f, c.Position.X, 0.001f);
                    if (c.Position.Z > 0f) north++;
                    else south++;
                }
                Assert.AreEqual(1, north, size + ": um acampamento do chefe ao norte");
                Assert.AreEqual(1, south, size + ": um ao sul");
            }
        }

        [Test]
        public void MiticasNoCentroOuNoEixoNorteSul()
        {
            var small = ArenaSizeRules.Build(ArenaSize.Pequena);
            Assert.IsTrue(small.MythicShops[0].IsCenter);
            var large = ArenaSizeRules.Build(ArenaSize.Grande);
            foreach (var m in large.MythicShops) Assert.AreEqual(0f, m.X, 0.001f);
            Assert.AreEqual(-large.MythicShops[0].Z, large.MythicShops[1].Z, 0.001f);
        }

        [Test]
        public void TudoTemEspelhoGirado180Graus()
        {
            foreach (var size in Sizes)
            {
                var l = ArenaSizeRules.Build(size);
                Assert.AreEqual(-l.SpawnBlue.X, l.SpawnRed.X, 0.001f);
                Assert.Less(l.SpawnBlue.X, 0f, "azul a oeste");
                AssertMirrored(l.CommonShops, size + " lojas");
                AssertMirrored(l.MythicShops, size + " míticas");
                AssertMirrored(l.RoamingGroups, size + " grupos soltos");
                foreach (CampKind kind in Enum.GetValues(typeof(CampKind)))
                {
                    var list = new List<ArenaPoint>();
                    foreach (var c in l.Camps) if (c.Kind == kind) list.Add(c.Position);
                    AssertMirrored(list.ToArray(), size + " acampamentos " + kind);
                }
            }
        }

        private static void AssertMirrored(ArenaPoint[] points, string what)
        {
            foreach (var p in points)
            {
                bool found = false;
                foreach (var q in points)
                    if (ArenaPoint.Distance(p.Mirrored, q) < 0.01f) found = true;
                Assert.IsTrue(found, what + ": falta o espelho de " + p);
            }
        }

        [Test]
        public void PontosDentroDaArenaESeparados()
        {
            foreach (var size in Sizes)
            {
                var l = ArenaSizeRules.Build(size);
                var all = AllPoints(l);
                foreach (var p in all)
                {
                    Assert.LessOrEqual(Math.Abs(p.X), l.Length / 2f - 3f, size + ": fora da arena " + p);
                    Assert.LessOrEqual(Math.Abs(p.Z), l.Width / 2f - 3f, size + ": fora da arena " + p);
                }
                for (int i = 0; i < all.Count; i++)
                for (int j = i + 1; j < all.Count; j++)
                    Assert.GreaterOrEqual(ArenaPoint.Distance(all[i], all[j]), 9.5f, size + ": perto demais " + all[i] + " e " + all[j]);
            }
        }

        [Test]
        public void GruposSoltosLongeDosRenascimentosEDasLojas()
        {
            foreach (var size in Sizes)
            {
                var l = ArenaSizeRules.Build(size);
                foreach (var r in l.RoamingGroups)
                {
                    Assert.GreaterOrEqual(ArenaPoint.Distance(r, l.SpawnBlue), ArenaSizeRules.MinRoamingToSpawn, size + " " + r);
                    Assert.GreaterOrEqual(ArenaPoint.Distance(r, l.SpawnRed), ArenaSizeRules.MinRoamingToSpawn, size + " " + r);
                    foreach (var s in l.CommonShops) Assert.GreaterOrEqual(ArenaPoint.Distance(r, s), ArenaSizeRules.MinRoamingToShop, size + " " + r);
                    foreach (var s in l.MythicShops) Assert.GreaterOrEqual(ArenaPoint.Distance(r, s), ArenaSizeRules.MinRoamingToShop, size + " " + r);
                }
            }
        }

        private static List<ArenaPoint> AllPoints(ArenaLayoutData l)
        {
            var all = new List<ArenaPoint> { l.SpawnBlue, l.SpawnRed };
            all.AddRange(l.MythicShops);
            all.AddRange(l.CommonShops);
            foreach (var c in l.Camps) all.Add(c.Position);
            all.AddRange(l.RoamingGroups);
            return all;
        }

        [Test]
        public void BaseABase()
        {
            // 5 m/s: 104 m na pequena (~21 s) e 140 m na grande (28 s).
            Assert.AreEqual(20.8f, ArenaSizeRules.BaseToBaseSeconds(ArenaSize.Pequena, 5f), 0.01f);
            Assert.AreEqual(28f, ArenaSizeRules.BaseToBaseSeconds(ArenaSize.Grande, 5f), 0.01f);
        }

        [Test]
        public void RendaDosAcampamentos()
        {
            var r = JsonRates();
            Assert.AreEqual(1f, r.SmallCamp, 0.0001f);          // (15 + 15 + 15) / 45
            Assert.AreEqual(50f / 60f, r.MediumCamp, 0.0001f);
            Assert.AreEqual(120f / 90f, r.LargeCamp, 0.0001f);
            Assert.AreEqual(30f / 45f, r.RoamingGroup, 0.0001f); // combatente + conjurador
            Assert.AreEqual(19f / 6f, ArenaSizeRules.ReferenceFarmPerPlayer(r), 0.0001f); // 6,333 / 2 jogadores
            Assert.AreEqual(56f / 3f, ArenaSizeRules.CampGoldPerSecond(ArenaSize.Pequena, r), 0.0001f); // 18,67
            Assert.AreEqual(92f / 3f, ArenaSizeRules.CampGoldPerSecond(ArenaSize.Grande, r), 0.0001f);  // 30,67
        }

        [Test]
        public void GoldPorMobPorTamanhoEModo()
        {
            var r = JsonRates();
            Assert.AreEqual(1f, ArenaSizeRules.MobGoldMultiplier(ArenaSize.Pequena, 1, r), "1x1: gold cheio (Caio, 29/11)");
            Assert.AreEqual(0.6786f, ArenaSizeRules.MobGoldMultiplier(ArenaSize.Pequena, 2, r), 0.0005f);
            Assert.AreEqual(0.6196f, ArenaSizeRules.MobGoldMultiplier(ArenaSize.Grande, 3, r), 0.0005f);
            Assert.AreEqual(0.8261f, ArenaSizeRules.MobGoldMultiplier(ArenaSize.Grande, 4, r), 0.0005f);
            Assert.AreEqual(1.0326f, ArenaSizeRules.MobGoldMultiplier(ArenaSize.Grande, 5, r), 0.0005f);
        }

        [Test]
        public void GoldDeFarmPorJogadorIgualAoDeReferencia()
        {
            var r = JsonRates();
            float reference = ArenaSizeRules.ReferenceFarmPerPlayer(r);
            for (int players = ArenaSizeRules.FullMobGoldMaxPlayersPerTeam + 1; players <= ArenaSizeRules.MaxPlayersPerTeam; players++)
            {
                var size = ArenaSizeRules.ForPlayersPerTeam(players);
                float perPlayer = ArenaSizeRules.CampGoldPerSecond(size, r) * ArenaSizeRules.MobGoldMultiplier(size, players, r) / (2f * players);
                Assert.AreEqual(reference, perPlayer, 0.0001f, players + "x" + players);
            }
        }

        [Test]
        public void No1x1OFarmPassaDaReferencia()
        {
            var r = JsonRates();
            float perPlayer = ArenaSizeRules.CampGoldPerSecond(ArenaSize.Pequena, r) * ArenaSizeRules.MobGoldMultiplier(ArenaSize.Pequena, 1, r) / 2f;
            Assert.Greater(perPlayer, ArenaSizeRules.ReferenceFarmPerPlayer(r), "1x1 com gold cheio rende mais que o mapa antigo");
        }
    }
}
