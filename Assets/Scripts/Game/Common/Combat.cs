using System.Collections.Generic;
using Arena.Core;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>Aplica golpes usando as fórmulas do núcleo e procura alvos na cena.</summary>
    public static class Combat
    {
        private static readonly Collider[] Buffer = new Collider[64];

        /// <returns>Dano causado.</returns>
        public static float Hit(Damageable attacker, Damageable target, DamageRequest request)
        {
            if (target == null || target.IsDead) return 0f;
            var attackerChampion = attacker as Champion;
            request.TargetIsMob = !target.IsHero;

            if (attackerChampion != null) attackerChampion.BeforeDealDamage(target, ref request);

            var result = DamageCalculator.Compute(
                attacker != null ? attacker.Stats : null,
                target.Stats,
                target.MaxHealth,
                request,
                Random.value);

            float dealt = target.ReceiveDamage(new DamageInfo
            {
                Source = attacker,
                Amount = result.Damage,
                Kind = request.Kind,
                Type = request.Type,
                Crit = result.Crit,
            });

            if (dealt > 0f)
            {
                target.AddBleed(attacker, result.BleedTotal);
                if (attacker != null && result.LifestealHeal > 0f) attacker.Heal(result.LifestealHeal);
                if (attacker != null)
                {
                    float antiHeal = attacker.Stats.Get(StatType.AntiHeal);
                    if (antiHeal > 0f) target.Status.AddAntiHeal(antiHeal, 3f);
                    float slowOnHit = attacker.Stats.Get(StatType.SlowOnHit);
                    if (slowOnHit > 0f && request.Kind == DamageKind.BasicAttack) target.Status.AddSlow(slowOnHit, 1.5f);
                }
                if (attackerChampion != null) attackerChampion.AfterDealDamage(target, dealt, request, result.Crit);
                FloatingText.Spawn(target.transform.position, dealt, result.Crit, request.Kind);
            }
            return dealt;
        }

        /// <summary>Inimigos vivos e visíveis num raio, mais próximos primeiro.</summary>
        public static List<Damageable> EnemiesInRadius(Vector3 center, float radius, int team, bool heroesOnly = false)
        {
            var list = new List<Damageable>();
            int count = Physics.OverlapSphereNonAlloc(center, radius, Buffer, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var d = Buffer[i].GetComponentInParent<Damageable>();
                if (d == null || d.Team == team || !d.IsTargetableBy(team) || list.Contains(d)) continue;
                if (heroesOnly && !d.IsHero) continue;
                list.Add(d);
            }
            list.Sort((a, b) =>
                (a.transform.position - center).sqrMagnitude.CompareTo((b.transform.position - center).sqrMagnitude));
            return list;
        }

        /// <summary>Alvo mais próximo no alcance, com prioridade para heróis (mira automática do GDD).</summary>
        public static Damageable NearestEnemy(Vector3 from, float range, int team)
        {
            // A mira automática não acerta herói que o time não enxerga (névoa de guerra); golpes em área acertam.
            var enemies = EnemiesInRadius(from, range, team);
            enemies.RemoveAll(e => e is Champion c && !VisionSystem.IsVisibleTo(team, c));
            foreach (var e in enemies) if (e.IsHero) return e;
            return enemies.Count > 0 ? enemies[0] : null;
        }

        public static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }
    }
}
