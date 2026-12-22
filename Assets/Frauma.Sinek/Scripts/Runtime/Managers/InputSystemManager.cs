using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using Frauma.Core;
using Frauma.Dev;

namespace Frauma.Sinek {
    public class InputSystemManager : SingletonBase<InputSystemManager> {
        [SerializeField] private InputActionAsset inputActions;

        private InputActionMap playerMap;
        private InputActionMap uiMap;

        private InputAction moveAction;
        private InputAction lookAction;
        private InputAction focusAction;
        private InputAction uiCancelAction;
        private InputAction uiSubmitAction;
        private InputAction uiClickAction;
        private InputAction uiPointAction;

        private bool focusPressedThisFrame;
        private bool focusReleasedThisFrame;
        private bool uiCancelPressedThisFrame;
        private bool blockedByConsole;

        public InputAction Move => moveAction;
        public InputAction Look => lookAction;
        public InputAction Focus => focusAction;
        public InputAction UI_Cancel => uiCancelAction;
        public InputAction UI_Submit => uiSubmitAction;
        public InputAction UI_Click => uiClickAction;
        public InputAction UI_Point => uiPointAction;

        public Vector2 PointerDelta { get; private set; }

        private void Awake() {
            SetupSingleton();
            InitializeActions();
        }

        private void OnEnable() {
            DevConsole.OnToggled += OnConsoleToggled;
            SetBlockedByConsole(DevConsole.IsOpen);
        }

        private void OnDisable() {
            DevConsole.OnToggled -= OnConsoleToggled;
            if (blockedByConsole) SetBlockedByConsole(false);
            inputActions?.Disable();
        }

        private void OnConsoleToggled(bool open) {
            // Closing is handled in LateUpdate, so the key that closed the console isn't read as game input.
            if (open) SetBlockedByConsole(true);
        }

        private void SetBlockedByConsole(bool blocked) {
            blockedByConsole = blocked;
            if (blocked) {
                inputActions?.Disable();
            }
            else {
                inputActions?.Enable();
            }

            // The UI input module has its own actions: without this, typing navigates and submits menus.
            if (EventSystem.current != null) {
                EventSystem.current.sendNavigationEvents = !blocked;
            }
        }

        private void InitializeActions() {
            if (inputActions == null) {
                Debug.LogError("InputSystemManager requires an InputActionAsset assigned.", this);
                return;
            }

            playerMap = inputActions.FindActionMap("Player", true);
            uiMap = inputActions.FindActionMap("UI", true);

            moveAction = playerMap?.FindAction("Move");
            lookAction = playerMap?.FindAction("Look");
            focusAction = playerMap?.FindAction("Focus", true);

            uiCancelAction = uiMap?.FindAction("Cancel", true);
            uiSubmitAction = uiMap?.FindAction("Submit");
            uiClickAction = uiMap?.FindAction("Click");
            uiPointAction = uiMap?.FindAction("Point");

            if (!DevConsole.IsOpen) inputActions.Enable();

            if (focusAction != null) {
                focusAction.started += ctx => focusPressedThisFrame = true;
                focusAction.canceled += ctx => focusReleasedThisFrame = true;
            }

            if (uiCancelAction != null) {
                uiCancelAction.performed += ctx => uiCancelPressedThisFrame = true;
            }
        }

        private void Update() {
            PointerDelta = DevConsole.IsOpen ? Vector2.zero : ReadPointerDelta();
        }

        private void LateUpdate() {
            focusPressedThisFrame = false;
            focusReleasedThisFrame = false;
            uiCancelPressedThisFrame = false;

            if (blockedByConsole && !DevConsole.IsOpen) SetBlockedByConsole(false);
        }

        public bool WasFocusPressedThisFrame() => focusPressedThisFrame;
        public bool WasFocusReleasedThisFrame() => focusReleasedThisFrame;
        public bool WasUICancelPressedThisFrame() => uiCancelPressedThisFrame;

        private static Vector2 ReadPointerDelta() {
            if (Pointer.current != null) {
                return Pointer.current.delta.ReadValue();
            }
            if (Mouse.current != null) {
                return Mouse.current.delta.ReadValue();
            }
            return Vector2.zero;
        }
    }
}
