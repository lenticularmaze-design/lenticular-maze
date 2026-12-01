using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// The rank emblems, drawn in code (crisp at any size, no image files). One shape and metal per
    /// tier: Bronze medallion, Silver shield, Gold crowned shield, Platinum hexagon, Diamond cut gem,
    /// Prism a glowing rainbow prism. Each has a bevelled rim and, Bronze to Platinum, a "lens" eye
    /// in the middle. Chevrons along the bottom show the division: III one, II two, I three.
    /// Built once each on first use (256 x 256, mipmapped).
    /// </summary>
    public static class RankEmblems
    {
        const int Size = 256;
        static readonly Dictionary<int, Texture2D> s_cache = new Dictionary<int, Texture2D>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            foreach (var t in s_cache.Values) if (t != null) Object.Destroy(t);
            s_cache.Clear();
            if (s_fx != null) Object.Destroy(s_fx);
            s_fx = null;
        }

        /// <summary>The emblem for rank index r (0 = Bronze III ... RankCount-1 = Prism), still image.</summary>
        public static Texture2D Get(int rankIndex) => Get(rankIndex, false);

        /// <summary>alt = the Prism's second image (the one the lenticular flip shows).</summary>
        static Texture2D Get(int rankIndex, bool alt)
        {
            int key = rankIndex + (alt ? 1000 : 0);
            if (s_cache.TryGetValue(key, out var t) && t != null) return t;
            var (tier, division) = RankedRating.RankAt(rankIndex);
            t = Build(tier, division, alt);
            s_cache[key] = t;
            return t;
        }

        public static Texture2D ForRating(float rating) => Get(RankedRating.RankIndex(rating));

        // ---------------- Drawing in the UI (with animation) ----------------

        static Material s_fx;

        /// <summary>
        /// Draw an emblem in OnGUI, animated where its tier has an effect: Diamond ranks get a glint
        /// sweeping across every few seconds; Prism flips between its two images like a lenticular
        /// card. fixedTime >= 0 freezes the animation at that moment (for screenshots).
        /// </summary>
        public static void Draw(Rect r, int rankIndex, float fixedTime = -1f)
        {
            // Keep it square, centred in the rect.
            float s = Mathf.Min(r.width, r.height);
            var sq = new Rect(r.center.x - s / 2f, r.center.y - s / 2f, s, s);
            var (tier, _) = RankedRating.RankAt(rankIndex);
            bool animated = tier == RankTier.Diamond || tier == RankTier.Prism;
            if (!animated || !EnsureFx()) { GUI.DrawTexture(sq, Get(rankIndex), ScaleMode.ScaleToFit); return; }
            if (Event.current.type != EventType.Repaint) return;
            s_fx.SetFloat("_Mode", tier == RankTier.Prism ? 2f : 1f);
            s_fx.SetFloat("_FixedTime", fixedTime);
            if (tier == RankTier.Prism) s_fx.SetTexture("_AltTex", Get(rankIndex, true));
            Graphics.DrawTexture(sq, Get(rankIndex), s_fx);
        }

        public static void DrawForRating(Rect r, float rating) => Draw(r, RankedRating.RankIndex(rating));

        /// <summary>For screenshots outside the UI: the effect material set up for rank r at a fixed time (null if not animated).</summary>
        public static Material EffectFor(int rankIndex, float time)
        {
            var (tier, _) = RankedRating.RankAt(rankIndex);
            if ((tier != RankTier.Diamond && tier != RankTier.Prism) || !EnsureFx()) return null;
            s_fx.SetFloat("_Mode", tier == RankTier.Prism ? 2f : 1f);
            s_fx.SetFloat("_FixedTime", time);
            if (tier == RankTier.Prism) s_fx.SetTexture("_AltTex", Get(rankIndex, true));
            return s_fx;
        }

        static bool EnsureFx()
        {
            if (s_fx != null) return true;
            var shader = Resources.Load<Shader>("EmblemFX");
            if (shader == null || !shader.isSupported) return false;
            s_fx = new Material(shader) { name = "EmblemFX", hideFlags = HideFlags.DontSave };
            return true;
        }

        /// <summary>The tier's colour, for text next to an emblem.</summary>
        public static Color TextColour(RankTier tier) => tier == RankTier.Prism ? new Color(1f, 0.72f, 0.95f) : Metal(tier).light;

        // ---------------- Shapes ----------------

        static Vector2 V(float x, float y) => new Vector2(x, y);

        static Vector2[] Outline(RankTier tier)
        {
            switch (tier)
            {
                case RankTier.Bronze: return Circle(0.82f, 64);
                case RankTier.Silver: return Shield(0.74f, false);
                case RankTier.Gold: return Shield(0.74f, true);
                case RankTier.Platinum: return Circle(0.88f, 6, 90f);
                case RankTier.Diamond: return new[] { V(-0.47f, 0.70f), V(0.47f, 0.70f), V(0.9f, 0.28f), V(0f, -0.9f), V(-0.9f, 0.28f) };
                default: return new[] { V(0f, 0.86f), V(0.86f, -0.66f), V(-0.86f, -0.66f) }; // Prism
            }
        }

        static Vector2[] Circle(float r, int sides, float startDeg = 0f)
        {
            var v = new Vector2[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = (startDeg - 360f * i / sides) * Mathf.Deg2Rad; // clockwise
                v[i] = V(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
            }
            return v;
        }

        /// <summary>A heater shield (flat top, curved point below), optionally with a three-point crown on top.</summary>
        static Vector2[] Shield(float halfWidth, bool crown)
        {
            var pts = new List<Vector2>();
            float top = crown ? 0.56f : 0.78f;
            if (crown)
            {
                pts.Add(V(-halfWidth, top));
                pts.Add(V(-halfWidth + 0.06f, 0.92f));
                pts.Add(V(-0.36f, 0.70f));
                pts.Add(V(0f, 0.96f));
                pts.Add(V(0.36f, 0.70f));
                pts.Add(V(halfWidth - 0.06f, 0.92f));
                pts.Add(V(halfWidth, top));
            }
            else
            {
                pts.Add(V(-halfWidth, top));
                pts.Add(V(halfWidth, top));
            }
            // Right side down, then a curve to the point and back up the left side.
            var a = V(halfWidth, 0.05f); var ctrl = V(halfWidth, -0.55f); var b = V(0f, -0.9f);
            pts.Add(a);
            for (int i = 1; i <= 12; i++) { float t = i / 12f; pts.Add((1 - t) * (1 - t) * a + 2 * (1 - t) * t * ctrl + t * t * b); }
            for (int i = 11; i >= 1; i--) { float t = i / 12f; var q = (1 - t) * (1 - t) * a + 2 * (1 - t) * t * ctrl + t * t * b; pts.Add(V(-q.x, q.y)); }
            pts.Add(V(-halfWidth, 0.05f));
            return pts.ToArray();
        }

        /// <summary>Signed distance to a polygon (negative inside).</summary>
        static float PolySdf(Vector2 p, Vector2[] v)
        {
            float d = Vector2.Dot(p - v[0], p - v[0]);
            float s = 1f;
            for (int i = 0, j = v.Length - 1; i < v.Length; j = i, i++)
            {
                var e = v[j] - v[i];
                var w = p - v[i];
                var b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / Vector2.Dot(e, e));
                d = Mathf.Min(d, Vector2.Dot(b, b));
                bool c1 = p.y >= v[i].y, c2 = p.y < v[j].y, c3 = e.x * w.y > e.y * w.x;
                if ((c1 && c2 && c3) || (!c1 && !c2 && !c3)) s = -s;
            }
            return s * Mathf.Sqrt(d);
        }

        static float SegSdf(Vector2 p, Vector2 a, Vector2 b)
        {
            var pa = p - a; var ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
            return (pa - ba * h).magnitude;
        }

        // ---------------- Colours ----------------

        struct MetalSet { public Color dark, mid, light; }

        static MetalSet Metal(RankTier tier)
        {
            switch (tier)
            {
                case RankTier.Bronze: return M(0.36f, 0.19f, 0.09f, 0.78f, 0.47f, 0.24f, 1f, 0.78f, 0.55f);
                case RankTier.Silver: return M(0.36f, 0.38f, 0.44f, 0.74f, 0.77f, 0.84f, 0.97f, 0.98f, 1f);
                case RankTier.Gold: return M(0.48f, 0.30f, 0.04f, 0.98f, 0.76f, 0.22f, 1f, 0.96f, 0.68f);
                case RankTier.Platinum: return M(0.12f, 0.36f, 0.38f, 0.48f, 0.84f, 0.80f, 0.85f, 1f, 0.97f);
                case RankTier.Diamond: return M(0.10f, 0.22f, 0.55f, 0.40f, 0.68f, 1f, 0.86f, 0.95f, 1f);
                default: return PrismMetal(false);
            }
            MetalSet M(float a, float b, float c, float d, float e, float f, float g, float h, float i) =>
                new MetalSet { dark = new Color(a, b, c), mid = new Color(d, e, f), light = new Color(g, h, i) };
        }

        /// <summary>The Prism's two images: A magenta, B cyan.</summary>
        static MetalSet PrismMetal(bool alt) => alt
            ? new MetalSet { dark = new Color(0.02f, 0.16f, 0.36f), mid = new Color(0.16f, 0.82f, 1f), light = new Color(0.86f, 1f, 1f) }
            : new MetalSet { dark = new Color(0.30f, 0.03f, 0.30f), mid = new Color(0.98f, 0.24f, 0.74f), light = new Color(1f, 0.84f, 0.96f) };

        static readonly Color Ink = new Color(0.06f, 0.05f, 0.08f);

        static Color Over(Color under, Color over)
        {
            float a = over.a + under.a * (1f - over.a);
            if (a < 1e-5f) return Color.clear;
            var c = (over * over.a + under * under.a * (1f - over.a)) / a;
            c.a = a;
            return c;
        }

        static Color A(Color c, float a) { c.a = a; return c; }

        /// <summary>Anti-aliased coverage of "d &lt; 0" for a pixel of size px.</summary>
        static float Cover(float d, float px) => Mathf.Clamp01(0.5f - d / px);

        // ---------------- Drawing ----------------

        static Texture2D Build(RankTier tier, int division, bool alt = false)
        {
            var outline = Outline(tier);
            bool prism = tier == RankTier.Prism;
            var m = prism ? PrismMetal(alt) : Metal(tier);
            var pixels = new Color[Size * Size];
            float px = 2f / Size;
            var light = V(-0.55f, 0.83f).normalized; // light from the top left

            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                var p = V((x + 0.5f) / Size * 2f - 1f, (y + 0.5f) / Size * 2f - 1f);
                float d = PolySdf(p, outline);
                var c = Color.clear;

                // Prism: a strong glow around it in this image's colour.
                if (prism && d > 0f)
                {
                    float g = Mathf.Clamp01(1f - d / 0.2f);
                    c = A(Color.Lerp(m.mid, m.light, 0.3f), g * g * 0.85f);
                }

                // Dark outline, then the emblem itself.
                c = Over(c, A(Ink, Cover(d - 0.045f, px)));
                float inside = Cover(d, px);
                if (inside > 0f) c = Over(c, A(Face(tier, division, p, d, m, light, outline, alt), inside));
                pixels[y * Size + x] = c;
            }

            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, true)
            {
                name = $"Emblem_{RankedRating.Name(tier, division)}{(alt ? "_B" : "")}",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 2,
            };
            tex.SetPixels(pixels);
            tex.Apply(true, true);
            return tex;
        }

        static Color Face(RankTier tier, int division, Vector2 p, float d, MetalSet m, Vector2 light, Vector2[] outline, bool alt)
        {
            float depth = -d;
            bool prism = tier == RankTier.Prism;
            float rimW = prism ? 0.06f : 0.09f;
            float px = 2f / Size;

            // Bevelled rim: shaded by which way the edge faces (bright toward the light).
            if (depth < rimW)
            {
                const float h = 0.01f;
                var n = V(PolySdf(p + V(h, 0f), outline) - PolySdf(p - V(h, 0f), outline),
                          PolySdf(p + V(0f, h), outline) - PolySdf(p - V(0f, h), outline)).normalized;
                float shade = 0.72f + 0.5f * Vector2.Dot(n, light);
                var rim = Color.Lerp(m.mid, m.light, Mathf.Clamp01(shade - 0.5f)) * Mathf.Clamp(shade, 0.55f, 1.25f);
                rim.a = 1f;
                // A thin engraved line where the rim meets the face.
                float groove = Cover(Mathf.Abs(depth - rimW) - 0.008f, px);
                return Color.Lerp(rim, Ink, groove * 0.7f);
            }

            // The face: darker at the bottom, with a diagonal glint.
            float t = Mathf.Clamp01((p.y + 1f) * 0.5f);
            Color face;
            if (prism) face = PrismCrystal(p, m, t, px);
            else face = Color.Lerp(m.dark, m.mid, Mathf.SmoothStep(0f, 1f, t * 1.15f));
            float glint = Mathf.Clamp01(1f - Mathf.Abs(p.x + p.y * 0.7f - 0.15f) / 0.22f);
            face = Color.Lerp(face, m.light, glint * glint * (prism ? 0.18f : 0.28f));
            face.a = 1f;

            // Prism: image A shows the lens eye, image B a bright star (the lenticular flip swaps them).
            if (prism)
            {
                var gc = V(0f, -0.06f);
                if (!alt) face = LensEye(face, p, gc, m, px);
                else face = Star(face, p, gc, m, px);
                return face;
            }

            // Diamond: facet lines on the gem.
            if (tier == RankTier.Diamond)
            {
                float f = 99f;
                f = Mathf.Min(f, SegSdf(p, V(-0.9f, 0.28f), V(0.9f, 0.28f)));
                f = Mathf.Min(f, SegSdf(p, V(-0.47f, 0.70f), V(-0.22f, 0.28f)));
                f = Mathf.Min(f, SegSdf(p, V(0.47f, 0.70f), V(0.22f, 0.28f)));
                f = Mathf.Min(f, SegSdf(p, V(-0.22f, 0.28f), V(0f, 0.70f)));
                f = Mathf.Min(f, SegSdf(p, V(0.22f, 0.28f), V(0f, 0.70f)));
                // Below the girdle only the outer pavilion facets, leaving the middle clear for the chevrons.
                f = Mathf.Min(f, SegSdf(p, V(-0.55f, 0.28f), V(0f, -0.9f)));
                f = Mathf.Min(f, SegSdf(p, V(0.55f, 0.28f), V(0f, -0.9f)));
                face = Color.Lerp(face, m.light, Cover(f - 0.012f, px) * 0.8f);
            }

            // The lens eye (Bronze to Platinum): a lens outline with a dark iris and a bright pupil.
            if (tier <= RankTier.Platinum) face = LensEye(face, p, V(0f, 0.16f), m, px);

            // Division chevrons (III = 1, II = 2, I = 3), pointing up.
            if (division > 0)
            {
                int count = 4 - division;
                float startY = tier == RankTier.Diamond ? -0.12f : -0.30f;
                float w = tier == RankTier.Diamond ? 0.13f : 0.18f;
                for (int i = 0; i < count; i++)
                {
                    float cy = startY - i * 0.14f;
                    float s = Mathf.Min(SegSdf(p, V(-w, cy - 0.08f), V(0f, cy)), SegSdf(p, V(0f, cy), V(w, cy - 0.08f)));
                    face = Color.Lerp(face, Ink, Cover(s - 0.042f, px) * 0.9f);
                    face = Color.Lerp(face, m.light, Cover(s - 0.026f, px));
                }
            }
            return face;
        }

        /// <summary>The lens eye: a lens outline with a dark iris, a bright pupil and a catch-light.</summary>
        static Color LensEye(Color face, Vector2 p, Vector2 gc, MetalSet m, float px)
        {
            float lens = Mathf.Max((p - (gc + V(0f, 0.27f))).magnitude - 0.42f, (p - (gc - V(0f, 0.27f))).magnitude - 0.42f);
            float pupilD = (p - gc).magnitude - 0.085f;
            face = Color.Lerp(face, Ink, Cover(Mathf.Abs(lens) - 0.02f, px) * 0.85f);
            face = Color.Lerp(face, Color.Lerp(m.dark, Ink, 0.4f), Cover(lens + 0.022f, px));
            face = Color.Lerp(face, m.light, Cover(pupilD, px));
            return Color.Lerp(face, Color.white, Cover((p - (gc + V(-0.03f, 0.03f))).magnitude - 0.025f, px) * 0.9f);
        }

        /// <summary>A bright four-point star with a smaller diagonal one behind it, outlined in ink.</summary>
        static Color Star(Color face, Vector2 p, Vector2 gc, MetalSet m, float px)
        {
            var q = p - gc;
            float Diamond(Vector2 v, float a, float b) => (Mathf.Abs(v.x) / a + Mathf.Abs(v.y) / b - 1f) * Mathf.Min(a, b);
            var r = V((q.x + q.y) * 0.7071f, (q.y - q.x) * 0.7071f);
            float big = Mathf.Min(Diamond(q, 0.07f, 0.36f), Diamond(q, 0.36f, 0.07f));
            float small = Mathf.Min(Diamond(r, 0.05f, 0.2f), Diamond(r, 0.2f, 0.05f));
            float star = Mathf.Min(big, small);
            face = Color.Lerp(face, Ink, Cover(star - 0.02f, px) * 0.85f);
            face = Color.Lerp(face, m.light, Cover(star, px));
            return Color.Lerp(face, Color.white, Cover(q.magnitude - 0.06f, px));
        }

        /// <summary>
        /// The Prism's crystal: three facets meeting at the centre, each lit differently, with light
        /// edges between them, in this image's colours.
        /// </summary>
        static Color PrismCrystal(Vector2 p, MetalSet m, float t, float px)
        {
            var top = V(0f, 0.86f); var right = V(0.86f, -0.66f); var left = V(-0.86f, -0.66f);
            var centre = V(0f, -0.153f);
            float ang = Mathf.Atan2(p.y - centre.y, p.x - centre.x) * Mathf.Rad2Deg;
            // Left facet (between the top and left corners) faces the light; the bottom one is darkest.
            float shade = ang >= 90f || ang < -150f ? 1f : ang >= -30f ? 0.72f : 0.5f;
            var face = Color.Lerp(m.dark, m.mid, 0.3f + 0.7f * shade) * Mathf.Lerp(0.85f, 1.12f, t);
            float edges = Mathf.Min(SegSdf(p, centre, top), Mathf.Min(SegSdf(p, centre, right), SegSdf(p, centre, left)));
            return Color.Lerp(face, m.light, Cover(edges - 0.014f, px) * 0.75f);
        }
    }
}
