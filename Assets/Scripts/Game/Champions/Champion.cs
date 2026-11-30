using System;
using System.Collections;
using System.Collections.Generic;
using Arena.Core;
using Arena.Core.Data;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>
    /// Campeão jogável. Recebe comandos (do jogador ou do bot) e aplica as regras do núcleo.
    /// Toda a lógica fica aqui, separada da entrada, para depois virar estado de rede no Photon Fusion.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class Champion : Damageable
    {
        public const int SlotAbility1 = 0;
        public const int SlotAbility2 = 1;
        public const int SlotSpecial = 2;
        private const float AssistWindow = 10f;

        public ChampionData Data { get; private set; }
        public ChampionClass Class { get; private set; }
        /// <summary>Classe secundária dos campeões mistos; null na classe única.</summary>
        public ChampionClass? SecondaryClass { get; private set; }
        public GameDatabase Db { get; private set; }
        public readonly Experience Xp = new Experience();
        public readonly Wallet Wallet = new Wallet();
        public Inventory Inventory { get; private set; }
        public Vector3 SpawnPoint { get; private set; }
        public bool IsLocalPlayer { get; private set; }
        /// <summary>Apelido do jogador que controla o campeão (placar).</summary>
        public string Nickname = "";

        public int Kills;
        public int Deaths;
        public int AssistCount;
        public float DamageDealtToHeroes;
        public float RespawnTimeLeft;

        public readonly AbilityData[] Abilities = new AbilityData[3];
        public readonly float[] CooldownLeft = new float[3];
        public float BasicCooldownLeft { get; private set; }
        public Vector3 Facing { get; private set; } = Vector3.forward;
        /// <summary>Bônus do próximo golpe (Passo Sombrio).</summary>
        public float NextHitBonus;
        /// <summary>Durante investidas e teleportes o movimento manual fica travado.</summary>
        public bool Busy;
        public float StillTime { get; private set; }
        /// <summary>Andando neste quadro (Embalo, Rastro Elétrico).</summary>
        public bool Moving { get; private set; }

        public override int Level => Xp.Level;
        public override bool IsHero => true;
        public override string DisplayName => Data != null ? Data.name : name;
        public override StatBlock Stats => _stats;

        public bool SpecialUnlocked => Level >= LevelGrowth.SpecialUnlockLevel;
        /// <summary>Dano do ataque básico: base × crescimento por nível + Dano dos itens.</summary>
        public float BasicDamage => Data.basicAttack.damage * LevelGrowth.DamageScaleAt(Level) + _stats.Get(StatType.Damage);
        /// <summary>Itens até +50% de velocidade de ataque; a aceleração das especiais de Suporte soma por cima.</summary>
        public float AttackInterval => AttackSpeedRules.Interval(Data.basicAttack.interval, _stats.Get(StatType.AttackSpeed), Status.AttackSpeedBonus);
        public float MoveSpeed => Data.moveSpeed * (1f + _stats.Get(StatType.MoveSpeed)) * (1f + Status.SpeedBonus) *
                                  (1f - Mathf.Clamp01(Status.Slow));
        public float BasicRange => Data.basicAttack.range;
        public DamageType BasicType => GameDatabase.Parse<DamageType>(Data.basicAttack.damageType);

        public event Action<Champion, int> LeveledUp;

        private StatBlock _stats = new StatBlock();
        private CharacterController _controller;
        private PassiveSet _passives;
        private Vector2 _moveInput;
        private bool _attackHeld;
        private Transform _visual;
        private Renderer[] _renderers;
        private readonly Dictionary<Champion, float> _recentAttackers = new Dictionary<Champion, float>();
        private Coroutine _flask;
        private Vector3 _push;
        private float _shieldItemCooldown;
        private float _eclipseCooldown;

        public void Init(ChampionData data, GameDatabase db, int team, Vector3 spawnPoint, bool isLocalPlayer)
        {
            Data = data;
            Db = db;
            Team = team;
            Class = GameDatabase.Parse<ChampionClass>(data.championClass);
            SecondaryClass = string.IsNullOrEmpty(data.secondaryClass) ? (ChampionClass?)null : GameDatabase.Parse<ChampionClass>(data.secondaryClass);
            Inventory = new Inventory(Class, SecondaryClass);
            SpawnPoint = spawnPoint;
            IsLocalPlayer = isLocalPlayer;
            name = data.name + (isLocalPlayer ? " (você)" : " (bot)");

            for (int i = 0; i < 2; i++) Abilities[i] = db.Ability(data.abilities != null && data.abilities.Length > i ? data.abilities[i] : null);
            Abilities[SlotSpecial] = db.Ability(data.special);
            _passives = new PassiveSet(this, data.passives);

            _controller = GetComponent<CharacterController>();
            _controller.height = 2f;
            _controller.radius = 0.45f;
            _controller.center = new Vector3(0f, 1f, 0f);
            BuildVisual();

            Recalculate();
            ResetHealth(MaxHealth);
            Teleport(spawnPoint);
            Facing = team == 0 ? Vector3.right : Vector3.left;
        }

        private void BuildVisual()
        {
            Color teamColor = Team == 0 ? new Color(0.2f, 0.6f, 1f) : new Color(1f, 0.3f, 0.3f);
            _visual = new GameObject("Visual").transform;
            _visual.SetParent(transform, false);
            // Modelo 3D montado pelas peças do JSON (o mesmo da loja de personagens).
            Rig = ChampionModel.Build(Data, _visual);
            Prims.Create(PrimitiveType.Cylinder, "Anel do time", transform.position + new Vector3(0f, 0.02f, 0f),
                new Vector3(1.6f, 0.02f, 1.6f), teamColor, _visual, false);
            _renderers = _visual.GetComponentsInChildren<Renderer>();
        }

        /// <summary>Esqueleto do modelo, usado pelas animações dos golpes.</summary>
        public ChampionRig Rig { get; private set; }

        /// <summary>Se o jogador local está vendo este personagem agora (visão e invisibilidade).</summary>
        public bool VisibleToLocal => _visual != null && _visual.gameObject.activeSelf && !_hiddenForLocal;
        private bool _hiddenForLocal;

        private readonly Dictionary<AbilityData, VfxStyle> _styles = new Dictionary<AbilityData, VfxStyle>();
        private VfxStyle _basicStyle;

        /// <summary>Visual do golpe: o "vfx" do JSON com os padrões do formato.</summary>
        public VfxStyle StyleOf(AbilityData ability)
        {
            if (!_styles.TryGetValue(ability, out var style))
                _styles[ability] = style = VfxStyle.For(ability, Prims.Hex(Data.color, Color.white));
            return style;
        }

        public VfxStyle BasicStyle => _basicStyle ??= VfxStyle.ForBasic(Data.basicAttack, Prims.Hex(Data.color, Color.white), BasicRange > 4f);

        // ---------- Comandos (jogador ou bot) ----------

        /// <summary>Troca quem é o jogador deste aparelho (quem volta após cair assume o personagem do bot).</summary>
        public void SetLocalPlayer(bool local) => IsLocalPlayer = local;

        public void SetMoveInput(Vector2 input) => _moveInput = Vector2.ClampMagnitude(input, 1f);
        public void SetAttackHeld(bool held) => _attackHeld = held;

        /// <summary>
        /// Trava a mira num campeão inimigo (null solta). O ataque básico e as habilidades com mira automática vão nele
        /// enquanto ele estiver vivo, à vista do time e a até 10 m (TargetLockRules); arrastar o botão ainda mira à mão.
        /// </summary>
        public void SetLockedTarget(Champion target)
        {
            _lockedTarget = target != null && target != this && target.Team != Team ? target : null;
            RefreshLock();
        }

        /// <summary>Alvo travado agora (já sem os que morreram, sumiram ou se afastaram).</summary>
        public Champion LockedTarget => _lockedTarget;

        /// <summary>Alvo da mira automática: o travado, se estiver no alcance; senão campeão antes de mob, o mais perto.</summary>
        public Damageable AutoTarget(float range)
        {
            RefreshLock();
            // + raio do corpo: a mira automática mede até a borda do colisor (OverlapSphere), não até o centro.
            if (_lockedTarget != null && Combat.FlatDistance(_lockedTarget.transform.position, transform.position) <= range + LockBodyRadius)
                return _lockedTarget;
            return Combat.NearestEnemy(transform.position, range, Team);
        }

        private void RefreshLock()
        {
            if (_lockedTarget == null) return;
            bool alive = !IsDead && !_lockedTarget.IsDead && _lockedTarget.IsTargetableBy(Team);
            bool keep = TargetLockRules.Keeps(alive, VisionSystem.IsVisibleTo(Team, _lockedTarget),
                Combat.FlatDistance(_lockedTarget.transform.position, transform.position));
            if (!keep) _lockedTarget = null;
        }

        private Champion _lockedTarget;
        private const float LockBodyRadius = 0.5f;

        /// <summary>Usa a habilidade do espaço (0, 1 ou 2 = especial). A mira é automática no alvo mais próximo.</summary>
        public bool TryCast(int slot) => CastInternal(slot, false, Vector3.zero, 0f);

        /// <summary>
        /// Usa a habilidade mirada pelo jogador: <paramref name="direction"/> no chão, sem depender de para onde o campeão
        /// está virado. <paramref name="aimLength"/> (0 a 1) decide a distância das habilidades com ponto no chão.
        /// </summary>
        public bool TryCastAimed(int slot, Vector3 direction, float aimLength)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) return TryCast(slot);
            return CastInternal(slot, true, direction.normalized, aimLength);
        }

        /// <summary>A habilidade do espaço pode ser mirada (avanços, lançamentos e áreas no chão).</summary>
        /// <summary>Em qual botão está a habilidade (0, 1 ou 2); -1 se não for deste campeão.</summary>
        public int SlotOf(AbilityData ability)
        {
            if (ability == null) return -1;
            for (int i = 0; i < Abilities.Length; i++)
                if (Abilities[i] == ability) return i;
            return -1;
        }

        public bool CanAim(int slot) => slot >= 0 && slot <= 2 && Abilities[slot] != null && AbilityRunner.IsAimable(Abilities[slot]);

        private bool CastInternal(int slot, bool aimed, Vector3 direction, float aimLength)
        {
            if (IsDead || Busy || slot < 0 || slot > 2 || Status.Stunned) return false;
            var ability = Abilities[slot];
            if (ability == null || CooldownLeft[slot] > 0f) return false;
            // Preso não sai do lugar: investidas, teleportes e saltos ficam travados; o resto pode.
            if (Status.Rooted && AbilityRunner.MovesCaster(ability)) return false;
            if (slot == SlotSpecial && !SpecialUnlocked) return false;

            float aimRange = Mathf.Max(ability.range, ability.radius) + 1f;
            var target = AutoTarget(aimRange);
            Vector3 aimPoint;
            if (aimed && AbilityRunner.IsAimable(ability))
            {
                // Mira manual: vira para a direção escolhida e segura o corpo nela durante o golpe.
                Face(direction);
                _faceLock = AttackFaceLock;
                float distance = AbilityRunner.UsesGroundPoint(ability)
                    ? AimRules.PointDistance(ability.range, aimLength)
                    : Mathf.Max(ability.range, 0.1f);
                aimPoint = transform.position + direction * distance;
            }
            else if (target != null)
            {
                Vector3 to = target.transform.position - transform.position;
                to.y = 0f;
                if (to.sqrMagnitude > 0.01f) Face(to);
                aimPoint = transform.position + Vector3.ClampMagnitude(to, Mathf.Max(ability.range, 0.1f));
            }
            else
            {
                aimPoint = transform.position + Facing * ability.range;
            }

            if (!AbilityRunner.Cast(this, ability, slot, aimPoint, target)) return false;
            float cooldown = ability.cooldown;
            if (slot != SlotSpecial) cooldown *= LevelGrowth.CooldownScaleAt(Level);
            CooldownLeft[slot] = cooldown;
            OnAttackAction();
            _passives.OnAbilityCast(slot);
            return true;
        }

        /// <summary>Um frasco está curando agora.</summary>
        public bool FlaskActive => _flask != null;

        public bool UseConsumable()
        {
            // Um frasco por vez: usar outro por cima jogaria fora o que ainda faltava curar.
            if (IsDead || _flask != null || !Inventory.UseConsumable()) return false;
            _flask = StartCoroutine(FlaskRoutine());
            return true;
        }

        private IEnumerator FlaskRoutine()
        {
            float total = 150f, duration = 10f, t = 0f;
            while (t < duration && !IsDead)
            {
                float dt = Time.deltaTime;
                Heal(total / duration * dt);
                t += dt;
                yield return null;
            }
            _flask = null;
        }

        // ---------- Ciclo ----------

        protected override void Update()
        {
            base.Update();
            if (Data == null) return;
            RefreshLock();
            if (IsDead) return;
            float dt = Time.deltaTime;

            // Aceleração do Suporte: só as habilidades 1 e 2 recarregam mais rápido; a especial não.
            float abilityStep = AttackSpeedRules.CooldownStep(dt, Status.CooldownRateBonus);
            if (CooldownLeft[SlotAbility1] > 0f) CooldownLeft[SlotAbility1] -= abilityStep;
            if (CooldownLeft[SlotAbility2] > 0f) CooldownLeft[SlotAbility2] -= abilityStep;
            if (CooldownLeft[SlotSpecial] > 0f) CooldownLeft[SlotSpecial] -= dt;
            if (BasicCooldownLeft > 0f) BasicCooldownLeft -= dt;
            if (_shieldItemCooldown > 0f) _shieldItemCooldown -= dt;
            if (_eclipseCooldown > 0f) _eclipseCooldown -= dt;

            if (_faceLock > 0f) _faceLock -= dt;
            if (_push.sqrMagnitude > 0f) _push = Vector3.MoveTowards(_push, Vector3.zero, 12f * dt);
            if (!Busy) Move(dt);
            else
            {
                Moving = false;
                if (Rig != null) Rig.MoveAmount = 0f;
            }
            TurnTowardsFacing(dt);
            if (_attackHeld) TryBasicAttack();
            _passives.Tick(dt);
        }

        private const float TurnSpeed = 900f;
        /// <summary>Tempo em que o personagem continua virado para o alvo depois de um golpe.</summary>
        private const float AttackFaceLock = 0.3f;
        private float _faceLock;

        private void Move(float dt)
        {
            Vector3 dir = Status.Rooted ? Vector3.zero : new Vector3(_moveInput.x, 0f, _moveInput.y);
            Vector3 velocity = dir * MoveSpeed + _push;
            bool moving = dir.sqrMagnitude > 0.01f;
            Moving = moving;
            if (moving)
            {
                // Logo depois de um golpe o corpo continua virado para o alvo, para o corte não sair de costas.
                if (_faceLock <= 0f) Face(dir, false);
                StillTime = 0f;
                if (_passives.SombraActive) RevealSelf();
            }
            else
            {
                StillTime += dt;
            }
            if (Rig != null) Rig.MoveAmount = moving ? _moveInput.magnitude : 0f;
            _controller.SimpleMove(velocity);
        }

        /// <param name="instant">Golpes viram na hora; andar vira com velocidade máxima, sem saltos de 180°.</param>
        public void Face(Vector3 dir, bool instant = true)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return;
            Facing = dir.normalized;
            if (instant) transform.rotation = Quaternion.LookRotation(Facing, Vector3.up);
        }

        private void TurnTowardsFacing(float dt)
        {
            var target = Quaternion.LookRotation(Facing, Vector3.up);
            if (transform.rotation != target)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, target, TurnSpeed * dt);
        }

        private void TryBasicAttack()
        {
            if (BasicCooldownLeft > 0f || Busy || Status.Stunned) return;
            var target = AutoTarget(BasicRange + 0.5f);
            if (target == null) return;
            Face(target.transform.position - transform.position);
            _faceLock = AttackFaceLock;
            BasicCooldownLeft = AttackInterval;
            OnAttackAction();
            StartCoroutine(BasicAttackRoutine(target));
        }

        /// <summary>O dano do básico sai quando a arma desce (no meio da animação), não no primeiro quadro.</summary>
        private IEnumerator BasicAttackRoutine(Damageable target)
        {
            var style = BasicStyle;
            // Com velocidade de ataque alta a animação encurta para caber no intervalo entre golpes.
            float duration = Mathf.Min(ChampionRig.DefaultDuration, AttackInterval * 0.9f);
            Vfx.Cast(this, style, BasicRange, 100f, false, duration);
            yield return new WaitForSeconds(ChampionRig.StrikeFraction * duration);
            if (IsDead || target == null || target.IsDead) yield break;
            if (BasicRange > 4f && VisibleToLocal)
                Vfx.Beam(transform.position + Vector3.up * 1.2f + Facing * 0.5f, target.transform.position + Vector3.up, style);
            var request = DamageRequest.Create(BasicDamage, BasicType, DamageKind.BasicAttack);
            Combat.Hit(this, target, request);
            if (!(target is Champion tc) || tc.VisibleToLocal) Vfx.Impact(target.transform.position, style, 0.6f);
        }

        /// <summary>Atacar encerra a proteção ao renascer e revela quem estava invisível.</summary>
        private void OnAttackAction()
        {
            Status.EndSpawnProtection();
            StillTime = 0f;
        }

        public void Teleport(Vector3 position)
        {
            if (_controller == null) _controller = GetComponent<CharacterController>();
            _controller.enabled = false;
            // Altura do chão no ponto (platôs e rampas), senão o personagem aparece dentro do bloco do platô.
            transform.position = new Vector3(position.x, ArenaGround.HeightAt(position), position.z);
            _controller.enabled = true;
        }

        /// <summary>Movimento forçado (investida). Respeita colisões.</summary>
        public void ForcedMove(Vector3 delta)
        {
            if (_controller.enabled) _controller.Move(delta);
        }

        public void Push(Vector3 impulse) => _push += new Vector3(impulse.x, 0f, impulse.z) * 6f;

        // ---------- Atributos e progressão ----------

        public void Recalculate()
        {
            float classHealth = LevelGrowth.HealthAt(Data.healthLevel1, Level);
            _stats = StatCaps.ApplyToItemBonus(Inventory.SumStats(), classHealth);
            float newMax = classHealth + _stats.Get(StatType.MaxHealth);
            if (MaxHealth <= 0f) MaxHealth = newMax;
            else SetMaxHealthKeepingDelta(newMax);
        }

        public void AddXp(int amount)
        {
            int gained = Xp.Add(amount);
            if (gained <= 0) return;
            Recalculate();
            for (int i = 0; i < gained; i++) Heal(MaxHealth * LevelGrowth.LevelUpHealFraction);
            LeveledUp?.Invoke(this, Level);
        }

        public void OnItemsChanged() => Recalculate();

        // ---------- Dano ----------

        /// <summary>Chamado antes de calcular cada golpe deste campeão.</summary>
        public void BeforeDealDamage(Damageable target, ref DamageRequest request)
        {
            float bonus = Status.DamageBonus;
            if (NextHitBonus > 0f && request.Kind != DamageKind.Bleed)
            {
                bonus += NextHitBonus;
                NextHitBonus = 0f;
            }
            bonus += _passives.OutgoingBonus(target, ref request);
            request.Amount *= 1f + bonus;

            if (request.Kind != DamageKind.Bleed && Status.Invisible)
            {
                // Primeiro ataque saindo da invisibilidade (Sombra Imóvel ou item) é crítico garantido.
                if (_passives.Has(PassiveSet.SombraImovel)) request.ForceCrit = true;
                RevealSelf();
            }
        }

        public void AfterDealDamage(Damageable target, float dealt, DamageRequest request, bool crit)
        {
            if (target.IsHero) DamageDealtToHeroes += dealt;
            _passives.OnDealtDamage(target, dealt, request);
        }

        /// <summary>Fim de uma habilidade: informa se acertou alguém (Eco Arcano, Fluxo).</summary>
        public void OnAbilityResolved(int slot, bool hitSomething) => _passives.OnAbilityResolved(slot, hitSomething);

        protected override void OnDamaged(DamageInfo info)
        {
            if (info.Source is Champion attacker && attacker.Team != Team)
            {
                _recentAttackers[attacker] = Time.time;
                if (_flask != null && info.Kind != DamageKind.Bleed)
                {
                    StopCoroutine(_flask);
                    _flask = null;
                }
            }
            if (info.Kind != DamageKind.Bleed && Status.Invisible) RevealSelf();
            if (info.Kind != DamageKind.Bleed && Rig != null && !IsDead) Rig.Flinch();
            _passives.OnTookDamage(info);

            if (Inventory.HasEffect("escudo_automatico") && _shieldItemCooldown <= 0f && !IsDead &&
                Health < MaxHealth * 0.25f)
            {
                AddShield(MaxHealth * 0.15f, 3f);
                _shieldItemCooldown = 60f;
            }
        }

        public void RevealSelf()
        {
            if (Status.Reveal()) _passives.OnRevealed();
        }

        /// <summary>Revelado por especial: sai da invisibilidade e não consegue sumir de novo por <paramref name="seconds"/>.</summary>
        public void RevealFor(float seconds)
        {
            if (Status.RevealFor(seconds)) _passives.OnRevealed();
        }

        /// <summary>Último campeão inimigo que causou dano nos últimos 10 s.</summary>
        public Champion KillCredit()
        {
            Champion best = null;
            float bestTime = float.MinValue;
            foreach (var pair in _recentAttackers)
            {
                if (pair.Key == null || Time.time - pair.Value > AssistWindow) continue;
                if (pair.Value > bestTime)
                {
                    best = pair.Key;
                    bestTime = pair.Value;
                }
            }
            return best;
        }

        public List<Champion> Assisters(Champion killer)
        {
            var list = new List<Champion>();
            foreach (var pair in _recentAttackers)
                if (pair.Key != null && pair.Key != killer && Time.time - pair.Value <= AssistWindow) list.Add(pair.Key);
            return list;
        }

        public void OnKill(Champion victim, bool assist)
        {
            _passives.OnKill(assist);
            if (assist) return;
            if (Inventory.HasEffect("abate_reinicia_investida")) CooldownLeft[SlotAbility1] = 0f;
            if (Inventory.HasEffect("abate_invisivel") && _eclipseCooldown <= 0f)
            {
                Status.SetInvisible(2f);
                _eclipseCooldown = 30f;
            }
        }

        protected override void Die(DamageInfo killingBlow)
        {
            base.Die(killingBlow);
            Deaths++;
            Busy = false;
            _attackHeld = false;
            _moveInput = Vector2.zero;
            if (_flask != null)
            {
                StopCoroutine(_flask);
                _flask = null;
            }
            _controller.enabled = false;
            if (Rig != null) Rig.ResetPose();
            _deathFall = StartCoroutine(DeathFall());
        }

        private Coroutine _deathFall;

        /// <summary>Animação curta de queda antes de o corpo sumir.</summary>
        private IEnumerator DeathFall()
        {
            const float duration = 0.35f;
            float t = 0f;
            while (t < duration && _visual != null)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / duration);
                _visual.localRotation = Quaternion.Euler(-85f * k * k, 0f, 0f);
                _visual.localPosition = new Vector3(0f, -0.3f * k, 0f);
                yield return null;
            }
            SetVisible(false);
            _deathFall = null;
        }

        public void Respawn(float protection)
        {
            // Revela antes de limpar os efeitos: se morreu invisível, a Sombra Imóvel precisa saber que acabou.
            RevealSelf();
            Status.Clear();
            Recalculate();
            ResetHealth(MaxHealth);
            Teleport(SpawnPoint);
            _recentAttackers.Clear();
            _passives.OnRespawn();
            NextHitBonus = 0f;
            StillTime = 0f;
            _faceLock = 0f;
            _push = Vector3.zero;
            if (_deathFall != null) { StopCoroutine(_deathFall); _deathFall = null; }
            SetVisible(true);
            if (Rig != null) Rig.ResetPose();
            Status.SetSpawnProtection(protection);
            if (IsLocalPlayer) FollowCamera.SnapToTarget();
        }

        private void SetVisible(bool visible)
        {
            if (_visual == null) return;
            _visual.localRotation = Quaternion.identity;
            _visual.localPosition = Vector3.zero;
            _visual.gameObject.SetActive(visible);
        }

        private void LateUpdate()
        {
            if (_renderers == null || IsDead) return;
            // Invisível ou fora da visão do time (névoa de guerra): some para o time inimigo do jogador local.
            // Na visão de espectador do vídeo (de cima) todo mundo aparece.
            bool hiddenForLocal = !SpectatorDirector.ShowAll && Team != MatchManager.LocalTeam &&
                                  (Status.Invisible || !VisionSystem.IsVisibleTo(MatchManager.LocalTeam, this));
            _hiddenForLocal = hiddenForLocal;
            foreach (var r in _renderers) r.enabled = !hiddenForLocal;

            // Borun: a casca engrossa com a Memória das Eras e com a Casca Milenar (até 12% maior).
            float growth = _passives.BarkGrowth;
            if (growth > 0f || _visual.localScale.x != 1f)
            {
                float target = 1f + BarkScale * growth;
                float scale = Mathf.MoveTowards(_visual.localScale.x, target, Time.deltaTime * 0.5f);
                _visual.localScale = new Vector3(scale, scale, scale);
            }
        }

        private const float BarkScale = 0.12f;
    }
}
