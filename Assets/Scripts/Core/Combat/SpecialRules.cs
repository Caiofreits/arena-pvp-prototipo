using System;

namespace Arena.Core
{
    /// <summary>
    /// Tipos de especial (GDD, decidido com Caio em 29/11): cada campeão tem a própria especial, de Dano,
    /// Controle ou Suporte. Os números de cada especial ficam no JSON do personagem; aqui ficam os limites
    /// e os valores padrão de cada tipo, que o jogo aplica por cima do JSON.
    /// </summary>
    public enum SpecialKind
    {
        Damage,
        Control,
        Support,
    }

    /// <summary>Limites das especiais de Controle: prender ou atordoar até 1,5 s, lentidão até 50% por 2 s.</summary>
    public static class ControlSpecial
    {
        public const float MaxDisableSeconds = 1.5f;
        public const float MaxSlow = 0.5f;
        public const float MaxSlowSeconds = 2f;
        /// <summary>Cerca de metade do dano de uma especial de Dano (380 a 500): no máximo 250 de base.</summary>
        public const float MaxBaseDamage = 250f;

        /// <summary>Tempo de prender ou atordoar dentro do limite.</summary>
        public static float ClampDisable(float seconds) => Clamp(seconds, 0f, MaxDisableSeconds);

        public static float ClampSlow(float slow) => Clamp(slow, 0f, MaxSlow);
        public static float ClampSlowSeconds(float seconds) => Clamp(seconds, 0f, MaxSlowSeconds);

        internal static float Clamp(float v, float min, float max) => Math.Max(min, Math.Min(max, v));
    }

    /// <summary>
    /// Especiais de Suporte: área de 6 m em volta de si que pega o próprio campeão e os aliados. 1 efeito com força
    /// total ou 2 efeitos com 60% da força cada. Valores de força total (proposta aprovada em 29/11):
    /// cura de 15% da vida máxima em 3 s, redução de dano de 20% por 4 s, inimigos imóveis por 0,8 s numa área de 3 m,
    /// e aceleração (+30% de velocidade de ataque acima do teto dos itens e recargas das habilidades 1 e 2
    /// 40% mais rápidas) por 5 s.
    /// </summary>
    public static class SupportSpecial
    {
        public const float AllyRadius = 6f;
        public const float DualEffectStrength = 0.6f;

        public const float HealOfMaxHealth = 0.15f;
        public const float HealSeconds = 3f;

        public const float DamageReduction = 0.20f;
        public const float DamageReductionSeconds = 4f;

        public const float RootSeconds = 0.8f;
        public const float RootRadius = 3f;

        public const float AttackSpeedBonus = 0.30f;
        public const float CooldownRateBonus = 0.40f;
        public const float AccelerationSeconds = 5f;

        /// <summary>Força de cada efeito: 100% com 1 efeito, 60% com 2 ou mais.</summary>
        public static float Strength(int effectCount) => effectCount >= 2 ? DualEffectStrength : 1f;

        /// <summary>Tempo que o Suporte prende, sempre menor que o do Controle (no máximo 0,8 s).</summary>
        public static float ClampRoot(float seconds) => ControlSpecial.Clamp(seconds, 0f, RootSeconds);

        public static float ClampHeal(float fraction) => ControlSpecial.Clamp(fraction, 0f, HealOfMaxHealth);
        public static float ClampDamageReduction(float fraction) => ControlSpecial.Clamp(fraction, 0f, DamageReduction);
        public static float ClampAttackSpeed(float bonus) => ControlSpecial.Clamp(bonus, 0f, AttackSpeedBonus);
        public static float ClampCooldownRate(float bonus) => ControlSpecial.Clamp(bonus, 0f, CooldownRateBonus);
    }

    /// <summary>Redução de dano temporária (passivas e especiais) somada, com teto de 35% no total.</summary>
    public static class DamageReductionRules
    {
        public const float MaxTotal = 0.35f;

        public static float Total(float sumOfSources) => ControlSpecial.Clamp(sumOfSources, 0f, MaxTotal);
    }

    /// <summary>
    /// Velocidade de ataque: itens até +50% (teto em <see cref="StatCaps"/>); a aceleração do Suporte soma por cima.
    /// </summary>
    public static class AttackSpeedRules
    {
        public static float Interval(float baseInterval, float cappedItemBonus, float temporaryBonus)
        {
            return baseInterval / (1f + Math.Max(0f, cappedItemBonus) + Math.Max(0f, temporaryBonus));
        }

        /// <summary>Quanto a recarga anda num quadro: recargas 40% mais rápidas andam 1,4 × dt.</summary>
        public static float CooldownStep(float dt, float rateBonus) => dt * (1f + Math.Max(0f, rateBonus));
    }
}
