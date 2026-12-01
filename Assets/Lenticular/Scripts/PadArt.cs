using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// The controller layout pictures (Controls > CONTROLLER LAYOUT): a clean one-line yellow line
    /// drawing of each controller (Xbox, PlayStation, Steam Deck), traced from reference line art
    /// (brand logos left out), with a thin leader line from each control to its label. Drawn once per
    /// controller into a texture; the labels' text and the face-button letters are drawn over it by
    /// the window. Also the right-stick diagram (how a flick picks a dimension).
    ///
    /// Shapes are written in each reference drawing's own pixel coordinates and mapped onto a
    /// 1400 × 650 canvas: the controller in the middle, labels in a column each side (and a row above
    /// and below for the controls in the middle).
    /// </summary>
    public static class PadArt
    {
        public const float CanvasW = 1400f, CanvasH = 650f;
        public const float LeftColumn = 390f, RightColumn = 1010f; // where the labels' text ends / starts
        const float Px = 1.5f;                                      // texture pixels per unit
        static readonly Vector2 C = new Vector2(700f, 335f);         // the controller's centre
        const float TopY = 42f, BottomY = 612f;                      // the label rows above and below it
        const float Line = 3f, Detail = 2.2f, Thin = 1.5f;           // stroke widths (units)

        public enum Side { Left, Right, Top, Bottom }
        /// <summary>A label: the control, its point on the drawing, which side the label sits, where its text ends (left / above-left) or starts.</summary>
        public struct Callout { public PadControl control; public Vector2 anchor; public Side side; public Vector2 label; public string text; }
        /// <summary>A letter drawn on a face button (Xbox and Steam Deck).</summary>
        public struct Letter { public string text; public Vector2 at; }

        public sealed class Art
        {
            public Texture2D tex;
            public List<Callout> callouts = new List<Callout>();
            public List<Letter> letters = new List<Letter>();
            public float leftColumn = LeftColumn, rightColumn = RightColumn;
            public float letterSize = 1f; // (relative size of the face letters)
        }

        static readonly Dictionary<PadKind, Art> s_cache = new Dictionary<PadKind, Art>();
        static Texture2D s_stick;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            foreach (var a in s_cache.Values) if (a.tex != null) UnityEngine.Object.Destroy(a.tex);
            s_cache.Clear();
            if (s_stick != null) UnityEngine.Object.Destroy(s_stick);
            s_stick = null;
        }

        /// <summary>
        /// What each control does (the fixed controller layout; see PadInput), in capitals: a control
        /// with more than one job lists them with "/", how or when in brackets after each
        /// ("NEW MAZE/ACTION (ARCADE)"). Moving around menus is in the note under the drawing.
        /// In English (it's kept with the drawing): the window translates it where it's drawn (Loc.T).
        /// </summary>
        public static string Action(PadControl c) => c switch
        {
            PadControl.LT => Loc.Mark("PEEK AT FULL MAP (HOLD)"),
            PadControl.LB => Loc.Mark("PREVIOUS DIMENSION"),
            PadControl.View => Loc.Mark("RESTART MAZE (HOLD 1 SECOND)"),
            PadControl.LeftStick => Loc.Mark("WALK/TURN/TURN AROUND"),
            PadControl.DPad => Loc.Mark("WALK/TURN/TURN AROUND"),
            PadControl.RT => Loc.Mark("WALK FORWARD (HOLD)"),
            PadControl.RB => Loc.Mark("NEXT DIMENSION"),
            PadControl.Menu => Loc.Mark("PAUSE"),
            PadControl.Y => Loc.Mark("FULL MAP"),
            PadControl.X => Loc.Mark("FIRST-PERSON VIEW"),
            PadControl.B => Loc.Mark("ZOOM (IN GAME)/BACK (MENUS)"),
            PadControl.A => Loc.Mark("NEW MAZE/ACTION (ARCADE)"),
            PadControl.RightStick => Loc.Mark("SHIFT DIMENSION (FLICK)"),
            _ => "",
        };

        public static Art Get(PadKind kind)
        {
            if (s_cache.TryGetValue(kind, out var art) && art.tex != null) return art;
            art = Build(kind);
            s_cache[kind] = art;
            return art;
        }

        // ---------------- The canvas ----------------

        sealed class Canvas
        {
            public readonly int w, h;
            public readonly float[] a;
            readonly float px;
            public Canvas(float width, float height, float px) { this.px = px; w = Mathf.RoundToInt(width * px); h = Mathf.RoundToInt(height * px); a = new float[w * h]; }

            /// <summary>Draw a shape's outline (width in units) within bounds (units).</summary>
            public void Stroke(Func<Vector2, float> sdf, Rect bounds, float width, float alpha = 1f)
            {
                int x0 = Mathf.Max(0, Mathf.FloorToInt((bounds.xMin - width) * px)), x1 = Mathf.Min(w - 1, Mathf.CeilToInt((bounds.xMax + width) * px));
                int y0 = Mathf.Max(0, Mathf.FloorToInt((bounds.yMin - width) * px)), y1 = Mathf.Min(h - 1, Mathf.CeilToInt((bounds.yMax + width) * px));
                float half = width * 0.5f;
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        var p = new Vector2((x + 0.5f) / px, (y + 0.5f) / px);
                        float d = Mathf.Abs(sdf(p)) - half;
                        float v = Mathf.Clamp01(0.5f - d * px) * alpha;
                        if (v <= 0f) continue;
                        int i = (h - 1 - y) * w + x;
                        if (v > a[i]) a[i] = v;
                    }
            }

            /// <summary>A straight line (round ends).</summary>
            public void Segment(Vector2 p, Vector2 q, float width, float alpha = 1f) =>
                Stroke(x => Seg(x, p, q, 0f), Rect.MinMaxRect(Mathf.Min(p.x, q.x), Mathf.Min(p.y, q.y), Mathf.Max(p.x, q.x), Mathf.Max(p.y, q.y)), width, alpha);

            public void Ring(Vector2 c, float r, float width, float alpha = 1f) =>
                Stroke(x => Circle(x, c, r), new Rect(c.x - r, c.y - r, 2f * r, 2f * r), width, alpha);

            public Texture2D ToTexture()
            {
                var gold = new Color(1f, 0.82f, 0.25f);
                var px = new Color[a.Length];
                for (int i = 0; i < px.Length; i++) px[i] = new Color(gold.r, gold.g, gold.b, a[i]);
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.HideAndDontSave };
                tex.SetPixels(px);
                tex.Apply(true, true);
                return tex;
            }
        }

        // ---------------- Drawing from a reference's coordinates ----------------

        /// <summary>Maps a reference drawing's pixels onto the canvas (its centre on the controller's centre, scaled by k).</summary>
        sealed class Ref
        {
            readonly Canvas cv; readonly Vector2 centre; readonly float k; readonly float mirrorX;
            public Ref(Canvas cv, Vector2 centre, float k) { this.cv = cv; this.centre = centre; this.k = k; mirrorX = centre.x * 2f; }
            public Vector2 P(float x, float y) => C + (new Vector2(x, y) - centre) * k;
            public Vector2 P(Vector2 v) => P(v.x, v.y);
            public float K => k;

            /// <summary>A smooth curve through the points (Catmull-Rom), or straight lines between them.</summary>
            public void Path(float[] xy, bool closed, bool smooth = true, float width = Line)
            {
                int n = xy.Length / 2;
                var pts = new Vector2[n];
                for (int i = 0; i < n; i++) pts[i] = P(xy[2 * i], xy[2 * i + 1]);
                int segs = closed ? n : n - 1;
                for (int i = 0; i < segs; i++)
                {
                    Vector2 p1 = pts[i], p2 = pts[(i + 1) % n];
                    if (!smooth) { cv.Segment(p1, p2, width); continue; }
                    Vector2 p0 = closed ? pts[(i - 1 + n) % n] : pts[Mathf.Max(0, i - 1)];
                    Vector2 p3 = closed ? pts[(i + 2) % n] : pts[Mathf.Min(n - 1, i + 2)];
                    int steps = Mathf.Clamp(Mathf.CeilToInt((p2 - p1).magnitude / 4f), 2, 24);
                    var prev = p1;
                    for (int s = 1; s <= steps; s++)
                    {
                        float t = s / (float)steps, t2 = t * t, t3 = t2 * t;
                        var q = 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
                        cv.Segment(prev, q, width);
                        prev = q;
                    }
                }
            }

            /// <summary>The same path mirrored left-right about the reference's centre.</summary>
            public void PathMirrored(float[] xy, bool closed, bool smooth = true, float width = Line)
            {
                var m = (float[])xy.Clone();
                for (int i = 0; i < m.Length; i += 2) m[i] = mirrorX - m[i];
                Path(m, closed, smooth, width);
            }

            public void Ring(float x, float y, float r, float width = Line) => cv.Ring(P(x, y), r * k, width);

            public void RoundRect(float cx, float cy, float hw, float hh, float r, float width = Line)
            {
                var c = P(cx, cy); var half = new Vector2(hw, hh) * k; float rr = r * k;
                cv.Stroke(p => Box(p, c, half, rr), new Rect(c - half, half * 2f), width);
            }

            public void Capsule(float ax, float ay, float bx, float by, float r, float width = Detail)
            {
                var a = P(ax, ay); var b = P(bx, by); float rr = r * k;
                cv.Stroke(p => Seg(p, a, b, rr), Rect.MinMaxRect(Mathf.Min(a.x, b.x) - rr, Mathf.Min(a.y, b.y) - rr, Mathf.Max(a.x, b.x) + rr, Mathf.Max(a.y, b.y) + rr), width);
            }

            /// <summary>A plus-shaped D-pad outline: arms half as wide as halfWidth, reaching reach from the centre.</summary>
            public void Cross(float cx, float cy, float halfWidth, float reach, float corner, float width = Line)
            {
                var c = P(cx, cy); float hw = halfWidth * k, re = reach * k, rr = corner * k;
                cv.Stroke(p => Mathf.Min(Box(p, c, new Vector2(hw, re), rr), Box(p, c, new Vector2(re, hw), rr)), new Rect(c.x - re, c.y - re, 2f * re, 2f * re), width);
            }
        }

        static Art Build(PadKind kind)
        {
            var cv = new Canvas(CanvasW, CanvasH, Px);
            var art = new Art();
            switch (kind)
            {
                case PadKind.PlayStation: PlayStation(cv, art); break;
                case PadKind.SteamDeck: SteamDeck(cv, art); break;
                default: Xbox(cv, art); break;
            }
            LayOutCallouts(cv, art);
            art.tex = cv.ToTexture();
            return art;
        }

        static void Add(Art art, Ref r, PadControl c, float x, float y, Side side) =>
            art.callouts.Add(new Callout { control = c, anchor = r.P(x, y), side = side });

        // ---------------- Xbox (traced from an Xbox One line drawing, 736 × 494) ----------------

        static void Xbox(Canvas cv, Art art)
        {
            var r = new Ref(cv, new Vector2(368f, 250f), 0.82f);
            // The shell: the left side down to the grip, the arch underneath, the right grip, up the right
            // side, over the right bumper, along the top plate and over the left bumper.
            r.Path(new[] {
                100f, 75f, 88f, 95f, 70f, 145f, 48f, 215f, 28f, 290f, 13f, 360f, 9f, 410f, 16f, 445f, 35f, 470f, 62f, 484f, 85f, 489f,
                105f, 479f, 130f, 452f, 165f, 413f, 200f, 380f, 225f, 366f, 255f, 364f, 368f, 364f, 481f, 364f, 511f, 366f, 536f, 380f,
                571f, 413f, 606f, 452f, 631f, 479f, 651f, 489f, 674f, 484f, 701f, 470f, 720f, 445f, 727f, 410f, 723f, 360f, 708f, 290f,
                688f, 215f, 666f, 145f, 648f, 95f, 636f, 75f, 626f, 60f, 614f, 45f, 580f, 28f, 545f, 13f, 515f, 6f, 492f, 9f, 472f, 20f,
                465f, 24f, 368f, 23f, 272f, 24f, 264f, 20f, 244f, 9f, 221f, 6f, 191f, 13f, 156f, 28f, 122f, 45f, 110f, 60f,
            }, closed: true);
            // The line under the bumpers, round the bottom of the top plate.
            r.Path(new[] { 100f, 75f, 140f, 58f, 190f, 42f, 220f, 36f, 240f, 39f, 255f, 56f, 278f, 84f, 298f, 108f, 315f, 115f, 368f, 115f,
                           421f, 115f, 438f, 108f, 458f, 84f, 481f, 56f, 496f, 39f, 516f, 36f, 546f, 42f, 596f, 58f, 636f, 75f }, closed: false);
            r.Path(new[] { 272f, 24f, 263f, 40f, 255f, 56f }, closed: false);
            r.Path(new[] { 465f, 24f, 473f, 40f, 481f, 56f }, closed: false);
            // Guide button (the logo left out), sticks, View / Menu, face buttons, D-pad.
            r.Ring(368f, 73f, 32f);
            foreach (float rr in new[] { 54f, 40f, 28f }) { r.Ring(186f, 151f, rr); r.Ring(464f, 262f, rr); }
            r.Ring(316f, 152f, 15f); r.Ring(421f, 152f, 15f);
            r.Ring(554f, 106f, 25f); r.Ring(505f, 152f, 25f); r.Ring(606f, 152f, 25f); r.Ring(554f, 200f, 25f);
            r.Ring(276f, 268f, 60f);
            r.Cross(276f, 268f, 18f, 51f, 8f);

            art.letters.Add(new Letter { text = "Y", at = r.P(554f, 106f) });
            art.letters.Add(new Letter { text = "X", at = r.P(505f, 152f) });
            art.letters.Add(new Letter { text = "B", at = r.P(606f, 152f) });
            art.letters.Add(new Letter { text = "A", at = r.P(554f, 200f) });
            art.letterSize = 1.25f;

            Add(art, r, PadControl.LT, 150f, 30f, Side.Left);
            Add(art, r, PadControl.LB, 200f, 41f, Side.Left);
            Add(art, r, PadControl.View, 316f, 152f, Side.Top);
            Add(art, r, PadControl.LeftStick, 186f, 151f, Side.Left);
            Add(art, r, PadControl.DPad, 276f, 268f, Side.Bottom);
            Add(art, r, PadControl.RT, 586f, 30f, Side.Right);
            Add(art, r, PadControl.RB, 536f, 41f, Side.Right);
            Add(art, r, PadControl.Menu, 421f, 152f, Side.Top);
            Add(art, r, PadControl.Y, 554f, 106f, Side.Right);
            Add(art, r, PadControl.X, 505f, 152f, Side.Right);
            Add(art, r, PadControl.B, 606f, 152f, Side.Right);
            Add(art, r, PadControl.A, 554f, 200f, Side.Right);
            Add(art, r, PadControl.RightStick, 464f, 262f, Side.Bottom);
        }

        // ---------------- PlayStation (traced from a DualSense line drawing, 736 × 531) ----------------

        static void PlayStation(Canvas cv, Art art)
        {
            var r = new Ref(cv, new Vector2(368f, 292f), 0.93f);
            // The shell, with L1 / R1 on top and the long grips.
            r.Path(new[] {
                112f, 112f, 122f, 107f, 124f, 95f, 150f, 83f, 185f, 78f, 207f, 80f, 211f, 92f, 240f, 88f, 300f, 82f, 368f, 80f, 436f, 82f,
                496f, 88f, 525f, 92f, 529f, 80f, 551f, 78f, 586f, 83f, 612f, 95f, 614f, 107f, 624f, 112f, 638f, 140f, 656f, 190f, 673f, 260f,
                684f, 330f, 689f, 400f, 684f, 450f, 670f, 482f, 651f, 497f, 636f, 500f, 602f, 506f, 596f, 480f, 581f, 430f, 561f, 385f,
                541f, 362f, 521f, 355f, 496f, 358f, 368f, 358f, 240f, 358f, 215f, 355f, 195f, 362f, 175f, 385f, 155f, 430f, 140f, 480f,
                134f, 506f, 100f, 500f, 85f, 497f, 66f, 482f, 52f, 450f, 47f, 400f, 52f, 330f, 63f, 260f, 80f, 190f, 98f, 140f,
            }, closed: true);
            r.Path(new[] { 124f, 107f, 211f, 92f }, closed: false, smooth: false, width: Detail);       // under L1
            r.Path(new[] { 525f, 92f, 612f, 107f }, closed: false, smooth: false, width: Detail);       // under R1
            // The touchpad and the edge round it.
            r.Path(new[] { 243f, 96f, 368f, 94f, 493f, 96f, 489f, 140f, 480f, 190f, 466f, 216f, 443f, 225f, 368f, 226f, 293f, 225f, 270f, 216f, 256f, 190f, 247f, 140f }, closed: true);
            r.Path(new[] { 226f, 96f, 236f, 150f, 248f, 205f, 262f, 226f, 295f, 234f, 368f, 235f, 441f, 234f, 474f, 226f, 488f, 205f, 500f, 150f, 510f, 96f }, closed: false);
            // The panel lines down the grips.
            var panel = new[] { 250f, 212f, 228f, 246f, 208f, 285f, 190f, 330f, 175f, 380f, 158f, 430f, 140f, 478f, 118f, 502f };
            r.Path(panel, closed: false, width: Detail);
            r.PathMirrored(panel, closed: false, width: Detail);
            // D-pad: four separate buttons pointing in, each with a little arrow.
            var dc = new Vector2(166f, 200f);
            var up = new[] { new Vector2(150f, 153f), new Vector2(155f, 147f), new Vector2(177f, 147f), new Vector2(182f, 153f), new Vector2(182f, 178f), new Vector2(166f, 192f), new Vector2(150f, 178f) };
            for (int q = 0; q < 4; q++)
            {
                var pts = new float[up.Length * 2];
                for (int i = 0; i < up.Length; i++) { var v = Rot90(up[i] - dc, q) + dc; pts[2 * i] = v.x; pts[2 * i + 1] = v.y; }
                r.Path(pts, closed: true, smooth: false, width: Detail);
                var tip = Rot90(new Vector2(0f, -40f), q) + dc;
                var b1 = Rot90(new Vector2(-5f, -32f), q) + dc; var b2 = Rot90(new Vector2(5f, -32f), q) + dc;
                r.Path(new[] { tip.x, tip.y, b2.x, b2.y, b1.x, b1.y }, closed: true, smooth: false, width: Thin);
            }
            // Face buttons with their symbols.
            r.Ring(572f, 153f, 22f); r.Ring(525f, 200f, 22f); r.Ring(619f, 200f, 22f); r.Ring(572f, 248f, 22f);
            r.Path(new[] { 572f, 142f, 583f, 162f, 561f, 162f }, closed: true, smooth: false, width: Detail);  // triangle
            r.Path(new[] { 515f, 190f, 535f, 190f, 535f, 210f, 515f, 210f }, closed: true, smooth: false, width: Detail); // square
            r.Ring(619f, 200f, 10f, Detail);                                                                   // circle
            r.Path(new[] { 563f, 239f, 581f, 257f }, closed: false, smooth: false, width: Detail);              // cross
            r.Path(new[] { 581f, 239f, 563f, 257f }, closed: false, smooth: false, width: Detail);
            // Create / Options, the sticks, the speaker, the PS button (the logo left out), the mute button.
            r.Capsule(216f, 120f, 220f, 140f, 8f);
            r.Capsule(520f, 120f, 516f, 140f, 8f);
            foreach (float rr in new[] { 41f, 35f, 25f }) { r.Ring(265f, 290f, rr, rr == 35f ? Detail : Line); r.Ring(471f, 290f, rr, rr == 35f ? Detail : Line); }
            foreach (float x in new[] { 344f, 357f, 370f, 383f, 396f }) r.Ring(x - 2f, 243f, 3f, Thin);
            foreach (float x in new[] { 350f, 363f, 376f, 389f }) r.Ring(x - 2f, 253f, 3f, Thin);
            r.Ring(368f, 286f, 12f, Detail);
            r.Capsule(356f, 323f, 380f, 323f, 6f);

            Add(art, r, PadControl.LT, 165f, 81f, Side.Left);
            Add(art, r, PadControl.LB, 172f, 100f, Side.Left);
            Add(art, r, PadControl.View, 218f, 130f, Side.Top);
            Add(art, r, PadControl.DPad, 166f, 200f, Side.Left);
            Add(art, r, PadControl.LeftStick, 265f, 290f, Side.Bottom);
            Add(art, r, PadControl.RT, 571f, 81f, Side.Right);
            Add(art, r, PadControl.RB, 564f, 100f, Side.Right);
            Add(art, r, PadControl.Menu, 518f, 130f, Side.Top);
            Add(art, r, PadControl.Y, 572f, 153f, Side.Right);
            Add(art, r, PadControl.X, 525f, 200f, Side.Right);
            Add(art, r, PadControl.B, 619f, 200f, Side.Right);
            Add(art, r, PadControl.A, 572f, 248f, Side.Right);
            Add(art, r, PadControl.RightStick, 471f, 290f, Side.Bottom);
        }

        // ---------------- Steam Deck (traced from a Steam Deck line drawing, 767 × 312) ----------------

        static void SteamDeck(Canvas cv, Art art)
        {
            var r = new Ref(cv, new Vector2(378f, 160f), 1.12f);
            art.leftColumn = 290f; art.rightColumn = 1110f;
            r.RoundRect(378f, 151f, 332f, 130f, 52f);                       // the body
            r.Path(new[] { 84f, 18f, 148f, 18f }, closed: false, width: Detail);   // L1 / R1 along the top edge
            r.Path(new[] { 608f, 18f, 672f, 18f }, closed: false, width: Detail);
            r.RoundRect(377f, 152f, 192f, 119f, 4f, Detail);                // the screen's bezel and the screen
            r.RoundRect(377f, 151f, 177f, 111f, 1f, Detail);
            var grip = new[] { 47f, 114f, 76f, 114f, 84f, 120f, 86f, 172f, 94f, 193f, 150f, 280f };
            r.Path(grip, closed: false, smooth: false, width: Detail);       // the grips' panel lines
            r.PathMirrored(grip, closed: false, smooth: false, width: Detail);
            r.Cross(87f, 57f, 10f, 25f, 4f, Detail);                          // D-pad
            r.Capsule(117f, 38f, 128f, 38f, 4.5f);                            // View / Menu
            r.Capsule(628f, 38f, 639f, 38f, 4.5f);
            foreach (var x in new[] { 150f, 612f })                           // sticks
            {
                r.Ring(x, 74f, 32f, Thin);
                r.Ring(x, 74f, 22f, Detail);
                r.Ring(x, 74f, 15f, Detail);
            }
            r.RoundRect(142f, 148f, 35f, 35f, 7f, Detail);                    // trackpads
            r.RoundRect(613f, 148f, 35f, 35f, 7f, Detail);
            r.Capsule(150f, 205f, 171f, 205f, 7f);                             // Steam / quick access
            r.Capsule(585f, 205f, 606f, 205f, 7f);
            foreach (var (y, xs) in new[] { (226f, new[] { 146f, 154f, 162f, 170f }), (233f, new[] { 150f, 158f, 166f, 174f }), (240f, new[] { 155f, 163f, 171f }) })
                foreach (var x in xs) { r.Capsule(x - 2.5f, y, x + 2.5f, y, 2.5f, Thin); r.Capsule(756f - x - 2.5f, y, 756f - x + 2.5f, y, 2.5f, Thin); }
            r.Ring(668f, 45f, 10f, Detail); r.Ring(649f, 64f, 10f, Detail); r.Ring(688f, 64f, 10f, Detail); r.Ring(668f, 83f, 10f, Detail);

            art.letters.Add(new Letter { text = "Y", at = r.P(668f, 45f) });
            art.letters.Add(new Letter { text = "X", at = r.P(649f, 64f) });
            art.letters.Add(new Letter { text = "B", at = r.P(688f, 64f) });
            art.letters.Add(new Letter { text = "A", at = r.P(668f, 83f) });
            art.letterSize = 0.8f;

            Add(art, r, PadControl.LT, 98f, 18f, Side.Left);
            Add(art, r, PadControl.LB, 135f, 18f, Side.Left);
            Add(art, r, PadControl.View, 122f, 38f, Side.Left);
            Add(art, r, PadControl.DPad, 87f, 57f, Side.Left);
            Add(art, r, PadControl.LeftStick, 150f, 74f, Side.Top);
            Add(art, r, PadControl.RT, 658f, 18f, Side.Right);
            Add(art, r, PadControl.RB, 621f, 18f, Side.Right);
            Add(art, r, PadControl.Menu, 634f, 38f, Side.Right);
            Add(art, r, PadControl.RightStick, 612f, 74f, Side.Top);
            Add(art, r, PadControl.Y, 668f, 45f, Side.Right);
            Add(art, r, PadControl.X, 649f, 64f, Side.Right);
            Add(art, r, PadControl.B, 688f, 64f, Side.Right);
            Add(art, r, PadControl.A, 668f, 83f, Side.Right);
        }

        static Vector2 Rot90(Vector2 v, int quarters)
        {
            for (int i = 0; i < quarters; i++) v = new Vector2(-v.y, v.x);
            return v;
        }

        // ---------------- Labels ----------------

        /// <summary>
        /// Place the labels: down each side column in the order of their controls (outer ones first
        /// on a level), and straight above or below for the top and bottom rows; then draw the leaders.
        /// </summary>
        static void LayOutCallouts(Canvas cv, Art art)
        {
            foreach (var sideName in new[] { Side.Left, Side.Right })
            {
                var sideList = new List<int>();
                for (int i = 0; i < art.callouts.Count; i++) if (art.callouts[i].side == sideName) sideList.Add(i);
                bool left = sideName == Side.Left;
                sideList.Sort((a, b) =>
                {
                    var pa = art.callouts[a].anchor; var pb = art.callouts[b].anchor;
                    if (Mathf.Abs(pa.y - pb.y) > 2f) return pa.y.CompareTo(pb.y);
                    return left ? pa.x.CompareTo(pb.x) : pb.x.CompareTo(pa.x);
                });
                const float top = 80f, bottom = 560f, gap = 50f;
                float y = top;
                var ys = new float[sideList.Count];
                for (int j = 0; j < sideList.Count; j++) { y = Mathf.Max(y, art.callouts[sideList[j]].anchor.y); ys[j] = y; y += gap; }
                float over = ys.Length > 0 ? ys[ys.Length - 1] - bottom : 0f;   // (too low: the column moves up)
                if (over > 0f) for (int j = 0; j < ys.Length; j++) ys[j] = Mathf.Max(top, ys[j] - over);
                for (int j = 0; j < sideList.Count; j++)
                {
                    var c = art.callouts[sideList[j]];
                    c.label = new Vector2(left ? art.leftColumn : art.rightColumn, ys[j]);
                    art.callouts[sideList[j]] = c;
                }
            }
            for (int i = 0; i < art.callouts.Count; i++)
            {
                var c = art.callouts[i];
                if (c.side == Side.Top) c.label = new Vector2(c.anchor.x, TopY);
                else if (c.side == Side.Bottom) c.label = new Vector2(c.anchor.x, BottomY);
                c.text = Action(c.control);
                art.callouts[i] = c;

                // The leader: a dot on the control, a line out to the label.
                var a = c.anchor;
                var end = c.side == Side.Left ? new Vector2(art.leftColumn + 14f, c.label.y)
                    : c.side == Side.Right ? new Vector2(art.rightColumn - 14f, c.label.y)
                    : new Vector2(a.x, c.side == Side.Top ? TopY + 18f : BottomY - 18f);
                cv.Segment(a, end, Thin, 0.75f);
                cv.Ring(a, 0f, 7f);
            }
        }

        // ---------------- The right-stick diagram ----------------

        public const float StickW = 600f;            // the diagram's square canvas (units)
        public const float StickBadgeRadius = 205f;  // how far out the dimension numbers sit

        /// <summary>
        /// How a right-stick flick picks a dimension: the stick seen from above, with an arrow out from
        /// its centre in each of the eight directions (the numbers, drawn by the window, sit at their tips
        /// in the map's keypad layout; the stick's click is 5, in the middle).
        /// </summary>
        public static Texture2D StickDiagram()
        {
            if (s_stick != null) return s_stick;
            var cv = new Canvas(StickW, StickW, Px);
            var c = new Vector2(StickW / 2f, StickW / 2f);
            cv.Ring(c, 140f, Line);                    // how far the stick moves
            cv.Ring(c, 44f, Line);                     // the stick, in the middle
            cv.Ring(c, 30f, Detail);
            for (int i = 0; i < 8; i++)
            {
                float ang = i * Mathf.PI / 4f;
                var d = new Vector2(Mathf.Cos(ang), -Mathf.Sin(ang));
                var from = c + d * 58f; var tip = c + d * (StickBadgeRadius - 46f);
                cv.Segment(from, tip, Line);
                var side = new Vector2(-d.y, d.x);
                cv.Segment(tip, tip - d * 18f + side * 11f, Line);
                cv.Segment(tip, tip - d * 18f - side * 11f, Line);
            }
            s_stick = cv.ToTexture();
            return s_stick;
        }

        /// <summary>Where each dimension's number sits on the diagram (units), keypad style: 8 up, 6 right, 5 in the middle...</summary>
        public static Vector2 StickBadge(int dimension)
        {
            int col = (dimension - 1) % 3 - 1, row = (dimension - 1) / 3 - 1; // (row 1 = top: 7 8 9, like a number pad)
            var c = new Vector2(StickW / 2f, StickW / 2f);
            if (col == 0 && row == 0) return c;
            var d = new Vector2(col, -row).normalized;
            return c + d * StickBadgeRadius;
        }

        // ---------------- Shapes (signed distances) ----------------

        static float Circle(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;

        static float Box(Vector2 p, Vector2 c, Vector2 half, float round)
        {
            var q = new Vector2(Mathf.Abs(p.x - c.x), Mathf.Abs(p.y - c.y)) - half + new Vector2(round, round);
            return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - round;
        }

        static float Seg(Vector2 p, Vector2 a, Vector2 b, float r)
        {
            var pa = p - a; var ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(1e-5f, Vector2.Dot(ba, ba)));
            return (pa - ba * h).magnitude - r;
        }
    }
}
