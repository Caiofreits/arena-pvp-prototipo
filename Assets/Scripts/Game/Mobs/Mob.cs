using Arena.Core;
using UnityEngine;

namespace Arena.Game
{
    public enum MobKind
    {
        Pequeno,
        Medio,
        Grande,
        GuardaDeLoja,
        GuardiaoAvancado,
    }

    /// <summary>Configuração de cada tipo de mob (GDD, Fontes de gold e experiência).</summary>
    public struct MobProfile
    {
        public float Health;
        public float Damage;
        public float AttackInterval;
        public float Gold;
        public int Xp;
        public float Respawn;
        public float Scale;
        public Color Color;

        public static MobProfile For(MobKind kind)
        {
            switch (kind)
            {
                case MobKind.Pequeno:
                    return new MobProfile { Health = 400, Damage = 25, AttackInterval = 1f, Gold = 15, Xp = 20, Respawn = 45, Scale = 0.7f, Color = new Color(0.55f, 0.7f, 0.4f) };
                case MobKind.Medio:
                    return new MobProfile { Health = 900, Damage = 45, AttackInterval = 1.2f, Gold = 50, Xp = 60, Respawn = 60, Scale = 1f, Color = new Color(0.45f, 0.6f, 0.3f) };
                case MobKind.Grande:
                    return new MobProfile { Health = 1800, Damage = 70, AttackInterval = 1.3f, Gold = 120, Xp = 150, Respawn = 90, Scale = 1.4f, Color = new Color(0.35f, 0.5f, 0.25f) };
                case MobKind.GuardaDeLoja:
                    return new MobProfile { Health = 600, Damage = 30, AttackInterval = 1f, Gold = 30, Xp = 30, Respawn = 50, Scale = 0.9f, Color = new Color(0.6f, 0.6f, 0.65f) };
                default:
                    return new MobProfile { Health = 3000, Damage = 0, AttackInterval = 1.2f, Gold = 200, Xp = 150, Respawn = 90, Scale = 1.6f, Color = new Color(0.85f, 0.7f, 0.2f) };
            }
        }
    }

    /// <summary>
    /// Mob simples: fica no acampamento, persegue quem o atacou até a coleira e volta curando.
    /// Guardas de loja também atacam quem estiver comprando na loja deles.
    /// O guardião avançado (só nas lojas míticas) tem golpe em área de até 35% da vida máxima, recarga de 6 a 8 s
    /// e aviso de 1 s; ataque básico de 3% da vida máxima do alvo (8% no crítico).
    /// </summary>
    public sealed class Mob : Damageable
    {
        private const float Leash = 9f;
        private const float AttackRange = 2.2f;
        private const float AdvancedAoeRadius = 4f;
        private const float AdvancedAoeFraction = 0.35f;

        public MobKind Kind { get; private set; }
        public MobProfile Profile { get; private set; }
        public ShopStation GuardedShop { get; private set; }
        public Vector3 Home { get; private set; }
        public float RespawnTimeLeft { get; private set; }

        public override StatBlock Stats => _stats;
        public override string DisplayName => Kind.ToString();

        private readonly StatBlock _stats = new StatBlock();
        private Damageable _target;
        private float _attackTimer;
        private float _aoeTimer;
        private bool _returning;
        private GameObject _body;

        /// <summary>Mobs vivos na cena (o bot percorre esta lista em vez de procurar na cena toda).</summary>
        public static readonly System.Collections.Generic.List<Mob> All = new System.Collections.Generic.List<Mob>();

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        public static Mob Spawn(MobKind kind, Vector3 position, Transform parent, ShopStation guardedShop = null)
        {
            var go = new GameObject("Mob " + kind);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var mob = go.AddComponent<Mob>();
            mob.Setup(kind, guardedShop);
            return mob;
        }

        private void Setup(MobKind kind, ShopStation guardedShop)
        {
            Kind = kind;
            Profile = MobProfile.For(kind);
            GuardedShop = guardedShop;
            Home = transform.position;
            Team = -1;
            var collider = gameObject.AddComponent<CapsuleCollider>();
            collider.center = new Vector3(0f, Profile.Scale, 0f);
            collider.height = 2f * Profile.Scale;
            collider.radius = 0.5f * Profile.Scale;
            _body = Prims.Create(kind == MobKind.GuardiaoAvancado ? PrimitiveType.Cube : PrimitiveType.Sphere, "Corpo",
                transform.position + Vector3.up * Profile.Scale, Vector3.one * (Profile.Scale * 1.4f), Profile.Color, transform, false);
            ResetHealth(Profile.Health);
            _aoeTimer = Random.Range(6f, 8f);
        }

        protected override void OnDamaged(DamageInfo info)
        {
            if (info.Source != null && info.Source != this && info.Source.IsHero && _target == null && !_returning)
                _target = info.Source;
        }

        protected override void Die(DamageInfo killingBlow)
        {
            base.Die(killingBlow);
            if (killingBlow.Source is Champion killer && MatchManager.Instance != null)
                MatchManager.Instance.RewardMobKill(killer, this);
            RespawnTimeLeft = Profile.Respawn;
            _target = null;
            _body.SetActive(false);
            GetComponent<Collider>().enabled = false;
        }

        protected override void Update()
        {
            base.Update();
            float dt = Time.deltaTime;
            if (IsDead)
            {
                RespawnTimeLeft -= dt;
                if (RespawnTimeLeft <= 0f) Revive();
                return;
            }

            if (_target == null && GuardedShop != null) _target = GuardedShop.CurrentBuyerNearby();

            if (_target != null && (_target.IsDead || !_target.IsTargetableBy(Team) ||
                                    Combat.FlatDistance(_target.transform.position, Home) > Leash))
            {
                _target = null;
                _returning = true;
            }

            if (_returning)
            {
                MoveTowards(Home, dt);
                Heal(MaxHealth * 0.25f * dt);
                if (Combat.FlatDistance(transform.position, Home) < 0.3f) _returning = false;
                return;
            }

            if (_target == null) return;
            // Atordoado por especial de Controle: não anda nem ataca.
            if (Status.Stunned) return;

            if (Kind == MobKind.GuardiaoAvancado)
            {
                _aoeTimer -= dt;
                if (_aoeTimer <= 0f)
                {
                    StartCoroutine(AdvancedAoe());
                    _aoeTimer = Random.Range(6f, 8f);
                }
            }

            float distance = Combat.FlatDistance(transform.position, _target.transform.position);
            if (distance > AttackRange) MoveTowards(_target.transform.position, dt);
            _attackTimer -= dt;
            if (distance <= AttackRange + 0.3f && _attackTimer <= 0f)
            {
                _attackTimer = Profile.AttackInterval;
                BasicHit(_target);
            }
        }

        private void BasicHit(Damageable target)
        {
            float amount = Profile.Damage;
            bool crit = false;
            if (Kind == MobKind.GuardiaoAvancado)
            {
                crit = Random.value < 0.25f;
                amount = target.MaxHealth * (crit ? 0.08f : 0.03f);
            }
            float dealt = target.ReceiveDamage(new DamageInfo
            {
                Source = this,
                Amount = amount * (1f - DamageCalculator.EffectiveArmor(_stats, target.Stats, DamageType.Physical)),
                Kind = DamageKind.Mob,
                Type = DamageType.Physical,
                Crit = crit,
            });
            if (!(target is Champion tc) || tc.VisibleToLocal) FloatingText.Spawn(target.transform.position, dealt, crit, DamageKind.Mob);
        }

        private System.Collections.IEnumerator AdvancedAoe()
        {
            Vector3 center = transform.position;
            // Sem o miolo das especiais: o golpe do guardião tira 35% em todo o disco, sem queda na borda.
            GroundTelegraph.Show(center, AdvancedAoeRadius, 1f, new Color(1f, 0.2f, 0.2f), false);
            yield return new WaitForSeconds(1f);
            if (IsDead) yield break;
            foreach (var enemy in Combat.EnemiesInRadius(center, AdvancedAoeRadius, Team, heroesOnly: true))
            {
                // A busca é uma esfera 3D que pega qualquer pedaço da cápsula: confere o centro no disco desenhado.
                if (Combat.FlatDistance(enemy.transform.position, center) > AdvancedAoeRadius ||
                    Mathf.Abs(enemy.transform.position.y - center.y) > 1.5f) continue;
                // Nunca mata de uma vez quem está com vida alta: no máximo 35% da vida máxima.
                float dealt = enemy.ReceiveDamage(new DamageInfo
                {
                    Source = this,
                    Amount = enemy.MaxHealth * AdvancedAoeFraction,
                    Kind = DamageKind.Mob,
                    Type = DamageType.True,
                });
                if (!(enemy is Champion ec) || ec.VisibleToLocal) FloatingText.Spawn(enemy.transform.position, dealt, false, DamageKind.Mob);
            }
        }

        private void MoveTowards(Vector3 destination, float dt)
        {
            Vector3 to = destination - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude < 0.01f || Status.Rooted) return;
            Vector3 next = transform.position + Vector3.ClampMagnitude(to.normalized * 4f * dt, to.magnitude);
            // Acompanha o relevo (platôs e rampas) ao perseguir.
            next.y = ArenaGround.HeightAt(next);
            transform.position = next;
            transform.rotation = Quaternion.LookRotation(to.normalized, Vector3.up);
        }

        private void Revive()
        {
            transform.position = Home;
            ResetHealth(Profile.Health);
            Status.Clear();
            _body.SetActive(true);
            GetComponent<Collider>().enabled = true;
            _returning = false;
            // Timers zerados: um guardião que morreu com o golpe em área quase pronto não o solta ao renascer.
            _target = null;
            _attackTimer = 0f;
            _aoeTimer = Random.Range(6f, 8f);
        }

        /// <summary>Mobs são neutros: qualquer time pode atacá-los.</summary>
        public override bool IsTargetableBy(int viewerTeam) => !IsDead && gameObject.activeInHierarchy;
    }
}
