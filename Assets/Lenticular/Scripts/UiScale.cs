using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Scales every on-screen menu and HUD with the screen size (and the player's Interface scale
    /// setting). The interface is laid out for a 2560×1440 screen; each OnGUI starts with
    /// <see cref="Begin"/>, which scales the drawing so it fills any resolution the same way, and
    /// lays out in a virtual screen of <see cref="W"/> × <see cref="H"/> instead of Screen.width/height.
    /// Mouse positions in GUI events are converted automatically.
    /// </summary>
    public static class UiScale
    {
        const float ReferenceHeight = 1440f; // the screen the interface was designed on (2560×1440)
        const float MinVirtualWidth = 1920f; // narrow (4:3, 5:4) screens shrink a little more so wide panels still fit

        /// <summary>Screen pixels per interface unit.</summary>
        public static float Factor { get; private set; } = 1f;

        /// <summary>The virtual screen size the interface is laid out in.</summary>
        public static float W => Screen.width / Factor;
        public static float H => Screen.height / Factor;

        /// <summary>
        /// Rotate what is drawn next around a point given in interface units. (Unity's
        /// GUIUtility.RotateAroundPivot takes the point in screen pixels, so with the interface scaled
        /// anything rotated lands in the wrong place.) Put GUI.matrix back afterwards.
        /// </summary>
        public static void RotateAround(float degrees, Vector2 pivot) =>
            GUI.matrix = GUI.matrix * Matrix4x4.Translate(pivot) * Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, degrees)) * Matrix4x4.Translate(-pivot);

        /// <summary>Call first thing in every OnGUI.</summary>
        public static void Begin()
        {
            float auto = Mathf.Min(Screen.height / ReferenceHeight, Screen.width / MinVirtualWidth);
            Factor = Mathf.Max(0.4f, auto * GameSettings.HudScale / 100f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(Factor, Factor, 1f));
            PadNav.AfterMatrix(); // (a controller click being delivered lands in the right place)
            UiLook.Use();         // (the game's own typeface, buttons and panels: see UiLook)
        }

        /// <summary>
        /// A line thickness in interface units, never thinner than one screen pixel. Scaled down (e.g. a
        /// 1-unit line on a 1080p screen is 0.75 px), a thin line can miss every pixel and vanish.
        /// </summary>
        public static float Hair(float units) => Mathf.Max(units, 1f / Factor);

        /// <summary>A screen-pixel position (bottom-left origin, e.g. from WorldToScreenPoint) in interface units (top-left origin).</summary>
        public static Vector2 FromScreen(Vector3 screen) => new Vector2(screen.x / Factor, (Screen.height - screen.y) / Factor);
    }
}
