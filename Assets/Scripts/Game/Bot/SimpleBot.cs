using System.Collections.Generic;
using Arena.Core;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>
    /// Bot simples para testar o 1x1 sem um segundo jogador: caça mobs, compra itens da sua lista,
    /// luta quando vê o inimigo e foge com pouca vida. Não é para ser forte, só para dar ritmo ao teste.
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
            if (_retreating && enemy == null && !_self.FlaskActive &&
                Combat.FlatDistance(transform.position, _self.SpawnPoint) < 3f)
                _retreating = false;
            if (_retreating)
            {
                _self.SetAttackHeld(enemy != null && Combat.FlatDistance(enemy.transform.position, transform.position) < _self.BasicRange);
                GoTo(_self.SpawnPoint);
                return;
            }

            if (enemy != null)
            {
                Fight(enemy);
                return;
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
            float bestDistance = float.MaxValue;
            foreach (var mob in Mob.All)
            {
                if (mob.IsDead || mob.GuardedShop != null) continue;
                float d = Combat.FlatDistance(mob.transform.position, transform.position);
                if (d < bestDistance)
                {
                    best = mob;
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
            _self.SetMoveInput(new Vector2(dir.x, dir.z));
        }
    }
}
