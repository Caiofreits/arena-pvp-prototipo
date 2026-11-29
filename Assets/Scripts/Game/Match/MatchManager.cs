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
            if (State == null || State.Phase == MatchPhase.Ended) return;
            float dt = Time.deltaTime;
            State.Tick(dt);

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

            // Moeda da conta (Essência) para o jogador local, usada na loja de personagens.
            foreach (var c in Champions)
            {
                if (!c.IsLocalPlayer) continue;
                var outcome = State.Winner == MatchState.Draw ? MatchOutcome.Empate
                    : State.Winner == c.Team ? MatchOutcome.Vitoria : MatchOutcome.Derrota;
                ProfileStore.Reward(outcome, BestOf(c.Team) == c);
            }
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
