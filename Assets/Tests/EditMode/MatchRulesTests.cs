using Arena.Core;
using NUnit.Framework;

namespace Arena.Core.Tests
{
    /// <summary>Partida 1x1 (10 min ou 15 abates, morte súbita de 2 min), renascimento de 5 a 9 s e visão.</summary>
    public class MatchRulesTests
    {
        [Test]
        public void RegrasDoPrototipo1x1()
        {
            var rules = MatchRules.Prototype1v1();
            Assert.AreEqual(600f, rules.DurationSeconds, 0.0001f);
            Assert.AreEqual(15, rules.KillTarget);
            Assert.AreEqual(120f, rules.SuddenDeathSeconds, 0.0001f);
            Assert.AreEqual(3f, rules.SpawnProtectionSeconds, 0.0001f);
            Assert.AreEqual(5f, rules.RespawnMin, 0.0001f);
            Assert.AreEqual(9f, rules.RespawnMax, 0.0001f);
        }

        [Test]
        public void DecimoQuintoAbateEncerraAPartida()
        {
            var match = new MatchState(MatchRules.Prototype1v1());
            for (int i = 0; i < 14; i++) match.RegisterKill(1);
            Assert.AreEqual(MatchPhase.Running, match.Phase, "14 abates ainda não vencem");
            match.RegisterKill(1);
            Assert.AreEqual(MatchPhase.Ended, match.Phase);
            Assert.AreEqual(1, match.Winner);
            Assert.AreEqual(15, match.Kills(1));
        }

        [Test]
        public void FimDoTempoComLiderEncerraNaViradaDos10Minutos()
        {
            var match = new MatchState(MatchRules.Prototype1v1());
            match.RegisterKill(0);
            match.RegisterKill(0);
            match.RegisterKill(1);
            match.Tick(599.9f);
            Assert.AreEqual(MatchPhase.Running, match.Phase);
            Assert.AreEqual(0.1f, match.TimeLeft, 0.01f);
            match.Tick(0.2f);
            Assert.AreEqual(MatchPhase.Ended, match.Phase);
            Assert.AreEqual(0, match.Winner);
            Assert.AreEqual(0f, match.TimeLeft, 0.0001f);
        }

        [Test]
        public void EmpateNoTempoViraMorteSubitaEEmpateDepoisDe2Minutos()
        {
            var match = new MatchState(MatchRules.Prototype1v1());
            match.RegisterKill(0);
            match.RegisterKill(1);
            match.Tick(600f);
            Assert.AreEqual(MatchPhase.SuddenDeath, match.Phase);
            Assert.AreEqual(MatchState.NoWinner, match.Winner);
            match.Tick(119.9f);
            Assert.AreEqual(MatchPhase.SuddenDeath, match.Phase);
            match.Tick(0.2f);
            Assert.AreEqual(MatchPhase.Ended, match.Phase);
            Assert.AreEqual(MatchState.Draw, match.Winner);
        }

        [Test]
        public void PartidaEncerradaNaoMudaMais()
        {
            var match = new MatchState(new MatchRules { KillTarget = 1 });
            match.RegisterKill(0);
            float elapsed = match.Elapsed;
            match.RegisterKill(1);
            match.RegisterKill(1);
            match.Tick(1000f);
            Assert.AreEqual(0, match.Winner);
            Assert.AreEqual(0, match.Kills(1), "Abate depois do fim não conta");
            Assert.AreEqual(elapsed, match.Elapsed, 0.0001f);
        }

        [Test]
        public void AbateDeTimeInvalidoEhIgnorado()
        {
            var match = new MatchState(MatchRules.Prototype1v1());
            Assert.DoesNotThrow(() => match.RegisterKill(-1));
            Assert.DoesNotThrow(() => match.RegisterKill(2));
            Assert.AreEqual(0, match.Kills(0));
            Assert.AreEqual(0, match.Kills(1));
            Assert.AreEqual(MatchPhase.Running, match.Phase);
        }

        [Test]
        public void LiderComEmpateEmMaisDeDoisTimes()
        {
            var match = new MatchState(MatchRules.Prototype1v1(), 3);
            Assert.AreEqual(-1, match.Leader(), "0 a 0 é empate");
            match.RegisterKill(1);
            match.RegisterKill(2);
            Assert.AreEqual(-1, match.Leader());
            match.RegisterKill(2);
            Assert.AreEqual(2, match.Leader());
        }

        [Test]
        public void RenascimentoPeloTempoDePartida()
        {
            var rules = MatchRules.Prototype1v1();
            Assert.AreEqual(5f, rules.RespawnSeconds(-10f), 0.001f, "Tempo negativo conta como começo");
            Assert.AreEqual(5f, rules.RespawnSeconds(0f), 0.001f);
            Assert.AreEqual(6.6f, rules.RespawnSeconds(240f), 0.001f, "5 + 4 × 240/600");
            Assert.AreEqual(9f, rules.RespawnSeconds(600f), 0.001f);
            Assert.AreEqual(9f, rules.RespawnSeconds(700f), 0.001f, "Morte súbita");
        }

        // ---------- Visão ----------

        [Test]
        public void VisaoNosLimitesDeDistancia()
        {
            Assert.IsTrue(VisionRules.CanSee(new VisionQuery { Distance = VisionRules.Radius }), "Exatamente 12 m ainda vê");
            Assert.IsFalse(VisionRules.CanSee(new VisionQuery { Distance = 1f, LineBlocked = true }), "Parede corta até de perto");

            Assert.IsTrue(VisionRules.CanSee(new VisionQuery { Distance = 2.5f, TargetInBush = true, TargetStealthy = true }),
                "Exatamente 2,5 m revela quem está no arbusto");
            Assert.IsFalse(VisionRules.CanSee(new VisionQuery { Distance = 2.6f, TargetInBush = true, TargetStealthy = true }));

            Assert.IsTrue(VisionRules.CanSee(new VisionQuery { Distance = 6f, HeightAboveViewer = 0.5f }), "0,5 m de diferença ainda não é terreno alto");
            Assert.IsTrue(VisionRules.CanSee(new VisionQuery { Distance = 3f, HeightAboveViewer = 0.9f }), "Exatamente 3 m revela quem está no alto");
            Assert.IsFalse(VisionRules.CanSee(new VisionQuery { Distance = 3.1f, HeightAboveViewer = 0.9f }));
        }
    }
}
