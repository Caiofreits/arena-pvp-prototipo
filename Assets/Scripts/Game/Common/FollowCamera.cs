using UnityEngine;

namespace Arena.Game
{
    /// <summary>Câmera fixa em três quartos seguindo o jogador (GDD, Requisitos técnicos).</summary>
    public sealed class FollowCamera : MonoBehaviour
    {
        public Transform Target;
        public Vector3 Offset = new Vector3(0f, 15f, -10f);
        public float Smooth = 10f;

        private void LateUpdate()
        {
            if (Target == null) return;
            Vector3 desired = Target.position + Offset;
            transform.position = Vector3.Lerp(transform.position, desired, 1f - Mathf.Exp(-Smooth * Time.unscaledDeltaTime));
            transform.rotation = Quaternion.LookRotation(Target.position + Vector3.up - transform.position, Vector3.up);
        }
    }
}
