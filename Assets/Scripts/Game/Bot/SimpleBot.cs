using System.Collections.Generic;
using Arena.Core;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>
    /// Bot simples que ocupa as vagas sem jogador (aliados e inimigos, do 1x1 ao 5x5): caça mobs, compra itens da sua lista,
    /// luta quando vê o inimigo e foge com pouca vida. Não é para ser forte, só para dar ritmo ao teste.
    /// No mapa maior: persegue por alguns segundos o último lugar onde viu o inimigo e, se ficar preso numa rocha,
    /// dá um passo de lado. Sem ver o inimigo por 40 s e com mais de 40% de vida, vai caçá-lo na loja mítica da vez (a mesma
    /// para os dois bots, troca a cada 2 min), porque no mapa grande os dois quase não se cruzavam farmando.
    /// </summary>
    public sealed class SimpleBot : MonoBehaviour
    {
        private static readonly Dictionary<ChampionClass, string[]> Builds = new Dictionary<ChampionClass, string[]>
        {
            { ChampionClass.Berserker, new[] { "frasco_seiva", "lamina_ferro_velho", "cinto_viajante", "machado_batedor", "colete_couro", "lanca_quebra_muralha", "machado_ultima_furia", "couraca_bastiao" } },
            { ChampionClass.Assassino, new[] { "frasco_seiva", "lamina_ferro_velho", "cinto_viajante", "adaga_dentada", "machado_batedor", "lanca_quebra_muralha", "lamina_eclipse", "couraca_bastiao" } },
            { ChampionClass.Mago, new[] { "frasco_seiva", "talisma_brasa", "cinto_viajante", "orbe_fraturado", "capuz_linho", "olho_cataclismo", "couraca_bastiao", "colete_couro" } },
        };

        /// <summary>Itens (sem contar frascos) que cabem no inventário: 3 normais, 1 de movimentação, 1 equipamento, 2 raros.</summary>
        public const int MaxBuildItems = 7;

        /// <summary>
        /// Itens de graça para o bot substituto (<see cref="ReplacementBotRules"/>): os primeiros da lista da classe,
        /// sem frasco e sem mítico antes de o baú mítico abrir. A lista de cada classe já respeita as vagas do inventário.
        /// </summary>
        public static void GiveLoadout(Champion champion, int count, float matchSeconds)
        {
            if (champion == null || count <= 0 || !Builds.TryGetValue(champion.Class, out var build)) return;
            int given = 0;
            foreach (var id in build)
            {
                if (given >= count) break;
                if (!champion.Db.Items.TryGetValue(id, out var item) || item.Slot == SlotType.Consumivel) continue;
                if (item.IsMythic && matchSeconds < ShopRules.MythicOpensAtSeconds) continue;
                if (champion.Inventory.CanAdd(item) != AddResult.Added) continue;
                champion.Inventory.Add(item, item.Price);
                given++;
            }
            champion.OnItemsChanged();
        }

        private Champion _self;
        private float _thinkTimer;
        private Vector3 _destination;
        private bool _hasDestination;
        private bool _retreating;
        private float _retreatTime;
        /// <summary>Segundos que ainda persegue o último lugar onde viu o inimigo.</summary>
        private const float ChaseMemory = 4f;
        private Vector3 _lastSeenEnemy;
        private float _chaseLeft;
        private const float HuntAfter = 40f;
        private float _quietTime;
        // Preso em obstáculo: quanto tempo quase sem andar, e o passo de lado.
        private Vector3 _lastPosition;
        private float _stuckTime;
        private float _sidestepLeft;
        private float _sidestepSign = 1f;

        private void Awake()
        {
            _self = GetComponent<Champion>();
        }

        private void Update()
        {
            if (_self == null || _self.Data == null || _self.IsDead || MatchManager.Instance == null) return;
            _thinkTimer -= Time.deltaTime;
            if (_thinkTimer <= 0f)
            {
                _thinkTimer = 0.2f;
                CheckStuck(0.2f);
                Think();
            }
            Steer();
        }

        private void Think()
        {
            float hp = _self.Health / _self.MaxHealth;
            // Um frasco por vez (antes gastava os 3 em 0,4 s e só o último curava).
            if (hp < 0.35f && _self.Inventory.Consumables > 0 && !_self.FlaskActive) _self.UseConsumable();
            if (hp < 0.25f) _retreating = true;
            if (hp > 0.7f) _retreating = false;

            var enemy = NearestEnemyHero(EngageRange);
            // Luta que não dá para ganhar (mais inimigos que aliados por perto e vida pior): não entra,
            // a não ser que o inimigo já esteja colado (aí fugir só dá as costas).
            if (enemy != null && !WorthFighting(enemy, hp)) enemy = null;
            // Não há cura na base: chegando lá sem inimigo por perto, para de fugir e volta a jogar
            // (antes ficava parado no renascimento até a partida acabar).
            // Nos times os aliados ocupam as vagas em volta: vale chegar perto da vaga, e quem fica 15 s fugindo
            // sem conseguir chegar (preso atrás de um aliado ou de uma rocha) também volta a jogar.
            _retreatTime = _retreating ? _retreatTime + 0.2f : 0f;
            if (_retreating && enemy == null && !_self.FlaskActive &&
                (Combat.FlatDistance(transform.position, _self.SpawnPoint) < 4f || _retreatTime > 15f))
                _retreating = false;
            if (_retreating)
            {
                // Mob perseguindo até a base: fugir não adianta mais, então revida.
                var chaser = MobAttackingMe(4f);
                if (chaser != null && enemy == null && Combat.FlatDistance(transform.position, _self.SpawnPoint) < 6f)
                {
                    Fight(chaser);
                    return;
                }
                _self.SetAttackHeld(enemy != null && Combat.FlatDistance(enemy.transform.position, transform.position) < _self.BasicRange);
                GoTo(_self.SpawnPoint);
                return;
            }

            // Aliado em luta com herói por perto: vai ajudar (as lutas em time decidem a partida).
            if (enemy == null && hp > 0.45f)
            {
                var allyFight = AllyFightingHero(HelpRange);
                if (allyFight != null)
                {
                    _self.SetAttackHeld(false);
                    GoTo(allyFight.transform.position);
                    return;
                }
            }

            if (enemy != null)
            {
                _lastSeenEnemy = enemy.transform.position;
                _chaseLeft = ChaseMemory;
                _quietTime = 0f;
                Fight(enemy);
                return;
            }

            // Perdeu de vista (arbusto, rocha, saiu da visão): vai até onde viu por último, por pouco tempo.
            _chaseLeft -= 0.2f;
            if (_chaseLeft > 0f && Combat.FlatDistance(transform.position, _lastSeenEnemy) > 1.5f)
            {
                _self.SetAttackHeld(false);
                GoTo(_lastSeenEnemy);
                return;
            }

            // Comprou: os guardas do baú vão atrás do comprador. Em vez de ficar parado apanhando até a entrega,
            // sai de perto (rumo à base, além dos 20 m que eles perseguem) e espera o item chegar longe deles.
            var waiting = ShopWithMyOrder();
            if (waiting != null)
            {
                _self.SetAttackHeld(false);
                Vector3 away = _self.SpawnPoint - waiting.transform.position;
                away.y = 0f;
                GoTo(waiting.transform.position + (away.sqrMagnitude > 0.01f ? away.normalized : Vector3.left) * 24f);
                return;
            }
            // Guarda atrás dele (a mira automática acertou um): revida só com vida boa e nível alto (os guardas
            // batem forte e perseguem até 20 m do baú); senão volta para a base.
            var guard = GuardAttackingMe(10f);
            if (guard != null)
            {
                if (hp > 0.6f && _self.Level >= 5) Fight(guard);
                else
                {
                    _self.SetAttackHeld(false);
                    GoTo(_self.SpawnPoint);
                }
                return;
            }

            _quietTime += 0.2f;
            float huntAfter = MatchManager.Instance.TeamSize(_self.Team) > 1 ? HuntAfter * 0.75f : HuntAfter;
            if (_quietTime > huntAfter && hp > 0.4f && ArenaLayout.MythicShops.Length > 0)
            {
                int index = Mathf.FloorToInt(MatchManager.MatchSeconds / 120f) % ArenaLayout.MythicShops.Length;
                Vector3 meet = ArenaLayout.MythicShops[index] + Vector3.back * 5f;
                if (Combat.FlatDistance(transform.position, meet) > 3f)
                {
                    _self.SetAttackHeld(false);
                    GoTo(meet);
                    return;
                }
                _quietTime = HuntAfter * 0.5f; // chegou e não viu ninguém: farma um pouco e volta a procurar
            }

            if (TryShop()) return;
            Farm(hp);
        }

        private void Fight(Damageable enemy)
        {
            float distance = Combat.FlatDistance(enemy.transform.position, transform.position);
            _self.SetAttackHeld(true);
            GoTo(distance > _self.BasicRange * 0.8f ? enemy.transform.position : transform.position);
            // Especial guardada para heróis e mobs fortes; as outras duas saem sempre que alcançam.
            var mob = enemy as Mob;
            bool special = mob == null || mob.Kind == MobKind.Grande || mob.Kind == MobKind.Chefe || mob.Kind == MobKind.GuardiaoAvancado;
            Vector3 aim = enemy.transform.position - transform.position;
            for (int slot = 0; slot < 3; slot++)
            {
                if (slot == Champion.SlotSpecial && !special) continue;
                var a = _self.Abilities[slot];
                if (a == null || _self.CooldownLeft[slot] > 0f) continue;
                float reach = Mathf.Max(a.range, a.radius);
                if (distance > reach + 0.5f) continue;
                // Mirada no alvo (a automática pode pegar outro mob ou o guarda de um baú ao lado).
                if (_self.CanAim(slot)) _self.TryCastAimed(slot, aim, Mathf.Clamp01(distance / Mathf.Max(1f, a.range)));
                else _self.TryCast(slot);
            }
        }

        private bool TryShop()
        {
            var manager = MatchManager.Instance;
            foreach (var id in Builds[_self.Class])
            {
                if (!_self.Db.Items.TryGetValue(id, out var item)) continue;
                var check = _self.Inventory.CanAdd(item);
                if (check != AddResult.Added) continue;
                if (item.Slot == SlotType.Consumivel && _self.Inventory.Consumables > 0) continue;
                if (item.IsMythic && MatchManager.MatchSeconds < ShopRules.MythicOpensAtSeconds) continue;
                if (!_self.Wallet.CanAfford(_self.Inventory.PriceFor(item))) return false;

                var shop = manager.NearestShop(transform.position, item.IsMythic);
                if (shop == null) return false;
                if (shop.InRange(_self))
                {
                    // Parado no baú não ataca: a mira automática pegaria os guardas e os acordaria.
                    _self.SetAttackHeld(false);
                    _self.SetMoveInput(Vector2.zero);
                    _hasDestination = false;
                    if (shop.ActiveOrderOf(_self) == null) shop.TryBuy(_self, item);
                }
                else
                {
                    _self.SetAttackHeld(false);
                    GoTo(shop.transform.position);
                }
                return true;
            }
            return false;
        }

        private void Farm(float hp)
        {
            Mob best = null;
            float bestDistance = float.MaxValue, bestScore = float.MaxValue;
            foreach (var mob in Mob.All)
            {
                if (mob.IsDead || mob.GuardedShop != null || mob.Suppressed) continue;
                float d = Combat.FlatDistance(mob.transform.position, transform.position);
                bool fightingMe = mob.Target == _self;
                int allies = AlliesNear(mob.transform.position, 8f);
                if (!fightingMe && !CanTake(mob.Kind, allies, hp)) continue;
                // Mob que um aliado já está enfrentando vale mais: farmar junto mata mais rápido e morre menos.
                float score = mob.Target is Champion ally && ally.Team == _self.Team && ally != _self ? d - 10f : d;
                if (fightingMe) score -= 20f;
                if (score < bestScore)
                {
                    best = mob;
                    bestScore = score;
                    bestDistance = d;
                }
            }
            if (best == null)
            {
                _self.SetAttackHeld(false);
                GoTo(Vector3.zero);
                return;
            }
            if (bestDistance < 8f) Fight(best);
            else
            {
                _self.SetAttackHeld(false);
                GoTo(best.transform.position);
            }
        }

        private ShopStation ShopWithMyOrder()
        {
            foreach (var shop in MatchManager.Instance.Shops)
                if (shop.ActiveOrderOf(_self) != null) return shop;
            return null;
        }

        private Mob GuardAttackingMe(float range) => MobAttackingMe(range, true);

        private Mob MobAttackingMe(float range, bool guardsOnly = false)
        {
            Mob best = null;
            float bestDistance = range;
            foreach (var mob in Mob.All)
            {
                if (mob.IsDead || (guardsOnly && mob.GuardedShop == null) || mob.Target != _self) continue;
                float d = Combat.FlatDistance(mob.transform.position, transform.position);
                if (d < bestDistance)
                {
                    best = mob;
                    bestDistance = d;
                }
            }
            return best;
        }

        /// <summary>Até onde enxerga um herói inimigo para lutar (a visão do time conta).</summary>
        private const float EngageRange = 16f;
        /// <summary>Distância em que vai ajudar um aliado que está lutando com herói.</summary>
        private const float HelpRange = 25f;

        private int AlliesNear(Vector3 point, float radius)
        {
            int n = 0;
            foreach (var c in MatchManager.Instance.Champions)
                if (c != _self && c.Team == _self.Team && !c.IsDead && Combat.FlatDistance(c.transform.position, point) < radius) n++;
            return n;
        }

        private int EnemiesNear(Vector3 point, float radius)
        {
            int n = 0;
            foreach (var c in MatchManager.Instance.Champions)
                if (c.Team != _self.Team && !c.IsDead && Combat.FlatDistance(c.transform.position, point) < radius) n++;
            return n;
        }

        /// <summary>
        /// Acampamento pelo nível (e por quantos aliados ajudam): pequenos e grupos soltos sempre; elite a partir do
        /// nível 4 (ou 3 com ajuda); elite reforçado a partir do 7 (ou 5 com ajuda); chefe só com 3 aliados juntos.
        /// Com menos de 40% de vida só os pequenos.
        /// </summary>
        private bool CanTake(MobKind kind, int allies, float hp)
        {
            int level = _self.Level;
            switch (kind)
            {
                case MobKind.Pequeno: return true;
                case MobKind.Medio: return hp >= 0.4f && (level >= 4 || level >= 3 && allies >= 1);
                case MobKind.Grande: return hp >= 0.6f && (level >= 7 || level >= 5 && allies >= 1);
                case MobKind.Chefe: return hp >= 0.7f && level >= 6 && allies >= 3;
                default: return false;
            }
        }

        /// <summary>Vale lutar: aliados ≥ inimigos por perto, ou vida (em fração) melhor que a do inimigo, ou ele já colado.</summary>
        private bool WorthFighting(Champion enemy, float hp)
        {
            float distance = Combat.FlatDistance(enemy.transform.position, transform.position);
            if (distance < 4f) return true;
            int mine = 1 + AlliesNear(transform.position, 12f);
            int theirs = EnemiesNear(enemy.transform.position, 12f);
            if (mine >= theirs) return hp > 0.3f;
            return hp > enemy.Health / enemy.MaxHealth + 0.2f;
        }

        private Champion AllyFightingHero(float range)
        {
            Champion best = null;
            float bestDistance = range;
            foreach (var ally in MatchManager.Instance.Champions)
            {
                if (ally == _self || ally.Team != _self.Team || ally.IsDead) continue;
                float d = Combat.FlatDistance(ally.transform.position, transform.position);
                if (d >= bestDistance) continue;
                foreach (var foe in MatchManager.Instance.Champions)
                {
                    if (foe.Team == _self.Team || foe.IsDead || !VisionSystem.IsVisibleTo(_self.Team, foe)) continue;
                    if (Combat.FlatDistance(foe.transform.position, ally.transform.position) < 9f)
                    {
                        best = ally;
                        bestDistance = d;
                        break;
                    }
                }
            }
            return best;
        }

        private Champion NearestEnemyHero(float range)
        {
            Champion best = null;
            float bestDistance = range;
            foreach (var c in MatchManager.Instance.Champions)
            {
                if (c.Team == _self.Team || !c.IsTargetableBy(_self.Team) || !VisionSystem.IsVisibleTo(_self.Team, c)) continue;
                float d = Combat.FlatDistance(c.transform.position, transform.position);
                if (d < bestDistance)
                {
                    best = c;
                    bestDistance = d;
                }
            }
            return best;
        }

        private void CheckStuck(float dt)
        {
            Vector3 p = transform.position;
            float moved = Combat.FlatDistance(p, _lastPosition);
            _lastPosition = p;
            if (_sidestepLeft > 0f)
            {
                _sidestepLeft -= dt;
                return;
            }
            bool wantsToMove = _hasDestination && Combat.FlatDistance(p, _destination) > 1f && !_self.Status.Rooted && !_self.Status.Stunned;
            _stuckTime = wantsToMove && moved < 0.15f ? _stuckTime + dt : 0f;
            if (_stuckTime >= 0.6f)
            {
                _stuckTime = 0f;
                _sidestepLeft = 0.7f;
                _sidestepSign = -_sidestepSign;
            }
        }

        private void GoTo(Vector3 point)
        {
            _destination = point;
            _hasDestination = true;
        }

        private void Steer()
        {
            if (!_hasDestination)
            {
                _self.SetMoveInput(Vector2.zero);
                return;
            }
            Vector3 to = _destination - transform.position;
            to.y = 0f;
            if (to.magnitude < 0.4f)
            {
                _self.SetMoveInput(Vector2.zero);
                _hasDestination = false;
                return;
            }
            Vector3 dir = to.normalized;
            // Preso: anda de lado (e um pouco para trás) para contornar a rocha.
            if (_sidestepLeft > 0f) dir = (new Vector3(-dir.z, 0f, dir.x) * _sidestepSign - dir * 0.3f).normalized;
            _self.SetMoveInput(new Vector2(dir.x, dir.z));
        }
    }
}
