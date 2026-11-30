using Arena.Core.Data;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>
    /// Indicador no chão enquanto o jogador mira uma habilidade: faixa na direção (avanços, lançamentos, cones)
    /// ou círculo no ponto (áreas no chão e saltos), com o alcance em volta. As peças são criadas uma vez e só
    /// movidas a cada quadro, sem alocar.
    /// </summary>
    public sealed class AimIndicator : MonoBehaviour
    {
        private static readonly Color AimColor = new Color(0.55f, 0.85f, 1f, 0.35f);
        private static readonly Color RangeColor = new Color(1f, 1f, 1f, 0.10f);

        private Transform _strip;
        private Transform _area;
        private Transform _range;

        public static AimIndicator Create()
        {
            var root = new GameObject("Mira");
            var indicator = root.AddComponent<AimIndicator>();
            indicator._range = Piece(PrimitiveType.Cylinder, "Alcance", root.transform, Prims.TransparentMaterial(RangeColor));
            indicator._strip = Piece(PrimitiveType.Cube, "Faixa", root.transform, Prims.TransparentMaterial(AimColor));
            indicator._area = Piece(PrimitiveType.Cylinder, "Área", root.transform, Prims.TransparentMaterial(AimColor));
            root.SetActive(false);
            return indicator;
        }

        private static Transform Piece(PrimitiveType type, string name, Transform parent, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go.transform;
        }

        public void Hide()
        {
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }

        /// <param name="direction">Direção no chão, já normalizada.</param>
        /// <param name="aimLength">De 0 a 1: distância do ponto nas habilidades no chão.</param>
        public void Show(Champion caster, AbilityData ability, Vector3 direction, float aimLength)
        {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            Vector3 origin = caster.transform.position;
            float y = ArenaGround.HeightAt(origin) + 0.04f;
            origin.y = y;
            transform.position = origin;

            float range = Mathf.Max(ability.range, 0.5f);
            _range.localPosition = Vector3.zero;
            _range.localScale = new Vector3(range * 2f, 0.005f, range * 2f);

            if (AbilityRunner.UsesGroundPoint(ability))
            {
                float distance = Arena.Core.AimRules.PointDistance(range, aimLength);
                float radius = Mathf.Max(ability.radius, 0.5f);
                _area.gameObject.SetActive(true);
                _area.localPosition = direction * distance + new Vector3(0f, 0.01f, 0f);
                _area.localScale = new Vector3(radius * 2f, 0.005f, radius * 2f);
                // Linha fina até o ponto, para ver de onde a área sai.
                SetStrip(direction, distance, 0.15f);
            }
            else
            {
                _area.gameObject.SetActive(false);
                float width = ability.shape == "Cone"
                    ? 2f * range * Mathf.Tan(Mathf.Deg2Rad * Mathf.Clamp((ability.angle > 0f ? ability.angle : 90f) * 0.5f, 5f, 80f))
                    : Mathf.Max(ability.radius * 2f, 0.6f);
                // Cone: a faixa mostra a largura na ponta (uma aproximação do leque, sem malha nova).
                SetStrip(direction, range, Mathf.Min(width, range * 2f));
            }
        }

        private void SetStrip(Vector3 direction, float length, float width)
        {
            _strip.localPosition = direction * (length * 0.5f) + new Vector3(0f, 0.02f, 0f);
            _strip.localRotation = Quaternion.LookRotation(direction, Vector3.up);
            _strip.localScale = new Vector3(width, 0.005f, length);
        }
    }
}
