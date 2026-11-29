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
            // Salto grande num quadro (renascer, teleporte longo): a câmera vai junto na hora, sem atravessar o mapa.
            if (_hasLast && (Target.position - _lastTargetPosition).sqrMagnitude > SnapDistance * SnapDistance) Snap();
            Vector3 velocity = _hasLast ? (Target.position - _lastTargetPosition) / dt : Vector3.zero;
            velocity.y = 0f;
            _lastTargetPosition = Target.position;
            _hasLast = true;
            // Antecipa o movimento devagar, para não balançar a cada ajuste do analógico.
            Vector3 wantedLead = velocity.sqrMagnitude > 0.25f ? Vector3.ClampMagnitude(velocity * 0.4f, LookAhead) : Vector3.zero;
            _lead = Vector3.Lerp(_lead, wantedLead, 1f - Mathf.Exp(-2.5f * dt));

            Vector3 focus = Target.position + _lead;
            Vector3 desired = focus + Offset;
            if (!_hasSmooth) { _smoothPosition = transform.position; _hasSmooth = true; }
            _smoothPosition = Vector3.Lerp(_smoothPosition, desired, 1f - Mathf.Exp(-Smooth * dt));
            // Ângulo fixo de três quartos, vindo só do deslocamento (GDD). Mirar o alvo cru a partir da posição
            // suavizada fazia a câmera girar de lado nas investidas e ao renascer.
            var wantedRotation = Quaternion.LookRotation(Vector3.up - Offset, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, wantedRotation, 1f - Mathf.Exp(-10f * dt));

            // Tremor dos golpes fortes: some rápido e não mexe na posição suavizada.
            _shake = Mathf.MoveTowards(_shake, 0f, dt * 2.5f);
            Vector3 jitter = Vector3.zero;
            if (_shake > 0f)
            {
                float a = _shake * _shake * 0.45f;
                float t = Time.unscaledTime * 38f;
                jitter = transform.right * (Mathf.PerlinNoise(t, 0.3f) - 0.5f) * 2f * a +
                         transform.up * (Mathf.PerlinNoise(0.7f, t) - 0.5f) * 2f * a;
            }
            transform.position = _smoothPosition + jitter;
        }

        private Vector3 _smoothPosition;
        private bool _hasSmooth;
        private float _shake;
        private static FollowCamera _active;

        private const float SnapDistance = 6f;
        private static readonly string[] ZoomNames = { "Zoom: perto", "Zoom: médio", "Zoom: longe" };
        private GUIStyle _zoomStyle;
        private int _zoomStyleHeight;

        private void OnEnable() => _active = this;

        /// <summary>Leva a câmera direto para o alvo, sem suavizar (renascimento do jogador local).</summary>
        public static void SnapToTarget()
        {
            if (_active != null) _active.Snap();
        }

        private void Snap()
        {
            if (Target == null) return;
            _lead = Vector3.zero;
            _lastTargetPosition = Target.position;
            _smoothPosition = Target.position + Offset;
            _hasSmooth = true;
            transform.position = _smoothPosition;
            transform.rotation = Quaternion.LookRotation(Vector3.up - Offset, Vector3.up);
        }

        /// <summary>
        /// Treme a câmera (0 a 1). Só treme se o golpe aconteceu perto do jogador local, para não incomodar.
        /// </summary>
        public static void Shake(float amount, Vector3 where)
        {
            if (_active == null || _active.Target == null || amount <= 0f) return;
            float distance = Vector3.Distance(_active.Target.position, where);
            float falloff = Mathf.Clamp01(1f - (distance - 4f) / 14f);
            _active._shake = Mathf.Clamp01(Mathf.Max(_active._shake, amount * falloff));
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
            // Estilo criado uma vez (e de novo só se a tela mudar de tamanho): o OnGUI roda várias vezes por quadro.
            if (_zoomStyle == null || _zoomStyleHeight != Screen.height)
            {
                _zoomStyle = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(16 * s) };
                _zoomStyleHeight = Screen.height;
            }
            if (GUI.Button(new Rect(Screen.width / 2f + 180 * s, 8 * s, 140 * s, 40 * s), ZoomNames[_zoom], _zoomStyle)) CycleZoom();
        }
    }
}
