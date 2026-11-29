using System;
using System.Collections.Generic;
using Arena.Core;
using UnityEngine;

namespace Arena.Game
{
    public struct DamageInfo
    {
        public Damageable Source;
        public float Amount;
        public DamageKind Kind;
        public DamageType Type;
        public bool Crit;
    }

    /// <summary>Qualquer coisa que tem vida: campeões e mobs.</summary>
    public abstract class Damageable : MonoBehaviour
    {
        public int Team;

        public float MaxHealth { get; protected set; }
        public float Health { get; protected set; }
        public float Shield { get; private set; }
        public bool IsDead => Health <= 0f;
        public readonly StatusEffects Status = new StatusEffects();

        /// <summary>Atributos atuais (ofensivos e defensivos).</summary>
        public abstract StatBlock Stats { get; }
        public virtual bool IsHero => false;
        public virtual int Level => 1;
        public virtual string DisplayName => name;

        /// <summary>Pode ser escolhido como alvo pelo time <paramref name="viewerTeam"/>.</summary>
        public virtual bool IsTargetableBy(int viewerTeam)
        {
            return !IsDead && gameObject.activeInHierarchy && (viewerTeam == Team || !Status.Invisible);
        }

        /// <summary>
        /// Pode ser atingido por golpe em área, projétil ou investida do time <paramref name="attackerTeam"/>.
        /// Diferente da mira automática, acerta quem está invisível ou escondido no arbusto (GDD): o golpe revela.
        /// </summary>
        public virtual bool IsHittableBy(int attackerTeam)
        {
            return !IsDead && gameObject.activeInHierarchy;
        }

        public event Action<DamageInfo> Damaged;
        public event Action<Damageable, DamageInfo> Died;

        private readonly List<BleedInstance> _bleeds = new List<BleedInstance>();
        private float _shieldTime;

        private readonly List<HealInstance> _heals = new List<HealInstance>();

        private sealed class HealInstance
        {
            public float PerSecond;
            public float TimeLeft;
        }

        private sealed class BleedInstance
        {
            public Damageable Source;
            public float PerSecond;
            public float TimeLeft;
        }

        protected virtual void Update()
        {
            float dt = Time.deltaTime;
            Status.Tick(dt);
            if (_shieldTime > 0f)
            {
                _shieldTime -= dt;
                if (_shieldTime <= 0f) Shield = 0f;
            }
            TickBleeds(dt);
            TickHeals(dt);
        }

        private void TickHeals(float dt)
        {
            for (int i = _heals.Count - 1; i >= 0 && !IsDead; i--)
            {
                var h = _heals[i];
                float step = Mathf.Min(dt, h.TimeLeft);
                h.TimeLeft -= step;
                Heal(h.PerSecond * step);
                if (h.TimeLeft <= 0f) _heals.RemoveAt(i);
            }
        }

        /// <summary>Cura ao longo do tempo (especiais de Suporte). Anti-cura reduz cada parte, como em <see cref="Heal"/>.</summary>
        public void AddHealOverTime(float total, float duration)
        {
            if (total <= 0f || IsDead) return;
            if (duration <= 0f) { Heal(total); return; }
            _heals.Add(new HealInstance { PerSecond = total / duration, TimeLeft = duration });
        }

        /// <summary>Custo de vida de uma habilidade (Maré Rubra). Nunca mata: deixa pelo menos 1 de vida.</summary>
        public void PayHealth(float amount)
        {
            if (IsDead || amount <= 0f) return;
            Health = Mathf.Max(1f, Health - amount);
        }

        private void TickBleeds(float dt)
        {
            for (int i = _bleeds.Count - 1; i >= 0 && !IsDead; i--)
            {
                var b = _bleeds[i];
                float step = Mathf.Min(dt, b.TimeLeft);
                b.TimeLeft -= step;
                ReceiveDamage(new DamageInfo
                {
                    Source = b.Source,
                    Amount = b.PerSecond * step,
                    Kind = DamageKind.Bleed,
                    Type = DamageType.True,
                });
                // O sangramento pode matar: Die limpa a lista, então não há mais o que tirar.
                if (IsDead || i >= _bleeds.Count) break;
                if (b.TimeLeft <= 0f) _bleeds.RemoveAt(i);
            }
        }

        public void AddBleed(Damageable source, float total)
        {
            if (total <= 0f || IsDead) return;
            _bleeds.Add(new BleedInstance
            {
                Source = source,
                PerSecond = total / DamageCalculator.BleedDuration,
                TimeLeft = DamageCalculator.BleedDuration,
            });
        }

        public void ClearBleeds() => _bleeds.Clear();

        public void AddShield(float amount, float duration)
        {
            Shield = Mathf.Max(Shield, amount);
            _shieldTime = Mathf.Max(_shieldTime, duration);
        }

        /// <returns>Dano que realmente tirou vida ou escudo.</returns>
        public virtual float ReceiveDamage(DamageInfo info)
        {
            if (IsDead || info.Amount <= 0f) return 0f;
            if (Status.SpawnProtected && info.Source != null && info.Source.IsHero) return 0f;

            float amount = info.Amount * (1f - Mathf.Clamp01(Status.DamageReduction));
            if (Status.CannotDie && amount >= Health + Shield) amount = Mathf.Max(0f, Health + Shield - 1f);

            float absorbed = Mathf.Min(Shield, amount);
            Shield -= absorbed;
            float toHealth = amount - absorbed;
            Health = Mathf.Max(0f, Health - toHealth);

            info.Amount = amount;
            OnDamaged(info);
            Damaged?.Invoke(info);
            if (Health <= 0f) Die(info);
            return amount;
        }

        protected virtual void OnDamaged(DamageInfo info) { }

        public virtual void Heal(float amount)
        {
            if (IsDead || amount <= 0f) return;
            float received = DamageCalculator.ApplyAntiHeal(amount, Status.AntiHeal);
            Health = Mathf.Min(MaxHealth, Health + received);
        }

        protected virtual void Die(DamageInfo killingBlow)
        {
            Health = 0f;
            Shield = 0f;
            _bleeds.Clear();
            _heals.Clear();
            Died?.Invoke(this, killingBlow);
        }

        protected void ResetHealth(float max)
        {
            MaxHealth = max;
            Health = max;
            Shield = 0f;
            _shieldTime = 0f;
            _bleeds.Clear();
            _heals.Clear();
        }

        /// <summary>Ajusta a vida máxima e soma a diferença à vida atual.</summary>
        protected void SetMaxHealthKeepingDelta(float newMax)
        {
            float delta = newMax - MaxHealth;
            MaxHealth = newMax;
            // Morto continua morto: subir de nível com XP de assistência durante o renascimento (comum nos times)
            // dava vida ao corpo e o deixava "vivo" com o controle de movimento desligado.
            if (Health <= 0f) return;
            Health = Mathf.Clamp(Health + Mathf.Max(0f, delta), 0f, MaxHealth);
        }
    }
}
