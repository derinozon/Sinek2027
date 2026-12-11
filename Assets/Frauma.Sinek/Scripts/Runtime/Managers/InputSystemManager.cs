using UnityEngine;
using UnityEngine.InputSystem;
using Frauma.Core;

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
            inputActions?.Enable();
        }

        private void OnDisable() {
            inputActions?.Disable();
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

            inputActions.Enable();

            if (focusAction != null) {
                focusAction.started += ctx => focusPressedThisFrame = true;
                focusAction.canceled += ctx => focusReleasedThisFrame = true;
            }

            if (uiCancelAction != null) {
                uiCancelAction.performed += ctx => uiCancelPressedThisFrame = true;
            }
        }

        private void Update() {
            PointerDelta = ReadPointerDelta();
        }

        private void LateUpdate() {
            focusPressedThisFrame = false;
            focusReleasedThisFrame = false;
            uiCancelPressedThisFrame = false;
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
