using System;
using System.Collections.Generic;

namespace Arena.Core
{
    public enum Rarity
    {
        Comum,
        Incomum,
        Epico,
        Raro,
        Mitico,
    }

    /// <summary>Espaços do inventário: 3 normais, 1 movimentação, 1 equipamento, 2 raros/míticos.</summary>
    public enum SlotType
    {
        Normal,
        Movimentacao,
        Equipamento,
        Raro,
        Consumivel,
    }

    public sealed class StatEntry
    {
        public StatType Stat;
        public float Value;

        public StatEntry(StatType stat, float value)
        {
            Stat = stat;
            Value = value;
        }
    }

    public sealed class ItemDefinition
    {
        public string Id;
        public string Name;
        public SlotType Slot;
        public Rarity Rarity;
        public int Price;
        public List<StatEntry> Stats = new List<StatEntry>();
        /// <summary>Classe que pode usar (míticos). Nulo = todas.</summary>
        public ChampionClass? ClassRestriction;
        /// <summary>Efeito especial tratado pela camada de jogo (ex.: "escudo_automatico").</summary>
        public string EffectId;
        public string Description;

        public bool IsMythic => Rarity == Rarity.Mitico;

        /// <summary>Espaço que o item ocupa no inventário: mítico sempre usa um espaço especial (Raro), mesmo com outro "slot" no JSON.</summary>
        public SlotType InventorySlot => IsMythic ? SlotType.Raro : Slot;
    }

    public sealed class OwnedItem
    {
        public ItemDefinition Definition;
        /// <summary>Nível do item, de 1 a 3 (recompra).</summary>
        public int Level = 1;
        public int GoldInvested;

        /// <summary>Cada nível acima do 1 dá +25% em todos os atributos.</summary>
        public float StatMultiplier => 1f + Inventory.UpgradeBonusPerLevel * (Level - 1);
    }

    public enum AddResult
    {
        Added,
        Upgraded,
        NoFreeSlot,
        MaxLevel,
        WrongClass,
        MythicLimit,
    }

    /// <summary>Inventário de 7 espaços com recompra até o nível 3 (GDD, Itens).</summary>
    public sealed class Inventory
    {
        public const int MaxItemLevel = 3;
        public const float UpgradeBonusPerLevel = 0.25f;
        public const float UpgradeCostFraction = 0.5f;
        public const float SellFraction = 0.6f;
        public const int MaxMythics = 1;
        public const int MaxConsumables = 3;

        private readonly List<OwnedItem> _items = new List<OwnedItem>();
        private readonly ChampionClass _ownerClass;
        private readonly ChampionClass? _secondaryClass;

        public Inventory(ChampionClass ownerClass, ChampionClass? secondaryClass = null)
        {
            _ownerClass = ownerClass;
            _secondaryClass = secondaryClass;
        }

        /// <summary>True se o dono pode usar o item: sem restrição, ou restrito à classe principal ou à secundária.</summary>
        public bool ClassAllows(ItemDefinition def)
        {
            return !def.ClassRestriction.HasValue || ChampionClasses.Allows(_ownerClass, _secondaryClass, def.ClassRestriction.Value);
        }

        public IReadOnlyList<OwnedItem> Items => _items;
        public int Consumables { get; private set; }

        public static int Capacity(SlotType slot)
        {
            switch (slot)
            {
                case SlotType.Normal: return 3;
                case SlotType.Movimentacao: return 1;
                case SlotType.Equipamento: return 1;
                case SlotType.Raro: return 2;
                case SlotType.Consumivel: return MaxConsumables;
                default: return 0;
            }
        }

        public int CountIn(SlotType slot)
        {
            if (slot == SlotType.Consumivel) return Consumables;
            int n = 0;
            foreach (var item in _items) if (item.Definition.InventorySlot == slot) n++;
            return n;
        }

        public OwnedItem Find(string itemId)
        {
            foreach (var item in _items) if (item.Definition.Id == itemId) return item;
            return null;
        }

        /// <summary>Preço para comprar agora: preço cheio se é novo; 50% se é recompra.</summary>
        public int PriceFor(ItemDefinition def)
        {
            if (def.Slot == SlotType.Consumivel) return def.Price;
            var owned = Find(def.Id);
            if (owned == null) return def.Price;
            return (int)Math.Round(def.Price * UpgradeCostFraction);
        }

        public AddResult CanAdd(ItemDefinition def)
        {
            if (!ClassAllows(def))
                return AddResult.WrongClass;
            if (def.Slot == SlotType.Consumivel)
                return Consumables < MaxConsumables ? AddResult.Added : AddResult.NoFreeSlot;

            var owned = Find(def.Id);
            if (owned != null)
                return owned.Level >= MaxItemLevel ? AddResult.MaxLevel : AddResult.Upgraded;

            if (CountIn(def.InventorySlot) >= Capacity(def.InventorySlot)) return AddResult.NoFreeSlot;
            if (def.IsMythic && MythicCount() >= MaxMythics) return AddResult.MythicLimit;
            return AddResult.Added;
        }

        public AddResult Add(ItemDefinition def, int goldPaid)
        {
            var check = CanAdd(def);
            if (check == AddResult.Added)
            {
                if (def.Slot == SlotType.Consumivel)
                {
                    Consumables++;
                    return check;
                }
                _items.Add(new OwnedItem { Definition = def, Level = 1, GoldInvested = goldPaid });
            }
            else if (check == AddResult.Upgraded)
            {
                var owned = Find(def.Id);
                owned.Level++;
                owned.GoldInvested += goldPaid;
            }
            return check;
        }

        public bool UseConsumable()
        {
            if (Consumables <= 0) return false;
            Consumables--;
            return true;
        }

        /// <returns>Gold devolvido (60% do investido), ou 0 se não tinha o item.</returns>
        public int Sell(string itemId)
        {
            var owned = Find(itemId);
            if (owned == null) return 0;
            _items.Remove(owned);
            return (int)Math.Round(owned.GoldInvested * SellFraction);
        }

        public int MythicCount()
        {
            int n = 0;
            foreach (var item in _items) if (item.Definition.IsMythic) n++;
            return n;
        }

        public bool HasEffect(string effectId)
        {
            foreach (var item in _items) if (item.Definition.EffectId == effectId) return true;
            return false;
        }

        /// <summary>Soma dos atributos de todos os itens, sem tetos.</summary>
        public StatBlock SumStats()
        {
            var sum = new StatBlock();
            foreach (var item in _items)
                foreach (var stat in item.Definition.Stats)
                    sum.Add(stat.Stat, stat.Value * item.StatMultiplier);
            return sum;
        }
    }
}
