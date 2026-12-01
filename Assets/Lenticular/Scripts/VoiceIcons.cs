using System;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// The voice chat icons, drawn by code like the rest of the game's art: a speaker, the sound
    /// waves coming off it, a microphone, and the slash that crosses out a muted one. White on
    /// clear, so they can be tinted when drawn (GUI.color).
    /// </summary>
    public static class VoiceIcons
    {
        const int Size = 64;
        static Texture2D s_speaker, s_waves, s_mic, s_slash, s_flag, s_kick, s_block;

        // Domain reload is off in the editor: textures made in one Play session are gone in the next.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_speaker = s_waves = s_mic = s_slash = s_flag = s_kick = s_block = null;

        /// <summary>Private lobby host: kick a player (a cross).</summary>
        public static Texture2D Kick => s_kick != null ? s_kick : s_kick = Make(KickShape);
        /// <summary>Private lobby host: block a player from the lobby (a circle with a slash).</summary>
        public static Texture2D Block => s_block != null ? s_block : s_block = Make(BlockShape);

        static float KickShape(float u, float v) =>
            Mathf.Min(Segment(u, v, 0.24f, 0.24f, 0.76f, 0.76f, 0.06f), Segment(u, v, 0.76f, 0.24f, 0.24f, 0.76f, 0.06f));

        static float BlockShape(float u, float v)
        {
            float qx = u - 0.5f, qy = v - 0.5f;
            float ring = Mathf.Abs(Mathf.Sqrt(qx * qx + qy * qy) - 0.33f) - 0.055f;
            return Mathf.Min(ring, Segment(u, v, 0.27f, 0.27f, 0.73f, 0.73f, 0.055f));
        }

        /// <summary>The flag that reports a player.</summary>
        public static Texture2D Flag => s_flag != null ? s_flag : s_flag = Make(FlagShape);

        public static Texture2D Speaker => s_speaker != null ? s_speaker : s_speaker = Make(SpeakerShape);
        public static Texture2D Waves => s_waves != null ? s_waves : s_waves = Make(WavesShape);
        public static Texture2D Mic => s_mic != null ? s_mic : s_mic = Make(MicShape);
        public static Texture2D Slash => s_slash != null ? s_slash : s_slash = Make(SlashShape);

        /// <summary>A texture from a shape: its distance function over the unit square (y down), negative inside.</summary>
        static Texture2D Make(Func<float, float, float> distance)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "VoiceIcon" };
            var px = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float u = (x + 0.5f) / Size, v = 1f - (y + 0.5f) / Size;
                float a = Mathf.Clamp01(0.5f - distance(u, v) * Size); // one pixel of soft edge
                px[y * Size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        static float Box(float u, float v, float cx, float cy, float hx, float hy)
        {
            float dx = Mathf.Abs(u - cx) - hx, dy = Mathf.Abs(v - cy) - hy;
            float outside = new Vector2(Mathf.Max(dx, 0f), Mathf.Max(dy, 0f)).magnitude;
            return outside + Mathf.Min(Mathf.Max(dx, dy), 0f);
        }

        static float Segment(float u, float v, float ax, float ay, float bx, float by, float radius)
        {
            float px = u - ax, py = v - ay, bxa = bx - ax, bya = by - ay;
            float h = Mathf.Clamp01((px * bxa + py * bya) / (bxa * bxa + bya * bya));
            float dx = px - bxa * h, dy = py - bya * h;
            return Mathf.Sqrt(dx * dx + dy * dy) - radius;
        }

        /// <summary>The speaker: a small box (the magnet) with a cone opening to the right.</summary>
        static float SpeakerShape(float u, float v)
        {
            float box = Box(u, v, 0.19f, 0.5f, 0.085f, 0.125f);
            // Cone: from half-height 0.125 at u = 0.26 out to 0.33 at u = 0.49.
            const float x0 = 0.26f, x1 = 0.49f, h0 = 0.125f, h1 = 0.33f;
            float slope = (h1 - h0) / (x1 - x0);
            float side = (Mathf.Abs(v - 0.5f) - (h0 + (u - x0) * slope)) / Mathf.Sqrt(1f + slope * slope);
            float cone = Mathf.Max(Mathf.Max(x0 - u, u - x1), side);
            return Mathf.Min(box, cone);
        }

        /// <summary>Two arcs of sound to the speaker's right.</summary>
        static float WavesShape(float u, float v)
        {
            const float cx = 0.47f, cy = 0.5f, half = 0.0275f;
            float qx = u - cx, qy = v - cy, r = Mathf.Sqrt(qx * qx + qy * qy);
            // Only within 50 degrees of straight right.
            const float sin = 0.766f, cos = 0.643f;
            float wedge = Mathf.Max(-sin * qx + cos * qy, -sin * qx - cos * qy);
            float rings = Mathf.Min(Mathf.Abs(r - 0.22f), Mathf.Abs(r - 0.37f)) - half;
            return Mathf.Max(rings, wedge);
        }

        /// <summary>A microphone: the capsule, the cradle under it, and a stand.</summary>
        static float MicShape(float u, float v)
        {
            float capsule = Segment(u, v, 0.5f, 0.25f, 0.5f, 0.45f, 0.115f);
            float qx = u - 0.5f, qy = v - 0.45f;
            float cradle = Mathf.Max(Mathf.Abs(Mathf.Sqrt(qx * qx + qy * qy) - 0.215f) - 0.026f, 0.45f - v);
            float stem = Box(u, v, 0.5f, 0.725f, 0.027f, 0.065f);
            float foot = Box(u, v, 0.5f, 0.81f, 0.14f, 0.027f);
            return Mathf.Min(Mathf.Min(capsule, cradle), Mathf.Min(stem, foot));
        }

        /// <summary>Distance to one edge of a shape with straight sides (positive outside); inX, inY = any point inside the shape.</summary>
        static float Edge(float u, float v, float ax, float ay, float bx, float by, float inX, float inY)
        {
            float nx = by - ay, ny = ax - bx, len = Mathf.Sqrt(nx * nx + ny * ny);
            nx /= len; ny /= len;
            float d = (u - ax) * nx + (v - ay) * ny, inside = (inX - ax) * nx + (inY - ay) * ny;
            return inside > 0f ? -d : d;
        }

        /// <summary>A flag: a pole with a pennant flying to the right.</summary>
        static float FlagShape(float u, float v)
        {
            float pole = Box(u, v, 0.24f, 0.5f, 0.032f, 0.37f);
            const float ax = 0.27f, ay = 0.14f, bx = 0.86f, by = 0.33f, cx = 0.27f, cy = 0.52f;
            float mx = (ax + bx + cx) / 3f, my = (ay + by + cy) / 3f;
            float cloth = Mathf.Max(Edge(u, v, ax, ay, bx, by, mx, my), Mathf.Max(Edge(u, v, bx, by, cx, cy, mx, my), Edge(u, v, cx, cy, ax, ay, mx, my)));
            return Mathf.Min(pole, cloth);
        }

        /// <summary>The slash across a muted icon, top-left to bottom-right.</summary>
        static float SlashShape(float u, float v) => Segment(u, v, 0.14f, 0.14f, 0.86f, 0.86f, 0.045f);
    }
}
