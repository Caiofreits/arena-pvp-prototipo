using System.Collections.Generic;
using Arena.Core;
using UnityEngine;
#if ARENA_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Arena.Game
{
    /// <summary>
    /// Controles do jogador local: analógico virtual à esquerda e 4 botões em arco à direita (GDD, Controles).
    /// No computador: WASD move, J segura o ataque básico, K e L são as habilidades, Espaço a especial,
    /// Q o Frasco de Seiva e T troca o alvo travado (trava de mira: tocar num campeão inimigo trava nele).
    /// As lojas são baús: perto de um, aparece o botão Abrir (ou E no teclado),
    /// e tocar no próprio baú também abre. O mouse funciona como um toque, para testar o layout no editor.
    /// Mira (Caio, 29/11): arrastar o botão de uma habilidade mira em qualquer direção, com indicador no chão, e soltar
    /// lança; toque rápido usa a mira automática; arrastar de volta para o botão cancela. No teclado, segurar K, L ou
    /// Espaço mira com o mouse e soltar lança.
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
            SwitchTarget,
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
        /// <summary>Apresentação do HUD (HudShowcase): não lê toque nem teclado, quem joga é um bot.</summary>
        public static bool ShowcaseMode;
        /// <summary>Chat aberto no HUD: as teclas vão para o texto, não para o campeão.</summary>
        public static bool KeyboardBlocked;
        /// <summary>Janela aberta pelo HUD (chat, detalhes de item, atributos): também bloqueia toques novos.</summary>
        public static Rect PopupRect;
        /// <summary>Área do minimapa na tela (coordenadas do GUI); o Minimap atualiza a cada quadro.</summary>
        public static Rect MinimapRect;
        /// <summary>Um dedo (ou o mouse) está segurando o minimapa: mostra a vista daquele ponto.</summary>
        public static bool MinimapHeld { get; private set; }
        /// <summary>Onde o dedo está, em coordenadas do GUI (pode sair um pouco da área; o Minimap limita).</summary>
        public static Vector2 MinimapHoldPosition { get; private set; }
        private int _minimapPointer = int.MinValue;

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
            KeyboardBlocked = false;
            if (_indicator != null) Destroy(_indicator.gameObject);
            if (_lockRing != null) Destroy(_lockRing.gameObject);
        }

        private int _joystickPointer = int.MinValue;

        // Mira em andamento (um dedo num botão de habilidade, ou uma tecla segurada).
        private const int NoPointer = int.MinValue;
        private const int KeyPointer = int.MinValue + 1;
        private int _aimSlot = -1;
        private int _aimPointer = NoPointer;
        private Vector2 _aimButtonCenter;
        private float _aimMaxDrag;
        private Vector2 _aimLastPosition;
        private bool _aiming;
        private bool _aimEverActive;
        private float _aimKeyHeld;
        private Vector3 _aimDirection;
        private float _aimLength;
        private AimIndicator _indicator;

        /// <summary>Espaço da habilidade sendo mirada agora (-1 = nenhuma). O HUD pode destacar o botão.</summary>
        public int AimingSlot => _aiming ? _aimSlot : -1;
        private readonly List<Pointer> _pointers = new List<Pointer>();

        private void Update()
        {
            if (Target == null) return;
            ShopInReach = MatchManager.Instance != null ? MatchManager.Instance.ShopInRange(Target) : null;
            if (OpenShop != null && OpenShop != ShopInReach) OpenShop = null;
            LayoutButtons();
            // Apresentação do HUD: um bot joga pelo jogador; os botões só aparecem e o anel da trava segue o alvo.
            if (ShowcaseMode)
            {
                UpdateLockRing();
                return;
            }
            if (HudLayout.Editing)
            {
                StopForHudEditing();
                return;
            }
            ReadPointers();
            bool interact = KeyDown(KeyInteract);

            Vector2 move = KeyboardMove();
            bool attack = KeyHeld(KeyAttack);
            var pressed = _pressed;
            System.Array.Clear(pressed, 0, pressed.Length);
            KeyboardAbility(KeyAbility1, Champion.SlotAbility1, Button.Ability1, pressed);
            KeyboardAbility(KeyAbility2, Champion.SlotAbility2, Button.Ability2, pressed);
            KeyboardAbility(KeySpecial, Champion.SlotSpecial, Button.Special, pressed);
            pressed[(int)Button.Flask] = KeyDown(KeyFlask);
            pressed[(int)Button.SwitchTarget] = KeyDown(KeySwitchTarget);

            bool joystickStillHeld = false;
            bool aimPointerSeen = false;
            bool minimapPointerSeen = false;
            bool panPointerSeen = false;
            foreach (var p in _pointers)
            {
                // Dedo no minimapa: só serve para espiar o mapa enquanto segura (não anda nem aperta botão).
                Vector2 gui = new Vector2(p.Position.x, Screen.height - p.Position.y);
                if (p.Id == _minimapPointer || (p.Began && p.Id != _joystickPointer && p.Id != _aimPointer && MinimapRect.Contains(gui)))
                {
                    _minimapPointer = p.Id;
                    minimapPointerSeen = true;
                    MinimapHoldPosition = gui;
                    continue;
                }
                // O dedo que está mirando só serve para a mira (não vira analógico nem aperta outro botão).
                if (p.Id == _aimPointer)
                {
                    aimPointerSeen = true;
                    UpdateDragAim(p.Position);
                    continue;
                }
                // Dedo arrastando a visão livre: só move a vista.
                if (p.Id == _panPointer)
                {
                    panPointerSeen = true;
                    FollowCamera.Pan(p.Position - _panLast);
                    _panLast = p.Position;
                    continue;
                }
                Vector2 guiPos = new Vector2(p.Position.x, Screen.height - p.Position.y);
                // O painel da loja bloqueia só toques novos: o dedo do analógico que passa por cima dele continua valendo.
                // O mesmo vale para as janelas e as partes do HUD que recebem toque (placar, voz e chat, vida, itens).
                if (p.Id != _joystickPointer &&
                    (BlockedRect.Contains(guiPos) || PopupRect.Contains(guiPos) ||
                     (HudLayout.BlocksTouch(guiPos) && !OverAnyButton(p.Position)))) continue;

                bool onButton = false;
                foreach (var b in Buttons)
                {
                    if (Vector2.Distance(p.Position, b.Center) > b.Radius) continue;
                    onButton = true;
                    if (b.Id == Button.Attack) attack = true;
                    // Habilidade mirável: começa a mira e lança ao soltar; as outras saem no toque.
                    else if (p.Began && !(_aimPointer == NoPointer && TryStartDragAim(b, p))) pressed[(int)b.Id] = true;
                }
                // Toque no baú só conta fora dos botões (senão apertar K sobre um baú abria a loja junto)
                // e só no próprio baú (os guardas são filhos da loja e antes também abriam).
                if (!onButton && p.Began && ShopInReach != null && TappedChest(p.Position, ShopInReach))
                {
                    interact = true;
                    onButton = true;
                }
                // Toque num campeão inimigo trava a mira nele (tocar de novo solta).
                // Só fora da área do analógico: tocar para andar com um inimigo atrás não pode travar a mira.
                bool joystickZone = !JoystickActive && (NearFixedJoystick(p.Position) || p.Position.x < Screen.width * 0.45f);
                if (!onButton && p.Began && !joystickZone && p.Id != _joystickPointer && TapLockEnemy(p.Position)) onButton = true;

                if (p.Id == _joystickPointer)
                {
                    joystickStillHeld = true;
                    JoystickCurrent = p.Position;
                }
                else if (!onButton && p.Began && !JoystickActive &&
                         (NearFixedJoystick(p.Position) || p.Position.x < Screen.width * 0.45f))
                {
                    _joystickPointer = p.Id;
                    JoystickActive = true;
                    joystickStillHeld = true;
                    // Analógico fixo do esboço: tocar perto dele usa o centro dele (mesmo se o jogador o levou para outro
                    // lugar); tocar em outro ponto da esquerda ainda funciona, com o analógico nascendo sob o dedo.
                    JoystickOrigin = NearFixedJoystick(p.Position) ? HudLayout.ScreenCenter(HudElement.Joystick) : p.Position;
                    JoystickCurrent = p.Position;
                }
                else if (!onButton && p.Began && FollowCamera.FreeLook && _panPointer == NoPointer)
                {
                    _panPointer = p.Id;
                    _panLast = p.Position;
                    panPointerSeen = true;
                }
            }

            if (!panPointerSeen || !FollowCamera.FreeLook) _panPointer = NoPointer;
            MinimapHeld = minimapPointerSeen;
            if (!minimapPointerSeen) _minimapPointer = int.MinValue;

            // Dedo da mira saiu da tela: lança (mirado ou toque rápido) ou cancela.
            if (_aimPointer != NoPointer && _aimPointer != KeyPointer && !aimPointerSeen) ReleaseAim();
            UpdateIndicator();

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
            if (pressed[(int)Button.SwitchTarget]) CycleTarget();
            UpdateLockRing();
            if ((interact || pressed[(int)Button.Interact]) && ShopInReach != null && !Target.IsDead)
                OpenShop = OpenShop == ShopInReach ? null : ShopInReach;
            if (Target.IsDead) OpenShop = null;
        }

        /// <summary>O toque caiu num botão de controle (os botões ganham das peças do HUD que bloqueiam toque).</summary>
        private bool OverAnyButton(Vector2 position)
        {
            for (int i = 0; i < Buttons.Count; i++)
                if (Vector2.Distance(position, Buttons[i].Center) <= Buttons[i].Radius) return true;
            return false;
        }

        private bool NearFixedJoystick(Vector2 position)
        {
            return Vector2.Distance(position, HudLayout.ScreenCenter(HudElement.Joystick)) <= JoystickRadius * 1.5f;
        }

        /// <summary>Modo Editar HUD: o campeão para, e a mira, o analógico e o minimapa soltam.</summary>
        private void StopForHudEditing()
        {
            Target.SetMoveInput(Vector2.zero);
            Target.SetAttackHeld(false);
            JoystickActive = false;
            _joystickPointer = int.MinValue;
            MinimapHeld = false;
            _minimapPointer = int.MinValue;
            _panPointer = NoPointer;
            _aimSlot = -1;
            _aimPointer = NoPointer;
            _aiming = false;
            _aimEverActive = false;
            UpdateIndicator();
            UpdateLockRing();
        }

        // ---------- trava de mira ----------

        /// <summary>Raio (m) em volta do ponto tocado no chão em que um campeão conta como tocado.</summary>
        private const float TapPickRadius = 1.4f;
        private readonly Champion[] _lockCandidates = new Champion[16];
        private readonly float[] _lockDistances = new float[16];
        private LockRing _lockRing;

        /// <summary>Inimigo que o time vê e que pode virar alvo agora.</summary>
        private bool Lockable(Champion c)
        {
            return c != null && c != Target && c.Team != Target.Team && !c.IsDead && c.IsTargetableBy(Target.Team) &&
                   VisionSystem.IsVisibleTo(Target.Team, c);
        }

        private bool TapLockEnemy(Vector2 screenPosition)
        {
            var match = MatchManager.Instance;
            if (match == null || Target.IsDead) return false;
            if (_camera == null) _camera = Camera.main;
            if (_camera == null) return false;
            var ray = _camera.ScreenPointToRay(screenPosition);
            var plane = new Plane(Vector3.up, Target.transform.position);
            if (!plane.Raycast(ray, out float enter)) return false;
            Vector3 point = ray.GetPoint(enter);
            Champion best = null;
            float bestDistance = TapPickRadius;
            var list = match.Champions;
            for (int i = 0; i < list.Count; i++)
            {
                var c = list[i];
                if (!Lockable(c)) continue;
                // Longe demais a trava soltaria na hora: o toque não conta.
                if (Combat.FlatDistance(c.transform.position, Target.transform.position) > TargetLockRules.MaxDistance) continue;
                float d = Combat.FlatDistance(c.transform.position, point);
                if (d > bestDistance) continue;
                best = c;
                bestDistance = d;
            }
            if (best == null) return false;
            Target.SetLockedTarget(Target.LockedTarget == best ? null : best);
            return true;
        }

        /// <summary>Botão Trocar alvo: passa para o próximo campeão inimigo perto, do mais perto para o mais longe.</summary>
        private void CycleTarget()
        {
            var match = MatchManager.Instance;
            if (match == null || Target.IsDead) return;
            int count = 0, current = -1;
            var list = match.Champions;
            for (int i = 0; i < list.Count && count < _lockCandidates.Length; i++)
            {
                var c = list[i];
                if (!Lockable(c)) continue;
                float d = Combat.FlatDistance(c.transform.position, Target.transform.position);
                if (d > TargetLockRules.MaxDistance) continue;
                if (c == Target.LockedTarget) current = count;
                _lockCandidates[count] = c;
                _lockDistances[count] = d;
                count++;
            }
            int next = TargetLockRules.Next(_lockDistances, count, current);
            if (next >= 0) Target.SetLockedTarget(_lockCandidates[next]);
            for (int i = 0; i < count; i++) _lockCandidates[i] = null;
        }

        private void UpdateLockRing()
        {
            var locked = Target != null && !Target.IsDead ? Target.LockedTarget : null;
            if (locked == null)
            {
                if (_lockRing != null) _lockRing.Hide();
                return;
            }
            if (_lockRing == null) _lockRing = LockRing.Create();
            _lockRing.Show(locked.transform.position);
        }

        private static int SlotOf(Button b)
        {
            switch (b)
            {
                case Button.Ability1: return Champion.SlotAbility1;
                case Button.Ability2: return Champion.SlotAbility2;
                case Button.Special: return Champion.SlotSpecial;
                default: return -1;
            }
        }

        /// <summary>Dedo começou num botão de habilidade mirável: a habilidade sai ao soltar.</summary>
        private bool TryStartDragAim(ButtonLayout b, Pointer p)
        {
            int slot = SlotOf(b.Id);
            if (slot < 0 || !Target.CanAim(slot) || Target.CooldownLeft[slot] > 0f) return false;
            _aimSlot = slot;
            _aimPointer = p.Id;
            _aimButtonCenter = b.Center;
            _aimMaxDrag = b.Radius * 2.3f;
            _aimLastPosition = p.Position;
            _aiming = false;
            _aimEverActive = false;
            return true;
        }

        private void UpdateDragAim(Vector2 position)
        {
            _aimLastPosition = position;
            Vector2 drag = position - _aimButtonCenter;
            _aiming = AimRules.DragToAim(drag.x, drag.y, _aimMaxDrag, out float ax, out float ay);
            if (!_aiming) return;
            _aimEverActive = true;
            // O arraste na tela vira direção no chão vista pela câmera (para cima na tela = para longe da câmera).
            if (_camera == null) _camera = Camera.main;
            Vector3 right = _camera != null ? _camera.transform.right : Vector3.right;
            Vector3 forward = _camera != null ? _camera.transform.forward : Vector3.forward;
            right.y = 0f;
            forward.y = 0f;
            Vector3 dir = right.normalized * ax + forward.normalized * ay;
            _aimLength = Mathf.Clamp01(new Vector2(ax, ay).magnitude);
            if (dir.sqrMagnitude > 0.0001f) _aimDirection = dir.normalized;
        }

        /// <summary>Tecla da habilidade: toque rápido lança na hora; segurada, mira com o mouse e lança ao soltar.</summary>
        private void KeyboardAbility(int key, int slot, Button button, bool[] pressed)
        {
            bool canMouseAim = Target.CanAim(slot) && Target.CooldownLeft[slot] <= 0f && MousePosition(out _);
            if (KeyDown(key))
            {
                if (!canMouseAim || _aimPointer != NoPointer) { pressed[(int)button] = true; return; }
                _aimSlot = slot;
                _aimPointer = KeyPointer;
                _aimKeyHeld = 0f;
                _aiming = false;
                _aimEverActive = false;
                return;
            }
            if (_aimPointer != KeyPointer || _aimSlot != slot) return;
            if (KeyHeld(key))
            {
                _aimKeyHeld += Time.deltaTime;
                if (_aimKeyHeld >= AimRules.KeyHoldToAimSeconds) UpdateMouseAim();
                return;
            }
            ReleaseAim();
        }

        private void UpdateMouseAim()
        {
            if (_camera == null) _camera = Camera.main;
            if (_camera == null || !MousePosition(out Vector2 mouse)) return;
            Vector3 origin = Target.transform.position;
            var plane = new Plane(Vector3.up, origin);
            var ray = _camera.ScreenPointToRay(mouse);
            if (!plane.Raycast(ray, out float enter)) return;
            Vector3 to = ray.GetPoint(enter) - origin;
            to.y = 0f;
            if (to.sqrMagnitude < 0.01f) return;
            var ability = Target.Abilities[_aimSlot];
            _aiming = true;
            _aimEverActive = true;
            _aimDirection = to.normalized;
            _aimLength = Mathf.Clamp01(to.magnitude / Mathf.Max(ability.range, 0.5f));
        }

        private void ReleaseAim()
        {
            int slot = _aimSlot;
            bool aimed = _aiming, cancelled = !_aiming && _aimEverActive;
            _aimSlot = -1;
            _aimPointer = NoPointer;
            _aiming = false;
            _aimEverActive = false;
            if (slot < 0 || Target == null || cancelled) return;
            if (aimed) Target.TryCastAimed(slot, _aimDirection, _aimLength);
            else Target.TryCast(slot);
        }

        private void UpdateIndicator()
        {
            if (!_aiming || _aimSlot < 0 || Target.IsDead || Target.Abilities[_aimSlot] == null)
            {
                if (_indicator != null) _indicator.Hide();
                return;
            }
            if (_indicator == null) _indicator = AimIndicator.Create();
            _indicator.Show(Target, Target.Abilities[_aimSlot], _aimDirection, _aimLength);
        }

        /// <summary>Botões nas posições do HUD (esboço do Caio ou o que o jogador personalizou em Editar HUD).</summary>
        private void LayoutButtons()
        {
            JoystickRadius = HudLayout.Rect(HudElement.Joystick).width * 0.5f;
            Buttons.Clear();
            AddButton(Button.Attack, HudElement.Attack);
            AddButton(Button.Ability1, HudElement.Ability1);
            AddButton(Button.Ability2, HudElement.Ability2);
            AddButton(Button.Special, HudElement.Special);
            AddButton(Button.Flask, HudElement.Flask);
            if (ShopInReach != null && OpenShop == null) AddButton(Button.Interact, HudElement.Interact);
            AddButton(Button.SwitchTarget, HudElement.SwitchTarget);
        }

        private void AddButton(Button id, HudElement element)
        {
            Buttons.Add(new ButtonLayout
            {
                Id = id,
                Center = HudLayout.ScreenCenter(element),
                Radius = HudLayout.Rect(element).width * 0.5f,
            });
        }

        /// <summary>Se o toque acertou o baú dessa loja (raio da câmera até o colisor do próprio baú).</summary>
        private bool TappedChest(Vector2 screenPosition, ShopStation shop)
        {
            if (_camera == null) _camera = Camera.main;
            if (_camera == null || shop.ChestCollider == null) return false;
            return shop.ChestCollider.Raycast(_camera.ScreenPointToRay(screenPosition), out _, 200f);
        }

        private Camera _camera;
        private int _panPointer = NoPointer;
        private Vector2 _panLast;
        private readonly bool[] _pressed = new bool[(int)Button.SwitchTarget + 1];

        private const int KeyAttack = 0, KeyAbility1 = 1, KeyAbility2 = 2, KeySpecial = 3, KeyFlask = 4, KeyInteract = 5, KeySwitchTarget = 6;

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

        private static bool MousePosition(out Vector2 position)
        {
            var mouse = Mouse.current;
            position = mouse != null ? mouse.position.ReadValue() : Vector2.zero;
            return mouse != null;
        }

        private static Vector2 KeyboardMove()
        {
            var k = Keyboard.current;
            if (k == null || KeyboardBlocked) return Vector2.zero;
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
                case KeySwitchTarget: return k.tKey;
                default: return k.qKey;
            }
        }

        private static bool KeyHeld(int key)
        {
            if (KeyboardBlocked) return false;
            var control = KeyFor(key);
            return control != null && control.isPressed;
        }

        private static bool KeyDown(int key)
        {
            if (KeyboardBlocked) return false;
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

        private static bool MousePosition(out Vector2 position)
        {
            position = Input.mousePosition;
            return Input.mousePresent;
        }

        private static Vector2 KeyboardMove()
        {
            if (KeyboardBlocked) return Vector2.zero;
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
                case KeySwitchTarget: return KeyCode.T;
                default: return KeyCode.Q;
            }
        }

        private static bool KeyHeld(int key) => !KeyboardBlocked && Input.GetKey(KeyFor(key));
        private static bool KeyDown(int key) => !KeyboardBlocked && Input.GetKeyDown(KeyFor(key));
#endif
    }
}
