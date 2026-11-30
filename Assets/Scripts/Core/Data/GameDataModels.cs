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
        /// <summary>Dash, SelfPulse, TeleportBehind, Cone, Projectile, GroundCircle, GroundRain, SupportPulse, LeapStrike, LineBursts.</summary>
        public string shape;
        public float baseDamage;
        public float ratio;
        /// <summary>Damage, MagicPower ou Hybrid (metade de cada, para campeões mistos).</summary>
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
        /// <summary>Empurra para longe do golpe (negativo puxa).</summary>
        public float knockback;
        public bool isSpecial;
        /// <summary>Tipo da especial: Damage, Control ou Support (GDD, 29/11).</summary>
        public string specialKind;
        /// <summary>Segundos preso (imóvel) e atordoado; nas especiais vale o limite do tipo (Controle 1,5 s, Suporte 0,8 s).</summary>
        public float root;
        public float stun;
        /// <summary>Suporte: cura em fração da vida máxima (em 3 s), para si e aliados a até 6 m.</summary>
        public float allyHeal;
        /// <summary>Suporte: redução de dano (por 4 s) para si e aliados.</summary>
        public float allyDamageReduction;
        /// <summary>Suporte: velocidade de ataque acima do teto (por 5 s) para si e aliados.</summary>
        public float allyAttackSpeed;
        /// <summary>Suporte: recargas das habilidades 1 e 2 mais rápidas (por 5 s) para si e aliados.</summary>
        public float allyCooldownRate;
        /// <summary>Suporte: raio em que os inimigos sofrem o efeito (ex.: presos a até 3 m).</summary>
        public float innerRadius;
        /// <summary>Revela invisíveis na área e impede que voltem a sumir por estes segundos.</summary>
        public float revealDuration;
        /// <summary>Custo em fração da vida máxima de quem usa (nunca mata).</summary>
        public float selfHealthCost;
        /// <summary>Projétil: explode nesta área ao acertar ou no fim do alcance.</summary>
        public float explodeRadius;
        /// <summary>Investida: atravessa e acerta todos no caminho em vez de parar no primeiro.</summary>
        public bool pierce;
        public string description;
        /// <summary>Animação e efeitos visuais do golpe (opcional).</summary>
        public VfxData vfx;
    }

    /// <summary>
    /// Como o golpe aparece em jogo. Todos os campos são opcionais: o que ficar vazio usa o padrão do formato.
    /// Ver docs/CRIAR-PERSONAGENS.md, seção "Animação dos golpes".
    /// </summary>
    [Serializable]
    public sealed class VfxData
    {
        /// <summary>Cor principal do efeito (#RRGGBB). Vazio = cor do personagem.</summary>
        public string color;
        /// <summary>Cor de destaque (brilho, faíscas). Vazio = branco.</summary>
        public string accent;
        /// <summary>Movimento do corpo: lunge, slash, thrust, spin, raise, throw, crouch, slam, none.</summary>
        public string pose;
        /// <summary>Forma do golpe na tela: arc (corte), thrust (estocada), none.</summary>
        public string swing;
        /// <summary>Deixa um rastro de imagens do personagem (bom para avanços e teleportes).</summary>
        public bool trail;
        /// <summary>Efeito no acerto ou na explosão: burst, ring, pillar, shards, none.</summary>
        public string impact;
        /// <summary>Quantidade de partículas no impacto (0 = padrão do efeito).</summary>
        public int particles;
        /// <summary>Tremor da câmera de 0 a 1 (só para quem está perto).</summary>
        public float shake;
        /// <summary>Escala do efeito (1 = normal).</summary>
        public float scale;
    }

    /// <summary>Peça do modelo 3D: uma forma simples presa a uma parte do corpo.</summary>
    [Serializable]
    public sealed class ModelPartData
    {
        public string name;
        /// <summary>cube, sphere, capsule ou cylinder.</summary>
        public string shape;
        /// <summary>Posição em metros a partir dos pés; x = direita, y = cima, z = frente.</summary>
        public float[] pos;
        public float[] scale;
        /// <summary>Rotação em graus (x, y, z).</summary>
        public float[] rot;
        public string color;
        /// <summary>Parte do corpo que move a peça: raiz, tronco, cabeca, bracoD, bracoE, arma.</summary>
        public string bone;
    }

    /// <summary>Modelo 3D do personagem, usado na partida e na loja de personagens.</summary>
    [Serializable]
    public sealed class ModelData
    {
        /// <summary>Altura total aproximada em metros (para enquadrar na loja).</summary>
        public float height;
        public ModelPartData[] parts;
    }

    [Serializable]
    public sealed class BasicAttackData
    {
        public string name;
        public float damage;
        public float interval;
        public float range;
        public string damageType;
        public VfxData vfx;
    }

    [Serializable]
    public sealed class ChampionData
    {
        public string id;
        public string name;
        public string championClass;
        /// <summary>Classe secundária dos campeões mistos (vazio = classe única).</summary>
        public string secondaryClass;
        public float healthLevel1;
        public float moveSpeed;
        public string color;
        public BasicAttackData basicAttack;
        public string[] abilities;
        public string[] passives;
        public string special;
        public string description;
        /// <summary>Preço na loja de personagens, na moeda ganha após as partidas (0 = já liberado).</summary>
        public int price;
        public ModelData model;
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
                    // Id repetido no JSON: fica o primeiro, para a loja não mostrar o mesmo item duas vezes.
                    if (db.Items.ContainsKey(def.Id)) continue;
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
            // Só aceita o nome de um valor do enum. Enum.TryParse sozinho também aceita números ("7")
            // e listas ("Normal, Raro"), o que deixaria passar erro de digitação no JSON como valor inexistente.
            if (!string.IsNullOrEmpty(value) && Enum.TryParse(value, true, out T result) &&
                string.Equals(Enum.GetName(typeof(T), result), value.Trim(), StringComparison.OrdinalIgnoreCase))
                return result;
            throw new FormatException("Valor inválido para " + typeof(T).Name + ": " + value);
        }
    }
}
