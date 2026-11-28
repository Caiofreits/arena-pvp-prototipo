using System.Collections.Generic;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>Efeitos temporários: lentidão, bônus de dano e velocidade, redução de dano, invisibilidade.</summary>
    public sealed class StatusEffects
    {
        private sealed class Timed
        {
            public string Key;
            public float Value;
            public float TimeLeft;
        }

        private readonly List<Timed> _slows = new List<Timed>();
        private readonly List<Timed> _damageBuffs = new List<Timed>();
        private readonly List<Timed> _speedBuffs = new List<Timed>();
        private readonly List<Timed> _reductions = new List<Timed>();
        private readonly List<Timed> _antiHeal = new List<Timed>();
        private float _invisibleTime;
        private bool _invisibleUntilReveal;
        private float _spawnProtection;
        private float _cannotDie;

        /// <summary>Maior lentidão ativa (lentidões não se somam).</summary>
        public float Slow => Max(_slows);
        /// <summary>Bônus de dano somados (0,15 = +15%).</summary>
        public float DamageBonus => Sum(_damageBuffs);
        /// <summary>Velocidade temporária de habilidades; soma por cima do teto dos itens.</summary>
        public float SpeedBonus => Sum(_speedBuffs);
        public float DamageReduction => Max(_reductions);
        public float AntiHeal => Max(_antiHeal);
        public bool Invisible => _invisibleTime > 0f || _invisibleUntilReveal;
        public bool SpawnProtected => _spawnProtection > 0f;
        public bool CannotDie => _cannotDie > 0f;

        public void AddSlow(float value, float duration) => Add(_slows, null, value, duration);
        public void AddAntiHeal(float value, float duration) => Add(_antiHeal, null, value, duration);

        /// <summary>Com <paramref name="key"/>, renova em vez de acumular.</summary>
        public void AddDamageBonus(string key, float value, float duration) => Add(_damageBuffs, key, value, duration);
        public void AddSpeedBonus(string key, float value, float duration) => Add(_speedBuffs, key, value, duration);
        public void AddDamageReduction(string key, float value, float duration) => Add(_reductions, key, value, duration);

        public void SetInvisible(float duration) => _invisibleTime = Mathf.Max(_invisibleTime, duration);
        public void SetInvisibleUntilReveal() => _invisibleUntilReveal = true;
        public void SetSpawnProtection(float duration) => _spawnProtection = duration;
        public void SetCannotDie(float duration) => _cannotDie = Mathf.Max(_cannotDie, duration);

        /// <returns>True se estava invisível.</returns>
        public bool Reveal()
        {
            bool was = Invisible;
            _invisibleTime = 0f;
            _invisibleUntilReveal = false;
            return was;
        }

        public void EndSpawnProtection() => _spawnProtection = 0f;

        public void Clear()
        {
            _slows.Clear();
            _damageBuffs.Clear();
            _speedBuffs.Clear();
            _reductions.Clear();
            _antiHeal.Clear();
            _invisibleTime = 0f;
            _invisibleUntilReveal = false;
            _cannotDie = 0f;
        }

        public void Tick(float dt)
        {
            TickList(_slows, dt);
            TickList(_damageBuffs, dt);
            TickList(_speedBuffs, dt);
            TickList(_reductions, dt);
            TickList(_antiHeal, dt);
            if (_invisibleTime > 0f) _invisibleTime -= dt;
            if (_spawnProtection > 0f) _spawnProtection -= dt;
            if (_cannotDie > 0f) _cannotDie -= dt;
        }

        private static void Add(List<Timed> list, string key, float value, float duration)
        {
            if (key != null)
            {
                foreach (var t in list)
                {
                    if (t.Key == key)
                    {
                        t.Value = value;
                        t.TimeLeft = Mathf.Max(t.TimeLeft, duration);
                        return;
                    }
                }
            }
            list.Add(new Timed { Key = key, Value = value, TimeLeft = duration });
        }

        private static void TickList(List<Timed> list, float dt)
        {
            for (int i = list.Count - 1; i >= 0; i--)
            {
                list[i].TimeLeft -= dt;
                if (list[i].TimeLeft <= 0f) list.RemoveAt(i);
            }
        }

        private static float Max(List<Timed> list)
        {
            float m = 0f;
            foreach (var t in list) m = Mathf.Max(m, t.Value);
            return m;
        }

        private static float Sum(List<Timed> list)
        {
            float s = 0f;
            foreach (var t in list) s += t.Value;
            return s;
        }
    }
}
