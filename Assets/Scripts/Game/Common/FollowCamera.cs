using UnityEngine;
#if ARENA_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Arena.Game
{
    /// <summary>
    /// Câmera fixa em três quartos seguindo o jogador (GDD, Requisitos técnicos).
    /// Olha um pouco à frente para onde o jogador anda (mais espaço para ver quem vem) e tem 3 níveis de zoom
    /// (botão "Zoom" ao lado do placar ou tecla Z). O padrão é o médio, um pouco mais alto que antes.
    /// </summary>
    public sealed class FollowCamera : MonoBehaviour
    {
        public Transform Target;
        /// <summary>Deslocamento atual (muda com o zoom).</summary>
        public Vector3 Offset = new Vector3(0f, 17f, -10.5f);
        public float Smooth = 8f;
        /// <summary>Quanto a câmera adianta na direção do movimento, em metros.</summary>
        public float LookAhead = 2.2f;

        private static readonly Vector3[] ZoomLevels =
        {
            new Vector3(0f, 14f, -9f),
            new Vector3(0f, 17f, -10.5f),
            new Vector3(0f, 20f, -12f),
        };

        private int _zoom = 1;
        private Vector3 _lastTargetPosition;
        private Vector3 _lead;
        private bool _hasLast;

        private void LateUpdate()
        {
            if (Target == null) return;
            if (ZoomPressed()) CycleZoom();

            float dt = Mathf.Max(Time.unscaledDeltaTime, 0.0001f);
            Vector3 velocity = _hasLast ? (Target.position - _lastTargetPosition) / dt : Vector3.zero;
            velocity.y = 0f;
            _lastTargetPosition = Target.position;
            _hasLast = true;
            // Antecipa o movimento devagar, para não balançar a cada ajuste do analógico.
            Vector3 wantedLead = velocity.sqrMagnitude > 0.25f ? Vector3.ClampMagnitude(velocity * 0.4f, LookAhead) : Vector3.zero;
            _lead = Vector3.Lerp(_lead, wantedLead, 1f - Mathf.Exp(-2.5f * dt));

            Vector3 focus = Target.position + _lead;
            Vector3 desired = focus + Offset;
            transform.position = Vector3.Lerp(transform.position, desired, 1f - Mathf.Exp(-Smooth * dt));
            transform.rotation = Quaternion.LookRotation(focus + Vector3.up - transform.position, Vector3.up);
        }

        private void CycleZoom()
        {
            _zoom = (_zoom + 1) % ZoomLevels.Length;
            Offset = ZoomLevels[_zoom];
        }

        private static bool ZoomPressed()
        {
#if ARENA_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.zKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Z);
#endif
        }

        private void OnGUI()
        {
            if (Target == null) return;
            float s = Screen.height / 720f;
            var style = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(16 * s) };
            string[] names = { "Zoom: perto", "Zoom: médio", "Zoom: longe" };
            if (GUI.Button(new Rect(Screen.width / 2f + 180 * s, 8 * s, 140 * s, 40 * s), names[_zoom], style)) CycleZoom();
        }
    }
}
