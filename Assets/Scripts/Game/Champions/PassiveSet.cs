using System.Collections.Generic;
using Arena.Core;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>
    /// Passivas dos personagens do protótipo (GDD, Primeiros personagens). Cada uma tem recarga própria.
    /// </summary>
    public sealed class PassiveSet
    {
        public const string Furia = "furia";
        public const string PeleDeFerro = "pele_de_ferro";
        public const string SedeDeBatalha = "sede_de_batalha";
        public const string Avanco = "avanco";
        public const string SombraImovel = "sombra_imovel";
        public const string InstintoDeCaca = "instinto_de_caca";
        public const string EcoArcano = "eco_arcano";
        public const string EscudoDeMana = "escudo_de_mana";
        public const string Fluxo = "fluxo";

        private readonly Champion _owner;
        private readonly HashSet<string> _ids = new HashSet<string>();
        private readonly Dictionary<string, float> _cooldowns = new Dictionary<string, float>();
        private readonly List<float> _recentHits = new List<float>();
        private readonly List<string> _keys = new List<string>();

        private Damageable _instinctTarget;
        private float _instinctTime;
        private int _abilityHitStreak;
        private bool _echoReady;

        public PassiveSet(Champion owner, string[] ids)
        {
            _owner = owner;
            if (ids != null) foreach (var id in ids) _ids.Add(id);
        }

        /// <summary>Invisível pela Sombra Imóvel (mover-se revela).</summary>
        public bool SombraActive { get; private set; }

        public bool Has(string id) => _ids.Contains(id);

        private bool Ready(string id) => Has(id) && (!_cooldowns.TryGetValue(id, out var t) || t <= 0f);
        private void StartCooldown(string id, float seconds) => _cooldowns[id] = seconds;

        public void Tick(float dt)
        {
            // Lista de chaves reutilizada: nada de lista nova por quadro.
            _keys.Clear();
            foreach (var k in _cooldowns.Keys) _keys.Add(k);
            for (int i = 0; i < _keys.Count; i++) _cooldowns[_keys[i]] -= dt;
            if (_instinctTime > 0f) _instinctTime -= dt;

            // A invisibilidade da Sombra pode acabar por fora (renascer, limpeza de efeitos): destrava a passiva.
            if (SombraActive && !_owner.Status.Invisible) OnRevealed();

            // Sombra Imóvel: invisível depois de 3 s parada.
            if (Ready(SombraImovel) && !SombraActive && _owner.StillTime >= 3f && !_owner.Status.Invisible)
            {
                _owner.Status.SetInvisibleUntilReveal();
                SombraActive = true;
            }
        }

        public void OnRevealed()
        {
            if (SombraActive)
            {
                SombraActive = false;
                StartCooldown(SombraImovel, 10f);
            }
        }

        /// <summary>Bônus de dano condicional deste golpe.</summary>
        public float OutgoingBonus(Damageable target, DamageRequest request)
        {
            float bonus = 0f;
            if (_instinctTime > 0f && target == _instinctTarget) bonus += 0.10f;
            if (_echoReady && request.Kind == DamageKind.Ability)
            {
                bonus += 0.20f;
                _echoReady = false;
                StartCooldown(EcoArcano, 8f);
            }
            return bonus;
        }

        public void OnDealtDamage(Damageable target, DamageRequest request)
        {
            // Instinto de Caça: alvo abaixo de 50% de vida, +10% de dano contra ele por 4 s.
            if (target.IsHero && Ready(InstintoDeCaca) && target.Health < target.MaxHealth * 0.5f)
            {
                _instinctTarget = target;
                _instinctTime = 4f;
                StartCooldown(InstintoDeCaca, 10f);
            }
        }

        public void OnAbilityResolved(int slot, bool hit)
        {
            if (slot == Champion.SlotSpecial) return;
            if (Has(EcoArcano))
            {
                _abilityHitStreak = hit ? _abilityHitStreak + 1 : 0;
                if (_abilityHitStreak >= 2 && Ready(EcoArcano))
                {
                    _echoReady = true;
                    _abilityHitStreak = 0;
                }
            }
            // Fluxo: acertar uma habilidade reduz 1 s da recarga da outra.
            if (hit && Ready(Fluxo))
            {
                int other = slot == Champion.SlotAbility1 ? Champion.SlotAbility2 : Champion.SlotAbility1;
                _owner.CooldownLeft[other] = Mathf.Max(0f, _owner.CooldownLeft[other] - 1f);
                StartCooldown(Fluxo, 3f);
            }
        }

        public void OnTookDamage(DamageInfo info)
        {
            if (_owner.IsDead) return;
            float hpFraction = _owner.Health / Mathf.Max(1f, _owner.MaxHealth);

            if (Ready(Furia) && hpFraction < 0.4f)
            {
                _owner.Status.AddDamageBonus(Furia, 0.15f, 5f);
                StartCooldown(Furia, 20f);
            }

            if (Has(PeleDeFerro) && info.Kind != DamageKind.Bleed)
            {
                float now = Time.time;
                _recentHits.Add(now);
                _recentHits.RemoveAll(t => now - t > 2f);
                if (_recentHits.Count >= 3 && Ready(PeleDeFerro))
                {
                    _owner.Status.AddDamageReduction(PeleDeFerro, 0.10f, 3f);
                    StartCooldown(PeleDeFerro, 15f);
                    _recentHits.Clear();
                }
            }

            if (Ready(EscudoDeMana) && hpFraction < 0.3f)
            {
                _owner.AddShield(_owner.MaxHealth * 0.10f, 3f);
                StartCooldown(EscudoDeMana, 50f);
            }
        }

        public void OnKill(bool assist)
        {
            if (Ready(Avanco))
            {
                _owner.Status.AddSpeedBonus(Avanco, 0.20f, 2f);
                StartCooldown(Avanco, 10f);
            }
            if (!assist && Ready(SedeDeBatalha))
            {
                _owner.Heal(_owner.MaxHealth * 0.12f);
                StartCooldown(SedeDeBatalha, 25f);
            }
        }
    }
}
