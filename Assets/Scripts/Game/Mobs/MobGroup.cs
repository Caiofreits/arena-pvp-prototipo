using System.Collections.Generic;
using Arena.Core.Mobs;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>
    /// Mobs que estão juntos (acampamento, guardas de um baú, grupo solto) agram juntos (Caio, 29/11):
    /// quando um deles pega um alvo (levou dano, protegeu o baú ou viu alguém na área), os outros vão junto,
    /// sem precisar levar dano.
    /// Grupos soltos também patrulham: andam entre pontos da área (<see cref="MobPatrolRules"/>) e atacam
    /// quem entrar nela. Só o grupo solto precisa de Update; nos outros o componente fica desligado.
    /// </summary>
    public sealed class MobGroup : MonoBehaviour
    {
        private const float DetectInterval = 0.25f;

        public readonly List<Mob> Members = new List<Mob>(5);
        /// <summary>Grupo solto que patrulha a área em volta de <see cref="Center"/>.</summary>
        public bool Patrols { get; private set; }
        public Vector3 Center { get; private set; }
        /// <summary>Ponto de patrulha atual (deslocamento em relação ao centro).</summary>
        public Vector3 PatrolPoint { get; private set; }

        private int _seed;
        private int _waypoint;
        private float _pause;
        private float _detect;

        public static MobGroup Create(string name, Transform parent, Vector3 center, bool patrols, int seed)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            var group = go.AddComponent<MobGroup>();
            group.Center = center;
            group.Patrols = patrols;
            group._seed = seed;
            group._pause = MobPatrolRules.Pause(seed, 0);
            // Espalha a detecção dos grupos entre os quadros.
            group._detect = DetectInterval * (Mathf.Abs(seed) % 4) / 4f;
            group.enabled = patrols;
            if (patrols) group.ShowArea();
            return group;
        }

        public void Add(Mob mob)
        {
            Members.Add(mob);
            mob.JoinGroup(this);
        }

        /// <summary>Um membro pegou um alvo: os outros que estão livres vão atrás dele também.</summary>
        public void Alert(Damageable target, Mob from)
        {
            if (target == null) return;
            for (int i = 0; i < Members.Count; i++)
                if (Members[i] != from) Members[i].Alert(target);
        }

        /// <summary>Algum membro está lutando ou voltando para casa (a patrulha espera).</summary>
        private bool Busy()
        {
            for (int i = 0; i < Members.Count; i++)
                if (Members[i].InCombat) return true;
            return false;
        }

        private bool AnyAwakeAlive()
        {
            for (int i = 0; i < Members.Count; i++)
                if (!Members[i].IsDead && !Members[i].Asleep) return true;
            return false;
        }

        private bool AllArrived()
        {
            for (int i = 0; i < Members.Count; i++)
                if (!Members[i].IsDead && !Members[i].AtPatrolPoint) return false;
            return true;
        }

        private void Update()
        {
            if (!AnyAwakeAlive()) return;
            float dt = Time.deltaTime;

            _detect -= dt;
            if (_detect <= 0f)
            {
                _detect = DetectInterval;
                if (!Busy())
                {
                    var intruder = NearestIntruder();
                    if (intruder != null) Alert(intruder, null);
                }
            }

            if (Busy()) return;
            // Todos chegaram ao ponto: espera um pouco e escolhe o próximo.
            if (!AllArrived()) return;
            _pause -= dt;
            if (_pause > 0f) return;
            NextPatrolPoint();
        }

        /// <summary>
        /// Próximo ponto de patrulha. Pula pontos atrás de rocha ou muro, ou em outro nível (platô), para o grupo
        /// não atravessar o cenário; depois de algumas tentativas, volta para o centro.
        /// </summary>
        private void NextPatrolPoint()
        {
            const int Attempts = 4;
            Vector3 eye = Vector3.up * 1f;
            for (int attempt = 0; attempt < Attempts; attempt++)
            {
                _waypoint++;
                MobPatrolRules.Waypoint(_seed, _waypoint, out float dx, out float dz);
                var point = new Vector3(Center.x + dx, Center.y, Center.z + dz);
                point.y = ArenaGround.HeightAt(point);
                if (Mathf.Abs(point.y - Center.y) > 0.3f) continue;
                if (ArenaGround.LineBlocked(Center + eye, point + eye)) continue;
                PatrolPoint = new Vector3(dx, 0f, dz);
                _pause = MobPatrolRules.Pause(_seed, _waypoint);
                return;
            }
            PatrolPoint = Vector3.zero;
            _pause = MobPatrolRules.Pause(_seed, _waypoint);
        }

        /// <summary>Campeão vivo mais perto do centro que está dentro da área de patrulha.</summary>
        private Champion NearestIntruder()
        {
            var match = MatchManager.Instance;
            if (match == null) return null;
            Champion best = null;
            float bestDistance = float.MaxValue;
            var champions = match.Champions;
            for (int i = 0; i < champions.Count; i++)
            {
                var c = champions[i];
                if (c == null || c.IsDead || !c.IsTargetableBy(-1)) continue;
                Vector3 p = c.transform.position;
                float dx = p.x - Center.x, dz = p.z - Center.z;
                if (!MobPatrolRules.IsInsideArea(dx, dz, p.y - Center.y)) continue;
                float d = dx * dx + dz * dz;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = c;
                }
            }
            return best;
        }

        /// <summary>Anel bem fraco no chão marcando a área: quem entrar nele será atacado.</summary>
        private void ShowArea()
        {
            float d = MobPatrolRules.AreaRadius * 2f;
            var ring = Prims.Create(PrimitiveType.Cylinder, "Área de patrulha", Center + Vector3.up * 0.03f,
                new Vector3(d, 0.005f, d), new Color(1f, 0.4f, 0.3f), transform, false);
            ring.GetComponent<Renderer>().material = Prims.TransparentMaterial(new Color(1f, 0.4f, 0.3f, 0.06f));
        }
    }
}
