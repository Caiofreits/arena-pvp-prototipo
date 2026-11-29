using System;

namespace Arena.Core.Mobs
{
    /// <summary>
    /// Quantos guardas cada baú (loja) tem ao longo da partida (Caio, 29/11): 3 a 4 no início, subindo até 5.
    /// PROPOSTA de números: loja comum começa com 3, ganha o 4º aos 4 min e o 5º aos 8 min (os mesmos momentos em que
    /// o gold sobe para 1,3x e 1,6x). A mítica começa com 4 (o guardião avançado + 3 guardas) e ganha o 5º aos 8 min.
    /// </summary>
    public static class ShopGuardRules
    {
        public const int CommonStartGuards = 3;
        /// <summary>Guardião avançado + 3 guardas comuns.</summary>
        public const int MythicStartGuards = 4;
        public const int MaxGuards = 5;
        /// <summary>Loja comum ganha o 4º guarda (gold passa a 1,3x).</summary>
        public const float CommonFourthGuardSeconds = 240f;
        /// <summary>Todas as lojas chegam a 5 guardas (gold passa a 1,6x).</summary>
        public const float FifthGuardSeconds = 480f;

        public static int GuardCount(ShopKind kind, float matchSeconds)
        {
            if (matchSeconds >= FifthGuardSeconds) return MaxGuards;
            if (kind == ShopKind.Mitica) return MythicStartGuards;
            return matchSeconds >= CommonFourthGuardSeconds ? CommonStartGuards + 1 : CommonStartGuards;
        }
    }

    /// <summary>
    /// Mobs soltos pelo mapa (Caio, 29/11): andam numa área pré-definida em volta do ponto do grupo e atacam
    /// qualquer jogador que entrar nela, sem precisar levar dano. Quanto perseguem fica em <see cref="MobAggroRules"/>.
    /// Os pontos de patrulha saem de uma conta fixa (semente do grupo), sem Random: iguais no cliente e no servidor.
    /// </summary>
    public static class MobPatrolRules
    {
        /// <summary>Raio da área de patrulha (e de detecção) em volta do ponto do grupo, em metros.</summary>
        public const float AreaRadius = 7f;
        /// <summary>Velocidade ao patrulhar, em fração da velocidade de perseguição.</summary>
        public const float SpeedFactor = 0.5f;
        /// <summary>Pontos de patrulha ficam entre esta fração e 85% do raio (nem colados no centro, nem na borda).</summary>
        public const float MinWaypointFraction = 0.25f;
        public const float MaxWaypointFraction = 0.85f;
        /// <summary>Pausa em cada ponto antes de seguir para o próximo, em segundos.</summary>
        public const float MinPause = 1f;
        public const float MaxPause = 2.5f;
        /// <summary>Diferença de altura acima da qual o jogador não conta como "dentro" da área (em cima de um platô).</summary>
        public const float MaxHeightDifference = 1.5f;

        /// <summary>
        /// Acampamentos também agram sozinhos quando um jogador chega a esta distância do centro (Caio, 29/11:
        /// mobs juntos agram juntos sem precisar levar dano). Menor que a área dos soltos, para dar para passar perto.
        /// </summary>
        public const float CampAggroRadius = 4.5f;

        /// <summary>O ponto (deslocamento dx, dz em relação ao centro) está dentro da área de patrulha?</summary>
        public static bool IsInsideArea(float dx, float dz, float heightDifference) => IsInside(dx, dz, heightDifference, AreaRadius);

        /// <summary>O ponto está a até <paramref name="radius"/> do centro, no mesmo nível?</summary>
        public static bool IsInside(float dx, float dz, float heightDifference, float radius)
        {
            return dx * dx + dz * dz <= radius * radius && Math.Abs(heightDifference) <= MaxHeightDifference;
        }

        /// <summary>Ponto de patrulha número <paramref name="index"/> do grupo <paramref name="seed"/>, como deslocamento do centro.</summary>
        public static void Waypoint(int seed, int index, out float dx, out float dz)
        {
            float angle = Unit(seed, index, 0) * (float)(2.0 * Math.PI);
            float distance = AreaRadius * (MinWaypointFraction + (MaxWaypointFraction - MinWaypointFraction) * Unit(seed, index, 1));
            dx = (float)Math.Cos(angle) * distance;
            dz = (float)Math.Sin(angle) * distance;
        }

        /// <summary>Pausa no ponto de patrulha número <paramref name="index"/>.</summary>
        public static float Pause(int seed, int index) => MinPause + (MaxPause - MinPause) * Unit(seed, index, 2);

        /// <summary>Número em [0, 1) que depende só dos três inteiros (mistura de bits; sem estado e sem Random).</summary>
        private static float Unit(int seed, int index, int salt)
        {
            unchecked
            {
                uint h = (uint)seed * 0x9E3779B1u;
                h ^= (uint)index * 0x85EBCA77u + 0x27D4EB2Fu;
                h ^= (uint)salt * 0xC2B2AE3Du;
                h ^= h >> 15;
                h *= 0x2C1B3C6Du;
                h ^= h >> 12;
                h *= 0x297A2D39u;
                h ^= h >> 15;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }
    }
}

namespace Arena.Core.Mobs
{
    /// <summary>
    /// Agro dos mobs numa luta entre jogadores (Caio, 29/11): o mob ataca os dois, sempre o jogador mais perto
    /// entre os que estão por perto, então dá para bater no mob para ele ir atrás de quem está fugindo.
    /// Persegue quem o agrou, mas sem contato por 3 s (não o acertou nem levou dano dele) perde o agro e volta.
    /// </summary>
    public static class MobAggroRules
    {
        /// <summary>Sem contato com o alvo por este tempo, o mob desiste e volta para o lugar dele.</summary>
        public const float ChaseSeconds = 3f;
        /// <summary>Durante a luta, qualquer jogador a até esta distância do mob vira alvo possível.</summary>
        public const float EngageRadius = 6f;
        /// <summary>Só troca de alvo se o outro estiver pelo menos isto mais perto (evita ficar trocando a cada passo).</summary>
        public const float SwitchMargin = 1f;
        /// <summary>Limite de segurança: nunca persegue para mais longe que isto da própria casa.</summary>
        public const float MaxChaseFromHome = 20f;

        /// <summary>Desiste do alvo: 3 s sem contato ou longe demais de casa.</summary>
        public static bool ShouldDrop(float secondsWithoutContact, float distanceFromHome)
        {
            return secondsWithoutContact >= ChaseSeconds || distanceFromHome > MaxChaseFromHome;
        }

        /// <summary>Troca para o outro jogador se ele estiver no raio da luta e claramente mais perto que o alvo atual.</summary>
        public static bool ShouldSwitch(float currentDistance, float candidateDistance)
        {
            return candidateDistance <= EngageRadius && candidateDistance + SwitchMargin < currentDistance;
        }
    }
}
