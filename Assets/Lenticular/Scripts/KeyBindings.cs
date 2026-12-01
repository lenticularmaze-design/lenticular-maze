using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.Utilities;

namespace Lenticular
{
    /// <summary>Every rebindable game action.</summary>
    public enum GameAction
    {
        WalkForward,
        TurnLeft,
        TurnRight,
        TurnAround,
        Dimension1,
        Dimension2,
        Dimension3,
        Dimension4,
        Dimension5,
        Dimension6,
        Dimension7,
        Dimension8,
        Dimension9,
        Map,
        FirstPerson,
        ZoomIn,
        ZoomOut,
        NewMaze,
        Restart,
        TitleScreen,
        PushToTalk,
        Action,      // Multiplayer Arcade: guess (Prop Hunt), disguise, levers and exit doors, wall break (The Minotaur)
    }

    /// <summary>
    /// Player key bindings. Each action has two slots (main and alternate), each holding an
    /// Input System control path such as "&lt;Keyboard&gt;/w" or "&lt;Mouse&gt;/rightButton".
    /// Any button can be bound (keys, mouse buttons, gamepad buttons); the scroll wheel can't,
    /// because it isn't a button (it always zooms, alongside whatever Zoom in / Zoom out are bound
    /// to). Bindings are saved in PlayerPrefs.
    /// </summary>
    public static class KeyBindings
    {
        public const int Slots = 2;
        static readonly int ActionCount = Enum.GetValues(typeof(GameAction)).Length;

        static readonly string[,] Defaults =
        {
            { "<Keyboard>/w", "<Keyboard>/upArrow" },        // WalkForward
            { "<Keyboard>/a", "<Keyboard>/leftArrow" },      // TurnLeft
            { "<Keyboard>/d", "<Keyboard>/rightArrow" },     // TurnRight
            { "<Keyboard>/s", "<Keyboard>/downArrow" },      // TurnAround
            { "<Keyboard>/1", "<Keyboard>/numpad1" },        // Dimension1
            { "<Keyboard>/2", "<Keyboard>/numpad2" },        // Dimension2
            { "<Keyboard>/3", "<Keyboard>/numpad3" },        // Dimension3
            { "<Keyboard>/4", "<Keyboard>/numpad4" },        // Dimension4
            { "<Keyboard>/5", "<Keyboard>/numpad5" },        // Dimension5
            { "<Keyboard>/6", "<Keyboard>/numpad6" },        // Dimension6
            { "<Keyboard>/7", "<Keyboard>/numpad7" },        // Dimension7
            { "<Keyboard>/8", "<Keyboard>/numpad8" },        // Dimension8
            { "<Keyboard>/9", "<Keyboard>/numpad9" },        // Dimension9
            { "<Keyboard>/m", "" },                          // Map
            { "<Keyboard>/leftShift", "<Keyboard>/rightShift" }, // FirstPerson
            { "<Keyboard>/numpadPlus", "" },                 // ZoomIn (the mouse wheel always zooms too)
            { "<Keyboard>/numpadMinus", "" },                // ZoomOut
            { "<Keyboard>/n", "" },                          // NewMaze
            { "<Keyboard>/r", "" },                          // Restart
            { "<Keyboard>/escape", "" },                     // TitleScreen
            { "<Keyboard>/v", "" },                          // PushToTalk (voice chat)
            { "<Keyboard>/e", "" },                          // Action (arcade modes)
        };

        static string[,] _paths;
        static ButtonControl[,] _controls;
        static bool[] _down, _wasDown;
        static int _frame = -1;

        public static event Action Changed;

        /// <summary>How many dimension shift keys there are (dimensions 1-9).</summary>
        public const int DimensionKeys = 9;

        /// <summary>The shift action for dimension index k (0-based: 0 = dimension 1).</summary>
        public static GameAction ShiftAction(int k) => GameAction.Dimension1 + k;

        /// <summary>The dimension index (0-based) a shift action goes to, or -1 if it isn't one.</summary>
        public static int DimensionOf(GameAction a)
        {
            int k = a - GameAction.Dimension1;
            return k >= 0 && k < DimensionKeys ? k : -1;
        }

        // Before dimensions were numbered, the first four shift actions had compass names;
        // custom bindings saved under those names carry over.
        static readonly string[] OldShiftNames = { "ShiftNorth", "ShiftEast", "ShiftSouth", "ShiftWest" };

        // Reset cached state each Play session (the project skips domain reload).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _paths = null;
            _controls = null;
            _frame = -1;
            s_names = null;
        }

        // (One whole name per dimension, so each has its row in the translation table.)
        static readonly string[] ShiftLabels =
        {
            Loc.Mark("Shift to dimension 1"), Loc.Mark("Shift to dimension 2"), Loc.Mark("Shift to dimension 3"),
            Loc.Mark("Shift to dimension 4"), Loc.Mark("Shift to dimension 5"), Loc.Mark("Shift to dimension 6"),
            Loc.Mark("Shift to dimension 7"), Loc.Mark("Shift to dimension 8"), Loc.Mark("Shift to dimension 9"),
        };

        /// <summary>An action's name, in English: whoever draws it translates it (Loc.T).</summary>
        public static string Label(GameAction a) => a switch
        {
            GameAction.WalkForward => Loc.Mark("Walk forward"),
            GameAction.TurnLeft => Loc.Mark("Turn left"),
            GameAction.TurnRight => Loc.Mark("Turn right"),
            GameAction.TurnAround => Loc.Mark("Turn around"),
            _ when DimensionOf(a) >= 0 => ShiftLabels[DimensionOf(a)],
            GameAction.Map => Loc.Mark("Full map"),
            GameAction.FirstPerson => Loc.Mark("First-person view on/off"),
            GameAction.ZoomIn => Loc.Mark("Zoom in (or mouse wheel up)"),
            GameAction.ZoomOut => Loc.Mark("Zoom out (or mouse wheel down)"),
            GameAction.NewMaze => Loc.Mark("New maze menu"),
            GameAction.Restart => Loc.Mark("Restart maze"),
            GameAction.PushToTalk => Loc.Mark("Push to talk (voice chat)"),
            GameAction.Action => Loc.Mark("Action (arcade: guess, disguise, lever, door, break a wall)"),
            _ => Loc.Mark("Pause menu / back"),
        };

        static void EnsureLoaded()
        {
            if (_paths != null) return;
            _paths = new string[ActionCount, Slots];
            _controls = new ButtonControl[ActionCount, Slots];
            _down = new bool[ActionCount];
            _wasDown = new bool[ActionCount];
            for (int a = 0; a < ActionCount; a++)
            for (int s = 0; s < Slots; s++)
            {
                string fallback = Defaults[a, s];
                int dim = DimensionOf((GameAction)a);
                if (dim >= 0 && dim < OldShiftNames.Length)
                    fallback = PlayerPrefs.GetString($"Lenticular.Bind.{OldShiftNames[dim]}.{s}", fallback);
                _paths[a, s] = PlayerPrefs.GetString(PrefKey(a, s), fallback);
            }
        }

        /// <summary>Every key the bindings are saved under (what the demo hands to the full game).</summary>
        internal static System.Collections.Generic.IEnumerable<string> SavedKeys()
        {
            for (int a = 0; a < ActionCount; a++)
            for (int s = 0; s < Slots; s++)
                yield return PrefKey(a, s);
        }

        static string PrefKey(int a, int s) => $"Lenticular.Bind.{(GameAction)a}.{s}";

        public static string GetPath(GameAction a, int slot)
        {
            EnsureLoaded();
            return _paths[(int)a, slot];
        }

        /// <summary>
        /// Bind a control path to an action slot. If another action slot already uses that
        /// control, it is cleared there (so one key never does two things).
        /// </summary>
        public static void SetBinding(GameAction a, int slot, string path)
        {
            EnsureLoaded();
            path ??= "";
            if (path.Length > 0)
            {
                for (int i = 0; i < ActionCount; i++)
                for (int s = 0; s < Slots; s++)
                    if ((i != (int)a || s != slot) && string.Equals(_paths[i, s], path, StringComparison.OrdinalIgnoreCase))
                        Store(i, s, "");
            }
            Store((int)a, slot, path);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static void ClearBinding(GameAction a, int slot) => SetBinding(a, slot, "");

        public static void ResetToDefaults()
        {
            EnsureLoaded();
            for (int a = 0; a < ActionCount; a++)
            for (int s = 0; s < Slots; s++)
                Store(a, s, Defaults[a, s]);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        static void Store(int a, int s, string path)
        {
            _paths[a, s] = path;
            _controls[a, s] = null;
            PlayerPrefs.SetString(PrefKey(a, s), path);
        }

        /// <summary>Human-readable name of a binding, e.g. "W", "Up Arrow", "Right Button [Mouse]".</summary>
        public static string DisplayName(GameAction a, int slot = 0)
        {
            if (PadInput.UsingGamepad) return slot == 0 ? PadInput.Hint(a) : "";
            return KeyName(a, slot);
        }

        /// <summary>The keyboard / mouse binding's name, whatever device is in use (the Controls page).</summary>
        public static string KeyName(GameAction a, int slot = 0)
        {
            string path = GetPath(a, slot);
            if (string.IsNullOrEmpty(path)) return "";
            // Cached: working a name out looks up input layouts and creates megabytes of garbage,
            // far too much to do every frame (hints are drawn every frame in places). The names are
            // kept in the language in use, and worked out afresh when the language changes.
            s_names ??= new System.Collections.Generic.Dictionary<string, string>();
            if (s_namesVersion != Loc.Version) { s_names.Clear(); s_namesVersion = Loc.Version; }
            if (s_names.TryGetValue(path, out string name)) return Loc.Keep(name);   // (kept from before: the Editor's check is told it has been through Loc)
            var options = path.StartsWith("<Keyboard>", StringComparison.OrdinalIgnoreCase)
                ? InputControlPath.HumanReadableStringOptions.OmitDevice
                : InputControlPath.HumanReadableStringOptions.None;
            // (A name that's a word is translated, if the table has it: see KeyNamesForTable. A letter,
            // a digit, F5 and the like, and any name the table doesn't have, show as the Input System gives them.)
            name = Loc.T(InputControlPath.ToHumanReadableString(path, options));
            s_names[path] = name;
            return name;
        }

        static System.Collections.Generic.Dictionary<string, string> s_names;
        static int s_namesVersion = -1;

        // The names the Input System gives the keys and mouse buttons that are words (spelled exactly
        // as it gives them), so they reach the translation table. Tab, Alt and the F keys stay as they are.
        internal static readonly string[] KeyNamesForTable =
        {
            Loc.Mark("Up Arrow"), Loc.Mark("Down Arrow"), Loc.Mark("Left Arrow"), Loc.Mark("Right Arrow"),
            Loc.Mark("Space"), Loc.Mark("Enter"), Loc.Mark("Escape"), Loc.Mark("Backspace"),
            Loc.Mark("Left Shift"), Loc.Mark("Right Shift"), Loc.Mark("Left Control"), Loc.Mark("Right Control"),
            Loc.Mark("Left Alt"), Loc.Mark("Right Alt"), Loc.Mark("Caps Lock"),
            Loc.Mark("Page Up"), Loc.Mark("Page Down"), Loc.Mark("Home"), Loc.Mark("End"), Loc.Mark("Insert"), Loc.Mark("Delete"),
            Loc.Mark("Numpad 0"), Loc.Mark("Numpad 1"), Loc.Mark("Numpad 2"), Loc.Mark("Numpad 3"), Loc.Mark("Numpad 4"),
            Loc.Mark("Numpad 5"), Loc.Mark("Numpad 6"), Loc.Mark("Numpad 7"), Loc.Mark("Numpad 8"), Loc.Mark("Numpad 9"),
            Loc.Mark("Numpad +"), Loc.Mark("Numpad -"), Loc.Mark("Numpad *"), Loc.Mark("Numpad /"), Loc.Mark("Numpad ."), Loc.Mark("Numpad Enter"),
            Loc.Mark("Left Button [Mouse]"), Loc.Mark("Right Button [Mouse]"), Loc.Mark("Middle Button [Mouse]"),
            Loc.Mark("Forward [Mouse]"), Loc.Mark("Back [Mouse]"),
        };

        /// <summary>Both bindings of an action for hints, e.g. "W / Up Arrow".</summary>
        public static string Hint(GameAction a)
        {
            if (PadInput.UsingGamepad)
            {
                string h = PadInput.Hint(a);
                return h.Length > 0 ? h : Loc.T("unbound");
            }
            string p = DisplayName(a, 0), s = DisplayName(a, 1);
            if (p.Length > 0 && s.Length > 0) return $"{p} / {s}";
            return p.Length > 0 ? p : s.Length > 0 ? s : Loc.T("unbound");
        }

        /// <summary>SPEEDRUN PROTOTYPE: the key bound to an action in a slot (SpeedrunInput times its presses).</summary>
        internal static ButtonControl BoundControl(GameAction a, int s) { EnsureLoaded(); return Control((int)a, s); }

        static ButtonControl Control(int a, int s)
        {
            var c = _controls[a, s];
            if (c != null && c.device.added) return c;
            string path = _paths[a, s];
            if (string.IsNullOrEmpty(path)) return null;
            c = InputSystem.FindControl(path) as ButtonControl;
            _controls[a, s] = c;
            return c;
        }

        static void Refresh()
        {
            EnsureLoaded();
            if (Time.frameCount == _frame) return;
            _frame = Time.frameCount;
            for (int a = 0; a < ActionCount; a++)
            {
                _wasDown[a] = _down[a];
                bool down = PadInput.Held((GameAction)a); // the controller's fixed layout (see PadInput)
                for (int s = 0; s < Slots; s++)
                {
                    var c = Control(a, s);
                    if (c != null && c.isPressed) down = true;
                }
                _down[a] = down;
            }
        }

        /// <summary>Is any key bound to this action held down right now?</summary>
        public static bool IsHeld(GameAction a)
        {
            Refresh();
            return _down[(int)a];
        }

        /// <summary>Is a keyboard or mouse key bound to this action held (the controller left out)?</summary>
        public static bool KeysHeld(GameAction a)
        {
            EnsureLoaded();
            for (int s = 0; s < Slots; s++)
            {
                var c = Control((int)a, s);
                if (c != null && c.isPressed) return true;
            }
            return false;
        }

        /// <summary>Was this action pressed this frame (held now, not last frame)?</summary>
        public static bool WasPressed(GameAction a)
        {
            Refresh();
            return _down[(int)a] && !_wasDown[(int)a];
        }

        /// <summary>
        /// Wait for the next button press of any kind and hand back its control path.
        /// The scroll wheel isn't a button, so it can never be recorded. Dispose the result to cancel.
        /// </summary>
        public static IDisposable RecordNextButton(Action<string> onRecorded)
        {
            // Controllers have a fixed layout for now (see PadInput): only keys and mouse buttons record.
            return InputSystem.onAnyButtonPress.Where(c => c.device is Keyboard || c.device is Mouse).CallOnce(ctrl =>
            {
                string path = ctrl.path;
                // Store a device-generic path ("<Keyboard>/w") so it works on any keyboard/mouse.
                var layout = ctrl.device.layout;
                if (ctrl.device is Keyboard) layout = "Keyboard";
                else if (ctrl.device is Mouse) layout = "Mouse";
                else if (ctrl.device is Gamepad) layout = "Gamepad";
                int slash = path.IndexOf('/', 1);
                string generic = slash > 0 ? $"<{layout}>{path.Substring(slash)}" : path;
                onRecorded(generic);
            });
        }
    }
}
