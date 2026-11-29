using System.Collections.Generic;
using Arena.Core;
using Arena.Core.Mobs;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>
    /// Posto de compra no mapa, em forma de baú: a loja só abre quando o jogador toca no baú
    /// ou no botão Abrir dentro do alcance de 4 m, e fecha ao sair dele. Lojas comuns vendem tudo menos míticos (raros inclusos, sem limite);
    /// a loja mítica vende os mesmos itens e também os míticos, a partir dos 6 min.
    /// Compra com risco: o gold sai na hora, o item chega depois de alguns segundos, e se o comprador
    /// morrer o item fica 20 s na loja para qualquer jogador resgatar.
    /// </summary>
    public sealed class ShopStation : MonoBehaviour
    {
        public ShopKind Kind { get; private set; }
        public readonly List<PurchaseOrder> Orders = new List<PurchaseOrder>();
        public readonly List<Mob> Guards = new List<Mob>();
        /// <summary>Colisor do baú em si: tocar nele abre a loja (tocar num guarda, não).</summary>
        public Collider ChestCollider { get; private set; }

        private readonly Dictionary<PurchaseOrder, Champion> _buyers = new Dictionary<PurchaseOrder, Champion>();
        private readonly List<Champion> _subscribed = new List<Champion>();
        private Renderer _marker;
        private Transform _lid;
        private float _lidAngle;

        public static ShopStation Create(ShopKind kind, Vector3 position, Transform parent)
        {
            var go = new GameObject(kind == ShopKind.Mitica ? "Loja mítica" : "Loja comum");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var shop = go.AddComponent<ShopStation>();
            shop.Kind = kind;
            Color color = kind == ShopKind.Mitica ? new Color(1f, 0.8f, 0.2f) : new Color(0.9f, 0.9f, 0.9f);
            // Baú: o jogador chega perto e toca nele (ou no botão Abrir) para ver os itens.
            Color wood = kind == ShopKind.Mitica ? new Color(0.85f, 0.65f, 0.15f) : new Color(0.5f, 0.32f, 0.18f);
            var chest = Prims.Create(PrimitiveType.Cube, "Baú", position + Vector3.up * 0.45f, new Vector3(1.6f, 0.9f, 1.1f), wood, go.transform);
            shop.ChestCollider = chest.GetComponent<Collider>();
            var hinge = new GameObject("Dobradiça").transform;
            hinge.SetParent(go.transform, false);
            hinge.position = position + new Vector3(0f, 0.9f, 0.55f);
            Prims.Create(PrimitiveType.Cube, "Tampa", position + new Vector3(0f, 1.0f, 0f), new Vector3(1.7f, 0.2f, 1.2f),
                wood * 0.8f + Color.black * 0.2f, hinge, false);
            Prims.Create(PrimitiveType.Cube, "Fecho", position + new Vector3(0f, 0.75f, -0.56f), new Vector3(0.25f, 0.3f, 0.05f),
                color, go.transform, false);
            shop._lid = hinge;
            var ring = Prims.Create(PrimitiveType.Cylinder, "Raio de compra", position + Vector3.up * 0.02f,
                new Vector3(ShopRules.PurchaseRadius * 2f, 0.01f, ShopRules.PurchaseRadius * 2f), color, go.transform, false);
            ring.GetComponent<Renderer>().material = Prims.TransparentMaterial(new Color(color.r, color.g, color.b, 0.12f));
            shop._marker = ring.GetComponent<Renderer>();

            // Guardas do baú (Caio, 29/11): todos nascem agora, mas só os da conta de ShopGuardRules ficam ligados;
            // os outros chegam com o tempo (comum 3 → 4 → 5; mítica 4 → 5). Todos agram juntos.
            shop._guardGroup = MobGroup.Create("Guardas", go.transform, position, false, 0);
            for (int i = 0; i < ShopGuardRules.MaxGuards; i++)
            {
                MobKind guardKind = kind == ShopKind.Mitica && i == 0 ? MobKind.GuardiaoAvancado : MobKind.GuardaDeLoja;
                var guard = Mob.Spawn(guardKind, position + GuardSlots[i], go.transform, shop);
                shop.Guards.Add(guard);
                shop._guardGroup.Add(guard);
            }
            shop.UpdateGuardCount();
            return shop;
        }

        /// <summary>Lugares dos guardas em volta do baú (os dois primeiros são os de antes; a frente do fecho fica livre).</summary>
        public static readonly Vector3[] GuardSlots =
        {
            new Vector3(2f, 0f, 1.5f),
            new Vector3(-2f, 0f, 1.5f),
            new Vector3(0f, 0f, 2.6f),
            new Vector3(2.6f, 0f, -1.1f),
            new Vector3(-2.6f, 0f, -1.1f),
        };

        private MobGroup _guardGroup;
        private int _activeGuards;
        private float _guardCheck;

        /// <summary>Liga os guardas que a hora da partida pede (só liga; quem já está ligado continua).</summary>
        private void UpdateGuardCount()
        {
            int wanted = ShopGuardRules.GuardCount(Kind, MatchManager.MatchSeconds);
            if (wanted == _activeGuards) return;
            for (int i = 0; i < Guards.Count; i++)
            {
                bool on = i < wanted;
                if (on == !Guards[i].Suppressed) continue;
                // Novo guarda chega descansado; um guarda nunca é desligado no meio da partida.
                if (on) Guards[i].SetSuppressed(false);
                else if (_activeGuards == 0) Guards[i].SetSuppressed(true);
            }
            _activeGuards = wanted;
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
            // Quem tem compra em andamento não resgata: o espaço reservado para a entrega poderia ser tomado.
            if (ActiveOrderOf(claimer) != null) return false;
            if (order.TryClaim(claimer.GetInstanceID(), claimer.Inventory))
            {
                claimer.OnItemsChanged();
                return true;
            }
            if (!claimer.Inventory.ClassAllows(order.Item))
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
            _guardCheck -= dt;
            if (_guardCheck <= 0f)
            {
                _guardCheck = 1f;
                UpdateGuardCount();
            }
            for (int i = Orders.Count - 1; i >= 0; i--)
            {
                var order = Orders[i];
                if (order.Tick(dt) && _buyers.TryGetValue(order, out var buyer) && buyer != null)
                {
                    order.Deliver(buyer.Inventory);
                    if (order.State == PurchaseState.Delivered)
                        buyer.OnItemsChanged();
                    else
                        buyer.Wallet.Add(order.GoldPaid); // não coube mais: devolve o gold em vez de sumir com ele
                }
                if (order.State == PurchaseState.Delivered || order.State == PurchaseState.Expired ||
                    order.State == PurchaseState.Destroyed || order.State == PurchaseState.Refunded)
                {
                    Orders.RemoveAt(i);
                    _buyers.Remove(order);
                }
            }

            if (_lid != null)
            {
                float target = PlayerControls.LocalOpenShop == this ? -100f : 0f;
                _lidAngle = Mathf.MoveTowards(_lidAngle, target, 400f * Time.unscaledDeltaTime);
                _lid.localRotation = Quaternion.Euler(_lidAngle, 0f, 0f);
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
