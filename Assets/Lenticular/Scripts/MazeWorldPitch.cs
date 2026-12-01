using UnityEngine;

namespace Lenticular
{
    // ---------------- The Pitch: materials (cel-shaded) ----------------
    public partial class MazeWorld
    {
        public bool PitchStyle => MazeSkinIndex == 16;

        /// <summary>The Pitch's materials shared by every dimension (made once).</summary>
        sealed class PitchShared
        {
            public Material grass, line, net, goalNet, cord, post, board, seat, concrete, steel, roof, glass, light, screen, crowd, ball, ballBlack, ballSeam, dark, plaza, skinTone, bark, leaf;
            public Texture2D led;
        }

        PitchShared _pitch;

        void CreatePitchMaterials()
        {
            Material T(string name, Color c, bool outline = true, float spec = 0.3f, float rim = 0.25f) => PitchArt.Toon(name, c, litShader, outline, spec, rim);
            var p = new PitchShared();

            p.grass = T("PitchGrass", Color.white, false, 0f, 0f);
            p.grass.SetTexture("_BaseMap", PitchArt.Grass());
            p.grass.SetColor("_ShadeColor", new Color(0.72f, 0.8f, 0.78f));
            p.line = T("PitchLine", new Color(0.97f, 0.97f, 0.95f), false, 0f, 0f);
            p.line.SetColor("_ShadeColor", new Color(0.8f, 0.82f, 0.88f));

            var netTex = PitchArt.Net();
            p.net = T("PitchNet", Color.white, false, 0f, 0f);
            p.net.SetTexture("_BaseMap", netTex);
            p.net.SetTextureScale("_BaseMap", new Vector2(cellSize / 0.3f, 2.3f / 0.3f)); // a 30 cm mesh
            PitchArt.CutOut(p.net);
            p.goalNet = T("PitchGoalNet", Color.white, false, 0f, 0f);
            p.goalNet.SetTexture("_BaseMap", netTex);
            p.goalNet.SetTextureScale("_BaseMap", new Vector2(24f, 12f));
            PitchArt.CutOut(p.goalNet);
            p.cord = T("PitchCord", new Color(0.96f, 0.96f, 0.97f), false, 0f, 0f); // (the goals' net cords)

            p.post = T("PitchPost", new Color(0.97f, 0.97f, 0.98f), true, 0.45f, 0.3f);
            p.board = T("PitchBoard", new Color(0.12f, 0.13f, 0.17f), true, 0.3f, 0.2f);
            p.seat = T("PitchSeat", new Color(0.36f, 0.42f, 0.56f), false, 0.2f, 0.15f);
            p.concrete = T("PitchConcrete", new Color(0.76f, 0.75f, 0.73f), true, 0.1f, 0.15f);
            p.steel = T("PitchSteel", new Color(0.88f, 0.9f, 0.93f), true, 0.5f, 0.2f);
            p.roof = T("PitchRoof", new Color(0.95f, 0.96f, 0.98f), true, 0.2f, 0.15f);
            p.glass = T("PitchGlass", new Color(0.3f, 0.42f, 0.55f), true, 0.8f, 0.4f);
            p.light = T("PitchFloodlight", new Color(1f, 0.98f, 0.9f), false, 0f, 0f);
            PitchArt.Glow(p.light, new Color(1f, 0.96f, 0.85f) * 1.4f);
            p.screen = T("PitchScreen", Color.white, true, 0.2f, 0f);
            p.screen.SetTexture("_BaseMap", PitchArt.Scoreboard());
            PitchArt.Glow(p.screen, Color.white * 0.9f);
            // The crowd: toon-shaded like the rest, by the crowd shader (it moves each fan on their own).
            p.crowd = MazeGeometry.CrowdMaterial("PitchCrowd", MazeGeometry.ModernCrowdSwatches(), true, litShader);
            p.crowd.SetFloat("_RimStrength", 0.15f);
            // The balls: the Footballer's own ball (white hexagons, black pentagons, grey seams; the same colours as hers).
            p.ball = T("PitchBall", new Color(0.96f, 0.96f, 0.95f), true, 0.4f, 0.2f);
            p.ballBlack = T("PitchBallBlack", new Color(0.06f, 0.06f, 0.065f), true, 0.4f, 0.2f);
            p.ballSeam = T("PitchBallSeam", new Color(0.32f, 0.32f, 0.33f), false, 0.2f, 0.2f);
            p.dark = T("PitchDark", new Color(0.1f, 0.1f, 0.12f), true, 0.4f, 0.2f);
            p.plaza = T("PitchPlaza", new Color(0.7f, 0.69f, 0.66f), false, 0f, 0f);
            p.skinTone = T("PitchSkinTone", new Color(0.94f, 0.76f, 0.62f), true, 0.1f, 0.2f);
            p.bark = T("PitchBark", new Color(0.42f, 0.3f, 0.2f), true, 0.1f, 0.1f);
            p.leaf = T("PitchLeaf", new Color(0.3f, 0.6f, 0.26f), true, 0.05f, 0.25f);
            p.led = PitchArt.LedAds();
            _pitch = p;
        }

        /// <summary>One dimension's Pitch materials: its own coloured ones, and the shared rest.</summary>
        void AssignPitchSkin(MazeGeometry.Skin s, int i)
        {
            var p = _pitch;
            s.pitchColor = PitchArt.Toon($"U{i}_PitchColor", Color.white, litShader, true, 0.35f, 0.3f);
            s.pitchLed = PitchArt.Toon($"U{i}_PitchLed", Color.white, litShader, true, 0.1f, 0f);
            s.pitchLed.SetTexture("_BaseMap", p.led);
            s.pitchGrass = p.grass; s.pitchLine = p.line; s.pitchNet = p.net; s.pitchGoalNet = p.goalNet; s.pitchCord = p.cord; s.pitchPost = p.post;
            s.pitchBoard = p.board; s.pitchSeat = p.seat; s.pitchConcrete = p.concrete; s.pitchSteel = p.steel; s.pitchRoof = p.roof;
            s.pitchGlass = p.glass; s.pitchLight = p.light; s.pitchScreen = p.screen; s.pitchCrowd = p.crowd; s.pitchBall = p.ball; s.pitchBallBlack = p.ballBlack; s.pitchBallSeam = p.ballSeam;
            s.pitchDark = p.dark; s.pitchPlaza = p.plaza; s.pitchSkinTone = p.skinTone; s.pitchBark = p.bark; s.pitchLeaf = p.leaf;
        }

        /// <summary>The Pitch in this dimension's colour: flags, kits, cones and seats in it; the LED boards glow in it.</summary>
        static void ApplyPitchPalette(MazeGeometry.Skin s, Color color)
        {
            color.a = 1f;
            s.pitchColor.SetColor("_BaseColor", color);
            s.pitchLed.SetColor("_BaseColor", Color.Lerp(color, Color.white, 0.15f) * 0.75f);
            PitchArt.Glow(s.pitchLed, Color.Lerp(color, Color.white, 0.2f) * 0.85f);
        }
    }
}
