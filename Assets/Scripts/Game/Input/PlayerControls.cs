using System.Collections.Generic;
using UnityEngine;
#if ARENA_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Arena.Game
{
    /// <summary>
    /// Controles do jogador local: analógico virtual à esquerda e 4 botões em arco à direita (GDD, Controles).
    /// No computador: WASD move, J segura o ataque básico, K e L são as habilidades, Espaço a especial
    /// e Q o Frasco de Seiva. As lojas são baús: perto de um, aparece o botão Abrir (ou E no teclado),
    /// e tocar no próprio baú também abre. O mouse funciona como um toque, para testar o layout no editor.
    /// </summary>
    public sealed class PlayerControls : MonoBehaviour
    {
        public enum Button
        {
            Attack,
            Ability1,
            Ability2,
            Special,
            Flask,
            Interact,
        }

        public struct ButtonLayout
        {
            public Button Id;
            /// <summary>Centro em pixels, com origem no canto inferior esquerdo.</summary>
            public Vector2 Center;
            public float Radius;
        }

        private struct Pointer
        {
            public int Id;
            public Vector2 Position;
            public bool Began;
        }

        public Champion Target;
        public readonly List<ButtonLayout> Buttons = new List<ButtonLayout>();
        public bool JoystickActive { get; private set; }
        public Vector2 JoystickOrigin { get; private set; }
        public Vector2 JoystickCurrent { get; private set; }
        public float JoystickRadius { get; private set; }
        /// <summary>Bloqueia o toque enquanto o painel da loja está sob o dedo.</summary>
        public static Rect BlockedRect;

        /// <summary>Loja aberta pelo jogador. Fecha sozinha ao sair do alcance.</summary>
        public ShopStation OpenShop
        {
            get => LocalOpenShop;
            private set => LocalOpenShop = value;
        }

        /// <summary>Baú aberto pelo jogador local (a tampa do baú abre no visual).</summary>
        public static ShopStation LocalOpenShop { get; private set; }
        /// <summary>Baú ao alcance (mostra o botão Abrir).</summary>
        public ShopStation ShopInReach { get; private set; }

        public void CloseShop() => OpenShop = null;

        private void OnDestroy()
        {
            LocalOpenShop = null;
        }

        private int _joystickPointer = int.MinValue;
        private readonly List<Pointer> _pointers = new List<Pointer>();

        private void Update()
        {
            if (Target == null) return;
            ShopInReach = MatchManager.Instance != null ? MatchManager.Instance.ShopInRange(Target) : null;
            if (OpenShop != null && OpenShop != ShopInReach) OpenShop = null;
            LayoutButtons();
            ReadPointers();
            bool interact = KeyDown(KeyInteract);

            Vector2 move = KeyboardMove();
            bool attack = KeyHeld(KeyAttack);
            var pressed = _pressed;
            System.Array.Clear(pressed, 0, pressed.Length);
            pressed[(int)Button.Ability1] = KeyDown(KeyAbility1);
            pressed[(int)Button.Ability2] = KeyDown(KeyAbility2);
            pressed[(int)Button.Special] = KeyDown(KeySpecial);
            pressed[(int)Button.Flask] = KeyDown(KeyFlask);

            bool joystickStillHeld = false;
            foreach (var p in _pointers)
            {
                Vector2 guiPos = new Vector2(p.Position.x, Screen.height - p.Position.y);
                // O painel da loja bloqueia só toques novos: o dedo do analógico que passa por cima dele continua valendo.
                if (p.Id != _joystickPointer && BlockedRect.Contains(guiPos)) continue;

                bool onButton = false;
                foreach (var b in Buttons)
                {
                    if (Vector2.Distance(p.Position, b.Center) > b.Radius) continue;
                    onButton = true;
                    if (b.Id == Button.Attack) attack = true;
                    else if (p.Began) pressed[(int)b.Id] = true;
                }
                // Toque no baú só conta fora dos botões (senão apertar K sobre um baú abria a loja junto)
                // e só no próprio baú (os guardas são filhos da loja e antes também abriam).
                if (!onButton && p.Began && ShopInReach != null && TappedChest(p.Position, ShopInReach))
                {
                    interact = true;
                    onButton = true;
                }

                if (p.Id == _joystickPointer)
                {
                    joystickStillHeld = true;
                    JoystickCurrent = p.Position;
                }
                else if (!onButton && p.Began && !JoystickActive && p.Position.x < Screen.width * 0.45f)
                {
                    _joystickPointer = p.Id;
                    JoystickActive = true;
                    joystickStillHeld = true;
                    JoystickOrigin = p.Position;
                    JoystickCurrent = p.Position;
                }
            }

            if (!joystickStillHeld)
            {
                JoystickActive = false;
                _joystickPointer = int.MinValue;
            }
            if (JoystickActive)
            {
                Vector2 delta = (JoystickCurrent - JoystickOrigin) / JoystickRadius;
                if (delta.magnitude > 0.15f) move = Vector2.ClampMagnitude(delta, 1f);
            }

            Target.SetMoveInput(move);
            Target.SetAttackHeld(attack);
            if (pressed[(int)Button.Ability1]) Target.TryCast(Champion.SlotAbility1);
            if (pressed[(int)Button.Ability2]) Target.TryCast(Champion.SlotAbility2);
            if (pressed[(int)Button.Special]) Target.TryCast(Champion.SlotSpecial);
            if (pressed[(int)Button.Flask]) Target.UseConsumable();
            if ((interact || pressed[(int)Button.Interact]) && ShopInReach != null && !Target.IsDead)
                OpenShop = OpenShop == ShopInReach ? null : ShopInReach;
            if (Target.IsDead) OpenShop = null;
        }

        private void LayoutButtons()
        {
            float s = Screen.height / 720f;
            float w = Screen.width;
            JoystickRadius = 90f * s;
            Buttons.Clear();
            Buttons.Add(new ButtonLayout { Id = Button.Attack, Center = new Vector2(w - 140f * s, 140f * s), Radius = 75f * s });
            Buttons.Add(new ButtonLayout { Id = Button.Ability1, Center = new Vector2(w - 300f * s, 95f * s), Radius = 52f * s });
            Buttons.Add(new ButtonLayout { Id = Button.Ability2, Center = new Vector2(w - 285f * s, 235f * s), Radius = 52f * s });
            Buttons.Add(new ButtonLayout { Id = Button.Special, Center = new Vector2(w - 160f * s, 305f * s), Radius = 52f * s });
            Buttons.Add(new ButtonLayout { Id = Button.Flask, Center = new Vector2(w - 60f * s, 420f * s), Radius = 38f * s });
            if (ShopInReach != null && OpenShop == null)
                Buttons.Add(new ButtonLayout { Id = Button.Interact, Center = new Vector2(w - 440f * s, 110f * s), Radius = 50f * s });
        }

        /// <summary>Se o toque acertou o baú dessa loja (raio da câmera até o colisor do próprio baú).</summary>
        private bool TappedChest(Vector2 screenPosition, ShopStation shop)
        {
            if (_camera == null) _camera = Camera.main;
            if (_camera == null || shop.ChestCollider == null) return false;
            return shop.ChestCollider.Raycast(_camera.ScreenPointToRay(screenPosition), out _, 200f);
        }

        private Camera _camera;
        private readonly bool[] _pressed = new bool[6];

        private const int KeyAttack = 0, KeyAbility1 = 1, KeyAbility2 = 2, KeySpecial = 3, KeyFlask = 4, KeyInteract = 5;

#if ARENA_INPUT_SYSTEM
        private void ReadPointers()
        {
            _pointers.Clear();
            var touch = Touchscreen.current;
            if (touch != null)
            {
                foreach (var t in touch.touches)
                {
                    if (!t.press.isPressed) continue;
                    _pointers.Add(new Pointer
                    {
                        Id = t.touchId.ReadValue(),
                        Position = t.position.ReadValue(),
                        Began = t.press.wasPressedThisFrame,
                    });
                }
            }
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.isPressed)
            {
                _pointers.Add(new Pointer
                {
                    Id = -1,
                    Position = mouse.position.ReadValue(),
                    Began = mouse.leftButton.wasPressedThisFrame,
                });
            }
        }

        private static Vector2 KeyboardMove()
        {
            var k = Keyboard.current;
            if (k == null) return Vector2.zero;
            Vector2 v = Vector2.zero;
            if (k.wKey.isPressed || k.upArrowKey.isPressed) v.y += 1f;
            if (k.sKey.isPressed || k.downArrowKey.isPressed) v.y -= 1f;
            if (k.dKey.isPressed || k.rightArrowKey.isPressed) v.x += 1f;
            if (k.aKey.isPressed || k.leftArrowKey.isPressed) v.x -= 1f;
            return Vector2.ClampMagnitude(v, 1f);
        }

        private static UnityEngine.InputSystem.Controls.KeyControl KeyFor(int key)
        {
            var k = Keyboard.current;
            if (k == null) return null;
            switch (key)
            {
                case KeyAttack: return k.jKey;
                case KeyAbility1: return k.kKey;
                case KeyAbility2: return k.lKey;
                case KeySpecial: return k.spaceKey;
                case KeyInteract: return k.eKey;
                default: return k.qKey;
            }
        }

        private static bool KeyHeld(int key)
        {
            var control = KeyFor(key);
            return control != null && control.isPressed;
        }

        private static bool KeyDown(int key)
        {
            var control = KeyFor(key);
            return control != null && control.wasPressedThisFrame;
        }
#else
        private void ReadPointers()
        {
            _pointers.Clear();
            for (int i = 0; i < Input.touchCount; i++)
            {
                var t = Input.GetTouch(i);
                if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) continue;
                _pointers.Add(new Pointer { Id = t.fingerId, Position = t.position, Began = t.phase == TouchPhase.Began });
            }
            if (Input.touchCount == 0 && Input.GetMouseButton(0))
                _pointers.Add(new Pointer { Id = -1, Position = Input.mousePosition, Began = Input.GetMouseButtonDown(0) });
        }

        private static Vector2 KeyboardMove()
        {
            return Vector2.ClampMagnitude(new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")), 1f);
        }

        private static KeyCode KeyFor(int key)
        {
            switch (key)
            {
                case KeyAttack: return KeyCode.J;
                case KeyAbility1: return KeyCode.K;
                case KeyAbility2: return KeyCode.L;
                case KeySpecial: return KeyCode.Space;
                case KeyInteract: return KeyCode.E;
                default: return KeyCode.Q;
            }
        }

        private static bool KeyHeld(int key) => Input.GetKey(KeyFor(key));
        private static bool KeyDown(int key) => Input.GetKeyDown(KeyFor(key));
#endif
    }
}
