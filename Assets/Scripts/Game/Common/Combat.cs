using System.Collections.Generic;
using Arena.Core;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>Aplica golpes usando as fórmulas do núcleo e procura alvos na cena.</summary>
    public static class Combat
    {
        private static readonly Collider[] Buffer = new Collider[64];

        /// <summary>Todo golpe que causou dano (atacante, alvo, tipo, dano). Usado por testes e estatísticas de balanceamento.</summary>
        public static event System.Action<Damageable, Damageable, DamageKind, float> HitDealt;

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
                // Quem leva golpe de um inimigo aparece no mapa para o time dele por um instante (mesmo no arbusto).
                if (attacker != null && target is Champion spotted && attacker.Team != spotted.Team && attacker.Team >= 0)
                    VisionSystem.Spot(spotted, attacker.Team);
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
                HitDealt?.Invoke(attacker, target, request.Kind, dealt);
                // Número de dano só sobre quem o jogador enxerga: senão o número entrega o inimigo escondido no arbusto.
                // Mob escondido na névoa também não mostra número (entregaria quem está farmando lá).
                if ((!(target is Champion tc) || tc.VisibleToLocal) && !(target is Mob tm && tm.HiddenByFog))
                    FloatingText.Spawn(target.transform.position, dealt, result.Crit, request.Kind);
            }
            return dealt;
        }

        /// <summary>Inimigos vivos num raio, mais próximos primeiro. Inclui invisíveis e escondidos: golpe em área acerta e revela.</summary>
        public static List<Damageable> EnemiesInRadius(Vector3 center, float radius, int team, bool heroesOnly = false)
        {
            var list = new List<Damageable>();
            int count = Physics.OverlapSphereNonAlloc(center, radius, Buffer, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var d = Buffer[i].GetComponentInParent<Damageable>();
                if (d == null || d.Team == team || !d.IsHittableBy(team) || list.Contains(d)) continue;
                if (heroesOnly && !d.IsHero) continue;
                list.Add(d);
            }
            list.Sort((a, b) =>
                (a.transform.position - center).sqrMagnitude.CompareTo((b.transform.position - center).sqrMagnitude));
            return list;
        }

        /// <summary>Preenche <paramref name="results"/> com os inimigos vivos no raio, sem alocar (investida que atravessa).</summary>
        public static void EnemiesInRadius(Vector3 center, float radius, int team, List<Damageable> results)
        {
            results.Clear();
            int count = Physics.OverlapSphereNonAlloc(center, radius, Buffer, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var d = Buffer[i].GetComponentInParent<Damageable>();
                if (d == null || d.Team == team || !d.IsHittableBy(team) || results.Contains(d)) continue;
                results.Add(d);
            }
        }

        /// <summary>Campeões vivos do time num raio, incluindo quem usou (especiais de Suporte).</summary>
        public static List<Champion> AlliesInRadius(Vector3 center, float radius, int team)
        {
            var list = new List<Champion>();
            int count = Physics.OverlapSphereNonAlloc(center, radius, Buffer, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var c = Buffer[i].GetComponentInParent<Champion>();
                if (c == null || c.Team != team || c.IsDead || list.Contains(c)) continue;
                list.Add(c);
            }
            return list;
        }

        /// <summary>Preenche <paramref name="results"/> com os campeões vivos do time no raio, sem alocar (passivas).</summary>
        public static void AlliesInRadius(Vector3 center, float radius, int team, List<Champion> results)
        {
            results.Clear();
            int count = Physics.OverlapSphereNonAlloc(center, radius, Buffer, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var c = Buffer[i].GetComponentInParent<Champion>();
                if (c == null || c.Team != team || c.IsDead || results.Contains(c)) continue;
                results.Add(c);
            }
        }

        /// <summary>Alvo mais próximo no alcance, com prioridade para heróis (mira automática do GDD). Não aloca: roda todo quadro.</summary>
        public static Damageable NearestEnemy(Vector3 from, float range, int team)
        {
            // A mira automática não acerta herói que o time não enxerga (névoa de guerra); golpes em área acertam.
            Damageable bestHero = null, bestAny = null;
            float heroDist = float.MaxValue, anyDist = float.MaxValue;
            int count = Physics.OverlapSphereNonAlloc(from, range, Buffer, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var d = Buffer[i].GetComponentInParent<Damageable>();
                if (d == null || d.Team == team || !d.IsTargetableBy(team)) continue;
                if (d is Champion c && !VisionSystem.IsVisibleTo(team, c)) continue;
                float dist = (d.transform.position - from).sqrMagnitude;
                if (d.IsHero && dist < heroDist) { bestHero = d; heroDist = dist; }
                if (dist < anyDist) { bestAny = d; anyDist = dist; }
            }
            return bestHero != null ? bestHero : bestAny;
        }

        /// <summary>Inimigo mais próximo num raio, sem filtro de visão nem de invisibilidade e sem alocar (investidas e projéteis).</summary>
        public static Damageable FirstEnemyInRadius(Vector3 center, float radius, int team)
        {
            Damageable best = null;
            float bestDist = float.MaxValue;
            int count = Physics.OverlapSphereNonAlloc(center, radius, Buffer, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var d = Buffer[i].GetComponentInParent<Damageable>();
                if (d == null || d.Team == team || !d.IsHittableBy(team)) continue;
                float dist = (d.transform.position - center).sqrMagnitude;
                if (dist < bestDist) { best = d; bestDist = dist; }
            }
            return best;
        }

        public static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }
    }
}
