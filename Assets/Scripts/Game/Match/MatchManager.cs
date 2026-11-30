using System.Collections.Generic;
using Arena.Core;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>
    /// Regras da partida em andamento: tempo, placar de abates, gold passivo, recompensas e renascimento.
    /// No futuro roda só no servidor (Photon Fusion, modo servidor autoritativo).
    /// </summary>
    public sealed class MatchManager : MonoBehaviour
    {
        public static MatchManager Instance { get; private set; }
        public static int LocalTeam { get; set; }
        public static float MatchSeconds => Instance != null && Instance.State != null ? Instance.State.Elapsed : 0f;

        public MatchState State { get; private set; }
        public readonly List<Champion> Champions = new List<Champion>();
        public readonly List<ShopStation> Shops = new List<ShopStation>();
        public readonly List<string> Feed = new List<string>();

        /// <summary>
        /// Gold dos mobs de acampamento e dos grupos soltos para o tamanho da arena e o modo
        /// (<see cref="ArenaSizeRules.MobGoldMultiplier"/>). Guardas de loja e chefe não mudam.
        /// </summary>
        public float MobGoldMultiplier = 1f;

        private readonly Dictionary<Champion, float> _respawnAt = new Dictionary<Champion, float>();

        // ---------- vagas de jogadores: quem cai e não volta é trocado por um bot (Caio, 29/11) ----------

        /// <summary>Vaga de um jogador humano: a regra de queda e quem está nela agora (ele ou o bot que entrou).</summary>
        public sealed class Seat
        {
            public readonly PlayerSeat Rule = new PlayerSeat();
            public Champion Current;
            public string Nickname;
            public bool Local;
        }

        public readonly List<Seat> Seats = new List<Seat>();

        /// <summary>Cria o bot substituto (personagem que ninguém usa, com <see cref="SimpleBot"/>) no time e no ponto dados.</summary>
        public System.Func<int, Vector3, Champion> SpawnReplacementBot;

        /// <summary>Avisa a cena que o personagem de uma vaga mudou (antigo, novo) ou que o jogador voltou (null, atual).</summary>
        public event System.Action<Seat, Champion, Champion> SeatChanged;

        public Seat AddSeat(Champion human, bool local)
        {
            var seat = new Seat { Current = human, Nickname = human.Nickname, Local = local };
            Seats.Add(seat);
            return seat;
        }

        public Seat SeatOf(Champion c)
        {
            foreach (var seat in Seats) if (seat.Current == c) return seat;
            return null;
        }

        public Seat LocalSeat
        {
            get
            {
                foreach (var seat in Seats) if (seat.Local) return seat;
                return null;
            }
        }

        /// <summary>O jogador caiu: o personagem para e, se ele não voltar no prazo, um bot entra no lugar.</summary>
        public void Disconnect(Seat seat)
        {
            if (seat == null || seat.Rule.Control != SeatControl.Jogador) return;
            seat.Rule.Disconnect();
            SetHumanControl(seat.Current, false);
            seat.Current.SetMoveInput(Vector2.zero);
            seat.Current.SetAttackHeld(false);
            AddFeed(seat.Nickname + " caiu da partida (volta em até " + Mathf.RoundToInt(PlayerSeat.ReplaceAfterSeconds) + " s ou um bot entra)");
        }

        /// <summary>O jogador voltou: retoma a vaga; se um bot já tinha entrado, assume o personagem do bot.</summary>
        public void Reconnect(Seat seat)
        {
            if (seat == null || seat.Rule.Control == SeatControl.Jogador) return;
            bool hadBot = seat.Rule.Control == SeatControl.Bot;
            seat.Rule.Reconnect();
            var bot = seat.Current.GetComponent<SimpleBot>();
            if (bot != null) Destroy(bot);
            seat.Current.Nickname = seat.Nickname;
            SetHumanControl(seat.Current, true);
            AddFeed(seat.Nickname + " voltou" + (hadBot ? " e assumiu " + seat.Current.DisplayName.Split(',')[0] : ""));
            SeatChanged?.Invoke(seat, null, seat.Current);
        }

        private static void SetHumanControl(Champion c, bool on)
        {
            var controls = c.GetComponent<PlayerControls>();
            if (controls != null) controls.enabled = on;
        }

        private void TickSeats(float dt)
        {
            foreach (var seat in Seats)
                if (seat.Rule.Tick(dt)) ReplaceWithBot(seat);
        }

        /// <summary>
        /// Tira da partida o personagem de quem caiu e põe um bot novo na base do time, com itens e gold pelo andamento
        /// da partida (<see cref="ReplacementBotRules"/>). Os abates do time continuam no placar.
        /// </summary>
        private void ReplaceWithBot(Seat seat)
        {
            var old = seat.Current;
            if (SpawnReplacementBot == null || old == null) return;
            var counts = new List<int>();
            var levels = new List<int>();
            foreach (var c in Champions)
            {
                if (c == old) continue;
                counts.Add(c.Inventory.Items.Count);
                levels.Add(c.Level);
            }
            var bot = SpawnReplacementBot(old.Team, old.SpawnPoint);
            int items = ReplacementBotRules.ItemCount(State.Elapsed, counts.ToArray(), SimpleBot.MaxBuildItems);
            SimpleBot.GiveLoadout(bot, items, State.Elapsed);
            // Nível médio dos jogadores (Caio, 29/11): entra antes de Register, sem encher o feed de "subiu de nível".
            int level = ReplacementBotRules.Level(levels.ToArray());
            if (level > 1) bot.AddXp(LevelCurve.TotalXpForLevel(level) - bot.Xp.TotalXp);
            int extra = bot.Wallet.Gold - ReplacementBotRules.Gold(State.Elapsed);
            if (extra > 0) bot.Wallet.TrySpend(extra);
            else if (extra < 0) bot.Wallet.Add(-extra);

            Champions.Remove(old);
            old.Died -= OnChampionDied;
            _respawnAt.Remove(old);
            Register(bot);
            seat.Current = bot;
            AddFeed(seat.Nickname + " não voltou: " + bot.DisplayName.Split(',')[0] + " (bot) entrou no time");
            SeatChanged?.Invoke(seat, old, bot);
            Destroy(old.gameObject);
        }

        private void Awake()
        {
            Instance = this;
        }

        /// <summary>Nome do modo ("1x1", "3x3", "Personalizada 4x4") para o placar.</summary>
        public string ModeLabel { get; private set; } = "1x1";

        public void Begin(MatchRules rules, string modeLabel = "1x1")
        {
            ModeLabel = modeLabel;
            State = new MatchState(rules);
            AddFeed("Partida " + modeLabel + " iniciada: " + Mathf.RoundToInt(rules.DurationSeconds / 60f) + " min ou " + rules.KillTarget + " abates do time.");
        }

        /// <summary>Campeões de um time, para o placar por time.</summary>
        public int TeamSize(int team)
        {
            int n = 0;
            foreach (var c in Champions) if (c.Team == team) n++;
            return n;
        }

        public void Register(Champion champion)
        {
            Champions.Add(champion);
            champion.Died += OnChampionDied;
            champion.LeveledUp += (c, level) =>
            {
                if (level == LevelGrowth.SpecialUnlockLevel) AddFeed(c.DisplayName + " liberou a especial!");
            };
        }

        public void RegisterShop(ShopStation shop) => Shops.Add(shop);

        private void Update()
        {
            if (State == null) return;
            if (State.Phase == MatchPhase.Ended)
            {
                // Fim que não veio de uma morte (abates registrados por fora, como nas capturas do editor).
                OnMatchEnded();
                return;
            }
            float dt = Time.deltaTime;
            State.Tick(dt);
            TickSeats(dt);

            float multiplier = GoldRules.Multiplier(State.Elapsed);
            foreach (var c in Champions)
            {
                if (!c.IsDead) c.Wallet.Add(GoldRules.PassivePerSecond * multiplier * dt);
                if (c.IsDead && _respawnAt.TryGetValue(c, out float at))
                {
                    c.RespawnTimeLeft = Mathf.Max(0f, at - State.Elapsed);
                    if (State.Elapsed >= at)
                    {
                        _respawnAt.Remove(c);
                        c.Respawn(State.Rules.SpawnProtectionSeconds);
                    }
                }
            }

            if (State.Phase == MatchPhase.Ended) OnMatchEnded();
        }

        private void OnChampionDied(Damageable dead, DamageInfo info)
        {
            var victim = (Champion)dead;
            var killer = victim.KillCredit();
            if (killer != null)
            {
                killer.Kills++;
                killer.Wallet.Add(GoldRules.Apply(GoldRules.KillGold(victim.Level), State.Elapsed));
                killer.AddXp(GoldRules.KillXp);
                killer.OnKill(victim, false);
                var assisters = victim.Assisters(killer);
                foreach (var a in assisters)
                {
                    a.AssistCount++;
                    a.Wallet.Add(GoldRules.Apply(GoldRules.KillGold(victim.Level) * GoldRules.AssistShare / assisters.Count, State.Elapsed));
                    a.AddXp(Mathf.RoundToInt(GoldRules.KillXp * GoldRules.AssistShare));
                    a.OnKill(victim, true);
                }
                State.RegisterKill(killer.Team);
                AddFeed(killer.DisplayName + " abateu " + victim.DisplayName);
            }
            else
            {
                AddFeed(victim.DisplayName + " morreu sem abate inimigo");
            }

            float respawn = State.Rules.RespawnSeconds(State.Elapsed);
            _respawnAt[victim] = State.Elapsed + respawn;
            victim.RespawnTimeLeft = respawn;
            if (State.Phase == MatchPhase.Ended) OnMatchEnded();
        }

        public void RewardMobKill(Champion killer, Mob mob)
        {
            if (State == null) return;
            bool camp = mob.Kind == MobKind.Pequeno || mob.Kind == MobKind.Medio || mob.Kind == MobKind.Grande;
            killer.Wallet.Add(GoldRules.Apply(mob.Profile.Gold * (camp ? MobGoldMultiplier : 1f), State.Elapsed));
            killer.AddXp(mob.Profile.Xp);
        }

        private bool _endAnnounced;

        private void OnMatchEnded()
        {
            if (_endAnnounced) return;
            _endAnnounced = true;
            Time.timeScale = 0f;
            AddFeed(State.Winner == MatchState.Draw ? "Empate!" : "Vitória do time " + (State.Winner == 0 ? "azul" : "vermelho") + "!");

            // O treino não dá Essência nem entra no histórico; o TutorialDirector mostra o fim dele.
            if (MenuSession.Tutorial) return;
            // Moeda da conta (Essência) para o jogador local, usada na loja de personagens, e o resto do perfil
            // (experiência, estatísticas, histórico e pontos da ranqueada).
            foreach (var c in Champions)
            {
                if (!c.IsLocalPlayer) continue;
                var outcome = State.Winner == MatchState.Draw ? MatchOutcome.Empate
                    : State.Winner == c.Team ? MatchOutcome.Vitoria : MatchOutcome.Derrota;
                bool best = BestOf(c.Team) == c;
                ProfileStore.Reward(outcome, best);
                AccountStore.RecordMatch(c, this, outcome, best, ProfileStore.LastReward);
            }
            if (MenuController.Instance != null) MenuController.Instance.ShowEnd();
        }

        public void AddFeed(string line)
        {
            Feed.Add(line);
            if (Feed.Count > 5) Feed.RemoveAt(0);
            Debug.Log("[Partida] " + line);
        }

        public float ScoreOf(Champion c) => MvpScore.Compute(c.Kills, c.AssistCount, c.DamageDealtToHeroes, c.Deaths);

        /// <summary>Destaque do time: maior pontuação; empate decidido por dano.</summary>
        public Champion BestOf(int team)
        {
            Champion best = null;
            foreach (var c in Champions)
            {
                if (c.Team != team) continue;
                if (best == null || ScoreOf(c) > ScoreOf(best) ||
                    Mathf.Approximately(ScoreOf(c), ScoreOf(best)) && c.DamageDealtToHeroes > best.DamageDealtToHeroes)
                    best = c;
            }
            return best;
        }

        public ShopStation ShopInRange(Champion champion)
        {
            foreach (var s in Shops) if (s.InRange(champion)) return s;
            return null;
        }

        public ShopStation NearestShop(Vector3 from, bool mythic)
        {
            ShopStation best = null;
            float bestDistance = float.MaxValue;
            foreach (var s in Shops)
            {
                if (mythic && s.Kind != ShopKind.Mitica) continue;
                float d = Combat.FlatDistance(from, s.transform.position);
                if (d < bestDistance)
                {
                    best = s;
                    bestDistance = d;
                }
            }
            return best;
        }
    }
}
