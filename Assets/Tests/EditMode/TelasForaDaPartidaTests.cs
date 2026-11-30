using System.Collections.Generic;
using Arena.Core;
using Arena.Core.Data;
using NUnit.Framework;

namespace Arena.Core.Tests
{
    /// <summary>Regras das telas fora da partida (Caio, 29/11): nível de conta, ranqueada, voto do mapa, seleção e perfil.</summary>
    public class TelasForaDaPartidaTests
    {
        // ---------- nível de conta ----------

        [Test]
        public void ExperienciaPorPartida()
        {
            Assert.AreEqual(140, AccountLevelRules.XpForMatch(MatchOutcome.Vitoria, true));
            Assert.AreEqual(120, AccountLevelRules.XpForMatch(MatchOutcome.Vitoria, false));
            Assert.AreEqual(100, AccountLevelRules.XpForMatch(MatchOutcome.Empate, false));
            Assert.AreEqual(100, AccountLevelRules.XpForMatch(MatchOutcome.Derrota, true));
            Assert.AreEqual(80, AccountLevelRules.XpForMatch(MatchOutcome.Derrota, false));
            Assert.AreEqual(0, AccountLevelRules.XpForMatch(MatchOutcome.Desistencia, true));
        }

        [Test]
        public void NivelCresceAosPoucos()
        {
            Assert.AreEqual(1, AccountLevelRules.LevelFor(0));
            Assert.AreEqual(1, AccountLevelRules.LevelFor(99));
            Assert.AreEqual(2, AccountLevelRules.LevelFor(100));
            Assert.AreEqual(120, AccountLevelRules.XpToNext(2));
            Assert.AreEqual(3, AccountLevelRules.LevelFor(220));
            Assert.AreEqual(20, AccountLevelRules.XpIntoLevel(120));
            // Nível 10 pede 1.620 de experiência: umas 15 partidas na média (cerca de 105 por partida).
            Assert.AreEqual(1620, AccountLevelRules.TotalXpFor(10));
            Assert.AreEqual(10, AccountLevelRules.LevelFor(1620));
            Assert.AreEqual(9, AccountLevelRules.LevelFor(1619));
            int matches = (1620 + 104) / 105;
            Assert.That(matches, Is.InRange(14, 17));
        }

        [Test]
        public void NivelTemTeto()
        {
            Assert.AreEqual(AccountLevelRules.MaxLevel, AccountLevelRules.LevelFor(int.MaxValue / 2));
        }

        [Test]
        public void RanqueadaPedeNivel10ETresCampeoes()
        {
            Assert.IsFalse(RankedUnlockRules.IsUnlocked(9, 3));
            Assert.IsFalse(RankedUnlockRules.IsUnlocked(10, 2));
            Assert.IsTrue(RankedUnlockRules.IsUnlocked(10, 3));
            Assert.IsTrue(RankedUnlockRules.IsUnlocked(25, 30));
        }

        // ---------- divisões ----------

        [Test]
        public void DivisoesDeCemPontos()
        {
            Assert.AreEqual(RankTier.Bronze, RankRules.TierOf(0));
            Assert.AreEqual(3, RankRules.DivisionOf(0));
            Assert.AreEqual(2, RankRules.DivisionOf(100));
            Assert.AreEqual(1, RankRules.DivisionOf(299));
            Assert.AreEqual(RankTier.Prata, RankRules.TierOf(300));
            Assert.AreEqual(3, RankRules.DivisionOf(300));
            Assert.AreEqual(46, RankRules.PointsInDivision(446));
            Assert.AreEqual(RankTier.Diamante, RankRules.TierOf(1499));
            Assert.AreEqual(RankTier.Mestre, RankRules.TierOf(1500));
            Assert.AreEqual(0, RankRules.DivisionOf(1600));
            Assert.AreEqual(120, RankRules.PointsInDivision(1620));
        }

        [Test]
        public void NomeDaDivisao()
        {
            Assert.AreEqual("Prata II", RankRules.Label(new RankData { points = 446, placementPlayed = 5 }));
            Assert.AreEqual("Mestre", RankRules.Label(new RankData { points = 1700, placementPlayed = 5 }));
            Assert.AreEqual("Classificação 3/5", RankRules.Label(new RankData { placementPlayed = 3 }));
        }

        [Test]
        public void ClassificacaoColocaPelaQuantidadeDeVitorias()
        {
            var r = new RankData();
            for (int i = 0; i < 4; i++) Assert.AreEqual(0, RankRules.Apply(r, i < 3 ? MatchOutcome.Vitoria : MatchOutcome.Derrota, false));
            Assert.IsTrue(RankRules.InPlacement(r));
            RankRules.Apply(r, MatchOutcome.Vitoria, false);
            Assert.IsFalse(RankRules.InPlacement(r));
            Assert.AreEqual(4, r.placementWins);
            Assert.AreEqual(500, r.points, "4 vitórias: Prata I");
            Assert.AreEqual("Prata I", RankRules.Label(r));
            Assert.AreEqual(100, RankRules.PlacementPoints(0), "sem vitórias: Bronze II");
            Assert.AreEqual(600, RankRules.PlacementPoints(5), "5 vitórias: Ouro III");
            Assert.AreEqual("Ouro III", RankRules.Label(new RankData { points = 600, placementPlayed = 5 }));
        }

        [Test]
        public void PontosDaPartidaComAjusteDoMvp()
        {
            Assert.AreEqual(20, RankRules.PointsChange(MatchOutcome.Vitoria, false));
            Assert.AreEqual(23, RankRules.PointsChange(MatchOutcome.Vitoria, true), "MVP vencedor ganha 3 a mais");
            Assert.AreEqual(-20, RankRules.PointsChange(MatchOutcome.Derrota, false));
            Assert.AreEqual(-17, RankRules.PointsChange(MatchOutcome.Derrota, true), "MVP perdedor perde 3 a menos");
            Assert.AreEqual(0, RankRules.PointsChange(MatchOutcome.Empate, true));
            Assert.AreEqual(-20, RankRules.PointsChange(MatchOutcome.Desistencia, true));
        }

        [Test]
        public void PontosNaoFicamNegativos()
        {
            var r = new RankData { points = 10, placementPlayed = 5 };
            Assert.AreEqual(-10, RankRules.Apply(r, MatchOutcome.Derrota, false));
            Assert.AreEqual(0, r.points);
        }

        [Test]
        public void RankingSoloSeparadoDoDeEquipe()
        {
            Assert.AreEqual(RankedQueue.Solo, RankRules.QueueFor(1));
            Assert.AreEqual(RankedQueue.Equipe, RankRules.QueueFor(2));
            Assert.AreEqual(RankedQueue.Equipe, RankRules.QueueFor(3));
        }

        // ---------- voto do mapa ----------

        [Test]
        public void MapaMaisVotadoGanha()
        {
            var rng = new System.Random(1);
            Assert.AreEqual(2, MapVoteRules.Winner(new[] { 2, 2, 0, 1, 2, 0 }, 3, rng));
            Assert.AreEqual(2, MapVoteRules.Count(new[] { 2, 2, 0 }, 2));
        }

        [Test]
        public void EmpateSorteiaSoEntreOsMaisVotados()
        {
            for (int seed = 0; seed < 30; seed++)
            {
                int w = MapVoteRules.Winner(new[] { 0, 2, 0, 2, MapVoteRules.NoVote }, 3, new System.Random(seed));
                Assert.That(w == 0 || w == 2, "mapa 1 não teve voto");
            }
        }

        [Test]
        public void SemVotosSorteiaEntreTodosComSemente()
        {
            var votes = new[] { MapVoteRules.NoVote, MapVoteRules.NoVote };
            int a = MapVoteRules.Winner(votes, 3, new System.Random(7));
            int b = MapVoteRules.Winner(votes, 3, new System.Random(7));
            Assert.AreEqual(a, b, "mesma semente, mesmo mapa");
            Assert.That(a, Is.InRange(0, 2));
        }

        // ---------- seleção de campeões ----------

        [Test]
        public void NuncaRepeteNoMesmoTime()
        {
            var picks = new List<PickEntry> { new PickEntry("torvak", 0), new PickEntry(null, 0), new PickEntry("nyra", 1) };
            Assert.IsTrue(ChampionPickRules.IsBlocked("torvak", 0, picks, QueueKind.Casual));
            Assert.IsFalse(ChampionPickRules.IsBlocked("torvak", 0, picks, QueueKind.Casual, 0), "a própria escolha não bloqueia");
        }

        [Test]
        public void CasualPermiteMesmoCampeaoEmTimesDiferentes()
        {
            var picks = new List<PickEntry> { new PickEntry("nyra", 1) };
            Assert.IsFalse(ChampionPickRules.IsBlocked("nyra", 0, picks, QueueKind.Casual));
            Assert.IsFalse(ChampionPickRules.IsBlocked("nyra", 0, picks, QueueKind.Personalizada));
            Assert.IsTrue(ChampionPickRules.IsBlocked("nyra", 0, picks, QueueKind.Ranqueada), "ranqueada: uma vez por partida");
        }

        [Test]
        public void EscolhaAutomaticaPegaOPrimeiroLivre()
        {
            var picks = new List<PickEntry> { new PickEntry("torvak", 0), new PickEntry("art", 1) };
            var pref = new[] { "torvak", "art", "nyra" };
            Assert.AreEqual("art", ChampionPickRules.AutoPick(pref, 0, picks, QueueKind.Casual));
            Assert.AreEqual("nyra", ChampionPickRules.AutoPick(pref, 0, picks, QueueKind.Ranqueada));
            Assert.IsNull(ChampionPickRules.AutoPick(new[] { "torvak" }, 0, picks, QueueKind.Casual));
        }

        // ---------- perfil ----------

        [Test]
        public void PerfilSomaPartidasEGuardaSoAsUltimas20()
        {
            var a = new AccountRecord();
            for (int i = 0; i < 25; i++)
            {
                a.Record(new MatchRecord
                {
                    champion = i % 3 == 0 ? "nyra" : "torvak", outcome = i % 2 == 0 ? MatchOutcome.Vitoria : MatchOutcome.Derrota,
                    kills = 2, deaths = 1, assists = 3, bestOfTeam = i == 0, xp = 100, mode = "Partida " + i,
                });
            }
            Assert.AreEqual(25, a.matches);
            Assert.AreEqual(13, a.wins);
            Assert.AreEqual(50, a.kills);
            Assert.AreEqual(1, a.bestOfTeam);
            Assert.AreEqual(2500, a.xp);
            Assert.AreEqual(AccountRecord.HistorySize, a.history.Count);
            Assert.AreEqual("Partida 24", a.history[0].mode, "mais recente primeiro");
            Assert.AreEqual("nyra", a.lastChampion, "a última (24) foi com Nyra");
            Assert.AreEqual(13f / 25f, a.WinRate, 1e-5f);
            Assert.AreEqual(2f, a.AverageKills, 1e-5f);

            var top = new List<ChampionPlays>();
            a.MostPlayed(3, top);
            Assert.AreEqual(2, top.Count);
            Assert.AreEqual("torvak", top[0].id);
            Assert.AreEqual(16, top[0].matches);
            Assert.AreEqual(9, top[1].matches);
        }

        [Test]
        public void RankingDoPerfilPorFila()
        {
            var a = new AccountRecord();
            RankRules.Apply(a.Rank(RankedQueue.Solo), MatchOutcome.Vitoria, false);
            Assert.AreEqual(1, a.solo.placementPlayed);
            Assert.AreEqual(0, a.team.placementPlayed);
        }

        [Test]
        public void TodaPassivaDosCampeoesTemNomeETexto()
        {
            string[] ids = { "furia", "pele_de_ferro", "sede_de_batalha", "avanco", "sombra_imovel", "instinto_de_caca",
                "eco_arcano", "escudo_de_mana", "fluxo", "casca_milenar", "memoria_das_eras" };
            foreach (var id in ids)
            {
                Assert.AreNotEqual(id, PassiveCatalog.Name(id), id);
                Assert.IsNotEmpty(PassiveCatalog.Description(id), id);
            }
        }
    }
}
