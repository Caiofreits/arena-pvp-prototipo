using System;

namespace Arena.Core
{
    /// <summary>
    /// Mira das habilidades (pedido do Caio, 29/11): arrastar o botão da habilidade mira em qualquer direção,
    /// sem depender de para onde o campeão está virado; soltar lança. Toque rápido, sem arrastar, usa a mira
    /// automática (alvo mais próximo ou a frente). Arrastar de volta para cima do botão cancela.
    /// </summary>
    public static class AimRules
    {
        /// <summary>Arraste menor que esta fração do arraste máximo conta como toque rápido.</summary>
        public const float DeadZone = 0.25f;
        /// <summary>Habilidades com ponto no chão nunca caem mais perto que esta fração do alcance.</summary>
        public const float MinPointDistance = 0.2f;
        /// <summary>No teclado, segurar a tecla por mais que isto (s) mira com o mouse; menos é toque rápido.</summary>
        public const float KeyHoldToAimSeconds = 0.18f;

        /// <summary>
        /// Converte o arraste do dedo (em pixels, a partir do centro do botão) em mira de 0 a 1.
        /// </summary>
        /// <returns>True se o arraste passou da zona morta (está mirando).</returns>
        public static bool DragToAim(float dx, float dy, float maxDrag, out float aimX, out float aimY)
        {
            aimX = 0f;
            aimY = 0f;
            if (maxDrag <= 0f) return false;
            float x = dx / maxDrag, y = dy / maxDrag;
            float length = (float)Math.Sqrt(x * x + y * y);
            if (length < DeadZone) return false;
            if (length > 1f)
            {
                x /= length;
                y /= length;
            }
            aimX = x;
            aimY = y;
            return true;
        }

        /// <summary>Distância do ponto mirado para habilidades no chão: proporcional ao arraste, entre 20% e 100% do alcance.</summary>
        public static float PointDistance(float range, float aimLength)
        {
            float t = Math.Max(MinPointDistance, Math.Min(1f, aimLength));
            return range * t;
        }
    }
}
