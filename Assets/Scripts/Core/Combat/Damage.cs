using System;

namespace Arena.Core
{
    public enum DamageType
    {
        Physical,
        Magic,
        True,
    }

    public enum DamageKind
    {
        BasicAttack,
        Ability,
        Special,
        Bleed,
        Mob,
    }

    /// <summary>Um golpe antes de armadura e crítico.</summary>
    public struct DamageRequest
    {
        public float Amount;
        public DamageType Type;
        public DamageKind Kind;
        public bool CanCrit;
        public bool ForceCrit;
        /// <summary>Multiplicador de queda por distância (especiais). 1 = epicentro.</summary>
        public float Falloff;
        /// <summary>Sangramento extra do golpe (habilidade), somado ao do atacante.</summary>
        public float ExtraBleed;
        /// <summary>Multiplica o sangramento total (ex.: Lâminas Cruzadas com os dois cortes).</summary>
        public float BleedMultiplier;
        public bool TargetIsMob;
        /// <summary>Dano de especial já causado ao alvo neste mesmo lançamento (antes da queda), para o teto valer por lançamento.</summary>
        public float SpecialCapUsed;
        /// <summary>De qual botão veio o golpe: 0 e 1 = habilidades, 2 = especial, -1 = básico, passiva ou outro.</summary>
        public int AbilitySlot;

        public static DamageRequest Create(float amount, DamageType type, DamageKind kind)
        {
            return new DamageRequest
            {
                Amount = amount,
                Type = type,
                Kind = kind,
                CanCrit = kind == DamageKind.BasicAttack,
                Falloff = 1f,
                BleedMultiplier = 1f,
                AbilitySlot = -1,
            };
        }
    }

    public struct DamageResult
    {
        public float Damage;
        public bool Crit;
        /// <summary>Dano total de sangramento a aplicar ao longo de <see cref="DamageCalculator.BleedDuration"/>.</summary>
        public float BleedTotal;
        /// <summary>Cura do atacante por vampirismo (antes do anti-cura que ele estiver sofrendo).</summary>
        public float LifestealHeal;
    }

    /// <summary>
    /// Fórmulas de dano do GDD. Armadura é % de redução direta (teto de 30% vindo de itens),
    /// reduzida pela penetração do atacante. Crítico causa 175%.
    /// </summary>
    public static class DamageCalculator
    {
        public const float CritMultiplier = 1.75f;
        public const float BleedDuration = 3f;
        public const float SpecialCapOfMaxHealth = 0.85f;
        public const float LifestealVsMobs = 0.5f;

        /// <param name="randomValue">Número entre 0 e 1 para sortear o crítico.</param>
        public static DamageResult Compute(StatBlock attacker, StatBlock target, float targetMaxHealth,
            DamageRequest request, double randomValue)
        {
            attacker = attacker ?? new StatBlock();
            target = target ?? new StatBlock();
            var result = new DamageResult();
            float amount = Math.Max(0f, request.Amount);

            if (request.Kind == DamageKind.BasicAttack && !request.TargetIsMob)
                amount += targetMaxHealth * attacker.Get(StatType.MaxHealthDamage);

            if (request.ForceCrit || (request.CanCrit && randomValue < attacker.Get(StatType.CritChance)))
            {
                float extra = (CritMultiplier - 1f) * (1f - Clamp01(target.Get(StatType.AntiCrit)));
                amount *= 1f + extra;
                result.Crit = true;
            }

            amount *= 1f - EffectiveArmor(attacker, target, request.Type);

            float falloff = request.Falloff <= 0f ? 0f : Math.Min(1f, request.Falloff);
            bool cappedSpecial = request.Kind == DamageKind.Special && !request.TargetIsMob;
            float capLeft = float.MaxValue;
            if (cappedSpecial)
            {
                // Teto: no epicentro, no máximo 85% da vida máxima do alvo (já depois da armadura).
                capLeft = Math.Max(0f, targetMaxHealth * SpecialCapOfMaxHealth - Math.Max(0f, request.SpecialCapUsed));
                amount = Math.Min(amount, capLeft);
            }
            amount *= falloff;

            result.Damage = amount;

            if (request.Kind != DamageKind.Bleed && request.Kind != DamageKind.Mob)
            {
                float bleed = attacker.Get(StatType.Bleed) + request.ExtraBleed;
                bleed *= request.BleedMultiplier <= 0f ? 1f : request.BleedMultiplier;
                result.BleedTotal = amount * bleed * (1f - Clamp01(target.Get(StatType.AntiBleed)));
                // O sangramento de uma especial entra no mesmo teto de 85%: golpe + sangramento nunca passam dele.
                if (cappedSpecial)
                    result.BleedTotal = Math.Min(result.BleedTotal, Math.Max(0f, capLeft * falloff - amount));
            }

            float lifesteal = attacker.Get(StatType.Lifesteal);
            if (request.TargetIsMob) lifesteal *= LifestealVsMobs;
            result.LifestealHeal = amount * lifesteal;
            return result;
        }

        public static float EffectiveArmor(StatBlock attacker, StatBlock target, DamageType type)
        {
            switch (type)
            {
                case DamageType.Physical:
                    return Math.Min(StatCaps.Armor, target.Get(StatType.PhysicalArmor)) *
                           (1f - Clamp01(attacker.Get(StatType.PhysicalPenetration)));
                case DamageType.Magic:
                    return Math.Min(StatCaps.Armor, target.Get(StatType.MagicArmor)) *
                           (1f - Clamp01(attacker.Get(StatType.MagicPenetration)));
                default:
                    return 0f;
            }
        }

        /// <summary>Cura recebida depois do anti-cura aplicado ao curado.</summary>
        public static float ApplyAntiHeal(float heal, float antiHealOnTarget)
        {
            return Math.Max(0f, heal) * (1f - Clamp01(antiHealOnTarget));
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }

    /// <summary>
    /// Dano de habilidade = valor base × crescimento por nível + parte do Dano ou do Poder mágico,
    /// multiplicado pelo bônus de itens (normais até +80%, especiais até +170%).
    /// </summary>
    public static class AbilityDamage
    {
        /// <summary>
        /// Habilidade mista (scalesWith "Hybrid"): cada atributo vale metade da proporção, para um campeão misto
        /// não ganhar o dobro somando itens de dano e de poder mágico.
        /// </summary>
        public const float HybridShare = 0.5f;

        /// <summary>Atributo que multiplica a proporção da habilidade: Damage, MagicPower ou Hybrid (metade de cada).</summary>
        public static float ScalingStat(string scalesWith, float damage, float magicPower)
        {
            if (scalesWith == "MagicPower") return magicPower;
            if (scalesWith == "Hybrid") return HybridShare * (damage + magicPower);
            return damage;
        }

        public static float Compute(float baseValue, float ratio, float scalingStat, int level,
            float itemDamageBonus)
        {
            float raw = baseValue * LevelGrowth.DamageScaleAt(level) + ratio * scalingStat;
            return raw * (1f + Math.Max(0f, itemDamageBonus));
        }

        /// <summary>
        /// Dano da especial: o valor base do GDD já é o do nível 4 (quando a especial libera), então o crescimento
        /// por nível conta a partir dali (nível 4 = 100% do valor base, +3% por nível acima).
        /// </summary>
        public static float ComputeSpecial(float baseValue, float ratio, float scalingStat, int level, float itemDamageBonus)
        {
            float growth = LevelGrowth.DamageScaleAt(level) / LevelGrowth.DamageScaleAt(LevelGrowth.SpecialUnlockLevel);
            float raw = baseValue * growth + ratio * scalingStat;
            return raw * (1f + Math.Max(0f, itemDamageBonus));
        }
    }

    /// <summary>
    /// Queda de dano das especiais: 100% até 1 m do centro, caindo de forma linear até 40% na borda.
    /// </summary>
    public static class SpecialFalloff
    {
        public const float CenterRadius = 1f;
        public const float EdgeMultiplier = 0.4f;

        public static float Multiplier(float distance, float radius)
        {
            if (distance < 0f) distance = 0f;
            if (distance > radius) return 0f;
            if (distance <= CenterRadius || radius <= CenterRadius) return 1f;
            float t = (distance - CenterRadius) / (radius - CenterRadius);
            return 1f + (EdgeMultiplier - 1f) * t;
        }
    }

    /// <summary>Pontuação de destaque (MVP): 3×abates + 1,5×assistências + dano/1000 − mortes.</summary>
    public static class MvpScore
    {
        public static float Compute(int kills, int assists, float damage, int deaths)
        {
            return 3f * kills + 1.5f * assists + damage / 1000f - deaths;
        }
    }
}
