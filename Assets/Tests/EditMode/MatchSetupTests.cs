using Arena.Core;
using NUnit.Framework;

namespace Arena.Core.Tests
{
    /// <summary>Modos de partida (1x1, 2x2, 3x3, personalizada até 5x5), meta por time e vagas de nascimento.</summary>
    public class MatchSetupTests
    {
        [TestCase(MatchMode.Duelo1x1, 1, 10, ArenaSize.Pequena)]
        [TestCase(MatchMode.Dupla2x2, 2, 15, ArenaSize.Pequena)]
        [TestCase(MatchMode.Trio3x3, 3, 20, ArenaSize.Grande)]
        [TestCase(MatchMode.Personalizada, 5, 30, ArenaSize.Grande)]
        public void ModosFixosTemTimeMetaEArena(MatchMode mode, int players, int target, ArenaSize size)
        {
            var setup = MatchSetup.For(mode);
            Assert.AreEqual(players, setup.PlayersPerTeam);
            Assert.AreEqual(players * 2, setup.TotalPlayers);
            Assert.AreEqual(target, setup.KillTarget);
            Assert.AreEqual(10, setup.Minutes);
            Assert.AreEqual(size, setup.ArenaSize);
        }

        [Test]
        public void UmContraUmContinuaIgualAoPrototipo()
        {
            var rules = MatchSetup.For(MatchMode.Duelo1x1).ToRules();
            var old = MatchRules.Prototype1v1();
            Assert.AreEqual(old.DurationSeconds, rules.DurationSeconds, 0.0001f);
            Assert.AreEqual(old.KillTarget, rules.KillTarget);
            Assert.AreEqual(old.RespawnMin, rules.RespawnMin, 0.0001f);
            Assert.AreEqual(old.RespawnMax, rules.RespawnMax, 0.0001f);
        }

        [Test]
        public void PersonalizadaFicaDentroDosLimites()
        {
            var low = MatchSetup.Custom(0, 1, 0);
            Assert.AreEqual(1, low.PlayersPerTeam);
            Assert.AreEqual(MatchSetup.MinMinutes, low.Minutes);
            Assert.AreEqual(MatchSetup.MinKillTarget, low.KillTarget);
            var high = MatchSetup.Custom(9, 99, 999);
            Assert.AreEqual(5, high.PlayersPerTeam);
            Assert.AreEqual(MatchSetup.MaxMinutes, high.Minutes);
            Assert.AreEqual(MatchSetup.MaxKillTarget, high.KillTarget);
            Assert.AreEqual("Personalizada 4x4", MatchSetup.Custom(4, 12, 25).Label);
            Assert.AreEqual("3x3", MatchSetup.For(MatchMode.Trio3x3).Label);
        }

        [Test]
        public void PersonalizadaViraRegrasDaPartida()
        {
            var rules = MatchSetup.Custom(4, 12, 25).ToRules();
            Assert.AreEqual(720f, rules.DurationSeconds, 0.0001f);
            Assert.AreEqual(25, rules.KillTarget);
        }

        [Test]
        public void AbatesDeQualquerJogadorContamParaOTime()
        {
            // 3x3: meta 20 do time, somando abates de jogadores diferentes do mesmo time.
            var match = new MatchState(MatchSetup.For(MatchMode.Trio3x3).ToRules());
            for (int i = 0; i < 19; i++) match.RegisterKill(0);
            for (int i = 0; i < 12; i++) match.RegisterKill(1);
            Assert.AreEqual(MatchPhase.Running, match.Phase);
            match.RegisterKill(0);
            Assert.AreEqual(MatchPhase.Ended, match.Phase);
            Assert.AreEqual(0, match.Winner);
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(5)]
        public void VagasDeNascimentoFicamNaBaseSemSobrepor(int count)
        {
            foreach (var size in new[] { ArenaSize.Pequena, ArenaSize.Grande })
            {
                var layout = ArenaSizeRules.Build(size);
                foreach (var center in new[] { layout.SpawnBlue, layout.SpawnRed })
                {
                    var slots = MatchSetup.SpawnSlots(center, count);
                    Assert.AreEqual(count, slots.Length);
                    for (int i = 0; i < slots.Length; i++)
                    {
                        // Dentro do círculo de renascimento (5 m de diâmetro).
                        Assert.LessOrEqual(ArenaPoint.Distance(slots[i], center), 2.5f);
                        for (int j = i + 1; j < slots.Length; j++)
                            Assert.Greater(ArenaPoint.Distance(slots[i], slots[j]), 1.2f, "jogadores não nascem um em cima do outro");
                    }
                }
            }
        }

        [Test]
        public void PrimeiraVagaFicaDoLadoDoMeioNosDoisTimes()
        {
            var layout = ArenaSizeRules.Build(ArenaSize.Grande);
            var blue = MatchSetup.SpawnSlots(layout.SpawnBlue, 3);
            var red = MatchSetup.SpawnSlots(layout.SpawnRed, 3);
            Assert.Greater(blue[0].X, layout.SpawnBlue.X);
            Assert.Less(red[0].X, layout.SpawnRed.X);
        }
    }
}
