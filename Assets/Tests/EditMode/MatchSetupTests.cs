using Arena.Core;
using NUnit.Framework;

namespace Arena.Core.Tests
{
    /// <summary>Modos de partida (1x1, 2x2, 3x3, personalizada até 5x5), meta por time e vagas de nascimento.</summary>
    public class MatchSetupTests
    {
        [TestCase(MatchMode.Duelo1x1, 1, 15, ArenaSize.Pequena)]
        [TestCase(MatchMode.Dupla2x2, 2, 25, ArenaSize.Pequena)]
        [TestCase(MatchMode.Trio3x3, 3, 25, ArenaSize.Grande)]
        [TestCase(MatchMode.Personalizada, 5, 25, ArenaSize.Grande)]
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

        [TestCase(1, 15)]
        [TestCase(2, 25)]
        [TestCase(3, 25)]
        [TestCase(4, 25)]
        [TestCase(5, 25)]
        public void MetaPadraoQuinzeNoDueloEVinteECincoEmTimes(int players, int target)
        {
            Assert.AreEqual(target, MatchSetup.DefaultKillTarget(players));
        }

        [Test]
        public void MetaDaPersonalizadaVaiAteTrinta()
        {
            Assert.AreEqual(30, MatchSetup.MaxKillTarget);
            Assert.AreEqual(30, MatchSetup.Custom(3, 10, 30).KillTarget);
            Assert.AreEqual(30, MatchSetup.Custom(3, 10, 35).KillTarget, "acima de 30 volta para 30");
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
            // 3x3: meta 25 do time, somando abates de jogadores diferentes do mesmo time.
            var match = new MatchState(MatchSetup.For(MatchMode.Trio3x3).ToRules());
            for (int i = 0; i < 24; i++) match.RegisterKill(0);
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
    
        [Test]
        public void JogadorQueCaiENaoVoltaViraBot()
        {
            var seat = new PlayerSeat();
            seat.Disconnect();
            Assert.AreEqual(SeatControl.Desconectado, seat.Control);
            Assert.IsFalse(seat.Tick(PlayerSeat.ReplaceAfterSeconds - 1f), "ainda no prazo de voltar");
            Assert.AreEqual(1f, seat.SecondsUntilBot, 0.001f);
            Assert.IsTrue(seat.Tick(1f), "passou do prazo: o bot assume");
            Assert.AreEqual(SeatControl.Bot, seat.Control);
            Assert.IsFalse(seat.Tick(5f), "assume uma vez só");
        }

        [Test]
        public void JogadorQueVoltaRetomaAVaga()
        {
            var seat = new PlayerSeat();
            seat.Disconnect();
            seat.Tick(5f);
            seat.Reconnect();
            Assert.AreEqual(SeatControl.Jogador, seat.Control);
            Assert.IsFalse(seat.Tick(100f), "conectado não vira bot");

            seat.Disconnect();
            seat.Tick(PlayerSeat.ReplaceAfterSeconds);
            Assert.AreEqual(SeatControl.Bot, seat.Control);
            seat.Reconnect();
            Assert.AreEqual(SeatControl.Jogador, seat.Control, "voltou depois do bot: tira o bot e joga de novo");
        }
    
        [Test]
        public void BotSubstitutoEntraComONivelMedio()
        {
            Assert.AreEqual(5, ReplacementBotRules.Level(new[] { 4, 5, 6, 5 }));
            Assert.AreEqual(4, ReplacementBotRules.Level(new[] { 3, 4 }), "3,5 arredonda para 4");
            Assert.AreEqual(1, ReplacementBotRules.Level(new int[0]));
            Assert.AreEqual(LevelGrowth.MaxLevel, ReplacementBotRules.Level(new[] { 12, 12 }));
        }

        [Test]
        public void BotSubstitutoNoInicioEntraComUmItem()
        {
            Assert.AreEqual(1, ReplacementBotRules.ItemCount(60f, new[] { 3, 2, 2 }, 7));
            Assert.AreEqual(GoldRules.StartingGold, ReplacementBotRules.Gold(60f));
        }

        [Test]
        public void BotSubstitutoNoMeioEFimEntraComAMediaDeItensE200DeGold()
        {
            Assert.AreEqual(3, ReplacementBotRules.ItemCount(300f, new[] { 2, 3, 4, 3 }, 7));
            Assert.AreEqual(3, ReplacementBotRules.ItemCount(300f, new[] { 2, 3 }, 7), "2,5 arredonda para 3");
            Assert.AreEqual(7, ReplacementBotRules.ItemCount(590f, new[] { 7, 7, 8 }, 7), "não passa do inventário");
            Assert.AreEqual(200, ReplacementBotRules.Gold(300f));
            Assert.AreEqual(200, ReplacementBotRules.Gold(590f));
        }
    }
}
