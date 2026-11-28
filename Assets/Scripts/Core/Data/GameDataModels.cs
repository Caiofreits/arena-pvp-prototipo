using System;
using System.Collections.Generic;

namespace Arena.Core.Data
{
    // Modelos dos arquivos JSON em Assets/Resources/Conteudo. Campos públicos e nomes em inglês
    // para funcionar com JsonUtility; enums vêm como texto e são convertidos pelo GameDatabase.

    [Serializable]
    public sealed class StatEntryData
    {
        public string stat;
        public float value;
    }

    [Serializable]
    public sealed class ItemData
    {
        public string id;
        public string name;
        public string slot;
        public string rarity;
        public int price;
        public StatEntryData[] stats;
        public string classRestriction;
        public string effect;
        public string description;
    }

    [Serializable]
    public sealed class ItemList
    {
        public ItemData[] items;
    }

    [Serializable]
    public sealed class AbilityData
    {
        public string id;
        public string name;
        /// <summary>Dash, SelfPulse, TeleportBehind, Cone, Projectile, GroundCircle, GroundRain.</summary>
        public string shape;
        public float baseDamage;
        public float ratio;
        /// <summary>Damage ou MagicPower.</summary>
        public string scalesWith;
        public string damageType;
        public float cooldown;
        public float range;
        public float radius;
        public float angle;
        public float delay;
        public float duration;
        public float tickInterval;
        public int hits;
        public float slow;
        public float slowDuration;
        public float bleed;
        public float knockback;
        public bool isSpecial;
        public string description;
    }

    [Serializable]
    public sealed class BasicAttackData
    {
        public string name;
        public float damage;
        public float interval;
        public float range;
        public string damageType;
    }

    [Serializable]
    public sealed class ChampionData
    {
        public string id;
        public string name;
        public string championClass;
        public float healthLevel1;
        public float moveSpeed;
        public string color;
        public BasicAttackData basicAttack;
        public string[] abilities;
        public string[] passives;
        public string special;
        public string description;
    }

    /// <summary>Um arquivo por personagem em Conteudo/Personagens: o personagem e as habilidades dele.</summary>
    [Serializable]
    public sealed class ChampionFile
    {
        /// <summary>Posição na tela de escolha.</summary>
        public int order;
        public ChampionData champion;
        public AbilityData[] abilities;
    }

    [Serializable]
    public sealed class ChampionList
    {
        public ChampionData[] champions;
        public AbilityData[] abilities;
    }

    /// <summary>Banco de dados já convertido para os tipos do núcleo.</summary>
    public sealed class GameDatabase
    {
        public readonly Dictionary<string, ItemDefinition> Items = new Dictionary<string, ItemDefinition>();
        public readonly List<ItemDefinition> ItemOrder = new List<ItemDefinition>();
        public readonly Dictionary<string, ChampionData> Champions = new Dictionary<string, ChampionData>();
        public readonly List<ChampionData> ChampionOrder = new List<ChampionData>();
        public readonly Dictionary<string, AbilityData> Abilities = new Dictionary<string, AbilityData>();

        public static GameDatabase Build(ItemList items, ChampionList champions)
        {
            var db = new GameDatabase();
            if (items?.items != null)
            {
                foreach (var data in items.items)
                {
                    var def = ToDefinition(data);
                    db.Items[def.Id] = def;
                    db.ItemOrder.Add(def);
                }
            }
            if (champions?.abilities != null)
                foreach (var a in champions.abilities) db.Abilities[a.id] = a;
            if (champions?.champions != null)
            {
                foreach (var c in champions.champions)
                {
                    db.Champions[c.id] = c;
                    db.ChampionOrder.Add(c);
                }
            }
            return db;
        }

        public AbilityData Ability(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            return Abilities.TryGetValue(id, out var a) ? a : null;
        }

        public static ItemDefinition ToDefinition(ItemData data)
        {
            var def = new ItemDefinition
            {
                Id = data.id,
                Name = data.name,
                Slot = Parse<SlotType>(data.slot),
                Rarity = Parse<Rarity>(data.rarity),
                Price = data.price,
                EffectId = string.IsNullOrEmpty(data.effect) ? null : data.effect,
                Description = data.description,
            };
            if (!string.IsNullOrEmpty(data.classRestriction))
                def.ClassRestriction = Parse<ChampionClass>(data.classRestriction);
            if (data.stats != null)
                foreach (var s in data.stats)
                    def.Stats.Add(new StatEntry(Parse<StatType>(s.stat), s.value));
            return def;
        }

        public static T Parse<T>(string value) where T : struct
        {
            if (Enum.TryParse(value, true, out T result)) return result;
            throw new FormatException("Valor inválido para " + typeof(T).Name + ": " + value);
        }
    }
}
