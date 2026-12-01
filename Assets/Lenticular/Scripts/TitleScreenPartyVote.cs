using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Party Night's vote between rounds (user's design, 2026-11-20): under the round's results, two
    /// buttons with the modes put up for the next round (click one to vote, the other to change your
    /// vote) and, to their right, a ring counting down the 30 seconds: the seconds in the middle, the
    /// ring full at the start and shrinking away to nothing at zero. The ring cycles through your
    /// palette's colours, each change sweeping round it as a lenticular shift (thin interleaved strips
    /// of the old and new colour, like the game's dimension flip).
    /// </summary>
    public partial class TitleScreen
    {
        GUIStyle _voteButton, _voteChosen, _voteNumber;
        Material _voteRingMat;

        /// <summary>Under a Party Night round's results: the vote for the next round, while it's open.</summary>
        void DrawPartyVote(Rect panel)
        {
            var s = Session;
            if (s == null || !s.PartyVoteOpen) return;
            var v = s.PartyVote;
            if (_voteButton == null)
            {
                _voteButton = new GUIStyle(_bigButton) { fontSize = 22 };
                _voteChosen = UiLook.Selected(new GUIStyle(_bigButton) { fontSize = 22 });
                _voteNumber = new GUIStyle(_label) { fontSize = 34, alignment = TextAnchor.MiddleCenter };
            }

            const float h = 150f, ring = 112f;
            float w = Mathf.Max(panel.width, 760f);
            var strip = new Rect(panel.center.x - w / 2f, panel.yMax + 18f, w, h);
            if (strip.yMax > UiScale.H - 12f) strip.y = Mathf.Max(12f, panel.y - h - 18f); // (no room under it: above)
            UiLook.Panel(strip, new Color(0.08f, 0.03f, 0.08f, 0.97f));

            int oldSize = _seedInfo.fontSize;
            _seedInfo.fontSize = 18;
            _seedInfo.normal.textColor = PartyPink;
            TextFit.Label(new Rect(strip.x + 20f, strip.y + 10f, strip.width - ring - 60f, 26f),
                Loc.F($"VOTE FOR ROUND {v.round} OF {MatchSettings.PartyRounds}  ·  click to vote, click the other to change it"), _seedInfo);

            // The two modes.
            float left = strip.x + 24f, right = strip.xMax - ring - 40f;
            float gap = 16f, bw = (right - left - gap) / 2f, by = strip.y + 44f;
            int mine = s.MyPartyVote;
            var (na, nb) = s.PartyVoteCounts();
            bool open = s.PartyVoteLeft > 0f;
            for (int k = 0; k < 2; k++)
            {
                var r = new Rect(left + k * (bw + gap), by, bw, 64f);
                var mode = k == 0 ? v.a : v.b;
                bool chosen = mine == k;
                bool was = GUI.enabled;
                GUI.enabled = was && open;
                if (PadNav.Button(r, Loc.Upper(Loc.T(MatchSettings.ArcadeName(mode))), chosen ? _voteChosen : _voteButton)) s.CastPartyVote(k);
                GUI.enabled = was;
                int n = k == 0 ? na : nb;
                _seedInfo.fontSize = 15;
                _seedInfo.normal.textColor = chosen ? Gold : Grey;
                TextFit.Label(new Rect(r.x, r.yMax + 6f, r.width, 22f),
                    chosen ? (n == 1 ? Loc.T("YOUR VOTE  ·  1 vote") : Loc.F($"YOUR VOTE  ·  {n} votes")) : (n == 1 ? Loc.T("1 vote") : Loc.F($"{n} votes")), _seedInfo);
            }
            _seedInfo.fontSize = oldSize;

            // The countdown ring, to their right.
            var c = new Vector2(strip.xMax - 24f - ring / 2f, strip.center.y);
            float leftSec = s.PartyVoteLeft;
            if (Event.current.type == EventType.Repaint) DrawVoteRing(c, ring / 2f - 8f, 12f, leftSec / MultiplayerSession.PartyNextRoundSeconds);
            _voteNumber.normal.textColor = Color.white;
            TextFit.Label(new Rect(c.x - 40f, c.y - 24f, 80f, 48f), Mathf.CeilToInt(leftSec).ToString(), _voteNumber);
        }

        // ---------------- The ring ----------------

        /// <summary>Seconds each palette colour holds before the next one sweeps round the ring.</summary>
        const float VoteRingColourSeconds = 1.6f;
        /// <summary>How long (a share of the circle) the lenticular band of the sweep is.</summary>
        const float VoteRingBand = 0.22f;

        void DrawVoteRing(Vector2 centre, float radius, float thick, float remaining)
        {
            remaining = Mathf.Clamp01(remaining);
            if (remaining <= 0f) return;
            var colours = Palettes.All[Mathf.Clamp(world.PaletteIndex, 0, Palettes.All.Length - 1)].colors;
            if (colours == null || colours.Length == 0) colours = new[] { PartyPink };
            if (_voteRingMat == null)
            {
                var sh = Shader.Find("UI/Default");
                if (sh == null) return;
                _voteRingMat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            }

            // Which colour is showing, which is sweeping in, and how far round the sweep has got (0..1+band).
            float t = Time.unscaledTime / VoteRingColourSeconds;
            int k = Mathf.FloorToInt(t);
            Color from = colours[((k % colours.Length) + colours.Length) % colours.Length];
            Color to = colours[(((k + 1) % colours.Length) + colours.Length) % colours.Length];
            float sweep = (t - k) * (1f + VoteRingBand); // (the band's tail leaves the circle just as the next colour starts)

            _voteRingMat.SetPass(0);
            GL.PushMatrix();
            GL.LoadPixelMatrix(0f, Screen.width, Screen.height, 0f);
            GL.MultMatrix(GUI.matrix);
            GL.Begin(GL.QUADS);
            float ri = radius - thick / 2f, ro = radius + thick / 2f;
            // A faint track for the whole circle (where the time's gone).
            RingQuads(centre, ri, ro, 0f, 1f, 96, _ => new Color(1f, 1f, 1f, 0.08f));
            // The time left: from the top, clockwise, shrinking back towards the top.
            const int Slices = 120; // (each slice is one strip of the lenticular band)
            int n = Mathf.Max(1, Mathf.CeilToInt(Slices * remaining));
            for (int i = 0; i < n; i++)
            {
                float a0 = remaining * i / n, a1 = remaining * (i + 1) / n;
                float mid = (a0 + a1) / 2f;
                // Behind the sweep: the new colour; ahead of it: the old; inside the band, interleaved strips.
                float into = (sweep - mid) / VoteRingBand; // 1+ fully new, 0- fully old
                if (into >= 1f) { RingQuads(centre, ri, ro, a0, a1, 1, _ => to); continue; }
                if (into <= 0f) { RingQuads(centre, ri, ro, a0, a1, 1, _ => from); continue; }
                // Lenticular strip: part of each slice already shows the new colour (more as the band
                // passes), with a bright lens edge between them.
                float split = Mathf.Lerp(a0, a1, into);
                RingQuads(centre, ri, ro, a0, split, 1, _ => to);
                RingQuads(centre, ri, ro, split, a1, 1, _ => from);
                var shine = Color.Lerp(to, Color.white, 0.55f);
                RingQuads(centre, ri, ro, Mathf.Max(a0, split - 0.0012f), Mathf.Min(a1, split + 0.0012f), 1, _ => shine);
            }
            // A soft glow outside the ring in the colour coming in.
            RingQuads(centre, ro, ro + 6f, 0f, remaining, Mathf.Max(8, n / 2), _ => new Color(to.r, to.g, to.b, 0.22f), fadeOut: true);
            GL.End();
            GL.PopMatrix();
        }

        /// <summary>The ring between radius ri and ro from a0 to a1 (0..1 of the circle, clockwise from the top), in steps.</summary>
        static void RingQuads(Vector2 c, float ri, float ro, float a0, float a1, int steps, System.Func<float, Color> colourAt, bool fadeOut = false)
        {
            for (int i = 0; i < steps; i++)
            {
                float s0 = Mathf.Lerp(a0, a1, i / (float)steps), s1 = Mathf.Lerp(a0, a1, (i + 1) / (float)steps);
                Color k0 = colourAt(s0), k1 = colourAt(s1);
                Color o0 = fadeOut ? new Color(k0.r, k0.g, k0.b, 0f) : k0, o1 = fadeOut ? new Color(k1.r, k1.g, k1.b, 0f) : k1;
                Vector2 p(float r, float a) { float rad = (90f - a * 360f) * Mathf.Deg2Rad; return new Vector2(c.x + Mathf.Cos(rad) * r, c.y - Mathf.Sin(rad) * r); }
                var q0 = p(ri, s0); var q1 = p(ro, s0); var q2 = p(ro, s1); var q3 = p(ri, s1);
                GL.Color(k0); GL.Vertex3(q0.x, q0.y, 0f);
                GL.Color(o0); GL.Vertex3(q1.x, q1.y, 0f);
                GL.Color(o1); GL.Vertex3(q2.x, q2.y, 0f);
                GL.Color(k1); GL.Vertex3(q3.x, q3.y, 0f);
            }
        }
    }
}
