using System.Collections.Generic;
using System.IO;
using Arena.Core.Data;
using Arena.Core.Mobs;
using NUnit.Framework;
using UnityEngine;

namespace Arena.Core.Tests
{
    /// <summary>Mobs de cada mapa (mobs.json), composição dos acampamentos e agenda do chefe (PROPOSTA).</summary>
    public class MobRulesTests
    {
        private static readonly string[] MapIds = { "brasa_fria", "bosque_do_veu", "cidadela_partida" };

        private static MobsFileData LoadFile()
        {
            string path = Path.Combine(Application.dataPath, "Resources", "Conteudo", "Mobs", "mobs.json");
            Assert.IsTrue(File.Exists(path), "mobs.json não encontrado em " + path);
            var data = JsonUtility.FromJson<MobsFileData>(File.ReadAllText(path));
            Assert.IsNotNull(data);
            return data;
        }

        [Test]
        public void AcampamentoPequenoTemDoisCombatentesEUmConjurador()
        {
            var roles = new List<MobRole>();
            for (int slot = 0; slot < MobCampRules.SmallCampSize; slot++) roles.Add(MobCampRules.RoleForSmallCampSlot(slot));
            Assert.AreEqual(2, roles.FindAll(r => r == MobRole.Combatente).Count);
            Assert.AreEqual(1, roles.FindAll(r => r == MobRole.Conjurador).Count);
        }

        [Test]
        public void CadaMapaTemOsQuatroMobsComModelo()
        {
            var file = LoadFile();
            foreach (var map in MapIds)
            {
                foreach (var role in new[] { MobRole.Combatente, MobRole.Conjurador, MobRole.Elite, MobRole.Chefe })
                {
                    var s = MobCampRules.Species(file, map, role);
                    Assert.IsNotNull(s, map + " sem " + role);
                    Assert.AreEqual(role, MobCampRules.ParseRole(s.role), map + ": papel errado em " + s.id);
                    Assert.IsFalse(string.IsNullOrEmpty(s.name), s.id + " sem nome");
                    Assert.IsNotNull(s.model, s.id + " sem modelo");
                    Assert.Greater(s.model.parts.Length, 5, s.id + " com modelo pobre demais");
                }
            }
        }

        [Test]
        public void EspeciesSaoDiferentesPorMapa()
        {
            var file = LoadFile();
            var ids = new HashSet<string>();
            foreach (var map in MapIds)
                foreach (var role in new[] { MobRole.Combatente, MobRole.Conjurador, MobRole.Elite, MobRole.Chefe })
                    Assert.IsTrue(ids.Add(MobCampRules.Species(file, map, role).id), "espécie repetida entre mapas");
            Assert.AreEqual(12, ids.Count);
        }

        [Test]
        public void EliteReforcadoUsaOVisualDoElite()
        {
            var file = LoadFile();
            foreach (var map in MapIds)
                Assert.AreSame(MobCampRules.Species(file, map, MobRole.Elite), MobCampRules.Species(file, map, MobRole.EliteReforcado));
        }

        [Test]
        public void MapaDesconhecidoUsaOsMobsDoPrimeiroMapa()
        {
            var file = LoadFile();
            Assert.IsNotNull(MobCampRules.Species(file, "mapa_que_nao_existe", MobRole.Combatente));
        }

        [Test]
        public void TodosOsPapeisTemNumeros()
        {
            var file = LoadFile();
            foreach (MobRole role in System.Enum.GetValues(typeof(MobRole)))
            {
                var stats = MobCampRules.Stats(file, role);
                Assert.IsNotNull(stats, "sem números para " + role);
                Assert.Greater(stats.health, 0f);
                Assert.Greater(stats.interval, 0f);
                Assert.Greater(stats.range, 0f);
            }
        }

        [Test]
        public void AcampamentosMantemOsNumerosDeAntes()
        {
            // Pequeno era 3 × (400 de vida, 15 de gold, 20 de XP); médio 900/50/60; grande 1800/120/150.
            var file = LoadFile();
            var fighter = MobCampRules.Stats(file, MobRole.Combatente);
            var caster = MobCampRules.Stats(file, MobRole.Conjurador);
            Assert.AreEqual(400f, fighter.health);
            Assert.AreEqual(45f, 2f * fighter.gold + caster.gold);
            Assert.AreEqual(60, 2 * fighter.xp + caster.xp);
            var elite = MobCampRules.Stats(file, MobRole.Elite);
            Assert.AreEqual(900f, elite.health);
            Assert.AreEqual(50f, elite.gold);
            var big = MobCampRules.Stats(file, MobRole.EliteReforcado);
            Assert.AreEqual(1800f, big.health);
            Assert.AreEqual(120f, big.gold);
            Assert.AreEqual(150, big.xp);
        }

        [Test]
        public void ConjuradorAtacaDeLongeEElitesTemGolpeEspecial()
        {
            var file = LoadFile();
            Assert.Greater(MobCampRules.Stats(file, MobRole.Conjurador).range, MobCampRules.Stats(file, MobRole.Combatente).range * 2f);
            foreach (var role in new[] { MobRole.Elite, MobRole.EliteReforcado, MobRole.Chefe })
            {
                var s = MobCampRules.Stats(file, role);
                Assert.Greater(s.specialCooldown, 0f, role + " sem recarga do especial");
                Assert.Greater(s.specialRadius, 0f, role + " sem raio do especial");
                Assert.Greater(s.specialWarning, 0f, role + " sem aviso no chão");
            }
        }

        [Test]
        public void EfeitosDosMobsSaoValidos()
        {
            var file = LoadFile();
            foreach (var map in file.maps)
                foreach (var s in map.species)
                {
                    if (string.IsNullOrEmpty(s.effect)) continue;
                    var effect = MobCampRules.ParseEffect(s.effect);
                    Assert.AreNotEqual(MobEffect.None, effect, s.id + ": efeito desconhecido " + s.effect);
                    Assert.Greater(s.effectDuration, 0f, s.id + " sem duração do efeito");
                    if (effect == MobEffect.Slow || effect == MobEffect.FrostFire)
                    {
                        Assert.Greater(s.effectValue, 0f);
                        Assert.LessOrEqual(s.effectValue, 0.5f, s.id + ": lentidão forte demais para um mob");
                    }
                }
        }

        [Test]
        public void VarkhunAlternaGeloEFogo()
        {
            Assert.IsFalse(MobCampRules.IsFireCast(MobEffect.FrostFire, 0));
            Assert.IsTrue(MobCampRules.IsFireCast(MobEffect.FrostFire, 1));
            Assert.IsFalse(MobCampRules.IsFireCast(MobEffect.FrostFire, 2));
            Assert.IsFalse(MobCampRules.IsFireCast(MobEffect.Root, 1));
            Assert.AreEqual(100f * 2f * MobCampRules.FireBonus, MobCampRules.SpecialDamage(100f, 2f, true), 0.001f);
            Assert.AreEqual(200f, MobCampRules.SpecialDamage(100f, 2f, false), 0.001f);
            Assert.AreEqual(0f, MobCampRules.SpecialDamage(100f, -1f, false));
        }

        [Test]
        public void ChefeNasceAosCincoMinutosNoNorte()
        {
            var schedule = new BossSchedule(300f, 180f);
            Assert.IsFalse(schedule.ShouldSpawn(299f));
            Assert.IsTrue(schedule.ShouldSpawn(300f));
            Assert.AreEqual(BossSchedule.NorthCamp, schedule.Spawn());
            Assert.IsTrue(schedule.Alive);
            Assert.IsFalse(schedule.ShouldSpawn(1000f), "só um chefe por vez");
        }

        [Test]
        public void ChefeRenasceTresMinutosDepoisAlternandoNorteESul()
        {
            var schedule = new BossSchedule(300f, 180f);
            schedule.Spawn();
            schedule.Killed(400f);
            Assert.AreEqual(580f, schedule.NextSpawnAt, 0.001f);
            Assert.IsFalse(schedule.ShouldSpawn(579f));
            Assert.IsTrue(schedule.ShouldSpawn(580f));
            Assert.AreEqual(BossSchedule.SouthCamp, schedule.Spawn());
            schedule.Killed(600f);
            Assert.AreEqual(BossSchedule.NorthCamp, schedule.Spawn());
        }

        [Test]
        public void MorteDeChefeQueNaoEstaVivoNaoMudaAgenda()
        {
            var schedule = new BossSchedule(300f, 180f);
            schedule.Killed(100f);
            Assert.AreEqual(300f, schedule.NextSpawnAt);
        }

        [Test]
        public void RecompensaDoChefeVemDoArquivo()
        {
            var boss = LoadFile().boss;
            Assert.IsNotNull(boss);
            Assert.AreEqual(300f, boss.firstSpawn, "proposta: chefe aos 5 min");
            Assert.AreEqual(180f, boss.respawn, "proposta: renasce 3 min depois");
            Assert.AreEqual(0.1f, BossRewardRules.DamageBonus(boss), 0.0001f);
            Assert.AreEqual(60f, BossRewardRules.BonusDuration(boss));
            Assert.Greater(BossRewardRules.GoldPerMember(boss), 0f);
            Assert.AreEqual(0f, BossRewardRules.GoldPerMember(null));
            Assert.AreEqual(1f, BossRewardRules.DamageBonus(new BossData { damageBonus = 5f }), "bônus nunca passa de 100%");
        }

        [Test]
        public void MapasDoArquivoDeMobsExistem()
        {
            var file = LoadFile();
            string folder = Path.Combine(Application.dataPath, "Resources", "Conteudo", "Mapas");
            var ids = new HashSet<string>();
            foreach (var f in Directory.GetFiles(folder, "*.json"))
            {
                var map = JsonUtility.FromJson<MapIdOnly>(File.ReadAllText(f));
                if (map != null && !string.IsNullOrEmpty(map.id)) ids.Add(map.id);
            }
            foreach (var m in file.maps) Assert.IsTrue(ids.Contains(m.map), "mapa " + m.map + " não existe em Conteudo/Mapas");
            foreach (var id in ids) Assert.IsTrue(System.Array.Exists(file.maps, m => m.map == id), "mapa " + id + " sem mobs");
        }

        [System.Serializable]
        private sealed class MapIdOnly
        {
            public string id;
        }
    }
}
