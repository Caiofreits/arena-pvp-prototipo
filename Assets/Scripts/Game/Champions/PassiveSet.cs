using System.Collections.Generic;
using Arena.Core;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>
    /// Passivas dos personagens do protótipo (GDD, Primeiros personagens). Cada uma tem recarga própria.
    /// As passivas próprias dos outros campeões (30/11) ficam em PassiveSet.Proprias.cs.
    /// </summary>
    public sealed partial class PassiveSet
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
        public const string CascaMilenar = "casca_milenar";
        public const string MemoriaDasEras = "memoria_das_eras";

        // Borun (kit de madeira, Caio 29/11). Proposta: Casca Milenar abaixo de 50% de vida dá 15% de redução
        // por 4 s (recarga 25 s); Memória das Eras dá +1% de redução por golpe recebido, até 6%, e zera após 3 s sem apanhar.
        private const float CascaHealthFraction = 0.5f;
        private const float CascaReduction = 0.15f;
        private const float CascaSeconds = 4f;
        private const float CascaCooldown = 25f;
        private const float MemoryPerHit = 0.01f;
        private const int MemoryMaxStacks = 6;
        private const float MemoryResetSeconds = 3f;

        private readonly Champion _owner;
        private readonly HashSet<string> _ids = new HashSet<string>();
        private readonly Dictionary<string, float> _cooldowns = new Dictionary<string, float>();
        private readonly List<float> _recentHits = new List<float>();
        private readonly List<string> _keys = new List<string>();

        private Damageable _instinctTarget;
        private float _instinctTime;
        private int _abilityHitStreak;
        private bool _echoReady;
        private int _memoryStacks;
        private float _memoryTime;
        private float _cascaTime;

        public PassiveSet(Champion owner, string[] ids)
        {
            _owner = owner;
            if (ids != null) foreach (var id in ids) _ids.Add(id);
        }

        /// <summary>Invisível pela Sombra Imóvel (mover-se revela).</summary>
        public bool SombraActive { get; private set; }

        public bool Has(string id) => _ids.Contains(id);

        /// <summary>
        /// Quanto a casca do Borun cresceu, de 0 a 1: metade pelas cargas da Memória das Eras e metade pela Casca Milenar ativa.
        /// Só visual (o modelo engrossa).
        /// </summary>
        public float BarkGrowth => 0.5f * _memoryStacks / MemoryMaxStacks + (_cascaTime > 0f ? 0.5f : 0f);

        private bool Ready(string id) => Has(id) && (!_cooldowns.TryGetValue(id, out var t) || t <= 0f);
        private void StartCooldown(string id, float seconds) => _cooldowns[id] = seconds;

        public void Tick(float dt)
        {
            // Lista de chaves reutilizada: nada de lista nova por quadro.
            _keys.Clear();
            foreach (var k in _cooldowns.Keys) _keys.Add(k);
            for (int i = 0; i < _keys.Count; i++) _cooldowns[_keys[i]] -= dt;
            if (_instinctTime > 0f) _instinctTime -= dt;
            if (_cascaTime > 0f) _cascaTime -= dt;
            if (_memoryTime > 0f)
            {
                _memoryTime -= dt;
                if (_memoryTime <= 0f) _memoryStacks = 0;
            }

            // A invisibilidade da Sombra pode acabar por fora (renascer, limpeza de efeitos): destrava a passiva.
            if (SombraActive && !_owner.Status.Invisible) OnRevealed();

            // Sombra Imóvel: invisível depois de 3 s parada.
            if (Ready(SombraImovel) && !SombraActive && _owner.StillTime >= 3f && !_owner.Status.Invisible && !_owner.Status.Revealed)
            {
                _owner.Status.SetInvisibleUntilReveal();
                SombraActive = true;
            }

            TickOwn(dt);
        }

        /// <summary>Ao renascer: a casca do Borun volta ao tamanho normal.</summary>
        public void OnRespawn()
        {
            _memoryStacks = 0;
            _memoryTime = 0f;
            _cascaTime = 0f;
            ResetOwn();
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
        /// <remarks>Recebe o golpe por referência: algumas passivas somam sangramento, crítico ou dano fixo.</remarks>
        public float OutgoingBonus(Damageable target, ref DamageRequest request)
        {
            float bonus = 0f;
            if (_instinctTime > 0f && target == _instinctTarget) bonus += 0.10f;
            if (_echoReady && request.Kind == DamageKind.Ability)
            {
                bonus += 0.20f;
                _echoReady = false;
                StartCooldown(EcoArcano, 8f);
            }
            bonus += OwnOutgoing(target, ref request);
            return bonus;
        }

        public void OnDealtDamage(Damageable target, float dealt, DamageRequest request)
        {
            OwnDealt(target, dealt, request);
            // Instinto de Caça: alvo abaixo de 50% de vida, +10% de dano contra ele por 4 s.
            if (target.IsHero && Ready(InstintoDeCaca) && target.Health < target.MaxHealth * 0.5f)
            {
                _instinctTarget = target;
                _instinctTime = 4f;
                StartCooldown(InstintoDeCaca, 10f);
            }
        }

        /// <summary>Uma habilidade acabou de ser usada (antes de acertar).</summary>
        public void OnAbilityCast(int slot) => OwnCast(slot);

        public void OnAbilityResolved(int slot, bool hit)
        {
            OwnResolved(slot, hit);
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

            if (Ready(CascaMilenar) && hpFraction < CascaHealthFraction)
            {
                _owner.Status.AddDamageReduction(CascaMilenar, CascaReduction, CascaSeconds);
                _cascaTime = CascaSeconds;
                StartCooldown(CascaMilenar, CascaCooldown);
            }

            if (Has(MemoriaDasEras) && info.Kind != DamageKind.Bleed)
            {
                if (_memoryStacks < MemoryMaxStacks) _memoryStacks++;
                _memoryTime = MemoryResetSeconds;
                _owner.Status.AddDamageReduction(MemoriaDasEras, _memoryStacks * MemoryPerHit, MemoryResetSeconds);
            }

            if (Ready(EscudoDeMana) && hpFraction < 0.3f)
            {
                _owner.AddShield(_owner.MaxHealth * 0.10f, 3f);
                StartCooldown(EscudoDeMana, 50f);
            }

            OwnTookDamage(info, hpFraction);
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
            OwnKill(assist);
        }
    }
}
