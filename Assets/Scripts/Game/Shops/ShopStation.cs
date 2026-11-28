using System.Collections.Generic;
using Arena.Core;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>
    /// Posto de compra no mapa. Lojas comuns vendem tudo menos míticos (raros inclusos, sem limite);
    /// a loja mítica vende os mesmos itens e também os míticos, a partir dos 6 min.
    /// Compra com risco: o gold sai na hora, o item chega depois de alguns segundos, e se o comprador
    /// morrer o item fica 20 s na loja para qualquer jogador resgatar.
    /// </summary>
    public sealed class ShopStation : MonoBehaviour
    {
        public ShopKind Kind { get; private set; }
        public readonly List<PurchaseOrder> Orders = new List<PurchaseOrder>();
        public readonly List<Mob> Guards = new List<Mob>();

        private readonly Dictionary<PurchaseOrder, Champion> _buyers = new Dictionary<PurchaseOrder, Champion>();
        private readonly List<Champion> _subscribed = new List<Champion>();
        private Renderer _marker;

        public static ShopStation Create(ShopKind kind, Vector3 position, Transform parent)
        {
            var go = new GameObject(kind == ShopKind.Mitica ? "Loja mítica" : "Loja comum");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var shop = go.AddComponent<ShopStation>();
            shop.Kind = kind;
            Color color = kind == ShopKind.Mitica ? new Color(1f, 0.8f, 0.2f) : new Color(0.9f, 0.9f, 0.9f);
            Prims.Create(PrimitiveType.Cylinder, "Balcão", position + Vector3.up * 0.5f, new Vector3(1.6f, 0.5f, 1.6f), color, go.transform);
            var ring = Prims.Create(PrimitiveType.Cylinder, "Raio de compra", position + Vector3.up * 0.02f,
                new Vector3(ShopRules.PurchaseRadius * 2f, 0.01f, ShopRules.PurchaseRadius * 2f), color, go.transform, false);
            ring.GetComponent<Renderer>().material = Prims.TransparentMaterial(new Color(color.r, color.g, color.b, 0.12f));
            shop._marker = ring.GetComponent<Renderer>();

            if (kind == ShopKind.Mitica)
            {
                shop.Guards.Add(Mob.Spawn(MobKind.GuardiaoAvancado, position + new Vector3(2.5f, 0f, 0f), go.transform, shop));
            }
            else
            {
                shop.Guards.Add(Mob.Spawn(MobKind.GuardaDeLoja, position + new Vector3(2f, 0f, 1.5f), go.transform, shop));
                shop.Guards.Add(Mob.Spawn(MobKind.GuardaDeLoja, position + new Vector3(-2f, 0f, 1.5f), go.transform, shop));
            }
            return shop;
        }

        public bool InRange(Champion champion)
        {
            return champion != null && !champion.IsDead &&
                   Combat.FlatDistance(champion.transform.position, transform.position) <= ShopRules.PurchaseRadius;
        }

        public bool Sells(ItemDefinition item) => ShopRules.Sells(Kind, item, MatchManager.MatchSeconds);

        public PurchaseOrder ActiveOrderOf(Champion champion)
        {
            foreach (var pair in _buyers)
                if (pair.Value == champion && pair.Key.State == PurchaseState.Delivering) return pair.Key;
            return null;
        }

        /// <summary>Por que a compra não pode ser feita, ou nulo se pode.</summary>
        public string WhyCannotBuy(Champion buyer, ItemDefinition item)
        {
            if (!InRange(buyer)) return "Fora do raio da loja";
            if (!Sells(item)) return item.IsMythic ? "Míticos só na loja mítica, a partir dos 6 min" : "Indisponível";
            if (ActiveOrderOf(buyer) != null) return "Já há uma compra em andamento";
            switch (buyer.Inventory.CanAdd(item))
            {
                case AddResult.NoFreeSlot: return "Sem espaço livre";
                case AddResult.MaxLevel: return "Já está no nível 3";
                case AddResult.WrongClass: return "Outra classe";
                case AddResult.MythicLimit: return "Só 1 mítico por vez";
            }
            if (!buyer.Wallet.CanAfford(buyer.Inventory.PriceFor(item))) return "Gold insuficiente";
            return null;
        }

        public bool TryBuy(Champion buyer, ItemDefinition item)
        {
            if (WhyCannotBuy(buyer, item) != null) return false;
            int price = buyer.Inventory.PriceFor(item);
            if (!buyer.Wallet.TrySpend(price)) return false;
            var order = new PurchaseOrder(item, buyer.GetInstanceID(), price);
            Orders.Add(order);
            _buyers[order] = buyer;
            if (!_subscribed.Contains(buyer))
            {
                buyer.Died += OnChampionDied;
                _subscribed.Add(buyer);
            }
            return true;
        }

        /// <summary>Resgata (ou destrói, se não puder usar) um item deixado por quem morreu comprando.</summary>
        public bool TryClaim(Champion claimer, PurchaseOrder order)
        {
            if (!InRange(claimer) || order.State != PurchaseState.Claimable) return false;
            if (order.TryClaim(claimer.GetInstanceID(), claimer.Inventory))
            {
                claimer.OnItemsChanged();
                return true;
            }
            if (order.Item.ClassRestriction.HasValue && order.Item.ClassRestriction.Value != claimer.Class)
                return order.TryDestroy();
            return false;
        }

        /// <summary>Comprador vivo dentro do raio (os guardas atacam quem compra).</summary>
        public Champion CurrentBuyerNearby()
        {
            foreach (var pair in _buyers)
                if (pair.Key.State == PurchaseState.Delivering && InRange(pair.Value)) return pair.Value;
            return null;
        }

        private void OnChampionDied(Damageable dead, DamageInfo info)
        {
            foreach (var pair in _buyers)
                if (pair.Value == dead) pair.Key.OnBuyerDied();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = Orders.Count - 1; i >= 0; i--)
            {
                var order = Orders[i];
                if (order.Tick(dt) && _buyers.TryGetValue(order, out var buyer) && buyer != null)
                {
                    buyer.Inventory.Add(order.Item, order.GoldPaid);
                    buyer.OnItemsChanged();
                }
                if (order.State == PurchaseState.Delivered || order.State == PurchaseState.Expired ||
                    order.State == PurchaseState.Destroyed)
                {
                    Orders.RemoveAt(i);
                    _buyers.Remove(order);
                }
            }

            if (_marker != null)
            {
                bool hasClaimable = false;
                foreach (var o in Orders) if (o.State == PurchaseState.Claimable) hasClaimable = true;
                var c = _marker.material.color;
                c.a = hasClaimable ? 0.35f + 0.2f * Mathf.Sin(Time.time * 6f) : 0.12f;
                _marker.material.color = c;
            }
        }

        private void OnDestroy()
        {
            foreach (var c in _subscribed) if (c != null) c.Died -= OnChampionDied;
        }
    }
}
