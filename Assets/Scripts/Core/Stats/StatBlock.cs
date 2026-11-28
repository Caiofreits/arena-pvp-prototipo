using System;
using System.Collections.Generic;

namespace Arena.Core
{
    /// <summary>Soma simples de atributos.</summary>
    public sealed class StatBlock
    {
        private readonly Dictionary<StatType, float> _values = new Dictionary<StatType, float>();

        public float Get(StatType type)
        {
            return _values.TryGetValue(type, out var v) ? v : 0f;
        }

        public void Set(StatType type, float value)
        {
            _values[type] = value;
        }

        public void Add(StatType type, float value)
        {
            _values[type] = Get(type) + value;
        }

        public void Add(StatBlock other, float multiplier = 1f)
        {
            if (other == null) return;
            foreach (var pair in other._values)
                Add(pair.Key, pair.Value * multiplier);
        }

        public IEnumerable<KeyValuePair<StatType, float>> All => _values;

        public StatBlock Clone()
        {
            var copy = new StatBlock();
            copy.Add(this);
            return copy;
        }

        public override string ToString()
        {
            var parts = new List<string>();
            foreach (var pair in _values) parts.Add(pair.Key + "=" + pair.Value.ToString("0.###"));
            return string.Join(", ", parts.ToArray());
        }
    }

    /// <summary>
    /// Tetos dos bônus vindos de itens (GDD, Tetos por atributo, decidido em 28/11).
    /// Habilidades temporárias somam por cima destes tetos.
    /// </summary>
    public static class StatCaps
    {
        public const float MoveSpeed = 0.40f;
        public const float AttackSpeed = 0.50f;
        public const float MaxHealthOfClassBase = 0.70f;
        public const float Armor = 0.30f;
        public const float SpecialDamage = 1.70f;
        public const float AbilityDamage = 0.80f;
        public const float OtherPercent = 1.00f;

        /// <summary>
        /// Aplica os tetos à soma dos itens. <paramref name="classBaseHealth"/> é a vida da classe no nível atual.
        /// Dano e Poder mágico não têm teto (ataque básico segue os itens).
        /// </summary>
        public static StatBlock ApplyToItemBonus(StatBlock itemSum, float classBaseHealth)
        {
            var capped = new StatBlock();
            foreach (var pair in itemSum.All)
                capped.Set(pair.Key, Cap(pair.Key, pair.Value, classBaseHealth));
            return capped;
        }

        public static float Cap(StatType type, float value, float classBaseHealth)
        {
            switch (type)
            {
                case StatType.Damage:
                case StatType.MagicPower:
                    return Math.Max(0f, value);
                case StatType.MaxHealth:
                    return Clamp(value, 0f, classBaseHealth * MaxHealthOfClassBase);
                case StatType.MoveSpeed:
                    return Clamp(value, 0f, MoveSpeed);
                case StatType.AttackSpeed:
                    return Clamp(value, 0f, AttackSpeed);
                case StatType.PhysicalArmor:
                case StatType.MagicArmor:
                    return Clamp(value, 0f, Armor);
                case StatType.SpecialDamage:
                    return Clamp(value, 0f, SpecialDamage);
                case StatType.AbilityDamage:
                    return Clamp(value, 0f, AbilityDamage);
                default:
                    return Clamp(value, 0f, OtherPercent);
            }
        }

        private static float Clamp(float v, float min, float max)
        {
            return v < min ? min : (v > max ? max : v);
        }
    }
}
