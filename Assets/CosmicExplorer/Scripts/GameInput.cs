using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace CosmicExplorer
{
    /// <summary>
    /// Small wrapper so the game works with either the new Input System
    /// (Unity 6 default) or the old Input Manager.
    /// </summary>
    public static class GameInput
    {
#if ENABLE_INPUT_SYSTEM
        static Key Map(KeyCode k)
        {
            switch (k)
            {
                case KeyCode.W: return Key.W;
                case KeyCode.A: return Key.A;
                case KeyCode.S: return Key.S;
                case KeyCode.D: return Key.D;
                case KeyCode.Z: return Key.Z;
                case KeyCode.C: return Key.C;
                case KeyCode.E: return Key.E;
                case KeyCode.M: return Key.M;
                case KeyCode.R: return Key.R;
                case KeyCode.P: return Key.P;
                case KeyCode.N: return Key.N;
                case KeyCode.U: return Key.U;
                case KeyCode.Tab: return Key.Tab;
                case KeyCode.F: return Key.F;
                case KeyCode.H: return Key.H;
                case KeyCode.F9: return Key.F9;
                case KeyCode.F10: return Key.F10;
                case KeyCode.Space: return Key.Space;
                case KeyCode.Escape: return Key.Escape;
                case KeyCode.Return: return Key.Enter;
                case KeyCode.LeftShift: return Key.LeftShift;
                case KeyCode.Alpha1: return Key.Digit1;
                case KeyCode.Alpha2: return Key.Digit2;
                case KeyCode.Alpha3: return Key.Digit3;
                case KeyCode.Alpha4: return Key.Digit4;
                default: return Key.None;
            }
        }
#endif

        public static bool Held(KeyCode k)
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            var key = Map(k);
            return kb != null && key != Key.None && kb[key].isPressed;
#else
            return Input.GetKey(k);
#endif
        }

        public static bool Down(KeyCode k)
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            var key = Map(k);
            return kb != null && key != Key.None && kb[key].wasPressedThisFrame;
#else
            return Input.GetKeyDown(k);
#endif
        }

        /// <summary>Mouse movement this frame, roughly in "legacy axis" units.</summary>
        public static Vector2 MouseDelta()
        {
#if ENABLE_INPUT_SYSTEM
            var m = Mouse.current;
            return m == null ? Vector2.zero : m.delta.ReadValue() * 0.1f;
#else
            return new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
#endif
        }
    }
}
