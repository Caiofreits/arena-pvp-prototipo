using Arena.Core;
using Arena.Core.Mobs;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>
    /// PROPOSTA DE CHEFE (para o Caio validar): um chefe por partida, do mapa atual.
    /// Nasce aos 5 min no acampamento grande do norte; ao morrer, renasce 3 min depois alternando norte e sul
    /// (números em mobs.json, regra em <see cref="BossSchedule"/>). Enquanto o chefe ocupa um acampamento grande,
    /// o elite reforçado daquele acampamento some; o outro acampamento grande continua com o seu.
    /// Recompensa: gold para cada campeão do time de quem deu o último golpe e +10% de dano por 60 s.
    /// Só funciona com a partida rodando (no menu, nada acontece).
    /// </summary>
    public sealed class BossDirector : MonoBehaviour
    {
        private const string BuffKey = "chefe";

        private BossSchedule _schedule;
        private readonly Mob[] _campElites = new Mob[2];
        private readonly Vector3[] _campPositions = new Vector3[2];
        private Mob _boss;
        private float _cleanupAt = -1f;

        public static BossDirector Create(Transform parent, Mob northElite, Vector3 northCamp, Mob southElite, Vector3 southCamp)
        {
            var boss = MobCatalog.File.boss;
            if (boss == null || MobCatalog.Species(MobRole.Chefe) == null) return null;
            var director = new GameObject("Chefe (diretor)").AddComponent<BossDirector>();
            director.transform.SetParent(parent, false);
            director._schedule = new BossSchedule(boss.firstSpawn, boss.respawn);
            director._campElites[BossSchedule.NorthCamp] = northElite;
            director._campElites[BossSchedule.SouthCamp] = southElite;
            director._campPositions[BossSchedule.NorthCamp] = northCamp;
            director._campPositions[BossSchedule.SouthCamp] = southCamp;
            return director;
        }

        private void Update()
        {
            var match = MatchManager.Instance;
            if (match == null || match.State == null) return;
            float now = MatchManager.MatchSeconds;

            if (_cleanupAt >= 0f && now >= _cleanupAt && _boss != null)
            {
                Destroy(_boss.gameObject);
                _boss = null;
                _cleanupAt = -1f;
            }
            if (_schedule.ShouldSpawn(now) && _boss == null) SpawnBoss(match);
        }

        private void SpawnBoss(MatchManager match)
        {
            int camp = _schedule.Spawn();
            var elite = _campElites[camp];
            if (elite != null) elite.SetSuppressed(true);
            _boss = Mob.Spawn(MobKind.Chefe, _campPositions[camp], transform.parent);
            _boss.Killed = OnBossKilled;
            match.AddFeed(_boss.DisplayName + " despertou no " + (camp == BossSchedule.NorthCamp ? "norte" : "sul") + "!");
        }

        private void OnBossKilled(Mob boss, Champion killer)
        {
            var match = MatchManager.Instance;
            float now = MatchManager.MatchSeconds;
            _schedule.Killed(now);
            _cleanupAt = now + 3f;
            var elite = _campElites[_schedule.CurrentCamp];
            if (elite != null) elite.SetSuppressed(false);
            if (match == null || killer == null) return;

            var data = MobCatalog.File.boss;
            float gold = BossRewardRules.GoldPerMember(data);
            float bonus = BossRewardRules.DamageBonus(data);
            float duration = BossRewardRules.BonusDuration(data);
            foreach (var c in match.Champions)
            {
                if (c == null || c.Team != killer.Team) continue;
                c.Wallet.Add(GoldRules.Apply(gold, now));
                if (bonus > 0f && duration > 0f) c.Status.AddDamageBonus(BuffKey, bonus, duration);
            }
            match.AddFeed(killer.DisplayName + " derrotou " + boss.DisplayName + ": time " + (killer.Team + 1) + " ganhou gold e +" +
                          Mathf.RoundToInt(bonus * 100f) + "% de dano por " + Mathf.RoundToInt(duration) + " s.");
        }
    }
}
