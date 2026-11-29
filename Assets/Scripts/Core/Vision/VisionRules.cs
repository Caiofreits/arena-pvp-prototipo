namespace Arena.Core
{
    /// <summary>O que um observador sabe sobre um alvo, já medido pela camada Unity.</summary>
    public struct VisionQuery
    {
        /// <summary>Distância no plano entre os dois.</summary>
        public float Distance;
        /// <summary>Altura do pé do alvo menos a do observador (positivo = alvo mais alto).</summary>
        public float HeightAboveViewer;
        /// <summary>Uma parede ou rocha corta a linha entre os olhos dos dois.</summary>
        public bool LineBlocked;
        /// <summary>O alvo está dentro de um arbusto.</summary>
        public bool TargetInBush;
        /// <summary>O alvo tem item de furtividade (só assim o arbusto esconde, como pede o GDD).</summary>
        public bool TargetStealthy;
        /// <summary>O observador está no mesmo arbusto do alvo.</summary>
        public bool SameBush;
    }

    /// <summary>
    /// Campo de visão (névoa de guerra) do GDD: cada jogador enxerga num raio, paredes e rochas cortam a visão,
    /// arbustos só escondem quem tem item de furtividade, e terreno alto esconde quem está em cima de quem está embaixo.
    /// O time divide a visão: um inimigo aparece para o time se qualquer aliado o enxergar.
    /// </summary>
    public static class VisionRules
    {
        /// <summary>Alcance da visão de cada jogador, em metros.</summary>
        public const float Radius = 12f;
        /// <summary>Até esta distância ninguém fica escondido no arbusto, nem com furtividade.</summary>
        public const float BushRevealRadius = 2.5f;
        /// <summary>Diferença de altura a partir da qual o alvo conta como "no alto".</summary>
        public const float HighGroundStep = 0.5f;
        /// <summary>De baixo, só se enxerga quem está no alto até esta distância.</summary>
        public const float HighGroundRevealRadius = 3f;
        /// <summary>Quem leva um golpe inimigo fica visível para o time que acertou por este tempo, mesmo no arbusto ou invisível.</summary>
        public const float HitRevealSeconds = 2f;
        /// <summary>Quantas vezes por segundo a visão é recalculada (barato e suficiente).</summary>
        public const float UpdatesPerSecond = 10f;

        public static bool CanSee(VisionQuery q)
        {
            if (q.Distance > Radius) return false;
            if (q.LineBlocked) return false;
            if (q.HeightAboveViewer > HighGroundStep && q.Distance > HighGroundRevealRadius) return false;
            if (q.TargetInBush && q.TargetStealthy && !q.SameBush && q.Distance > BushRevealRadius) return false;
            return true;
        }
    }
}
