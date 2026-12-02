using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;

namespace Lanternkeeper.View
{
    /// <summary>
    /// 12-02 Steam Deck (docs/specs/2026-12-02-steam-deck.md): a gamepad drives the game through the mouse and keyboard the
    /// rest of the code already reads. The left stick moves the pointer, A clicks, the right stick scrolls, and the other
    /// buttons press the menu keys. Nothing else in the game needs a second input path.
    /// <see cref="Active"/> says whether the pad was the last thing used, for the button names on screen (glyphs).
    /// </summary>
    public static class GamepadBridge
    {
        /// <summary>The pad was used last (glyphs show pad buttons); a real key or mouse move turns it off.</summary>
        public static bool Active { get; private set; }
        /// <summary>Raised when <see cref="Active"/> changes, so labels that show keys can be rewritten.</summary>
        public static event System.Action Changed;

        // Pad button → the key it presses (the HUD's menu keys and the game's own shortcuts).
        static readonly (System.Func<Gamepad, ButtonControl> button, Key key)[] Map =
        {
            (p => p.buttonEast, Key.Escape),       // B: close / back
            (p => p.startButton, Key.Escape),      // ☰: game menu
            (p => p.buttonNorth, Key.I),           // Y: bag
            (p => p.buttonWest, Key.T),            // X: skill tree
            (p => p.leftTrigger, Key.R),           // LT: skill loadout
            (p => p.rightTrigger, Key.Space),      // RT: ignite
            (p => p.leftShoulder, Key.Q),          // LB / RB: turn pages
            (p => p.rightShoulder, Key.E),
            (p => p.selectButton, Key.C),          // ⧉ View: stats
            (p => p.dpad.up, Key.J),               // codex
            (p => p.dpad.down, Key.U),             // story
            (p => p.dpad.left, Key.G),             // notice log
            (p => p.dpad.right, Key.H),            // help
            (p => p.leftStickButton, Key.Y),       // L3: town
            (p => p.rightStickButton, Key.F2),     // R3: hide the UI
        };

        /// <summary>The pad button's name for a key shown on screen (null: the key has no pad button).</summary>
        public static string Glyph(string key) => key switch
        {
            "Esc" => "B", "I" => "Y", "T" => "X", "R" => "LT", "Space" => "RT", "Q" => "LB", "E" => "RB", "C" => "View",
            "J" => "↑", "U" => "↓", "G" => "←", "H" => "→", "Y" => "L3", "F2" => "R3", _ => null,
        };

        // Key names inside a line: "[Space]", "(Esc)", "Hide UI F2", "Q/E Flip", "[J]" — whole words only.
        static readonly System.Text.RegularExpressions.Regex Named =
            new System.Text.RegularExpressions.Regex(@"(?<![A-Za-z0-9])(Esc|Space|F2|Q/E)(?![A-Za-z0-9])");
        static readonly System.Text.RegularExpressions.Regex Bracketed =
            new System.Text.RegularExpressions.Regex(@"\[([A-Z])\]");

        /// <summary>The line with its key names as pad buttons while the pad is in use (Deck glyph rule); else unchanged.</summary>
        public static string SwapKeys(string s)
        {
            if (!Active || string.IsNullOrEmpty(s)) return s;
            s = Named.Replace(s, m => m.Value == "Q/E" ? "LB/RB" : Glyph(m.Value) ?? m.Value);
            return Bracketed.Replace(s, m => "[" + (Glyph(m.Groups[1].Value) ?? m.Groups[1].Value) + "]");
        }

        static readonly HashSet<Key> _held = new HashSet<Key>();
        static bool _click, _wasClick;
        static Vector2 _cursor;
        static bool _cursorSet;
        static int _injectFrame = -1;

        /// <summary>Once a frame, before the game reads its input (GameBootstrap.Update).</summary>
        public static void Update(float dt)
        {
            var pad = Gamepad.current;
            // A Deck with no mouse or keyboard seen yet: our own, so the pointer and the keys still have somewhere to go.
            if (pad != null && Mouse.current == null) InputSystem.AddDevice<Mouse>("PadMouse");
            if (pad != null && Keyboard.current == null) InputSystem.AddDevice<Keyboard>("PadKeyboard");
            var mouse = Mouse.current;
            var kb = Keyboard.current;
            // A real key or mouse move hands the glyphs back to the keyboard (our own injected frames do not count).
            if (Active && Time.frameCount > _injectFrame + 1)
            {
                bool realKey = kb != null && kb.anyKey.wasPressedThisFrame;
                bool realMouse = mouse != null && (mouse.delta.ReadValue().sqrMagnitude > 4f || mouse.leftButton.wasPressedThisFrame);
                if (realKey || realMouse) SetActive(false);
            }
            if (pad == null || mouse == null || kb == null) return;

            Vector2 stick = pad.leftStick.ReadValue(), scroll = pad.rightStick.ReadValue();
            bool any = stick.sqrMagnitude > 0.04f || scroll.sqrMagnitude > 0.04f || pad.buttonSouth.isPressed;
            foreach (var (button, _) in Map) any |= button(pad).isPressed;
            if (!any && !_wasClick && _held.Count == 0) return;
            if (any) SetActive(true);

            // The pointer: speed grows with the push (squared), in screen pixels scaled to the window height.
            if (!_cursorSet) { _cursor = mouse.position.ReadValue(); _cursorSet = true; }
            bool moved = stick.sqrMagnitude > 0.04f;
            if (moved)
            {
                float speed = 1100f * Screen.height / 1080f * stick.sqrMagnitude;
                _cursor += stick.normalized * speed * dt;
                _cursor.x = Mathf.Clamp(_cursor.x, 0f, Screen.width - 1f);
                _cursor.y = Mathf.Clamp(_cursor.y, 0f, Screen.height - 1f);
                mouse.WarpCursorPosition(_cursor);
                _injectFrame = Time.frameCount;
            }
            else _cursor = mouse.position.ReadValue();

            // A = left button, held while held; right stick = wheel.
            _click = pad.buttonSouth.isPressed;
            float wheel = Mathf.Abs(scroll.y) > 0.3f ? scroll.y * 1200f * dt : 0f;
            if (moved || _click != _wasClick || wheel != 0f) // the position too: a mouse we added has no OS pointer to warp
            {
                var ms = new MouseState { position = _cursor, scroll = new Vector2(0f, wheel) }.WithButton(MouseButton.Left, _click);
                InputSystem.QueueStateEvent(mouse, ms);
                _wasClick = _click;
                _injectFrame = Time.frameCount;
            }

            // The other buttons: the keys they stand for, held while held.
            bool changed = false;
            foreach (var (button, key) in Map)
            {
                bool down = button(pad).isPressed;
                if (down && _held.Add(key)) changed = true;
                else if (!down && _held.Remove(key)) changed = true;
            }
            if (changed)
            {
                var ks = new KeyboardState();
                foreach (var k in _held) ks.Set(k, true);
                InputSystem.QueueStateEvent(kb, ks);
                _injectFrame = Time.frameCount;
            }
        }

        /// <summary>Tests: as if the pad (or the keyboard) were used last.</summary>
        public static void SetActiveForTests(bool on) => SetActive(on);

        static void SetActive(bool on)
        {
            if (Active == on) return;
            Active = on;
            Changed?.Invoke();
        }
    }
}
