using System.Collections;
using System.Collections.Generic;
using Arena.Core;
using Arena.Core.Data;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>
    /// Executa habilidades a partir dos dados (forma, alcance, raio, dano). Novas habilidades com formas
    /// já existentes entram só pelo JSON.
    /// </summary>
    public static class AbilityRunner
    {
        private static readonly Color AbilityColor = new Color(1f, 0.85f, 0.3f);
        private static readonly Color SpecialColor = new Color(1f, 0.4f, 0.1f);

        /// <returns>False se a habilidade não pôde ser usada (ex.: Passo Sombrio sem alvo); a recarga não é gasta.</returns>
        public static bool Cast(Champion caster, AbilityData ability, int slot, Vector3 aimPoint, Damageable target)
        {
            switch (ability.shape)
            {
                case "Dash":
                    caster.StartCoroutine(Dash(caster, ability, slot));
                    return true;
                case "SelfPulse":
                    caster.StartCoroutine(SelfPulse(caster, ability, slot));
                    return true;
                case "TeleportBehind":
                    return TeleportBehind(caster, ability, slot);
                case "Cone":
                    caster.StartCoroutine(Cone(caster, ability, slot));
                    return true;
                case "Projectile":
                    caster.StartCoroutine(Projectile(caster, ability, slot));
                    return true;
                case "GroundCircle":
                    caster.StartCoroutine(GroundCircle(caster, ability, slot, aimPoint, 1f));
                    return true;
                case "GroundRain":
                    caster.StartCoroutine(GroundRain(caster, ability, slot, aimPoint));
                    return true;
                default:
                    Debug.LogWarning("Forma de habilidade desconhecida: " + ability.shape);
                    return false;
            }
        }


        /// <summary>Dano da habilidade antes de armadura: base × nível + parte do Dano/Poder mágico, com bônus de itens.</summary>
        public static float DamageOf(Champion caster, AbilityData ability)
        {
            var stats = caster.Stats;
            float scaling = AbilityDamage.ScalingStat(ability.scalesWith, stats.Get(StatType.Damage), stats.Get(StatType.MagicPower));
            float itemBonus = ability.isSpecial ? stats.Get(StatType.SpecialDamage) : stats.Get(StatType.AbilityDamage);
            // Especial: o valor do JSON é o do nível 4 (GDD), sem os 9% de crescimento dos níveis 1 a 3.
            if (ability.isSpecial)
                return AbilityDamage.ComputeSpecial(ability.baseDamage, ability.ratio, scaling, caster.Level, itemBonus);
            return AbilityDamage.Compute(ability.baseDamage, ability.ratio, scaling, caster.Level, itemBonus);
        }

        private static DamageRequest Request(Champion caster, AbilityData ability, float multiplier = 1f)
        {
            var type = GameDatabase.Parse<DamageType>(string.IsNullOrEmpty(ability.damageType) ? "Physical" : ability.damageType);
            var request = DamageRequest.Create(DamageOf(caster, ability) * multiplier, type,
                ability.isSpecial ? DamageKind.Special : DamageKind.Ability);
            request.ExtraBleed = ability.bleed;
            return request;
        }

        private static void ApplyOnHit(Damageable target, AbilityData ability, Vector3 pushDirection)
        {
            if (ability.slow > 0f) target.Status.AddSlow(ability.slow, ability.slowDuration > 0f ? ability.slowDuration : 1f);
            if (ability.knockback > 0f && target is Champion c) c.Push(pushDirection.normalized * ability.knockback);
        }

        private static IEnumerator Dash(Champion caster, AbilityData ability, int slot)
        {
            caster.Busy = true;
            const float duration = 0.2f;
            Vector3 dir = caster.Facing;
            var style = caster.StyleOf(ability);
            Vfx.Cast(caster, style, ability.radius + 1f);
            float travelled = 0f;
            bool hit = false;
            while (travelled < ability.range && !caster.IsDead)
            {
                float step = ability.range / duration * Time.deltaTime;
                caster.ForcedMove(dir * step);
                travelled += step;
                var first = Combat.FirstEnemyInRadius(caster.transform.position + dir * 0.6f, ability.radius, caster.Team);
                if (first != null)
                {
                    Combat.Hit(caster, first, Request(caster, ability));
                    ApplyOnHit(first, ability, dir);
                    Vfx.Impact(first.transform.position, style, ability.radius);
                    hit = true;
                    break;
                }
                yield return null;
            }
            caster.Busy = false;
            caster.OnAbilityResolved(slot, hit);
        }

        private static IEnumerator SelfPulse(Champion caster, AbilityData ability, int slot)
        {
            float elapsed = 0f;
            bool hit = false;
            float interval = ability.tickInterval > 0f ? ability.tickInterval : 0.5f;
            // Especial em volta de si (Explosão Carmesim, Nova Glacial): queda do centro para a borda e teto de 85%.
            Dictionary<Damageable, float> capUsed = ability.isSpecial ? new Dictionary<Damageable, float>() : null;
            while (elapsed < ability.duration && !caster.IsDead)
            {
                var style = caster.StyleOf(ability);
                // Escondido (arbusto, névoa ou invisível): o aviso e o anel não podem entregar onde ele está.
                if (caster.VisibleToLocal)
                {
                    GroundTelegraph.Show(caster.transform.position, ability.radius, interval * 0.8f, AbilityColor);
                    Vfx.Impact(caster.transform.position, style, ability.radius);
                }
                Vfx.Cast(caster, style, ability.radius, 360f);
                foreach (var enemy in Combat.EnemiesInRadius(caster.transform.position, ability.radius, caster.Team))
                {
                    var request = Request(caster, ability);
                    if (capUsed != null)
                    {
                        request.Falloff = SpecialFalloff.Multiplier(Combat.FlatDistance(enemy.transform.position, caster.transform.position), ability.radius);
                        capUsed.TryGetValue(enemy, out float used);
                        request.SpecialCapUsed = used;
                    }
                    float dealt = Combat.Hit(caster, enemy, request);
                    if (capUsed != null && request.Falloff > 0f) capUsed[enemy] = (capUsed.TryGetValue(enemy, out float u) ? u : 0f) + dealt / request.Falloff;
                    ApplyOnHit(enemy, ability, enemy.transform.position - caster.transform.position);
                    hit = true;
                }
                yield return new WaitForSeconds(interval);
                elapsed += interval;
            }
            caster.OnAbilityResolved(slot, hit);
        }

        private static bool TeleportBehind(Champion caster, AbilityData ability, int slot)
        {
            var target = Combat.NearestEnemy(caster.transform.position, ability.range, caster.Team);
            if (target == null) return false;
            Vector3 targetForward = target.transform.forward;
            targetForward.y = 0f;
            if (targetForward.sqrMagnitude < 0.01f) targetForward = (target.transform.position - caster.transform.position).normalized;
            var style = caster.StyleOf(ability);
            Vector3 origin = caster.transform.position;
            Vector3 destination = target.transform.position - targetForward.normalized * 1.3f;
            // Atrás do alvo há rocha, muro ou borda? Então aparece do lado de onde veio.
            if (ArenaGround.LineBlocked(target.transform.position + Vector3.up, destination + Vector3.up) || !InsideArena(destination))
            {
                Vector3 back = origin - target.transform.position;
                back.y = 0f;
                if (back.sqrMagnitude < 0.01f) back = -targetForward;
                destination = target.transform.position + back.normalized * 1.3f;
            }
            // Some num estalo de sombra e reaparece atrás do alvo; o rastro liga os dois pontos.
            // Escondida (invisível ou na névoa), nenhum efeito mostra de onde saiu nem onde apareceu.
            bool visible = caster.VisibleToLocal;
            if (visible) Vfx.Impact(origin, style, 1f);
            caster.Teleport(destination);
            caster.Face(target.transform.position - caster.transform.position);
            if (visible && style.Trail) Vfx.AfterimageLine(caster, origin, caster.transform.position, style.Color);
            if (caster.Rig != null && caster.VisibleToLocal) caster.Rig.Play(style.Pose);
            if (visible) Vfx.Impact(caster.transform.position, style, 1f);
            caster.NextHitBonus = 0.40f;
            caster.OnAbilityResolved(slot, false);
            return true;
        }

        private static bool InsideArena(Vector3 p)
        {
            const float margin = 0.6f;
            return Mathf.Abs(p.x) <= ArenaLayout.Length * 0.5f - margin && Mathf.Abs(p.z) <= ArenaLayout.Width * 0.5f - margin;
        }

        private static IEnumerator Cone(Champion caster, AbilityData ability, int slot)
        {
            int hits = Mathf.Max(1, ability.hits);
            float halfAngle = (ability.angle > 0f ? ability.angle : 90f) * 0.5f;
            var hitCount = new Dictionary<Damageable, int>();
            var capUsed = new Dictionary<Damageable, float>();
            for (int i = 0; i < hits && !caster.IsDead; i++)
            {
                var style = caster.StyleOf(ability);
                if (caster.VisibleToLocal)
                    GroundTelegraph.Show(caster.transform.position + caster.Facing * ability.range * 0.5f, ability.range * 0.5f,
                        ChampionRig.StrikeDelay + 0.05f, ability.isSpecial ? SpecialColor : AbilityColor);
                // Os cortes ímpares vão no sentido contrário (Lâminas Cruzadas: dois cortes em X).
                Vfx.Cast(caster, style, ability.range, halfAngle * 2f, i % 2 == 1);
                // O acerto espera a arma descer, para dano, empurrão e tremor da câmera saírem junto com o golpe.
                yield return new WaitForSeconds(ChampionRig.StrikeDelay);
                if (caster.IsDead) break;
                Vector3 origin = caster.transform.position;
                Vector3 forward = caster.Facing;
                if (ability.isSpecial) Vfx.Impact(origin + forward * ability.range * 0.5f, style, ability.range * 0.5f);
                foreach (var enemy in Combat.EnemiesInRadius(origin, ability.range, caster.Team))
                {
                    Vector3 to = enemy.transform.position - origin;
                    to.y = 0f;
                    if (to.sqrMagnitude > 0.25f && Vector3.Angle(forward, to) > halfAngle) continue;
                    var request = Request(caster, ability);
                    hitCount.TryGetValue(enemy, out int previous);
                    // Lâminas Cruzadas: se os dois cortes acertarem, o sangramento do segundo dobra.
                    if (previous > 0 && hits > 1) request.BleedMultiplier = 2f;
                    if (ability.isSpecial)
                    {
                        request.Falloff = SpecialFalloff.Multiplier(to.magnitude, ability.range);
                        capUsed.TryGetValue(enemy, out float used);
                        request.SpecialCapUsed = used;
                    }
                    float dealt = Combat.Hit(caster, enemy, request);
                    if (ability.isSpecial && request.Falloff > 0f) capUsed[enemy] = (capUsed.TryGetValue(enemy, out float u) ? u : 0f) + dealt / request.Falloff;
                    hitCount[enemy] = previous + 1;
                    ApplyOnHit(enemy, ability, to);
                    if (!ability.isSpecial) Vfx.Impact(enemy.transform.position, style, 0.8f);
                }
                if (i < hits - 1) yield return new WaitForSeconds(0.15f);
            }
            caster.OnAbilityResolved(slot, hitCount.Count > 0);
        }

        private static IEnumerator Projectile(Champion caster, AbilityData ability, int slot)
        {
            const float speed = 18f;
            Vector3 dir = caster.Facing;
            Vector3 pos = caster.transform.position + Vector3.up + dir * 0.6f;
            var style = caster.StyleOf(ability);
            Vfx.Cast(caster, style, ability.range);
            // A bola sai da mão quando o braço termina de arremessar, não com o braço ainda para trás.
            yield return new WaitForSeconds(ChampionRig.StrikeDelay);
            if (caster.IsDead) { caster.OnAbilityResolved(slot, false); yield break; }
            dir = caster.Facing;
            pos = caster.transform.position + Vector3.up + dir * 0.6f;
            var ball = Prims.Create(PrimitiveType.Sphere, ability.name, pos, Vector3.one * (ability.radius * 2f),
                style.Color, null, false);            float trailTimer = 0f;
            float travelled = 0f;
            bool hit = false;
            while (travelled < ability.range && !caster.IsDead)
            {
                float step = speed * Time.deltaTime;
                pos += dir * step;
                travelled += step;
                ball.transform.position = pos;
                trailTimer -= Time.deltaTime;
                if (trailTimer <= 0f)
                {
                    trailTimer = 0.04f;
                    Vfx.Flash(pos, ability.radius * 1.4f, style.Accent);
                }
                var first = Combat.FirstEnemyInRadius(new Vector3(pos.x, 0.5f, pos.z), ability.radius + 0.4f, caster.Team);
                if (first != null)
                {
                    Combat.Hit(caster, first, Request(caster, ability));
                    ApplyOnHit(first, ability, dir);
                    hit = true;
                    break;
                }
                yield return null;
            }
            Object.Destroy(ball);
            Vfx.Impact(pos, style, ability.radius + 0.6f);
            caster.OnAbilityResolved(slot, hit);
        }

        private static IEnumerator GroundCircle(Champion caster, AbilityData ability, int slot, Vector3 point, float multiplier)
        {
            point.y = 0f;
            GroundTelegraph.Show(point, ability.radius, ability.delay, ability.isSpecial ? SpecialColor : AbilityColor);
            var style = caster.StyleOf(ability);
            Vfx.Cast(caster, style, ability.radius);
            if (ability.delay > 0f) yield return new WaitForSeconds(ability.delay);
            Vfx.Impact(point, style, ability.radius);
            bool hit = Explode(caster, ability, point, multiplier);

            // Olho do Cataclismo: o Círculo Rúnico explode de novo, com metade do dano, 1 s depois.
            if (multiplier >= 1f && ability.id == "art_circulo_runico" && caster.Inventory.HasEffect("circulo_duplo"))
            {
                GroundTelegraph.Show(point, ability.radius, 1f, AbilityColor);
                yield return new WaitForSeconds(1f);
                Vfx.Impact(point, style, ability.radius * 0.8f);
                hit |= Explode(caster, ability, point, 0.5f);
            }
            caster.OnAbilityResolved(slot, hit);
        }

        private static bool Explode(Champion caster, AbilityData ability, Vector3 point, float multiplier)
        {
            bool hit = false;
            foreach (var enemy in Combat.EnemiesInRadius(point, ability.radius, caster.Team))
            {
                var request = Request(caster, ability, multiplier);
                request.Falloff = SpecialFalloff.Multiplier(Combat.FlatDistance(enemy.transform.position, point), ability.radius);
                Combat.Hit(caster, enemy, request);
                ApplyOnHit(enemy, ability, enemy.transform.position - point);
                hit = true;
            }
            return hit;
        }

        private static IEnumerator GroundRain(Champion caster, AbilityData ability, int slot, Vector3 point)
        {
            point.y = 0f;
            int drops = Mathf.Max(1, ability.hits);
            float interval = ability.duration / drops;
            GroundTelegraph.Show(point, ability.radius, ability.duration, SpecialColor);
            var style = caster.StyleOf(ability);
            Vfx.Cast(caster, style, ability.radius);
            var capUsed = new Dictionary<Damageable, float>();
            bool hit = false;
            for (int i = 0; i < drops; i++)
            {
                yield return new WaitForSeconds(interval);
                // Onde cada adaga cai segue um padrão fixo (ângulo de ouro), sem sorteio: o mesmo ponto vale
                // para o visual e para o dano, e o servidor consegue reproduzir.
                float angle = i * 137.5f * Mathf.Deg2Rad;
                float dist = ability.radius * 0.45f * Mathf.Sqrt((i + 0.5f) / drops);
                Vector3 drop = point + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * dist;
                Vfx.Impact(drop, style, ability.radius * 0.6f);
                foreach (var enemy in Combat.EnemiesInRadius(point, ability.radius, caster.Team))
                {
                    var request = Request(caster, ability);
                    // Queda medida a partir de onde a adaga caiu, dentro da área toda da especial.
                    request.Falloff = SpecialFalloff.Multiplier(Combat.FlatDistance(enemy.transform.position, drop), ability.radius);
                    capUsed.TryGetValue(enemy, out float used);
                    request.SpecialCapUsed = used;
                    float dealt = Combat.Hit(caster, enemy, request);
                    if (request.Falloff > 0f) capUsed[enemy] = used + dealt / request.Falloff;
                    hit = true;
                }
            }
            caster.OnAbilityResolved(slot, hit);
        }
    }
}
