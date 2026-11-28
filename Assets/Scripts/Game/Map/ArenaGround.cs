using UnityEngine;

namespace Arena.Game
{
    /// <summary>Marca um colisor como chão onde se anda (chão, platô, rampa).</summary>
    public sealed class Walkable : MonoBehaviour
    {
    }

    /// <summary>Marca um colisor que corta a linha de visão (rochas, muros, troncos, torre).</summary>
    public sealed class VisionBlocker : MonoBehaviour
    {
    }

    /// <summary>Consultas de terreno: altura do chão num ponto e linha de visão.</summary>
    public static class ArenaGround
    {
        private const float ProbeTop = 12f;
        private static readonly RaycastHit[] Hits = new RaycastHit[16];

        /// <summary>Altura do chão (o mais alto entre chão, platôs e rampas) no ponto do plano.</summary>
        public static float HeightAt(Vector3 point)
        {
            var origin = new Vector3(point.x, ProbeTop, point.z);
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, Hits, ProbeTop + 2f, ~0, QueryTriggerInteraction.Ignore);
            float best = 0f;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                if (Hits[i].collider.GetComponent<Walkable>() == null) continue;
                if (!found || Hits[i].point.y > best)
                {
                    best = Hits[i].point.y;
                    found = true;
                }
            }
            return found ? best : 0f;
        }

        /// <summary>Verdadeiro se alguma rocha ou muro fica entre os dois pontos.</summary>
        public static bool LineBlocked(Vector3 from, Vector3 to)
        {
            Vector3 delta = to - from;
            float length = delta.magnitude;
            if (length < 0.01f) return false;
            int count = Physics.RaycastNonAlloc(from, delta / length, Hits, length, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (Hits[i].collider.GetComponent<VisionBlocker>() != null) return true;
            return false;
        }
    }
}
