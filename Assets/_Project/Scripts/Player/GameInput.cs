using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace DestroyAMountain.Player
{
    /// <summary>
    /// Single input facade. Uses the Input System package (actions created in code, keyboard/mouse
    /// and gamepad bindings) and falls back to the legacy Input Manager when the project is
    /// configured for it. Rebinding UI (Phase 4) will plug into the same actions.
    /// </summary>
    public sealed class GameInput
    {
#if ENABLE_INPUT_SYSTEM
        private readonly InputAction _move, _look, _lookPad, _jump, _sprint, _fire, _camera, _pause, _save, _load, _dev, _nextTool, _prevTool, _shop, _travel, _streamer, _emergency;
        private readonly InputAction[] _slots = new InputAction[9];

        public GameInput()
        {
            _move = new InputAction("Move", InputActionType.Value);
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            _move.AddBinding("<Gamepad>/leftStick");

            _look = new InputAction("Look", InputActionType.Value, "<Mouse>/delta");
            _lookPad = new InputAction("LookPad", InputActionType.Value, "<Gamepad>/rightStick");
            _jump = Button("Jump", "<Keyboard>/space", "<Gamepad>/buttonSouth");
            _sprint = Button("Sprint", "<Keyboard>/leftShift", "<Gamepad>/leftStickPress");
            _fire = Button("Fire", "<Mouse>/leftButton", "<Gamepad>/rightTrigger");
            _camera = Button("Camera", "<Keyboard>/c", "<Gamepad>/select");
            _pause = Button("Pause", "<Keyboard>/escape", "<Gamepad>/start");
            _save = Button("Save", "<Keyboard>/f5", null);
            _load = Button("Load", "<Keyboard>/f9", null);
            _dev = Button("Dev", "<Keyboard>/f1", null);
            _nextTool = Button("NextTool", "<Keyboard>/e", "<Gamepad>/rightShoulder");
            _prevTool = Button("PrevTool", "<Keyboard>/q", "<Gamepad>/leftShoulder");
            _shop = Button("Shop", "<Keyboard>/tab", "<Gamepad>/buttonNorth");
            _shop.AddBinding("<Keyboard>/b");
            _travel = Button("Travel", "<Keyboard>/n", null);
            _streamer = Button("StreamerPanel", "<Keyboard>/f2", null);
            _emergency = Button("StreamerEmergency", "<Keyboard>/f8", null);
            for (int i = 0; i < _slots.Length; i++) _slots[i] = Button("Slot" + (i + 1), "<Keyboard>/" + (i + 1), null);

            foreach (var a in All()) a.Enable();
        }

        private static InputAction Button(string name, string primary, string secondary)
        {
            var a = new InputAction(name, InputActionType.Button, primary);
            if (!string.IsNullOrEmpty(secondary)) a.AddBinding(secondary);
            return a;
        }

        private System.Collections.Generic.IEnumerable<InputAction> All()
        {
            yield return _move; yield return _look; yield return _lookPad; yield return _jump; yield return _sprint;
            yield return _fire; yield return _camera; yield return _pause; yield return _save; yield return _load;
            yield return _dev; yield return _nextTool; yield return _prevTool; yield return _shop; yield return _travel;
            yield return _streamer; yield return _emergency;
            foreach (var s in _slots) yield return s;
        }

        public Vector2 Move => _move.ReadValue<Vector2>();
        /// <summary>Look delta in "mouse pixels" for this frame (gamepad stick is scaled to match).</summary>
        public Vector2 LookDelta => _look.ReadValue<Vector2>() + _lookPad.ReadValue<Vector2>() * (600f * Time.unscaledDeltaTime);
        public bool JumpPressed => _jump.WasPressedThisFrame();
        public bool SprintHeld => _sprint.IsPressed();
        public bool FireHeld => _fire.IsPressed();
        public bool FirePressed => _fire.WasPressedThisFrame();
        public bool CameraPressed => _camera.WasPressedThisFrame();
        public bool PausePressed => _pause.WasPressedThisFrame();
        public bool SavePressed => _save.WasPressedThisFrame();
        public bool LoadPressed => _load.WasPressedThisFrame();
        public bool DevPressed => _dev.WasPressedThisFrame();
        public bool NextToolPressed => _nextTool.WasPressedThisFrame();
        public bool PrevToolPressed => _prevTool.WasPressedThisFrame();
        public bool ShopPressed => _shop.WasPressedThisFrame();
        public bool TravelPressed => _travel.WasPressedThisFrame();
        public bool StreamerPanelPressed => _streamer.WasPressedThisFrame();
        public bool EmergencyPressed => _emergency.WasPressedThisFrame();

        public int SlotPressed()
        {
            for (int i = 0; i < _slots.Length; i++) if (_slots[i].WasPressedThisFrame()) return i;
            return -1;
        }

        public void Dispose()
        {
            foreach (var a in All()) { a.Disable(); a.Dispose(); }
        }
#else
        public Vector2 Move => new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        public Vector2 LookDelta => new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 10f;
        public bool JumpPressed => Input.GetKeyDown(KeyCode.Space);
        public bool SprintHeld => Input.GetKey(KeyCode.LeftShift);
        public bool FireHeld => Input.GetMouseButton(0);
        public bool FirePressed => Input.GetMouseButtonDown(0);
        public bool CameraPressed => Input.GetKeyDown(KeyCode.C);
        public bool PausePressed => Input.GetKeyDown(KeyCode.Escape);
        public bool SavePressed => Input.GetKeyDown(KeyCode.F5);
        public bool LoadPressed => Input.GetKeyDown(KeyCode.F9);
        public bool DevPressed => Input.GetKeyDown(KeyCode.F1);
        public bool NextToolPressed => Input.GetKeyDown(KeyCode.E);
        public bool PrevToolPressed => Input.GetKeyDown(KeyCode.Q);
        public bool ShopPressed => Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.B);
        public bool TravelPressed => Input.GetKeyDown(KeyCode.N);
        public bool StreamerPanelPressed => Input.GetKeyDown(KeyCode.F2);
        public bool EmergencyPressed => Input.GetKeyDown(KeyCode.F8);

        public int SlotPressed()
        {
            for (int i = 0; i < 9; i++) if (Input.GetKeyDown(KeyCode.Alpha1 + i)) return i;
            return -1;
        }

        public void Dispose() { }
#endif
    }
}
