using System.Collections.Generic;
using System.IO;
using Arena.Core;
using Arena.Core.Data;
using NUnit.Framework;
using UnityEngine;

namespace Arena.Core.Tests
{
    /// <summary>
    /// Passivas próprias (Caio, 30/11): cada campeão tem as suas, nenhuma emprestada. Torvak, Nyra e Art ficam com 3
    /// (os primeiros do GDD); os outros 27 com 2. Sombra Imóvel é só da Nyra.
    /// </summary>
    public class PassivasPropriasTests
    {
        private const float Eps = 0.0001f;
        private static readonly string[] ComTres = { "torvak", "nyra", "art" };

        private static List<ChampionFile> LoadChampionFiles()
        {
            // Os testes EditMode rodam com a pasta do projeto como diretório atual.
            string folder = Path.Combine(Directory.GetCurrentDirectory(), "Assets", "Resources", "Conteudo", "Personagens");
            var list = new List<ChampionFile>();
            foreach (var path in Directory.GetFiles(folder, "*.json"))
            {
                var file = JsonUtility.FromJson<ChampionFile>(File.ReadAllText(path));
                if (file != null && file.champion != null && !string.IsNullOrEmpty(file.champion.id)) list.Add(file);
            }
            return list;
        }

        // ---------- Conteúdo ----------

        [Test]
        public void TresPrimeirosTem3Passivas_OsOutrosTem2()
        {
            var files = LoadChampionFiles();
            Assert.AreEqual(30, files.Count);
            foreach (var f in files)
            {
                int expected = System.Array.IndexOf(ComTres, f.champion.id) >= 0 ? 3 : 2;
                Assert.IsNotNull(f.champion.passives, f.champion.id);
                Assert.AreEqual(expected, f.champion.passives.Length, f.champion.id);
            }
        }

        [Test]
        public void NenhumaPassivaEmprestada_CadaUmaTemUmSoDono()
        {
            var owner = new Dictionary<string, string>();
            foreach (var f in LoadChampionFiles())
            {
                foreach (var p in f.champion.passives)
                {
                    Assert.IsFalse(owner.ContainsKey(p), p + " está em " + (owner.ContainsKey(p) ? owner[p] : "") + " e em " + f.champion.id);
                    owner[p] = f.champion.id;
                }
            }
            Assert.AreEqual("nyra", owner["sombra_imovel"], "Sombra Imóvel é só da Nyra (Caio, 30/11)");
            Assert.AreEqual("borun", owner["casca_milenar"]);
            Assert.AreEqual("borun", owner["memoria_das_eras"]);
        }

        [Test]
        public void TodaPassivaDosArquivosEstaNoCatalogo_ETodaDoCatalogoTemDono()
        {
            var used = new HashSet<string>();
            foreach (var f in LoadChampionFiles())
            {
                foreach (var p in f.champion.passives)
                {
                    Assert.IsTrue(PassiveCatalog.Exists(p), p + " (" + f.champion.id + ") não está no catálogo");
                    Assert.AreNotEqual(p, PassiveCatalog.Name(p), p);
                    Assert.IsNotEmpty(PassiveCatalog.Description(p), p);
                    used.Add(p);
                }
            }
            // 9 dos primeiros + 2 do Borun + 52 próprias.
            Assert.AreEqual(63, PassiveCatalog.Count);
            for (int i = 0; i < PassiveCatalog.Count; i++)
                Assert.IsTrue(used.Contains(PassiveCatalog.IdAt(i)), PassiveCatalog.IdAt(i) + " não é de nenhum campeão");
        }

        [Test]
        public void TextoDaPassivaCitaARecargaOuOReinicio()
        {
            // GDD: cada passiva tem recarga. As de carga dizem quando zeram; Sangue Fervendo recalcula a cada golpe.
            for (int i = 0; i < PassiveCatalog.Count; i++)
            {
                string id = PassiveCatalog.IdAt(i);
                string d = PassiveCatalog.Description(id);
                bool ok = d.Contains("recarga") || d.Contains("zera") || d.Contains("recalcula") || d.Contains("sem levar dano");
                Assert.IsTrue(ok, id + ": " + d);
            }
        }

        // ---------- Regras ----------

        [Test]
        public void SangueFervendo_2PorCentoACada10DeVidaPerdida_Ate12()
        {
            Assert.AreEqual(0f, PassiveRules.Thessa.FervendoBonus(1f), Eps);
            Assert.AreEqual(0f, PassiveRules.Thessa.FervendoBonus(0.95f), Eps);
            Assert.AreEqual(0.02f, PassiveRules.Thessa.FervendoBonus(0.9f), Eps);
            Assert.AreEqual(0.06f, PassiveRules.Thessa.FervendoBonus(0.7f), Eps);
            Assert.AreEqual(0.12f, PassiveRules.Thessa.FervendoBonus(0.4f), Eps);
            Assert.AreEqual(0.12f, PassiveRules.Thessa.FervendoBonus(0.05f), Eps, "teto de +12%");
            Assert.AreEqual(0f, PassiveRules.Thessa.FervendoBonus(1.5f), Eps);
        }

        [Test]
        public void RastroEletrico_5PorCentoPorCargaInteira_Ate40()
        {
            Assert.AreEqual(0f, PassiveRules.Nim.RastroBonus(0.9f), Eps);
            Assert.AreEqual(0.15f, PassiveRules.Nim.RastroBonus(3.7f), Eps);
            Assert.AreEqual(0.40f, PassiveRules.Nim.RastroBonus(8f), Eps);
            Assert.AreEqual(0.40f, PassiveRules.Nim.RastroBonus(25f), Eps);
        }

        [Test]
        public void SemDescanso_4PorCentoPorGolpe_Ate20()
        {
            Assert.AreEqual(0f, PassiveRules.Kesh.AttackSpeed(0), Eps);
            Assert.AreEqual(0.12f, PassiveRules.Kesh.AttackSpeed(3), Eps);
            Assert.AreEqual(0.20f, PassiveRules.Kesh.AttackSpeed(5), Eps);
            Assert.AreEqual(0.20f, PassiveRules.Kesh.AttackSpeed(9), Eps);
        }

        [Test]
        public void CorrenteDeGuerra_5PorCentoPorInimigo_Ate15()
        {
            Assert.AreEqual(0.05f, PassiveRules.Ulla.CorrenteReduction(1), Eps);
            Assert.AreEqual(0.15f, PassiveRules.Ulla.CorrenteReduction(3), Eps);
            Assert.AreEqual(0.15f, PassiveRules.Ulla.CorrenteReduction(6), Eps);
            Assert.AreEqual(0f, PassiveRules.Ulla.CorrenteReduction(-2), Eps);
        }

        [Test]
        public void SequenciaNoMesmoAlvo_TrocarDeAlvoRecomeca()
        {
            Assert.AreEqual(1, PassiveRules.NextStreak(0, true));
            Assert.AreEqual(3, PassiveRules.NextStreak(2, true));
            Assert.AreEqual(1, PassiveRules.NextStreak(2, false));
        }

        [Test]
        public void ReducoesDasPassivasCabemNoTetoDe35()
        {
            float[] reductions =
            {
                PassiveRules.Ulla.CorrenteReduction(PassiveRules.Ulla.CorrenteMaxStacks), PassiveRules.Hask.BronzeReduction,
                PassiveRules.Ammon.CouroReduction, PassiveRules.Taddeo.PartidoSelfReduction, PassiveRules.Taddeo.PartidoAllyReduction,
                PassiveRules.Zerith.EstrelasReduction,
            };
            foreach (var r in reductions)
            {
                Assert.Greater(r, 0f);
                Assert.LessOrEqual(r, DamageReductionRules.MaxTotal);
            }
            // A soma do próprio campeão (ex.: Taddeo com a Juramento do Escudo, 20%) é cortada no teto de 35%.
            Assert.AreEqual(DamageReductionRules.MaxTotal, DamageReductionRules.Total(PassiveRules.Taddeo.PartidoSelfReduction + 0.20f + 0.12f), Eps);
        }

        [Test]
        public void CurasDasPassivasSaoPequenas()
        {
            // Cura só por itens, passivas ou nível (GDD): nenhuma passiva nova cura mais que a Sede de Batalha (12%).
            float[] heals =
            {
                PassiveRules.Merra.SeivaHeal, PassiveRules.Auren.ChamaHeal, PassiveRules.Thessa.TransfusaoHeal,
                PassiveRules.Kaarn.FeraLifesteal * 0.5f,
            };
            foreach (var h in heals) Assert.LessOrEqual(h, 0.12f);
            Assert.LessOrEqual(PassiveRules.Kaarn.FeraLifesteal, 0.25f, "Fera Acuada cura parte do dano, não da vida");
        }

        [Test]
        public void EscudosDasPassivasSaoMenoresQueOEscudoDeMana()
        {
            float[] shields =
            {
                PassiveRules.Gorvan.AventalShield, PassiveRules.Maelis.VeuShield, PassiveRules.Vellum.PergaminhoShield,
                PassiveRules.Hrolda.ParedeShield, PassiveRules.Taddeo.GuardaShield,
            };
            foreach (var s in shields) Assert.LessOrEqual(s, 0.10f);
        }

        [Test]
        public void InvisibilidadeDasPassivasNovasEhCurta()
        {
            // Só a Nyra fica invisível por tempo indeterminado (Sombra Imóvel); as novas somem por no máximo 1,5 s.
            Assert.LessOrEqual(PassiveRules.Tavi.ViboraInvisibleSeconds, 1.5f);
            Assert.LessOrEqual(PassiveRules.Seln.SentencaInvisibleSeconds, 1.5f);
            Assert.LessOrEqual(PassiveRules.Fenn.SilenciadorSeconds, 1.5f);
            Assert.GreaterOrEqual(PassiveRules.Tavi.ViboraCooldown, 30f);
        }

        [Test]
        public void SaltoInquieto_TresSaltosPorCiclo()
        {
            Assert.AreEqual(2, PassiveRules.Nim.InquietoMaxResets, "1 salto normal + 2 de volta = os 3 saltos do desenho da Nim");
            Assert.Less(PassiveRules.Nim.InquietoRecast, PassiveRules.Nim.InquietoCooldown);
            Assert.AreEqual(0.5f, PassiveRules.Nim.InquietoRecastPenalty, Eps, "saltos de volta valem metade do dano");
        }
    }
}
