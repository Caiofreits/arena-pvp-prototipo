using System;
using System.Collections.Generic;
using System.IO;
using Arena.Core;
using Arena.Core.Data;
using NUnit.Framework;
using UnityEngine;

namespace Arena.Core.Tests
{
    /// <summary>
    /// Uma especial própria por personagem, em 3 tipos (decidido com Caio, 29/11): Dano, Controle e Suporte.
    /// Testa os limites de cada tipo no Core e confere os JSON dos 30 campeões contra esses limites.
    /// </summary>
    public class EspeciaisTests
    {
        private const float Eps = 0.0001f;

        // ---------- Regras do Core ----------

        [Test]
        public void Controle_PrendeOuAtordoaNoMaximo1Segundo5_ELentidaoAte50PorCento2Segundos()
        {
            Assert.AreEqual(1.5f, ControlSpecial.ClampDisable(3f), Eps);
            Assert.AreEqual(1.2f, ControlSpecial.ClampDisable(1.2f), Eps);
            Assert.AreEqual(0f, ControlSpecial.ClampDisable(-1f), Eps);
            Assert.AreEqual(0.5f, ControlSpecial.ClampSlow(0.8f), Eps);
            Assert.AreEqual(2f, ControlSpecial.ClampSlowSeconds(5f), Eps);
        }

        [Test]
        public void Suporte_ValoresDeForcaTotal()
        {
            Assert.AreEqual(6f, SupportSpecial.AllyRadius, Eps);
            Assert.AreEqual(0.15f, SupportSpecial.HealOfMaxHealth, Eps);
            Assert.AreEqual(3f, SupportSpecial.HealSeconds, Eps);
            Assert.AreEqual(0.20f, SupportSpecial.DamageReduction, Eps);
            Assert.AreEqual(4f, SupportSpecial.DamageReductionSeconds, Eps);
            Assert.AreEqual(0.8f, SupportSpecial.RootSeconds, Eps);
            Assert.AreEqual(3f, SupportSpecial.RootRadius, Eps);
            Assert.AreEqual(0.30f, SupportSpecial.AttackSpeedBonus, Eps);
            Assert.AreEqual(0.40f, SupportSpecial.CooldownRateBonus, Eps);
            Assert.AreEqual(5f, SupportSpecial.AccelerationSeconds, Eps);
        }

        [Test]
        public void Suporte_DoisEfeitosValem60PorCentoCada()
        {
            Assert.AreEqual(1f, SupportSpecial.Strength(1), Eps);
            Assert.AreEqual(0.6f, SupportSpecial.Strength(2), Eps);
            // Aceleração com 2 efeitos: +18% de velocidade de ataque e recargas 24% mais rápidas.
            Assert.AreEqual(0.18f, SupportSpecial.AttackSpeedBonus * SupportSpecial.Strength(2), Eps);
            Assert.AreEqual(0.24f, SupportSpecial.CooldownRateBonus * SupportSpecial.Strength(2), Eps);
        }

        [Test]
        public void Suporte_PrendeMenosQueControle()
        {
            Assert.Less(SupportSpecial.RootSeconds, ControlSpecial.MaxDisableSeconds);
            Assert.AreEqual(0.8f, SupportSpecial.ClampRoot(1.5f), Eps);
            Assert.AreEqual(0.15f, SupportSpecial.ClampHeal(0.5f), Eps);
            Assert.AreEqual(0.20f, SupportSpecial.ClampDamageReduction(0.3f), Eps);
        }

        [Test]
        public void ReducaoDeDano_SomaComTetoDe35PorCento()
        {
            Assert.AreEqual(0.35f, DamageReductionRules.MaxTotal, Eps);
            Assert.AreEqual(0.10f, DamageReductionRules.Total(0.10f), Eps);
            // Juramento do Escudo (20%) + Casca Milenar (15%) + Memória das Eras (6%) passaria de 35%.
            Assert.AreEqual(0.35f, DamageReductionRules.Total(0.20f + 0.15f + 0.06f), Eps);
            Assert.AreEqual(0f, DamageReductionRules.Total(-0.1f), Eps);
        }

        [Test]
        public void Aceleracao_PassaDoTetoDeVelocidadeDeAtaqueDosItens()
        {
            float comItensNoTeto = AttackSpeedRules.Interval(1f, StatCaps.AttackSpeed, 0f);
            float comAceleracao = AttackSpeedRules.Interval(1f, StatCaps.AttackSpeed, SupportSpecial.AttackSpeedBonus);
            Assert.AreEqual(1f / 1.5f, comItensNoTeto, Eps);
            Assert.AreEqual(1f / 1.8f, comAceleracao, Eps);
        }

        [Test]
        public void Aceleracao_RecargasAndam40PorCentoMaisRapido()
        {
            Assert.AreEqual(1f, AttackSpeedRules.CooldownStep(1f, 0f), Eps);
            Assert.AreEqual(1.4f, AttackSpeedRules.CooldownStep(1f, SupportSpecial.CooldownRateBonus), Eps);
            // 5 s de aceleração tiram 2 s de cada recarga.
            Assert.AreEqual(2f, AttackSpeedRules.CooldownStep(SupportSpecial.AccelerationSeconds, 0.4f) - SupportSpecial.AccelerationSeconds, Eps);
        }

        // ---------- Conteúdo: os 30 campeões ----------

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

        private static AbilityData SpecialOf(ChampionFile file)
        {
            foreach (var a in file.abilities)
                if (a.id == file.champion.special) return a;
            return null;
        }

        /// <summary>Dano total do lançamento: soma dos golpes das especiais com várias partes.</summary>
        private static float TotalBase(AbilityData a)
        {
            int parts = 1;
            if (a.shape == "GroundRain" || a.shape == "LineBursts") parts = Math.Max(1, a.hits);
            else if (a.shape == "SelfPulse" && a.tickInterval > 0f) parts = Math.Max(1, (int)Math.Ceiling(a.duration / a.tickInterval - 0.001f));
            return a.baseDamage * parts;
        }

        [Test]
        public void CadaCampeaoTemAPropriaEspecial_NoProprioArquivo()
        {
            var files = LoadChampionFiles();
            Assert.AreEqual(30, files.Count, "Elenco de 30 campeões");
            var seen = new HashSet<string>();
            foreach (var f in files)
            {
                var special = SpecialOf(f);
                Assert.IsNotNull(special, f.champion.id + ": a especial precisa estar no arquivo do personagem");
                Assert.IsTrue(special.isSpecial, f.champion.id);
                Assert.IsTrue(seen.Add(special.id), "Especial repetida: " + special.id);
            }
        }

        [Test]
        public void TiposDeEspecial_18Dano7Controle5Suporte()
        {
            int damage = 0, control = 0, support = 0;
            foreach (var f in LoadChampionFiles())
            {
                var kind = GameDatabase.Parse<SpecialKind>(SpecialOf(f).specialKind);
                if (kind == SpecialKind.Damage) damage++;
                else if (kind == SpecialKind.Control) control++;
                else support++;
            }
            Assert.AreEqual(18, damage);
            Assert.AreEqual(7, control);
            Assert.AreEqual(5, support);
        }

        [Test]
        public void EspeciaisDeDano_Base380a500_Recarga60a90()
        {
            foreach (var f in LoadChampionFiles())
            {
                var s = SpecialOf(f);
                if (s.specialKind != "Damage") continue;
                float total = TotalBase(s);
                Assert.That(total, Is.InRange(380f, 500f), s.id + " dano base total");
                Assert.That(s.cooldown, Is.InRange(60f, 90f), s.id + " recarga");
            }
        }

        [Test]
        public void EspeciaisDeControle_DentroDosLimites()
        {
            foreach (var f in LoadChampionFiles())
            {
                var s = SpecialOf(f);
                if (s.specialKind != "Control") continue;
                Assert.LessOrEqual(s.root, ControlSpecial.MaxDisableSeconds, s.id);
                Assert.LessOrEqual(s.stun, ControlSpecial.MaxDisableSeconds, s.id);
                Assert.LessOrEqual(s.slow, ControlSpecial.MaxSlow, s.id);
                Assert.LessOrEqual(s.slowDuration, ControlSpecial.MaxSlowSeconds, s.id);
                Assert.IsTrue(s.root > 0f || s.stun > 0f || s.slow > 0f || s.knockback != 0f, s.id + " precisa controlar");
                Assert.LessOrEqual(TotalBase(s), ControlSpecial.MaxBaseDamage, s.id + " dano de Controle é cerca de metade");
                Assert.That(s.cooldown, Is.InRange(70f, 90f), s.id + " recarga");
            }
        }

        [Test]
        public void EspeciaisDeSuporte_UmEfeitoCheioOuDoisCom60PorCento()
        {
            foreach (var f in LoadChampionFiles())
            {
                var s = SpecialOf(f);
                if (s.specialKind != "Support") continue;
                Assert.AreEqual("SupportPulse", s.shape, s.id);
                int effects = 0;
                if (s.allyHeal > 0f) effects++;
                if (s.allyDamageReduction > 0f) effects++;
                if (s.allyAttackSpeed > 0f || s.allyCooldownRate > 0f) effects++;
                if (s.root > 0f) effects++;
                Assert.That(effects, Is.InRange(1, 2), s.id);
                float k = SupportSpecial.Strength(effects);
                Assert.LessOrEqual(s.allyHeal, SupportSpecial.HealOfMaxHealth * k + Eps, s.id);
                Assert.LessOrEqual(s.allyDamageReduction, SupportSpecial.DamageReduction * k + Eps, s.id);
                Assert.LessOrEqual(s.allyAttackSpeed, SupportSpecial.AttackSpeedBonus * k + Eps, s.id);
                Assert.LessOrEqual(s.allyCooldownRate, SupportSpecial.CooldownRateBonus * k + Eps, s.id);
                // Prender com 2 efeitos: 60% de 0,8 s arredondado para 0,5 s.
                Assert.LessOrEqual(s.root, SupportSpecial.RootSeconds * k + 0.05f, s.id);
                Assert.That(s.cooldown, Is.InRange(80f, 90f), s.id + " recarga");
            }
        }
    }
}
