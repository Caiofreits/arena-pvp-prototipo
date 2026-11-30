using System;
using Arena.Core.Data;

namespace Arena.Core.Mobs
{
    /// <summary>Papel do mob no acampamento. Os números de cada papel ficam em Conteudo/Mobs/mobs.json.</summary>
    public enum MobRole
    {
        /// <summary>Corpo a corpo, rápido (Lobo do Véu, Cão de Obsidiana, Sentinela Fragmentada).</summary>
        Combatente,
        /// <summary>Ataca à distância com projétil (Esporídeo, Espectro da Brasa, Oráculo Arcano).</summary>
        Conjurador,
        /// <summary>Acampamento médio: golpe pesado em área com efeito (Guardião das Raízes, Colosso da Forja, Guardião Real).</summary>
        Elite,
        /// <summary>Acampamento grande enquanto o chefe não está lá: o elite do mapa, maior e mais forte.</summary>
        EliteReforcado,
        /// <summary>Chefe do mapa (PROPOSTA a validar): Sylvaron, Varkhûn, Aetherion.</summary>
        Chefe,
    }

    /// <summary>Efeito do golpe especial do elite e do chefe (e do projétil do conjurador).</summary>
    public enum MobEffect
    {
        None,
        /// <summary>Lentidão: valor = fração (0,3 = 30% mais lento).</summary>
        Slow,
        /// <summary>Preso: não anda, mas ataca.</summary>
        Root,
        /// <summary>Atordoado: não anda nem ataca.</summary>
        Stun,
        /// <summary>Alterna gelo (lentidão) e fogo (dano extra) a cada golpe especial (Varkhûn).</summary>
        FrostFire,
    }

    /// <summary>Composição dos acampamentos com os mobs de cada mapa.</summary>
    public static class MobCampRules
    {
        /// <summary>Acampamento pequeno: 2 combatentes e 1 conjurador.</summary>
        public const int SmallCampSize = 3;

        public static MobRole RoleForSmallCampSlot(int slot)
        {
            return slot % SmallCampSize == SmallCampSize - 1 ? MobRole.Conjurador : MobRole.Combatente;
        }

        /// <summary>Converte o texto do JSON ("Combatente", "Chefe"...) no papel; desconhecido vira Combatente.</summary>
        public static MobRole ParseRole(string text)
        {
            // Só aceita nomes do enum: "2" ou "99" no JSON não viram papel por número.
            return Enum.TryParse(text, true, out MobRole role) && Enum.IsDefined(typeof(MobRole), role) && !IsNumber(text) ? role : MobRole.Combatente;
        }

        public static MobEffect ParseEffect(string text)
        {
            return !string.IsNullOrEmpty(text) && !IsNumber(text) && Enum.TryParse(text, true, out MobEffect effect) && Enum.IsDefined(typeof(MobEffect), effect) ? effect : MobEffect.None;
        }

        private static bool IsNumber(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            string t = text.Trim();
            if (t.Length == 0) return false;
            char c = t[0];
            return char.IsDigit(c) || c == '-' || c == '+';
        }

        /// <summary>Números do papel no arquivo de mobs, ou nulo se faltar.</summary>
        public static MobRoleData Stats(MobsFileData file, MobRole role)
        {
            if (file?.roles == null) return null;
            foreach (var r in file.roles)
                if (r != null && string.Equals(r.role, role.ToString(), StringComparison.OrdinalIgnoreCase))
                    return r;
            return null;
        }

        /// <summary>
        /// Espécie do mapa para o papel. O elite reforçado usa a espécie do elite. Sem a espécie no mapa,
        /// usa a do primeiro mapa do arquivo (nunca fica sem modelo).
        /// </summary>
        public static MobSpeciesData Species(MobsFileData file, string mapId, MobRole role)
        {
            if (file?.maps == null) return null;
            MobRole wanted = role == MobRole.EliteReforcado ? MobRole.Elite : role;
            MobSpeciesData fallback = null;
            foreach (var map in file.maps)
            {
                if (map?.species == null) continue;
                foreach (var s in map.species)
                {
                    if (s == null || ParseRole(s.role) != wanted) continue;
                    if (map.map == mapId) return s;
                    if (fallback == null) fallback = s;
                }
            }
            return fallback;
        }

        /// <summary>
        /// Efeito do golpe especial número <paramref name="castIndex"/> (0, 1, 2...). FrostFire alterna:
        /// pares são gelo (lentidão), ímpares são fogo (dano extra, sem lentidão).
        /// </summary>
        public static bool IsFireCast(MobEffect effect, int castIndex)
        {
            return effect == MobEffect.FrostFire && castIndex % 2 == 1;
        }

        /// <summary>Dano do golpe especial: dano base × multiplicador do papel (× 1,5 no golpe de fogo do Varkhûn).</summary>
        public static float SpecialDamage(float baseDamage, float multiplier, bool fire)
        {
            return baseDamage * Math.Max(0f, multiplier) * (fire ? FireBonus : 1f);
        }

        public const float FireBonus = 1.5f;
    }

    /// <summary>
    /// Agenda do chefe (PROPOSTA para o Caio validar): nasce aos <see cref="FirstSpawn"/> segundos num acampamento
    /// grande (o primeiro é o norte), e renasce <see cref="Respawn"/> segundos depois de morrer, alternando norte e sul.
    /// Só um chefe por vez.
    /// </summary>
    public sealed class BossSchedule
    {
        public const int NorthCamp = 0;
        public const int SouthCamp = 1;

        public float FirstSpawn { get; }
        public float Respawn { get; }
        public bool Alive { get; private set; }
        public int SpawnCount { get; private set; }
        public float NextSpawnAt { get; private set; }
        /// <summary>Acampamento onde o chefe está (ou esteve por último): 0 norte, 1 sul; -1 antes do primeiro.</summary>
        public int CurrentCamp { get; private set; } = -1;

        public BossSchedule(float firstSpawn, float respawn)
        {
            FirstSpawn = Math.Max(0f, firstSpawn);
            Respawn = Math.Max(0f, respawn);
            NextSpawnAt = FirstSpawn;
        }

        public bool ShouldSpawn(float matchSeconds) => !Alive && matchSeconds >= NextSpawnAt;

        /// <summary>Marca o chefe como vivo e devolve o acampamento onde ele nasce (alterna a cada vez).</summary>
        public int Spawn()
        {
            Alive = true;
            CurrentCamp = SpawnCount % 2 == 0 ? NorthCamp : SouthCamp;
            SpawnCount++;
            return CurrentCamp;
        }

        public void Killed(float matchSeconds)
        {
            if (!Alive) return;
            Alive = false;
            NextSpawnAt = matchSeconds + Respawn;
        }
    }

    /// <summary>Recompensa do chefe: só gold para cada campeão do time de quem deu o último golpe (sem bônus de dano, decisão do Caio em 29/11).</summary>
    public static class BossRewardRules
    {
        /// <summary>Gold que cada membro do time recebe (antes do multiplicador de tempo da partida).</summary>
        public static float GoldPerMember(BossData boss) => boss == null ? 0f : Math.Max(0f, boss.teamGold);
    }
}
