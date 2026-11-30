using UnityEngine;

namespace Arena.Game
{
    /// <summary>
    /// Anel vermelho embaixo do campeão inimigo em que a mira está travada (Caio, 29/11). Criado uma vez e só movido
    /// a cada quadro, sem alocar.
    /// </summary>
    public sealed class LockRing : MonoBehaviour
    {
        private static readonly Color Outer = new Color(1f, 0.25f, 0.2f, 0.45f);
        private static readonly Color Inner = new Color(1f, 0.25f, 0.2f, 0.12f);
        private const float Diameter = 2.2f;

        public static LockRing Create()
        {
            var root = new GameObject("Trava de mira");
            var ring = root.AddComponent<LockRing>();
            ring._outer = Disc(root.transform, Diameter, 0f, Outer);
            // Disco de dentro mais claro: lido como um anel visto de cima, sem malha nova.
            ring._inner = Disc(root.transform, Diameter * 0.78f, 0.005f, Inner);
            root.SetActive(false);
            return ring;
        }

        private Material _outer, _inner;

        /// <summary>Os materiais são criados para o anel: destruídos junto, para não vazar a cada partida.</summary>
        private void OnDestroy()
        {
            if (_outer != null) Destroy(_outer);
            if (_inner != null) Destroy(_inner);
        }

        private static Material Disc(Transform parent, float diameter, float lift, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "Anel";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, lift, 0f);
            go.transform.localScale = new Vector3(diameter, 0.005f, diameter);
            var material = Prims.TransparentMaterial(color);
            go.GetComponent<Renderer>().sharedMaterial = material;
            return material;
        }

        public void Show(Vector3 at)
        {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            // O campeão já está no chão: sem raio por quadro.
            at.y += 0.05f;
            transform.position = at;
        }

        public void Hide()
        {
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }
    }
}
