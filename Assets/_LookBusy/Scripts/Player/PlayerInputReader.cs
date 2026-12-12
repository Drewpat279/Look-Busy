using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace LookBusy.Player
{
    /// <summary>
    /// One place to read keyboard and mouse. Works with either Unity input backend
    /// (old Input Manager or the Input System package), so the project compiles no
    /// matter which one "Active Input Handling" is set to in Player Settings.
    /// Later we can swap this for an Input Actions asset without touching gameplay code.
    /// </summary>
    public static class PlayerInputReader
    {
        /// <summary>When true (a menu is open), gameplay input reads as zero.</summary>
        public static bool GameplayBlocked;

        public static Vector2 Move
        {
            get
            {
                if (GameplayBlocked) return Vector2.zero;
                Vector2 v = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
                Keyboard k = Keyboard.current;
                if (k == null) return v;
                if (k.wKey.isPressed) v.y += 1f;
                if (k.sKey.isPressed) v.y -= 1f;
                if (k.dKey.isPressed) v.x += 1f;
                if (k.aKey.isPressed) v.x -= 1f;
#else
                if (Input.GetKey(KeyCode.W)) v.y += 1f;
                if (Input.GetKey(KeyCode.S)) v.y -= 1f;
                if (Input.GetKey(KeyCode.D)) v.x += 1f;
                if (Input.GetKey(KeyCode.A)) v.x -= 1f;
#endif
                return Vector2.ClampMagnitude(v, 1f);
            }
        }

        /// <summary>Mouse movement this frame, in degrees (already scaled by sensitivity).</summary>
        public static Vector2 Look(float sensitivity)
        {
            if (GameplayBlocked) return Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            Mouse m = Mouse.current;
            if (m == null) return Vector2.zero;
            // Input System gives pixels; 0.05 makes it feel like the old axis at the same sensitivity.
            return m.delta.ReadValue() * (0.05f * sensitivity);
#else
            return new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * sensitivity;
#endif
        }

        public static bool JumpPressed => !GameplayBlocked && Pressed(KeyCode.Space);
        public static bool SprintHeld => !GameplayBlocked && Held(KeyCode.LeftShift);
        public static bool InteractPressed => !GameplayBlocked && Pressed(KeyCode.E);
        /// <summary>Push-to-talk works even with a menu open.</summary>
        public static bool PushToTalkHeld => Held(KeyCode.V);
        public static bool MenuPressed => Pressed(KeyCode.Escape);
        public static bool ScoreboardHeld => Held(KeyCode.Tab);
        /// <summary>Hold Left Ctrl to crouch.</summary>
        public static bool CrouchHeld => !GameplayBlocked && Held(KeyCode.LeftControl);
        /// <summary>Boss only: hold Left Alt to creep (slow, near-silent).</summary>
        public static bool CreepHeld => !GameplayBlocked && Held(KeyCode.LeftAlt);
        /// <summary>Tap C to toggle crouch.</summary>
        public static bool CrouchTogglePressed => !GameplayBlocked && Pressed(KeyCode.C);

        public static bool Held(KeyCode key)
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard k = Keyboard.current;
            return k != null && ToKey(k, key) is { } c && c.isPressed;
#else
            return Input.GetKey(key);
#endif
        }

        public static bool Pressed(KeyCode key)
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard k = Keyboard.current;
            return k != null && ToKey(k, key) is { } c && c.wasPressedThisFrame;
#else
            return Input.GetKeyDown(key);
#endif
        }

        public static bool MouseHeld(int button)
        {
#if ENABLE_INPUT_SYSTEM
            Mouse m = Mouse.current;
            if (m == null) return false;
            return button == 0 ? m.leftButton.isPressed : button == 1 ? m.rightButton.isPressed : m.middleButton.isPressed;
#else
            return Input.GetMouseButton(button);
#endif
        }

        public static bool MousePressed(int button)
        {
#if ENABLE_INPUT_SYSTEM
            Mouse m = Mouse.current;
            if (m == null) return false;
            return button == 0 ? m.leftButton.wasPressedThisFrame : button == 1 ? m.rightButton.wasPressedThisFrame : m.middleButton.wasPressedThisFrame;
#else
            return Input.GetMouseButtonDown(button);
#endif
        }

#if ENABLE_INPUT_SYSTEM
        private static UnityEngine.InputSystem.Controls.KeyControl ToKey(Keyboard k, KeyCode key)
        {
            switch (key)
            {
                case KeyCode.Space: return k.spaceKey;
                case KeyCode.LeftShift: return k.leftShiftKey;
                case KeyCode.LeftControl: return k.leftCtrlKey;
                case KeyCode.LeftAlt: return k.leftAltKey;
                case KeyCode.C: return k.cKey;
                case KeyCode.E: return k.eKey;
                case KeyCode.F: return k.fKey;
                case KeyCode.Q: return k.qKey;
                case KeyCode.R: return k.rKey;
                case KeyCode.V: return k.vKey;
                case KeyCode.Escape: return k.escapeKey;
                case KeyCode.Tab: return k.tabKey;
                case KeyCode.Return: return k.enterKey;
                case KeyCode.Alpha1: return k.digit1Key;
                case KeyCode.Alpha2: return k.digit2Key;
                case KeyCode.Alpha3: return k.digit3Key;
                case KeyCode.W: return k.wKey;
                case KeyCode.A: return k.aKey;
                case KeyCode.S: return k.sKey;
                case KeyCode.D: return k.dKey;
                case KeyCode.F1: return k.f1Key;
                case KeyCode.F2: return k.f2Key;
                default: return null;
            }
        }
#endif

        /// <summary>Locks and hides the cursor for mouse-look, or frees it for menus.</summary>
        public static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
            GameplayBlocked = !locked;
        }
    }
}
