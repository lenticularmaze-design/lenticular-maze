using System;
using UnityEngine;

namespace Lenticular
{
    /// <summary>Everything on a controller that can be mapped: buttons, triggers, D-pad directions, left-stick directions and right-stick flicks.</summary>
    public enum PadIn
    {
        None,
        A, B, X, Y, LB, RB, LT, RT, View, Menu, L3, R3,
        DUp, DDown, DLeft, DRight,
        LsUp, LsDown, LsLeft, LsRight,
        RsUp, RsUpRight, RsRight, RsDownRight, RsDown, RsDownLeft, RsLeft, RsUpLeft,
    }

    /// <summary>The in-game functions a controller map assigns (the controller's own list: there's no alternate).</summary>
    public enum PadAction
    {
        WalkForward, WalkHold, TurnLeft, TurnRight, TurnAround,
        Dimension1, Dimension2, Dimension3, Dimension4, Dimension5, Dimension6, Dimension7, Dimension8, Dimension9,
        PrevDimension, NextDimension,
        Map, PeekMap, FirstPerson, Zoom, NewMaze, Restart, Pause, PushToTalk,   // (NewMaze is also Action in matches: one control)
    }

    /// <summary>
    /// Controller mapping (user's design, 2026-11-20): every in-game function has one control, set in
    /// Controls > CONTROLLER LAYOUT > MAP CONTROLLER (only for the controller in use). Each kind of
    /// controller (Xbox, PlayStation, Steam Deck) keeps its own map, saved in PlayerPrefs. The map is
    /// for play only: menus always use the fixed layout (A select, B back, D-pad / left stick to move).
    ///
    /// The D-pad copies the left stick (walk, turn, turn around) unless a D-pad direction is mapped to
    /// something itself. A control does one thing (user's rule, as with the keys): mapping it clears it
    /// from anything else. New maze menu and Action are one function here: Action is only for matches,
    /// where the New maze menu is off, so one control does whichever applies.
    /// </summary>
    public static class PadMap
    {
        public static readonly int Count = Enum.GetValues(typeof(PadAction)).Length;

        static readonly PadIn[] Defaults =
        {
            PadIn.LsUp, PadIn.RT, PadIn.LsLeft, PadIn.LsRight, PadIn.LsDown,
            PadIn.RsDownLeft, PadIn.RsDown, PadIn.RsDownRight, PadIn.RsLeft, PadIn.R3, PadIn.RsRight, PadIn.RsUpLeft, PadIn.RsUp, PadIn.RsUpRight,
            PadIn.LB, PadIn.RB,
            PadIn.Y, PadIn.LT, PadIn.X, PadIn.B, PadIn.A, PadIn.View, PadIn.Menu, PadIn.L3,
        };

        public static PadIn Default(PadAction a) => Defaults[(int)a];

        static PadIn[][] s_maps;
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_maps = null;

        static string Key(PadKind k, PadAction a) => $"Lenticular.Pad.{k}.{a}";

        static PadIn[] MapOf(PadKind k)
        {
            if (s_maps == null) s_maps = new PadIn[3][];
            var m = s_maps[(int)k];
            if (m != null) return m;
            m = new PadIn[Count];
            for (int i = 0; i < Count; i++)
                m[i] = Enum.TryParse(PlayerPrefs.GetString(Key(k, (PadAction)i), ""), out PadIn v) ? v : Defaults[i];
            s_maps[(int)k] = m;
            return m;
        }

        /// <summary>The control mapped to a function on this kind of controller (None if nothing).</summary>
        public static PadIn Get(PadKind k, PadAction a) => MapOf(k)[(int)a];
        /// <summary>The same, for the controller in use.</summary>
        public static PadIn Get(PadAction a) => Get(PadInput.Kind, a);

        /// <summary>Map a control to a function, clearing it from any other function (as the key bindings do: one control, one thing).</summary>
        public static void Set(PadKind k, PadAction a, PadIn input)
        {
            var m = MapOf(k);
            if (input != PadIn.None)
                for (int i = 0; i < Count; i++)
                    if (i != (int)a && m[i] == input) Store(k, m, i, PadIn.None);
            Store(k, m, (int)a, input);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static void ResetToDefaults(PadKind k)
        {
            var m = MapOf(k);
            for (int i = 0; i < Count; i++) Store(k, m, i, Defaults[i]);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        static void Store(PadKind k, PadIn[] m, int i, PadIn v)
        {
            m[i] = v;
            if (v == Defaults[i]) PlayerPrefs.DeleteKey(Key(k, (PadAction)i));
            else PlayerPrefs.SetString(Key(k, (PadAction)i), v.ToString());
        }

        /// <summary>Is this kind's map still the default layout?</summary>
        public static bool IsDefault(PadKind k)
        {
            var m = MapOf(k);
            for (int i = 0; i < Count; i++) if (m[i] != Defaults[i]) return false;
            return true;
        }

        /// <summary>Is any function mapped to this control?</summary>
        public static bool IsMapped(PadKind k, PadIn input)
        {
            foreach (var v in MapOf(k)) if (v == input) return true;
            return false;
        }

        /// <summary>The functions mapped to a control, in list order.</summary>
        public static System.Collections.Generic.List<PadAction> ActionsOn(PadKind k, PadIn input)
        {
            var list = new System.Collections.Generic.List<PadAction>();
            var m = MapOf(k);
            for (int i = 0; i < Count; i++) if (m[i] == input) list.Add((PadAction)i);
            return list;
        }

        /// <summary>The dimension (0-based) a shift function goes to, or -1.</summary>
        public static int DimensionOf(PadAction a)
        {
            int d = a - PadAction.Dimension1;
            return d >= 0 && d < 9 ? d : -1;
        }

        // ---------------- Names ----------------

        // (One whole name per dimension, so each has its row in the translation table.)
        static readonly string[] ShiftLabels =
        {
            Loc.Mark("Shift to dimension 1"), Loc.Mark("Shift to dimension 2"), Loc.Mark("Shift to dimension 3"),
            Loc.Mark("Shift to dimension 4"), Loc.Mark("Shift to dimension 5"), Loc.Mark("Shift to dimension 6"),
            Loc.Mark("Shift to dimension 7"), Loc.Mark("Shift to dimension 8"), Loc.Mark("Shift to dimension 9"),
        };
        static readonly string[] ShortShiftLabels =
        {
            Loc.Mark("DIMENSION 1"), Loc.Mark("DIMENSION 2"), Loc.Mark("DIMENSION 3"),
            Loc.Mark("DIMENSION 4"), Loc.Mark("DIMENSION 5"), Loc.Mark("DIMENSION 6"),
            Loc.Mark("DIMENSION 7"), Loc.Mark("DIMENSION 8"), Loc.Mark("DIMENSION 9"),
        };

        /// <summary>A function's name, in English: whoever draws it translates it (Loc.T).</summary>
        public static string Label(PadAction a) => a switch
        {
            PadAction.WalkForward => Loc.Mark("Walk forward"),
            PadAction.WalkHold => Loc.Mark("Walk forward (hold)"),
            PadAction.TurnLeft => Loc.Mark("Turn left"),
            PadAction.TurnRight => Loc.Mark("Turn right"),
            PadAction.TurnAround => Loc.Mark("Turn around"),
            PadAction.PrevDimension => Loc.Mark("Previous dimension"),
            PadAction.NextDimension => Loc.Mark("Next dimension"),
            PadAction.Map => Loc.Mark("Full map on/off"),
            PadAction.PeekMap => Loc.Mark("Peek at the full map (hold)"),
            PadAction.FirstPerson => Loc.Mark("First-person view on/off"),
            PadAction.Zoom => Loc.Mark("Zoom (in, mid, out)"),
            PadAction.NewMaze => Loc.Mark("New maze menu / Action (arcade: guess, disguise, lever, door, break a wall)"),
            PadAction.Restart => Loc.Mark("Restart maze (hold 1 second)"),
            PadAction.Pause => Loc.Mark("Pause menu"),
            PadAction.PushToTalk => Loc.Mark("Push to talk (voice chat, hold)"),
            _ => ShiftLabels[Mathf.Clamp(DimensionOf(a), 0, 8)],   // (everything not named above is a shift)
        };

        /// <summary>Short, for the layout drawing's labels: "TURN LEFT", "DIMENSION 3"... In English: translated where it's drawn (Loc.T).</summary>
        public static string ShortLabel(PadAction a) => a switch
        {
            PadAction.WalkForward => Loc.Mark("WALK"),
            PadAction.WalkHold => Loc.Mark("WALK (HOLD)"),
            PadAction.TurnLeft => Loc.Mark("TURN LEFT"),
            PadAction.TurnRight => Loc.Mark("TURN RIGHT"),
            PadAction.TurnAround => Loc.Mark("TURN AROUND"),
            PadAction.PrevDimension => Loc.Mark("PREVIOUS DIMENSION"),
            PadAction.NextDimension => Loc.Mark("NEXT DIMENSION"),
            PadAction.Map => Loc.Mark("FULL MAP"),
            PadAction.PeekMap => Loc.Mark("PEEK AT FULL MAP (HOLD)"),
            PadAction.FirstPerson => Loc.Mark("FIRST-PERSON VIEW"),
            PadAction.Zoom => Loc.Mark("ZOOM"),
            PadAction.NewMaze => Loc.Mark("NEW MAZE/ACTION (ARCADE)"),
            PadAction.Restart => Loc.Mark("RESTART (HOLD 1 SECOND)"),
            PadAction.Pause => Loc.Mark("PAUSE"),
            PadAction.PushToTalk => Loc.Mark("PUSH TO TALK"),
            _ => ShortShiftLabels[Mathf.Clamp(DimensionOf(a), 0, 8)],
        };

        /// <summary>
        /// A control's name on this kind of controller, in the language in use (drawn as it is, not
        /// translated again): "RT", "Right stick up-left", "D-pad down"...
        /// </summary>
        public static string Name(PadIn i, PadKind k)
        {
            switch (i)
            {
                case PadIn.None: return "";
                case PadIn.A: return PadInput.Name(PadControl.A, k);
                case PadIn.B: return PadInput.Name(PadControl.B, k);
                case PadIn.X: return PadInput.Name(PadControl.X, k);
                case PadIn.Y: return PadInput.Name(PadControl.Y, k);
                case PadIn.LB: return PadInput.Name(PadControl.LB, k);
                case PadIn.RB: return PadInput.Name(PadControl.RB, k);
                case PadIn.LT: return PadInput.Name(PadControl.LT, k);
                case PadIn.RT: return PadInput.Name(PadControl.RT, k);
                case PadIn.View: return PadInput.Name(PadControl.View, k);
                case PadIn.Menu: return PadInput.Name(PadControl.Menu, k);
                case PadIn.L3: return PadInput.Name(PadControl.L3, k);
                case PadIn.R3: return PadInput.Name(PadControl.R3, k);
                case PadIn.DUp: return Loc.T("D-pad up");
                case PadIn.DDown: return Loc.T("D-pad down");
                case PadIn.DLeft: return Loc.T("D-pad left");
                case PadIn.DRight: return Loc.T("D-pad right");
                case PadIn.LsUp: return Loc.T("Left stick up");
                case PadIn.LsDown: return Loc.T("Left stick down");
                case PadIn.LsLeft: return Loc.T("Left stick left");
                case PadIn.LsRight: return Loc.T("Left stick right");
                default: return Loc.T(FlickName(i));
            }
        }

        public static string Name(PadIn i) => Name(i, PadInput.Kind);

        // (Each flick's whole name, in English, so it can be translated as one piece.)
        static string FlickName(PadIn i) => i switch
        {
            PadIn.RsUp => Loc.Mark("Right stick up"), PadIn.RsUpRight => Loc.Mark("Right stick up-right"),
            PadIn.RsRight => Loc.Mark("Right stick right"), PadIn.RsDownRight => Loc.Mark("Right stick down-right"),
            PadIn.RsDown => Loc.Mark("Right stick down"), PadIn.RsDownLeft => Loc.Mark("Right stick down-left"),
            PadIn.RsLeft => Loc.Mark("Right stick left"), _ => Loc.Mark("Right stick up-left"),
        };

        /// <summary>The right-stick flick for one of the 8 directions (0 = right, then every 45° anticlockwise).</summary>
        public static PadIn FlickAt(int sector) => sector switch
        {
            0 => PadIn.RsRight, 1 => PadIn.RsUpRight, 2 => PadIn.RsUp, 3 => PadIn.RsUpLeft,
            4 => PadIn.RsLeft, 5 => PadIn.RsDownLeft, 6 => PadIn.RsDown, _ => PadIn.RsDownRight,
        };

        public static bool IsFlick(PadIn i) => i >= PadIn.RsUp && i <= PadIn.RsUpLeft;

        /// <summary>Which physical control a mappable input belongs to (for the layout drawing).</summary>
        public static PadControl ControlOf(PadIn i)
        {
            if (i >= PadIn.DUp && i <= PadIn.DRight) return PadControl.DPad;
            if (i >= PadIn.LsUp && i <= PadIn.LsRight) return PadControl.LeftStick;
            if (IsFlick(i)) return PadControl.RightStick;
            return i switch
            {
                PadIn.A => PadControl.A, PadIn.B => PadControl.B, PadIn.X => PadControl.X, PadIn.Y => PadControl.Y,
                PadIn.LB => PadControl.LB, PadIn.RB => PadControl.RB, PadIn.LT => PadControl.LT, PadIn.RT => PadControl.RT,
                PadIn.View => PadControl.View, PadIn.Menu => PadControl.Menu, PadIn.L3 => PadControl.L3, _ => PadControl.R3,
            };
        }

        /// <summary>
        /// The layout drawing's label for a control with this kind's map (null: the control is mapped as
        /// by default, so the drawing's own wording stands). In the language in use: drawn as it is.
        /// </summary>
        public static string LayoutText(PadKind k, PadControl c)
        {
            var m = MapOf(k);
            bool custom = false;
            var names = new System.Collections.Generic.List<string>();
            bool dims = false;
            for (int i = 0; i < Count; i++)
            {
                var on = m[i];
                bool mine = on != PadIn.None && (ControlOf(on) == c || (c == PadControl.RightStick && on == PadIn.R3) || (c == PadControl.LeftStick && on == PadIn.L3));
                bool wasMine = Defaults[i] != PadIn.None && (ControlOf(Defaults[i]) == c || (c == PadControl.RightStick && Defaults[i] == PadIn.R3) || (c == PadControl.LeftStick && Defaults[i] == PadIn.L3));
                if (mine != wasMine || (mine && on != Defaults[i])) custom = true;
                if (!mine) continue;
                if (DimensionOf((PadAction)i) >= 0) { dims = true; continue; }
                string s = Loc.T(ShortLabel((PadAction)i));
                if (!names.Contains(s)) names.Add(s);
            }
            // The D-pad copies the left stick wherever it isn't mapped itself.
            if (c == PadControl.DPad && names.Count == 0 && !dims) return LayoutText(k, PadControl.LeftStick) ?? null;
            if (!custom) return null;
            if (dims) names.Insert(0, Loc.T("SHIFT DIMENSION"));
            if (c == PadControl.B) names.Add(Loc.T("BACK (MENUS)"));
            return names.Count == 0 ? "—" : string.Join("/", names);
        }
    }
}
