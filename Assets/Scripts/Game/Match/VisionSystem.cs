using System.Collections.Generic;
using Arena.Core;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>
    /// Névoa de guerra: recalcula 10 vezes por segundo quais heróis cada time enxerga (regras em <see cref="VisionRules"/>).
    /// A visão é do time: um inimigo aparece se qualquer aliado vivo o enxergar.
    /// Custo baixo: com 2 a 10 heróis são no máximo algumas dezenas de raios por atualização.
    /// Mobs e lojas ficam sempre visíveis; a névoa só esconde heróis inimigos.
    /// </summary>
    public sealed class VisionSystem : MonoBehaviour
    {
        public static VisionSystem Instance { get; private set; }

        /// <summary>Altura dos "olhos" acima do pé, usada na linha de visão.</summary>
        private const float EyeHeight = 1.2f;

        private readonly Dictionary<int, HashSet<Champion>> _visible = new Dictionary<int, HashSet<Champion>>();
        private float _timer;

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>O time enxerga o herói? Aliados sempre se enxergam; sem partida, tudo é visível.</summary>
        public static bool IsVisibleTo(int team, Champion target)
        {
            if (target == null) return false;
            if (Instance == null || target.Team == team) return true;
            if (Instance.IsSpotted(team, target)) return true;
            return Instance._visible.TryGetValue(team, out var set) && set.Contains(target);
        }

        // Até quando (em segundos de partida) cada herói fica revelado para cada time depois de levar um golpe.
        private readonly Dictionary<(int team, Champion target), float> _spottedUntil = new Dictionary<(int, Champion), float>();

        /// <summary>Revela o herói para o time que o acertou por <see cref="VisionRules.HitRevealSeconds"/> (arbusto ou névoa).</summary>
        public static void Spot(Champion target, int team) => Spot(target, team, VisionRules.HitRevealSeconds);

        /// <summary>Revela o herói para o time por <paramref name="seconds"/> (Luz do Farol). Nunca encurta uma revelação maior.</summary>
        public static void Spot(Champion target, int team, float seconds)
        {
            if (Instance == null || target == null || target.Team == team) return;
            float until = MatchManager.MatchSeconds + seconds;
            if (Instance._spottedUntil.TryGetValue((team, target), out float current) && current > until) return;
            Instance._spottedUntil[(team, target)] = until;
        }

        private bool IsSpotted(int team, Champion target)
        {
            return !target.IsDead && _spottedUntil.TryGetValue((team, target), out float until) && MatchManager.MatchSeconds < until;
        }

        private void Update()
        {
            _timer -= Time.deltaTime;
            if (_timer > 0f) return;
            _timer = 1f / VisionRules.UpdatesPerSecond;
            Recompute();
        }

        private void Recompute()
        {
            var match = MatchManager.Instance;
            if (match == null) return;
            foreach (var set in _visible.Values) set.Clear();

            foreach (var target in match.Champions)
            {
                if (target.IsDead) continue;
                foreach (var viewer in match.Champions)
                {
                    if (viewer.IsDead || viewer.Team == target.Team) continue;
                    if (!_visible.TryGetValue(viewer.Team, out var set))
                    {
                        set = new HashSet<Champion>();
                        _visible[viewer.Team] = set;
                    }
                    if (set.Contains(target)) continue;
                    if (Sees(viewer, target)) set.Add(target);
                }
            }
        }

        private static bool Sees(Champion viewer, Champion target)
        {
            Vector3 v = viewer.transform.position, t = target.transform.position;
            float distance = Combat.FlatDistance(v, t);
            if (distance > VisionRules.Radius) return false;

            Bush targetBush = Bush.Find(t);
            var q = new VisionQuery
            {
                Distance = distance,
                HeightAboveViewer = t.y - v.y,
                TargetInBush = targetBush != null,
                TargetStealthy = target.Inventory.HasEffect(StealthEffect),
                SameBush = targetBush != null && targetBush == Bush.Find(v),
            };
            // O raio é o passo mais caro, então só é feito se o resto ainda permitir ver.
            if (!VisionRules.CanSee(q)) return false;
            q.LineBlocked = ArenaGround.LineBlocked(v + Vector3.up * EyeHeight, t + Vector3.up * EyeHeight);
            return VisionRules.CanSee(q);
        }

        /// <summary>Efeito de item que faz o arbusto esconder o herói (GDD: arbusto só esconde quem tem furtividade).</summary>
        public const string StealthEffect = "furtividade";
    }
}
