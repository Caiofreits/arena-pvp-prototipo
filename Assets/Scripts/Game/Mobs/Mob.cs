using System.Collections.Generic;
using Arena.Core;
using Arena.Core.Data;
using Arena.Core.Mobs;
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
        /// <summary>Chefe do mapa (PROPOSTA para validar; ver <see cref="BossDirector"/>).</summary>
        Chefe,
    }

    /// <summary>Configuração de cada mob em jogo (GDD, Fontes de gold e experiência; números dos acampamentos em mobs.json).</summary>
    public struct MobProfile
    {
        public float Health;
        public float Damage;
        public float AttackInterval;
        public float Range;
        public float MoveSpeed;
        public float Gold;
        public int Xp;
        public float Respawn;
        public float Scale;
        public Color Color;

        /// <summary>Números fixos (guardas de loja seguem as regras de loja do GDD; os outros são reserva se faltar mobs.json).</summary>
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
                case MobKind.Chefe:
                    return new MobProfile { Health = 6000, Damage = 110, AttackInterval = 1.5f, Gold = 0, Xp = 300, Respawn = 0, Scale = 2f, Color = new Color(0.5f, 0.3f, 0.7f) };
                default:
                    return new MobProfile { Health = 3000, Damage = 0, AttackInterval = 1.2f, Gold = 200, Xp = 150, Respawn = 90, Scale = 1.6f, Color = new Color(0.85f, 0.7f, 0.2f) };
            }
        }

        /// <summary>Números do papel vindos de mobs.json (acampamentos e chefe).</summary>
        public static MobProfile From(MobRoleData d, MobProfile fallback)
        {
            if (d == null) return fallback;
            return new MobProfile
            {
                Health = d.health > 0f ? d.health : fallback.Health,
                Damage = d.damage,
                AttackInterval = d.interval > 0.1f ? d.interval : fallback.AttackInterval,
                Range = d.range > 0f ? d.range : fallback.Range,
                MoveSpeed = d.moveSpeed > 0f ? d.moveSpeed : fallback.MoveSpeed,
                Gold = d.gold,
                Xp = d.xp,
                Respawn = d.respawn,
                Scale = d.scale > 0f ? d.scale : fallback.Scale,
                Color = fallback.Color,
            };
        }
    }

    /// <summary>
    /// Mob simples: fica no acampamento, persegue quem o agrou e, 3 s sem contato, volta curando (<see cref="MobAggroRules"/>).
    /// Numa luta ataca os dois jogadores: vai sempre no mais perto dentro de 6 m.
    /// Agra ao levar dano e leva o grupo junto (<see cref="MobGroup"/>): acampamento, guardas do baú e grupo solto
    /// sempre atacam juntos. O grupo solto patrulha a área dele e ataca quem entrar.
    /// Cada mapa tem 4 mobs próprios (mobs.json): combatente (corpo a corpo), conjurador (projétil de longe, pode deixar lento),
    /// elite (golpe pesado em área com efeito) e chefe. Acampamento pequeno = 2 combatentes + 1 conjurador;
    /// médio = elite; grande = elite reforçado. Guardas de loja usam o visual do combatente do mapa e o guardião
    /// avançado o do elite, mantendo as regras de antes:
    /// o guardião avançado (só nas lojas míticas) tem golpe em área de até 35% da vida máxima, recarga de 6 a 8 s
    /// e aviso de 1 s; ataque básico de 3% da vida máxima do alvo (8% no crítico).
    /// </summary>
    public sealed class Mob : Damageable
    {
        private const float AdvancedAoeRadius = 4f;
        private const float AdvancedAoeFraction = 0.35f;
        /// <summary>Sem campeão a menos disto, o mob dorme: sem IA e sem animação (desempenho com 40 a 60 mobs).</summary>
        public const float SleepDistance = 25f;
        /// <summary>Dormindo e sem campeão a menos disto, o modelo some (fora da câmera e dentro da névoa).</summary>
        public const float HideDistance = 50f;
        private const float SleepCheckInterval = 0.5f;

        public MobKind Kind { get; private set; }
        public MobRole Role { get; private set; }
        public MobSpeciesData Species { get; private set; }
        public MobProfile Profile { get; private set; }
        public ShopStation GuardedShop { get; private set; }
        public Vector3 Home { get; private set; }
        public float RespawnTimeLeft { get; private set; }
        /// <summary>Grupo do mob (acampamento, guardas do baú ou grupo solto), ou nulo para o chefe.</summary>
        public MobGroup Group { get; private set; }
        /// <summary>Lutando ou voltando para casa.</summary>
        public bool InCombat => !IsDead && (_target != null || _returning);
        /// <summary>Quem o mob está atacando agora (nulo fora de luta). Usado pelo bot para revidar os guardas do baú.</summary>
        public Damageable Target => _target;
        /// <summary>Chegou ao ponto de patrulha atual do grupo (ou não patrulha).</summary>
        public bool AtPatrolPoint { get; private set; } = true;
        /// <summary>Desligado até o baú precisar dele (guardas que chegam com o tempo).</summary>
        public bool Suppressed => !gameObject.activeSelf;

        /// <summary>Chamado quando o mob morre (o chefe usa para dar a recompensa ao time). O campeão pode ser nulo.</summary>
        public System.Action<Mob, Champion> Killed;

        public override StatBlock Stats => _stats;
        public override string DisplayName => Species != null && !string.IsNullOrEmpty(Species.name) ? Species.name : Kind.ToString();

        private readonly StatBlock _stats = new StatBlock();
        private Damageable _target;
        private float _attackTimer;
        private float _aoeTimer;
        private float _specialTimer;
        private int _specialCount;
        private bool _returning;
        private GameObject _body;
        private MobRig _rig;
        private bool _asleep;
        private bool _hidden;
        private float _sleepCheck;
        private MobRoleData _roleData;
        private MobEffect _effect;
        private Color _effectColor;

        private static readonly List<Damageable> Hits = new List<Damageable>(8);

        /// <summary>Mobs vivos na cena (o bot percorre esta lista em vez de procurar na cena toda).</summary>
        public static readonly List<Mob> All = new List<Mob>();

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        /// <param name="slot">Posição no acampamento (no pequeno, a terceira é o conjurador).</param>
        public static Mob Spawn(MobKind kind, Vector3 position, Transform parent, ShopStation guardedShop = null, int slot = 0)
        {
            var go = new GameObject("Mob " + kind);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var mob = go.AddComponent<Mob>();
            mob.Setup(kind, guardedShop, slot);
            return mob;
        }

        private static MobRole RoleFor(MobKind kind, int slot)
        {
            switch (kind)
            {
                case MobKind.Pequeno: return MobCampRules.RoleForSmallCampSlot(slot);
                case MobKind.Medio: return MobRole.Elite;
                case MobKind.Grande: return MobRole.EliteReforcado;
                case MobKind.GuardiaoAvancado: return MobRole.Elite;
                case MobKind.Chefe: return MobRole.Chefe;
                default: return MobRole.Combatente;
            }
        }

        private bool IsGuard => Kind == MobKind.GuardaDeLoja || Kind == MobKind.GuardiaoAvancado;
        private bool HasSpecial => _roleData != null && _roleData.specialCooldown > 0f && _roleData.specialRadius > 0f;

        private void Setup(MobKind kind, ShopStation guardedShop, int slot)
        {
            Kind = kind;
            Role = RoleFor(kind, slot);
            Species = MobCatalog.Species(Role);
            var fallback = MobProfile.For(kind);
            fallback.Range = 2.2f;
            fallback.MoveSpeed = 4f;
            // Guardas mantêm as regras de loja; acampamentos e chefe usam os números do papel em mobs.json.
            _roleData = IsGuard ? null : MobCatalog.Stats(Role);
            Profile = IsGuard ? fallback : MobProfile.From(_roleData, fallback);
            _effect = Species != null ? MobCampRules.ParseEffect(Species.effect) : MobEffect.None;
            _effectColor = Species != null ? Prims.Hex(Species.effectColor, new Color(1f, 0.3f, 0.3f)) : new Color(1f, 0.3f, 0.3f);
            GuardedShop = guardedShop;
            Home = transform.position;
            Team = -1;

            var collider = gameObject.AddComponent<CapsuleCollider>();
            collider.center = new Vector3(0f, Profile.Scale, 0f);
            collider.height = 2f * Profile.Scale;
            collider.radius = 0.5f * Profile.Scale;

            float visualScale = Role == MobRole.EliteReforcado ? 1.2f : Kind == MobKind.GuardiaoAvancado ? 1.15f : 1f;
            _rig = MobModel.Build(Species, transform, visualScale);
            if (_rig != null)
            {
                _body = _rig.gameObject;
                gameObject.name = DisplayName;
            }
            else
            {
                // Sem modelo no arquivo: o bloco simples de antes.
                _body = Prims.Create(kind == MobKind.GuardiaoAvancado ? PrimitiveType.Cube : PrimitiveType.Sphere, "Corpo",
                    transform.position + Vector3.up * Profile.Scale, Vector3.one * (Profile.Scale * 1.4f), Profile.Color, transform, false);
            }
            ResetHealth(Profile.Health);
            _aoeTimer = Random.Range(6f, 8f);
            _specialTimer = HasSpecial ? _roleData.specialCooldown * 0.5f : 0f;
            // Espalha a conferência de sono entre os quadros.
            _sleepCheck = Random.Range(0f, SleepCheckInterval);
        }

        protected override void OnDamaged(DamageInfo info)
        {
            Wake();
            if (_rig != null) _rig.Flinch();
            if (info.Source == null || info.Source == this || !info.Source.IsHero) return;
            if (IsGuard && Group != null) Group.Provoked = true;
            // Levou dano: volta a lutar mesmo se já estava voltando para casa (dá para puxar o mob de novo).
            if (_target == null)
            {
                _returning = false;
                Acquire(info.Source);
            }
            else if (info.Source == _target) _contactTimer = MobAggroRules.ChaseSeconds;
            else if (IsGuard && info.Source.IsTargetableBy(Team))
            {
                // Guarda acertado vai direto em quem bateu nele, mesmo com o comprador mais perto (Caio, 29/11).
                _target = info.Source;
                _contactTimer = MobAggroRules.ChaseSeconds;
                // Sem isto, a troca pelo mais perto (a cada 0,25 s) o devolvia ao comprador logo em seguida.
                _retargetTimer = MobAggroRules.ChaseSeconds;
            }
        }

        /// <summary>Tempo que ainda persegue sem contato com o alvo (acertar ou levar dano dele) antes de desistir.</summary>
        private float _contactTimer;
        private float _retargetTimer;
        private const float RetargetInterval = 0.25f;

        /// <summary>Campeão atacável mais perto do mob dentro do raio da luta, ou nulo.</summary>
        private Champion NearestFighter(out float distance)
        {
            distance = float.MaxValue;
            var match = MatchManager.Instance;
            if (match == null) return null;
            Champion best = null;
            var champions = match.Champions;
            for (int i = 0; i < champions.Count; i++)
            {
                var c = champions[i];
                if (c == null || c.IsDead || !c.IsTargetableBy(Team)) continue;
                if (Mathf.Abs(c.transform.position.y - transform.position.y) > MobPatrolRules.MaxHeightDifference) continue;
                float d = Combat.FlatDistance(c.transform.position, transform.position);
                if (d <= MobAggroRules.EngageRadius && d < distance)
                {
                    distance = d;
                    best = c;
                }
            }
            return best;
        }

        public void JoinGroup(MobGroup group) => Group = group;

        /// <summary>Quem atacar depois de perder o alvo: o comprador do baú (guardas) ou quem está na área do grupo.</summary>
        private Damageable NextTarget()
        {
            if (IsGuard && !Provoked) return GuardedShop != null ? GuardedShop.CurrentBuyerNearby() : null;
            var fighter = NearestFighter(out _);
            if (fighter != null) return fighter;
            if (GuardedShop != null) return GuardedShop.CurrentBuyerNearby();
            if (Group == null || Group.AggroRadius <= 0f) return null;
            return Group.NearestIntruder();
        }

        /// <summary>Pega o alvo e avisa o grupo, que vem junto sem precisar levar dano.</summary>
        private void Acquire(Damageable target)
        {
            _target = target;
            _contactTimer = MobAggroRules.ChaseSeconds;
            if (Group != null) Group.Alert(target, this);
        }

        /// <summary>Aviso do grupo: vai atrás do alvo se estiver livre (não estando morto, voltando ou já lutando).</summary>
        public void Alert(Damageable target)
        {
            if (IsDead || _returning || _target != null || Suppressed || target == null) return;
            if (target.IsDead || !target.IsTargetableBy(Team)) return;
            _target = target;
            _contactTimer = MobAggroRules.ChaseSeconds;
            Wake();
        }

        private bool PatrolMob => Group != null && Group.Patrols;
        private bool Provoked => Group != null && Group.Provoked;


        protected override void Die(DamageInfo killingBlow)
        {
            base.Die(killingBlow);
            var killer = killingBlow.Source as Champion;
            if (killer != null && MatchManager.Instance != null)
                MatchManager.Instance.RewardMobKill(killer, this);
            if (Killed != null) Killed(this, killer);
            RespawnTimeLeft = Profile.Respawn;
            _target = null;
            StopAllCoroutines();
            _body.SetActive(false);
            GetComponent<Collider>().enabled = false;
        }

        private bool _grounded;

        protected override void Update()
        {
            base.Update();
            float dt = Time.deltaTime;
            UpdateFogVisibility(dt);
            // Nasce com altura 0 (layout); no primeiro quadro assenta no chão real (relevo e platôs), casa inclusive.
            if (!_grounded)
            {
                _grounded = true;
                var home = Home;
                home.y = ArenaGround.HeightAt(home);
                Home = home;
                if (!IsDead) transform.position = new Vector3(transform.position.x, ArenaGround.HeightAt(transform.position), transform.position.z);
            }
            if (IsDead)
            {
                // O chefe não renasce sozinho: quem decide é o BossDirector.
                if (Kind == MobKind.Chefe) return;
                RespawnTimeLeft -= dt;
                if (RespawnTimeLeft <= 0f) Revive();
                return;
            }

            // Dorme longe de todos os campeões (só fora de combate); confere a cada 0,5 s, não a cada quadro.
            if (_target == null && !_returning)
            {
                _sleepCheck -= dt;
                if (_sleepCheck <= 0f)
                {
                    _sleepCheck = SleepCheckInterval;
                    UpdateSleep();
                }
                if (_asleep) return;
            }

            if (_rig != null) _rig.MoveAmount = 0f;
            if (_target == null && GuardedShop != null)
            {
                var buyer = GuardedShop.CurrentBuyerNearby();
                if (buyer != null) Acquire(buyer);
            }

            if (_target != null)
            {
                // Agro (Caio, 29/11): persegue quem o agrou, mas 3 s sem contato (não acertou nem levou dano dele)
                // ou longe demais de casa, desiste e volta. Se o alvo morre ou some, pega o jogador mais perto da luta.
                _contactTimer -= dt;
                bool lost = _target.IsDead || !_target.IsTargetableBy(Team);
                bool gaveUp = !lost && MobAggroRules.ShouldDrop(MobAggroRules.ChaseSeconds - _contactTimer,
                    Combat.FlatDistance(transform.position, Home));
                if (lost || gaveUp)
                {
                    _target = null;
                    var next = lost ? NextTarget() : null;
                    if (next != null) Acquire(next);
                    else _returning = true;
                }
            }

            // Guardas do baú: atacam só o comprador e quem bate neles (GDD, Lojas); depois que alguém bate num guarda,
            // atacam também quem estiver por perto (Caio, 29/11).
            if (_target != null && (!IsGuard || Provoked))
            {
                // Ataca os dois: durante a luta, vai no jogador mais perto (bater no mob o manda atrás de quem foge).
                _retargetTimer -= dt;
                if (_retargetTimer <= 0f)
                {
                    _retargetTimer = RetargetInterval;
                    var closer = NearestFighter(out float closerDistance);
                    if (closer != null && closer != _target &&
                        MobAggroRules.ShouldSwitch(Combat.FlatDistance(transform.position, _target.transform.position), closerDistance))
                    {
                        _target = closer;
                        _contactTimer = MobAggroRules.ChaseSeconds;
                    }
                }
            }

            if (_returning)
            {
                MoveTowards(Home, dt);
                Heal(MaxHealth * 0.25f * dt);
                if (Combat.FlatDistance(transform.position, Home) < 0.3f)
                {
                    _returning = false;
                    // Todos os guardas voltaram: deixam de estar provocados.
                    if (IsGuard && Group != null && Group.Calm()) Group.Provoked = false;
                }
                return;
            }

            if (_target == null)
            {
                Patrol(dt);
                return;
            }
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
            if (HasSpecial)
            {
                _specialTimer -= dt;
                if (_specialTimer <= 0f && distance <= _roleData.specialRadius + 1f)
                {
                    _specialTimer = _roleData.specialCooldown;
                    StartCoroutine(SpecialStrike());
                }
            }

            if (distance > Profile.Range) MoveTowards(_target.transform.position, dt);
            else FaceTowards(_target.transform.position);
            // Alvo ao alcance conta como contato (não desiste enquanto está brigando com ele).
            if (distance <= Profile.Range + 0.3f) _contactTimer = MobAggroRules.ChaseSeconds;
            _attackTimer -= dt;
            if (distance <= Profile.Range + 0.3f && _attackTimer <= 0f)
            {
                _attackTimer = Profile.AttackInterval;
                if (_rig != null) _rig.PlayAttack();
                if (Role == MobRole.Conjurador && !IsGuard) RangedHit(_target);
                else BasicHit(_target);
            }
        }

        /// <summary>Distância (no plano) até o campeão mais próximo, vivo ou não; infinita fora de partida.</summary>
        private float NearestChampionDistance()
        {
            var match = MatchManager.Instance;
            if (match == null) return -1f;
            float best = float.MaxValue;
            var champions = match.Champions;
            for (int i = 0; i < champions.Count; i++)
            {
                var c = champions[i];
                if (c == null) continue;
                float d = Combat.FlatDistance(c.transform.position, transform.position);
                if (d < best) best = d;
            }
            return best;
        }

        // Névoa de guerra (Caio, 30/11): mob fora da visão do time do jogador some da tela, como os heróis inimigos.
        private Renderer[] _fogRenderers;
        private bool _fogHidden;
        /// <summary>O time do jogador local não enxerga este mob agora (corpo escondido pela névoa).</summary>
        public bool HiddenByFog => _fogHidden;
        private float _fogTimer;

        /// <summary>Esconde o corpo do mob onde o time local não enxerga (10 vezes por segundo, sem alocar depois da 1ª vez).</summary>
        private void UpdateFogVisibility(float dt)
        {
            _fogTimer -= dt;
            if (_fogTimer > 0f) return;
            _fogTimer = 0.1f;
            var fog = FogOfWar.Instance;
            bool hide = fog != null && fog.Grid != null && !SpectatorDirector.ShowAll &&
                        !fog.Grid.IsVisibleAt(transform.position.x, transform.position.z);
            if (hide == _fogHidden) return;
            _fogHidden = hide;
            if (_fogRenderers == null && _body != null) _fogRenderers = _body.GetComponentsInChildren<Renderer>(true);
            if (_fogRenderers == null) return;
            for (int i = 0; i < _fogRenderers.Length; i++)
                if (_fogRenderers[i] != null) _fogRenderers[i].enabled = !hide;
        }

        private void UpdateSleep()
        {
            float d = NearestChampionDistance();
            // Fora de partida (menu, capturas) ninguém dorme.
            if (d < 0f || d < SleepDistance)
            {
                Wake();
                return;
            }
            if (!_asleep)
            {
                _asleep = true;
                if (_rig != null) _rig.enabled = false;
            }
            bool hide = d > HideDistance;
            if (hide != _hidden)
            {
                _hidden = hide;
                if (_body != null) _body.SetActive(!hide);
            }
        }

        private void Wake()
        {
            if (_asleep)
            {
                _asleep = false;
                if (_rig != null) _rig.enabled = true;
            }
            if (_hidden)
            {
                _hidden = false;
                if (_body != null && !IsDead) _body.SetActive(true);
            }
        }

        /// <summary>Verdadeiro se o mob está dormindo (longe de todos os campeões).</summary>
        public bool Asleep => _asleep;

        private float ArmoredDamage(float amount, Damageable target, DamageType type) =>
            amount * (1f - DamageCalculator.EffectiveArmor(_stats, target.Stats, type));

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
                Amount = ArmoredDamage(amount, target, DamageType.Physical),
                Kind = DamageKind.Mob,
                Type = DamageType.Physical,
                Crit = crit,
            });
            ShowDamage(target, dealt, crit);
        }

        /// <summary>Conjurador: projétil de longe (dano mágico na hora; a esfera é só visual) e lentidão se a espécie tiver.</summary>
        private void RangedHit(Damageable target)
        {
            MobBolt.Fire(transform.position + Vector3.up * (Profile.Scale * 1.4f), target.transform, _effectColor);
            float dealt = target.ReceiveDamage(new DamageInfo
            {
                Source = this,
                Amount = ArmoredDamage(Profile.Damage, target, DamageType.Magic),
                Kind = DamageKind.Mob,
                Type = DamageType.Magic,
            });
            if (_effect == MobEffect.Slow && Species != null && Species.effectValue > 0f)
                target.Status.AddSlow(Species.effectValue, Species.effectDuration);
            ShowDamage(target, dealt, false);
        }

        /// <summary>
        /// Golpe especial do elite e do chefe: aviso no chão, depois dano em área com o efeito da espécie
        /// (raízes prendem, gelo deixa lento, arcano atordoa; o Varkhûn alterna gelo e fogo).
        /// </summary>
        private System.Collections.IEnumerator SpecialStrike()
        {
            Vector3 center = transform.position;
            float radius = _roleData.specialRadius;
            float warning = Mathf.Max(0.3f, _roleData.specialWarning);
            bool fire = MobCampRules.IsFireCast(_effect, _specialCount);
            _specialCount++;
            Color color = fire ? new Color(1f, 0.45f, 0.15f) : _effectColor;
            GroundTelegraph.Show(center, radius, warning, color, false);
            if (_rig != null) _rig.PlaySpecial(warning);
            yield return new WaitForSeconds(warning);
            if (IsDead) yield break;

            float amount = MobCampRules.SpecialDamage(Profile.Damage, _roleData.specialMultiplier, fire);
            Combat.EnemiesInRadius(center, radius, Team, Hits);
            for (int i = 0; i < Hits.Count; i++)
            {
                var enemy = Hits[i];
                if (!enemy.IsHero) continue;
                if (Combat.FlatDistance(enemy.transform.position, center) > radius ||
                    Mathf.Abs(enemy.transform.position.y - center.y) > 1.5f) continue;
                float dealt = enemy.ReceiveDamage(new DamageInfo
                {
                    Source = this,
                    Amount = ArmoredDamage(amount, enemy, DamageType.Physical),
                    Kind = DamageKind.Mob,
                    Type = DamageType.Physical,
                });
                ApplyEffect(enemy, fire);
                ShowDamage(enemy, dealt, fire);
            }
        }

        private void ApplyEffect(Damageable enemy, bool fire)
        {
            if (Species == null) return;
            switch (_effect)
            {
                case MobEffect.Slow:
                    enemy.Status.AddSlow(Species.effectValue, Species.effectDuration);
                    break;
                case MobEffect.Root:
                    enemy.Status.AddRoot(Species.effectDuration);
                    break;
                case MobEffect.Stun:
                    enemy.Status.AddStun(Species.effectDuration);
                    break;
                case MobEffect.FrostFire:
                    if (!fire) enemy.Status.AddSlow(Species.effectValue, Species.effectDuration);
                    break;
            }
        }

        private static void ShowDamage(Damageable target, float dealt, bool crit)
        {
            if (!(target is Champion tc) || tc.VisibleToLocal) FloatingText.Spawn(target.transform.position, dealt, crit, DamageKind.Mob);
        }

        private System.Collections.IEnumerator AdvancedAoe()
        {
            Vector3 center = transform.position;
            // Sem o miolo das especiais: o golpe do guardião tira 35% em todo o disco, sem queda na borda.
            GroundTelegraph.Show(center, AdvancedAoeRadius, 1f, new Color(1f, 0.2f, 0.2f), false);
            if (_rig != null) _rig.PlaySpecial(1f);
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
                ShowDamage(enemy, dealt, false);
            }
        }

        private void FaceTowards(Vector3 point)
        {
            Vector3 to = point - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to.normalized, Vector3.up), 1f - Mathf.Exp(-12f * Time.deltaTime));
        }

        /// <summary>Grupo solto sem alvo: anda até o ponto de patrulha do grupo, mantendo a posição relativa no grupo.</summary>
        private void Patrol(float dt)
        {
            if (!PatrolMob || Status.Stunned)
            {
                AtPatrolPoint = true;
                return;
            }
            Vector3 destination = Home + Group.PatrolPoint;
            AtPatrolPoint = Combat.FlatDistance(transform.position, destination) < 0.3f;
            if (!AtPatrolPoint) MoveTowards(destination, dt, MobPatrolRules.SpeedFactor);
        }

        private void MoveTowards(Vector3 destination, float dt, float speedFactor = 1f)
        {
            Vector3 to = destination - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude < 0.01f || Status.Rooted) return;
            float speed = (Profile.MoveSpeed > 0f ? Profile.MoveSpeed : 4f) * speedFactor;
            Vector3 next = transform.position + Vector3.ClampMagnitude(to.normalized * speed * dt, to.magnitude);
            // Acompanha o relevo (platôs e rampas) ao perseguir.
            next.y = ArenaGround.HeightAt(next);
            transform.position = next;
            transform.rotation = Quaternion.LookRotation(to.normalized, Vector3.up);
            if (_rig != null) _rig.MoveAmount = speedFactor;
        }

        private void Revive()
        {
            transform.position = Home;
            ResetHealth(Profile.Health);
            Status.Clear();
            _body.SetActive(true);
            _hidden = false;
            _sleepCheck = 0f;
            GetComponent<Collider>().enabled = true;
            _returning = false;
            AtPatrolPoint = !PatrolMob;
            // Timers zerados: um guardião que morreu com o golpe em área quase pronto não o solta ao renascer.
            _target = null;
            _attackTimer = 0f;
            _aoeTimer = Random.Range(6f, 8f);
            _specialTimer = HasSpecial ? _roleData.specialCooldown * 0.5f : 0f;
        }

        /// <summary>Some do acampamento enquanto o chefe ocupa o lugar (o elite reforçado do acampamento grande).</summary>
        public void SetSuppressed(bool suppressed)
        {
            if (suppressed)
            {
                StopAllCoroutines();
                _target = null;
                gameObject.SetActive(false);
                return;
            }
            gameObject.SetActive(true);
            Revive();
        }

        /// <summary>Mobs são neutros: qualquer time pode atacá-los.</summary>
        public override bool IsTargetableBy(int viewerTeam) => !IsDead && gameObject.activeInHierarchy;
    }
}
