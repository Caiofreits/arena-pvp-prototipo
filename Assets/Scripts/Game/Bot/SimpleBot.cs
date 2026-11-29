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

            var enemy = NearestEnemyHero(10f);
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
            // sai de perto (rumo à base) e espera o item chegar longe deles.
            var waiting = ShopWithMyOrder();
            if (waiting != null)
            {
                _self.SetAttackHeld(false);
                Vector3 away = _self.SpawnPoint - waiting.transform.position;
                away.y = 0f;
                GoTo(waiting.transform.position + (away.sqrMagnitude > 0.01f ? away.normalized : Vector3.left) * 14f);
                return;
            }
            // Guarda atrás dele (a mira automática acertou um): revida com vida boa, senão volta para a base.
            var guard = GuardAttackingMe(10f);
            if (guard != null)
            {
                if (hp > 0.5f) Fight(guard);
                else
                {
                    _self.SetAttackHeld(false);
                    GoTo(_self.SpawnPoint);
                }
                return;
            }

            _quietTime += 0.2f;
            if (_quietTime > HuntAfter && hp > 0.4f && ArenaLayout.MythicShops.Length > 0)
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
            Farm();
        }

        private void Fight(Damageable enemy)
        {
            float distance = Combat.FlatDistance(enemy.transform.position, transform.position);
            _self.SetAttackHeld(true);
            GoTo(distance > _self.BasicRange * 0.8f ? enemy.transform.position : transform.position);
            for (int slot = 0; slot < 3; slot++)
            {
                var a = _self.Abilities[slot];
                if (a == null || _self.CooldownLeft[slot] > 0f) continue;
                float reach = Mathf.Max(a.range, a.radius);
                if (distance <= reach + 0.5f) _self.TryCast(slot);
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

        private void Farm()
        {
            Mob best = null;
            float bestDistance = float.MaxValue, bestScore = float.MaxValue;
            foreach (var mob in Mob.All)
            {
                if (mob.IsDead || mob.GuardedShop != null) continue;
                float d = Combat.FlatDistance(mob.transform.position, transform.position);
                // Nos times, mob que um aliado já está farmando (e de que este bot ainda está longe) vale menos:
                // os bots se espalham pelo mapa em vez de irem todos no mesmo acampamento.
                float score = d > 4f && AllyNear(mob.transform.position, 4f) ? d + 12f : d;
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
            _self.SetAttackHeld(bestDistance < _self.BasicRange + 0.5f);
            GoTo(bestDistance > _self.BasicRange * 0.8f ? best.transform.position : transform.position);
            if (bestDistance < 3f && _self.CooldownLeft[Champion.SlotAbility2] <= 0f) _self.TryCast(Champion.SlotAbility2);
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

        private bool AllyNear(Vector3 point, float radius)
        {
            foreach (var c in MatchManager.Instance.Champions)
                if (c != _self && c.Team == _self.Team && !c.IsDead && Combat.FlatDistance(c.transform.position, point) < radius) return true;
            return false;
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
