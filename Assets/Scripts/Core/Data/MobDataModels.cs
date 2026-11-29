using System;

namespace Arena.Core.Data
{
    // Modelos do arquivo Assets/Resources/Conteudo/Mobs/mobs.json (JsonUtility: campos públicos, enums como texto).

    /// <summary>Números de um papel de mob (vale para os três mapas; só o visual e o efeito mudam por mapa).</summary>
    [Serializable]
    public sealed class MobRoleData
    {
        /// <summary>Combatente, Conjurador, Elite, EliteReforcado ou Chefe.</summary>
        public string role;
        public float health;
        public float damage;
        /// <summary>Segundos entre ataques básicos.</summary>
        public float interval;
        /// <summary>Alcance do ataque básico em metros (conjurador ataca de longe).</summary>
        public float range;
        public float gold;
        public int xp;
        /// <summary>Segundos para renascer no acampamento (o chefe segue a agenda própria).</summary>
        public float respawn;
        /// <summary>Tamanho do colisor (1 = humano).</summary>
        public float scale;
        public float moveSpeed;
        /// <summary>Golpe especial (elite e chefe): recarga, raio, aviso no chão e multiplicador do dano básico.</summary>
        public float specialCooldown;
        public float specialRadius;
        public float specialWarning;
        public float specialMultiplier;
    }

    /// <summary>Um mob de um mapa: nome, papel, efeito e modelo montado por peças (mesmo formato dos campeões).</summary>
    [Serializable]
    public sealed class MobSpeciesData
    {
        public string id;
        public string name;
        public string role;
        public string description;
        /// <summary>Efeito do projétil (conjurador) ou do golpe especial (elite e chefe): Slow, Root, Stun, FrostFire.</summary>
        public string effect;
        /// <summary>Lentidão em fração (Slow e gelo do FrostFire).</summary>
        public float effectValue;
        public float effectDuration;
        /// <summary>Cor do projétil ou do aviso do golpe (cores de efeito ficam fora da paleta do mapa).</summary>
        public string effectColor;
        /// <summary>Peças cujo nome começa com "brilho" brilham. Ossos: raiz, corpo, cabeca, ataque, flutua.</summary>
        public ModelData model;
    }

    [Serializable]
    public sealed class MobMapData
    {
        /// <summary>Id do mapa (o mesmo de Conteudo/Mapas).</summary>
        public string map;
        public MobSpeciesData[] species;
    }

    /// <summary>Regras do chefe (PROPOSTA para validar).</summary>
    [Serializable]
    public sealed class BossData
    {
        public float firstSpawn;
        public float respawn;
        /// <summary>Gold para cada campeão do time que deu o último golpe.</summary>
        public float teamGold;
        public float damageBonus;
        public float bonusDuration;
    }

    [Serializable]
    public sealed class MobsFileData
    {
        public MobRoleData[] roles;
        public BossData boss;
        public MobMapData[] maps;
    }
}
