using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;

namespace Lenticular
{
    /// <summary>
    /// SPEEDRUN PROTOTYPE (see Speedrun.cs): exactly when a turn or shift was pressed, from the
    /// input system's own event timestamps, so the timing of a perfect doesn't depend on the frame
    /// rate (the game only reads input once a frame: 33 ms apart at 30 fps).
    ///
    /// Sticks are timed from when they start moving, not when they commit: a right-stick flick from
    /// passing 35% (it shifts at 70%), a left-stick turn from passing 35% along its direction (it
    /// turns at 60%). How hard you flick then doesn't change your timing.
    ///
    /// Times are on the input timeline (Time.realtimeSinceStartupAsDouble). -1 means "no press
    /// seen" (the caller uses now).
    /// </summary>
    public static class SpeedrunInput
    {
        /// <summary>How long ago a button press can be and still be the one being handled.</summary>
        const double ButtonWindow = 0.1;
        /// <summary>The furthest back a stick's start can be dated (a stick resting half out isn't a flick).</summary>
        const double StickBackdate = 0.15;
        const float StickStart = 0.35f, StickRest = 0.3f;

        static readonly Dictionary<InputControl, double> s_pressAt = new Dictionary<InputControl, double>();
        static double s_flickAt = -1;
        static bool s_flickOut;
        static readonly double[] s_leftAt = { -1, -1, -1, -1 }; // left stick: up, right, down, left
        static readonly bool[] s_leftOut = new bool[4];
        static bool s_hooked;

        static readonly GameAction[] Moves = { GameAction.WalkForward, GameAction.TurnRight, GameAction.TurnAround, GameAction.TurnLeft };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_pressAt.Clear();
            s_flickAt = -1; s_flickOut = false;
            for (int i = 0; i < 4; i++) { s_leftAt[i] = -1; s_leftOut[i] = false; }
        }

        /// <summary>Start listening (once; a speedrun was armed).</summary>
        public static void Hook()
        {
            if (s_hooked) return;
            s_hooked = true;
            InputSystem.onEvent += OnEvent;
        }

        // Called for every input event before it's applied (so a control's current value is its value before it).
        static void OnEvent(InputEventPtr ptr, InputDevice device)
        {
            if (!Speedrun.Momentum) return;
            if (!ptr.IsA<StateEvent>() && !ptr.IsA<DeltaStateEvent>()) return;
            double t = ptr.time;

            if (device is Gamepad g)
            {
                Button(g.dpad.up, ptr, t); Button(g.dpad.right, ptr, t); Button(g.dpad.down, ptr, t); Button(g.dpad.left, ptr, t);
                Button(g.rightTrigger, ptr, t);
                Button(g.leftShoulder, ptr, t); Button(g.rightShoulder, ptr, t); Button(g.rightStickButton, ptr, t);

                if (g.rightStick.ReadValueFromEvent(ptr, out Vector2 rs))
                {
                    float m = rs.magnitude;
                    if (m < StickRest) s_flickOut = false;
                    else if (!s_flickOut && m >= StickStart) { s_flickOut = true; s_flickAt = t; }
                }
                if (g.leftStick.ReadValueFromEvent(ptr, out Vector2 ls))
                    for (int d = 0; d < 4; d++)
                    {
                        float v = d == 0 ? ls.y : d == 1 ? ls.x : d == 2 ? -ls.y : -ls.x;
                        float across = d % 2 == 0 ? Mathf.Abs(ls.x) : Mathf.Abs(ls.y);
                        bool on = s_leftOut[d] ? v > StickRest : v >= StickStart && v >= across;
                        if (on && !s_leftOut[d]) s_leftAt[d] = t;
                        s_leftOut[d] = on;
                    }
            }
            else if (device is Keyboard || device is Mouse)
            {
                foreach (var a in Moves) Bound(a, device, ptr, t);
                for (int k = 0; k < KeyBindings.DimensionKeys; k++) Bound(KeyBindings.ShiftAction(k), device, ptr, t);
            }
        }

        static void Bound(GameAction a, InputDevice device, InputEventPtr ptr, double t)
        {
            for (int s = 0; s < KeyBindings.Slots; s++)
            {
                var c = KeyBindings.BoundControl(a, s);
                if (c != null && c.device == device) Button(c, ptr, t);
            }
        }

        static void Button(ButtonControl b, InputEventPtr ptr, double t)
        {
            if (b.ReadValueFromEvent(ptr, out float v) && b.IsValueConsideredPressed(v) && !b.isPressed) s_pressAt[b] = t;
        }

        // ---------------- Queries ----------------

        static double Now => Time.realtimeSinceStartupAsDouble;

        // (Ages count from the previous frame, so a long frame — a hitch — never throws a real press away.)
        static double Since(double window) => Now - Time.unscaledDeltaTime - window;

        static void Take(ButtonControl b, ref double best)
        {
            if (b != null && s_pressAt.TryGetValue(b, out double t) && t >= Since(ButtonWindow) && t > best) best = t;
        }

        static void TakeStick(double t, ref double best)
        {
            if (t >= 0 && t >= Since(StickBackdate) && t > best) best = t;
        }

        /// <summary>When the walk / turn key being handled now was pressed (-1: unknown, use now).</summary>
        public static double PressTime(GameAction a)
        {
            double best = -1;
            for (int s = 0; s < KeyBindings.Slots; s++) Take(KeyBindings.BoundControl(a, s), ref best);
            var g = Gamepad.current;
            if (g != null)
            {
                int d = System.Array.IndexOf(Moves, a);
                if (d == 0) { Take(g.dpad.up, ref best); Take(g.rightTrigger, ref best); }
                else if (d == 1) Take(g.dpad.right, ref best);
                else if (d == 2) Take(g.dpad.down, ref best);
                else if (d == 3) Take(g.dpad.left, ref best);
                if (d >= 0) TakeStick(s_leftAt[d], ref best);
            }
            return best;
        }

        /// <summary>When the shift being made now was pressed: its key, LB / RB / R3, or the start of a right-stick flick (-1: unknown).</summary>
        public static double ShiftPressTime(int dimension)
        {
            double best = -1;
            if (dimension >= 0 && dimension < KeyBindings.DimensionKeys)
                for (int s = 0; s < KeyBindings.Slots; s++) Take(KeyBindings.BoundControl(KeyBindings.ShiftAction(dimension), s), ref best);
            var g = Gamepad.current;
            if (g != null)
            {
                Take(g.leftShoulder, ref best); Take(g.rightShoulder, ref best); Take(g.rightStickButton, ref best);
                if (best < 0) TakeStick(s_flickAt, ref best); // (a flick: dated from when it started)
            }
            return best;
        }
    }
}
