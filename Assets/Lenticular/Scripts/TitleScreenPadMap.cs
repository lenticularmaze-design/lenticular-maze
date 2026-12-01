using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Controls > CONTROLLER LAYOUT > MAP CONTROLLER (user's design, 2026-11-20): like the key mapping
    /// window, but one box per function (no alternate). Pick a box (A, or a click) and press any button,
    /// trigger, D-pad direction, left-stick direction or right-stick flick on the controller: that's
    /// now the function's control in play. RESET TO DEFAULTS and BACK as on the key window. The button
    /// that opens it shows only on the layout page of the controller in use; menus always keep the
    /// fixed layout (A select, B back), so mapping never locks you out of them. See PadMap.
    /// </summary>
    public partial class TitleScreen
    {
        bool _padMapWindow;
        PadAction? _padCapturing;

        /// <summary>Can the controller shown on the layout page be mapped (it's the one in use)?</summary>
        bool PadMappable => PadInput.UsingGamepad && PadInput.Pad != null && PadInput.Kind == _padLayoutKind;

        void OpenPadMap()
        {
            _padMapWindow = true;
            _padCapturing = null;
        }

        void ClosePadMap()
        {
            StopPadCapture();
            _padMapWindow = false;
        }

        void StartPadCapture(PadAction a)
        {
            StopPadCapture();
            _padCapturing = a;
            var kind = _padLayoutKind;
            PadInput.Capture(input =>
            {
                if (_padCapturing.HasValue) PadMap.Set(kind, _padCapturing.Value, input);
                _padCapturing = null;
            });
        }

        void StopPadCapture()
        {
            if (_padCapturing.HasValue) PadInput.CancelCapture();
            _padCapturing = null;
        }

        void DrawPadMapWindow()
        {
            // (The controller gave up waiting: the box goes back to what it was.)
            if (_padCapturing.HasValue && PadInput.CaptureLeft <= 0f) _padCapturing = null;

            int n = PadMap.Count;
            float rowH = Mathf.Clamp((UiScale.H - 330f) / n, 26f, 38f);
            float w = Mathf.Min(1000f, UiScale.W - 40f), h = 118f + n * rowH + 140f;
            var win = MpWindow(w, h);
            TextFit.Label(new Rect(win.x, win.y + 16f, win.width, 32f), Loc.F($"MAP CONTROLLER  ·  {Loc.T(PadKindNames[(int)_padLayoutKind])}"), _label);
            _seedInfo.normal.textColor = Grey;
            int oldInfo = _seedInfo.fontSize;
            _seedInfo.fontSize = 16;
            TextFit.Label(new Rect(win.x + 20f, win.y + 52f, win.width - 40f, 24f),
                Loc.T("Pick a box, then press a button, trigger, D-pad direction, left-stick direction or right-stick flick."), _seedInfo);

            float labelW = win.width * 0.55f, boxW = win.width - labelW - 70f;
            float lx = win.x + 30f, bx = lx + labelW + 10f;
            _colHeader.alignment = TextAnchor.MiddleLeft;
            TextFit.Label(new Rect(lx, win.y + 82f, labelW, 24f), Loc.T("IN PLAY"), _colHeader);
            TextFit.Label(new Rect(bx, win.y + 82f, boxW, 24f), Loc.T("CONTROL"), _colHeader);
            _colHeader.alignment = TextAnchor.MiddleCenter;

            int oldRow = _rowLabel.fontSize;
            _rowLabel.fontSize = rowH < 30f ? 15 : 17;
            _bindBox.fontSize = _bindBoxActive.fontSize = rowH < 30f ? 14 : 16;
            float y = win.y + 112f;
            for (int i = 0; i < n; i++)
            {
                var a = (PadAction)i;
                _rowLabel.normal.textColor = Color.white;
                TextFit.Label(new Rect(lx, y, labelW, rowH - 6f), Loc.T(PadActionLabel(a)), _rowLabel);
                var box = new Rect(bx, y, boxW, rowH - 6f);
                bool capturing = _padCapturing == a;
                string text = capturing ? Loc.F($"Press a control…  {Mathf.CeilToInt(PadInput.CaptureLeft)}") : PadMap.Name(PadMap.Get(_padLayoutKind, a), _padLayoutKind);
                if (string.IsNullOrEmpty(text)) text = "—";
                bool was = GUI.enabled;
                GUI.enabled = was && !_padCapturing.HasValue;
                if (PadNav.Button(box, text, capturing ? _bindBoxActive : _bindBox)) StartPadCapture(a);
                GUI.enabled = was;
                y += rowH;
            }
            _rowLabel.fontSize = oldRow;

            _seedInfo.fontSize = 15;
            TextFit.Label(new Rect(win.x + 20f, y + 6f, win.width - 40f, 44f),
                Loc.T("A control does one thing: mapping it here takes it off whatever had it.\n") +
                Loc.F($"The D-pad copies the left stick unless you map it. These are for play only: menus always use the D-pad / left stick, {PadInput.Name(PadControl.A, _padLayoutKind)} and {PadInput.Name(PadControl.B, _padLayoutKind)}."), _seedInfo);
            _seedInfo.fontSize = oldInfo;

            float bw = 260f, by = win.yMax - 80f;
            bool en = GUI.enabled;
            GUI.enabled = en && !_padCapturing.HasValue;
            if (PadNav.Button(new Rect(win.center.x - bw - 12f, by, bw, 60f), Loc.T("RESET TO DEFAULTS"), _midButton)) PadMap.ResetToDefaults(_padLayoutKind);
            if (PadNav.Button(new Rect(win.center.x + 12f, by, bw, 60f), Loc.T("BACK"), _bigButton)) ClosePadMap();
            GUI.enabled = en;
            SwallowOutside(win);
        }

        /// <summary>A function's name in the list (no colour names on the shifts: user's rule). In English: translated where it's drawn.</summary>
        static string PadActionLabel(PadAction a) => PadMap.Label(a);
    }
}
