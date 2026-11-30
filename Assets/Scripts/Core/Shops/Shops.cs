using System;

namespace Arena.Core
{
    public enum ShopKind
    {
        /// <summary>Vende todos os itens menos os míticos, inclusive raros, sem limite. Guardada por mobs comuns.</summary>
        Comum,
        /// <summary>Vende os mesmos itens da comum e também os míticos (a partir dos 6 min). Única com guardiões avançados.</summary>
        Mitica,
    }

    public static class ShopRules
    {
        public const float PurchaseRadius = 4f;
        public const float MythicOpensAtSeconds = 360f;
        public const float ClaimWindowSeconds = 20f;

        public static bool Sells(ShopKind shop, ItemDefinition item, float matchSeconds)
        {
            if (!item.IsMythic) return true;
            return shop == ShopKind.Mitica && matchSeconds >= MythicOpensAtSeconds;
        }

        /// <summary>Tempo de entrega da compra com risco, por raridade.</summary>
        public static float DeliverySeconds(Rarity rarity)
        {
            switch (rarity)
            {
                case Rarity.Comum: return 1f;
                case Rarity.Incomum: return 1.5f;
                case Rarity.Epico: return 2f;
                case Rarity.Raro: return 3f;
                case Rarity.Mitico: return 4f;
                default: return 1f;
            }
        }
    }

    public enum PurchaseState
    {
        Delivering,
        Delivered,
        /// <summary>O comprador morreu durante a entrega: qualquer jogador pode resgatar.</summary>
        Claimable,
        Expired,
        Destroyed,
        /// <summary>A entrega terminou mas o item não cabia mais (inventário cheio, nível 3, segundo mítico): o gold volta.</summary>
        Refunded,
    }

    /// <summary>
    /// Compra com risco (decidido): o gold sai ao abrir a compra; o item leva alguns segundos para ser entregue.
    /// Levar dano não cancela, só a morte. Se o comprador morrer, o item fica na loja por 20 s para
    /// qualquer jogador (aliado ou inimigo) resgatar.
    /// </summary>
    public sealed class PurchaseOrder
    {
        public ItemDefinition Item { get; }
        public int BuyerId { get; private set; }
        public int GoldPaid { get; }
        public PurchaseState State { get; private set; } = PurchaseState.Delivering;
        public float Elapsed { get; private set; }
        public float ClaimTimeLeft { get; private set; }
        public float Duration { get; }
        /// <summary>O item já foi posto num inventário (entrega ou resgate): a mesma compra não entra duas vezes.</summary>
        private bool _placed;

        public PurchaseOrder(ItemDefinition item, int buyerId, int goldPaid)
        {
            Item = item;
            BuyerId = buyerId;
            GoldPaid = goldPaid;
            Duration = ShopRules.DeliverySeconds(item.Rarity);
        }

        public float Progress => Duration <= 0f ? 1f : Math.Min(1f, Elapsed / Duration);

        /// <returns>True no quadro em que a entrega termina.</returns>
        public bool Tick(float dt)
        {
            if (State == PurchaseState.Delivering)
            {
                Elapsed += dt;
                if (Elapsed >= Duration)
                {
                    State = PurchaseState.Delivered;
                    return true;
                }
            }
            else if (State == PurchaseState.Claimable)
            {
                ClaimTimeLeft -= dt;
                if (ClaimTimeLeft <= 0f) State = PurchaseState.Expired;
            }
            return false;
        }

        /// <summary>
        /// Põe o item no inventário do comprador quando a entrega termina. Se não couber mais
        /// (algo mudou durante a entrega), a compra vira <see cref="PurchaseState.Refunded"/> e quem chama devolve o gold.
        /// </summary>
        public AddResult Deliver(Inventory buyerInventory)
        {
            if (_placed) return AddResult.NoFreeSlot;
            if (State != PurchaseState.Delivered || buyerInventory == null)
            {
                if (State == PurchaseState.Delivered) State = PurchaseState.Refunded;
                return AddResult.NoFreeSlot;
            }
            var result = buyerInventory.Add(Item, GoldPaid);
            if (result == AddResult.Added || result == AddResult.Upgraded) _placed = true;
            else State = PurchaseState.Refunded;
            return result;
        }

        public void OnBuyerDied()
        {
            if (State != PurchaseState.Delivering) return;
            State = PurchaseState.Claimable;
            ClaimTimeLeft = ShopRules.ClaimWindowSeconds;
        }

        /// <summary>Resgate: quem pode usar leva o item; quem não pode (mítico de outra classe) só pode destruí-lo.</summary>
        public bool TryClaim(int claimerId, Inventory claimerInventory)
        {
            if (State != PurchaseState.Claimable || claimerInventory == null) return false;
            var check = claimerInventory.CanAdd(Item);
            if (check != AddResult.Added && check != AddResult.Upgraded) return false;
            claimerInventory.Add(Item, 0);
            _placed = true;
            BuyerId = claimerId;
            State = PurchaseState.Delivered;
            return true;
        }

        public bool TryDestroy()
        {
            if (State != PurchaseState.Claimable) return false;
            State = PurchaseState.Destroyed;
            return true;
        }
    }
}
