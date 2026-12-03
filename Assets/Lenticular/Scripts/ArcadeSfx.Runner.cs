using System;

namespace Lenticular
{
    /// <summary>
    /// The runners' own sounds (the owner's design, 2026-12-02), synthesised here like everything else: footsteps for
    /// the walkers, each kind of foot its own, and loops for the rest. RunnerSounds plays them.
    ///
    /// How they're made (reworked the same day after the owner found the first ones mechanical and one-dimensional):
    /// - An impact is a struck object (<see cref="Strike"/>): a tiny burst of noise, as bright as the thing is hard, rings
    ///   a set of resonances, each with its own pitch, length and level, slightly different left and right. That's how
    ///   a heel, a hoof or a steel track link really sounds, rather than one filtered click.
    /// - Surfaces are textures (<see cref="Grit"/>): many tiny impacts scattered in time (grit, grass blades, gravel).
    /// - Every step carries the runner's own movement under it (clothes, a cape, leather, mail, a costume), and
    ///   every version differs in timing, weight and brightness, so no two steps match.
    ///
    /// Levels (the loudest 0.4 s, in LUFS): the music sits at about -20 in play, so steps are set 4-10 dB under it
    /// and the loops 7-14 dB under it: heard without covering the music, or being covered by it.
    /// </summary>
    public static partial class ArcadeSfx
    {
        /// <summary>The kinds of footstep, each in <see cref="StepVariants"/> versions (GearShift is the race car's, not a step).</summary>
        public enum StepKind { Boot, Dress, Cowboy, Canvas, Sandal, Studs, Drag, Shuffle, Hoof, SoftShoe, Moon, Cape, GearShift }

        /// <summary>The runners' loops (they play while the runner moves, faded in and out).</summary>
        public enum RunnerLoop { Ghost, Wisp, Wings, Tracks, Digger, Boat, Engine, Drift, Skirt }

        public const int StepVariants = 6;

        /// <summary>Make one footstep (interleaved stereo at <see cref="SampleRate"/>).</summary>
        public static float[] RenderStep(StepKind kind, int variant)
        {
            var rng = new Rng(1000 + (int)kind * 97 + variant * 13);
            var b = new Buf(1.2);
            double lufs, wet = 0.12;
            switch (kind)
            {
                case StepKind.Boot: StepBoot(b, rng); lufs = -25; break;
                case StepKind.Dress: StepDress(b, rng, false); lufs = -29.5; break;
                case StepKind.Cape: StepDress(b, rng, true); lufs = -29; break;
                case StepKind.Cowboy: StepCowboy(b, rng); lufs = -25.5; break;
                case StepKind.Canvas: StepCanvas(b, rng, variant); lufs = -26.5; break;
                case StepKind.Sandal: StepSandal(b, rng); lufs = -26; break;
                case StepKind.Studs: StepGrass(b, rng); lufs = -31; wet = 0.05; break;   // (soft patters: well under the others)
                case StepKind.Drag: StepDrag(b, rng); lufs = -27; break;
                case StepKind.Shuffle: StepShuffle(b, rng); lufs = -30; break;
                case StepKind.Hoof: StepHoof(b, rng, variant); lufs = -24.5; wet = 0.06; break;
                case StepKind.SoftShoe: StepSoftShoe(b, rng); lufs = -28; break;
                case StepKind.GearShift: GearShift(b, rng); lufs = -25; wet = 0.08; break;
                default: StepMoon(b, rng); lufs = -28.5; break;
            }
            // Nothing under 55 Hz (the music's bass lives there; a step's weight is its knock, not its rumble), then a
            // small room: the maze's walls give it depth without a long tail.
            HighPass(b.l, 55); HighPass(b.r, 55);
            Space(b, wet, 0.36, 4400, 4, 0.5);
            return Finish(b, lufs, Ceiling);
        }

        /// <summary>Make one loop: interleaved stereo at <see cref="SampleRate"/> that runs on into itself with no seam.</summary>
        public static float[] RenderLoop(RunnerLoop loop)
        {
            switch (loop)
            {
                case RunnerLoop.Ghost: return Seamless(GhostLoop(6.0), 6.0, -31);
                case RunnerLoop.Wisp: return Seamless(WispLoop(4.0), 4.0, -33);
                case RunnerLoop.Wings: return Seamless(WingsLoop(2.0), 2.0, -29.5);
                case RunnerLoop.Tracks: return Seamless(TracksLoop(2.0, 7, 41, 1), 2.0, -27);
                case RunnerLoop.Digger: return Seamless(TracksLoop(2.0, 5, 33, 2), 2.0, -27);
                case RunnerLoop.Boat: return Seamless(BoatLoop(3.0), 3.0, -27.5);
                case RunnerLoop.Engine: return Seamless(EngineLoop(2.0), 2.0, -27);
                case RunnerLoop.Drift: return Seamless(DriftLoop(2.0), 2.0, -28);
                default: return Seamless(SkirtLoop(2.4), 2.4, -34);
            }
        }

        // ---------------- The building blocks ----------------

        /// <summary>
        /// A struck object: a burst of noise <paramref name="excite"/> seconds long, as bright as <paramref name="hardHz"/>
        /// (a hard heel is bright, a hoof on turf dull), rings resonances <paramref name="f"/> (Hz), each dying away over
        /// <paramref name="len"/> seconds at level <paramref name="g"/>. Left and right are tuned a hair apart and struck
        /// by their own noise, so the sound has width instead of sitting on a line.
        /// </summary>
        static void Strike(Buf b, double at, double[] f, double[] len, double[] g, double hardHz, double excite, double amp, double pan, Rng rng, double width = 1)
        {
            int start = (int)(at * Sr);
            if (start < 0 || start >= b.n) return;
            double longest = 0;
            foreach (var x in len) longest = Math.Max(longest, x);
            int n = Math.Min(b.n - start, (int)((excite * 6 + longest * 7) * Sr));
            Pan(pan, out double gl, out double gr);
            int m = f.Length;
            double a = 1 - Math.Exp(-TwoPi * Math.Min(hardHz, Sr * 0.45) / Sr);
            for (int ch = 0; ch < 2; ch++)
            {
                var c1 = new double[m]; var c2 = new double[m]; var gn = new double[m]; var y1 = new double[m]; var y2 = new double[m];
                for (int k = 0; k < m; k++)
                {
                    double ff = f[k] * (1 + width * 0.007 * (ch == 0 ? -1 : 1) * (0.4 + rng.Next()));
                    if (ff >= Sr * 0.45) continue;
                    double r = Math.Exp(-1 / (len[k] * Sr)), w = TwoPi * ff / Sr;
                    c1[k] = 2 * r * Math.Cos(w); c2[k] = -r * r;
                    gn[k] = g[k] * Math.Sin(w) * 8 * Math.Sqrt(0.01 / len[k]);   // (a ring is 1/sin w loud, and a short one gathers less: this levels them)
                }
                double lp1 = 0, lp2 = 0, side = ch == 0 ? gl : gr;
                var dst = ch == 0 ? b.l : b.r;
                for (int i = 0; i < n; i++)
                {
                    double t = i / Sr;
                    double env = t < 0.00012 ? t / 0.00012 : Math.Exp(-(t - 0.00012) / excite);
                    double e = env > 1e-5 ? rng.Bi() * env : 0;
                    lp1 += (e - lp1) * a; lp2 += (lp1 - lp2) * a;
                    double s = 0;
                    for (int k = 0; k < m; k++)
                    {
                        double y = c1[k] * y1[k] + c2[k] * y2[k] + lp2 * gn[k];
                        y2[k] = y1[k]; y1[k] = y;
                        s += y;
                    }
                    dst[start + i] += s * amp * side;
                }
            }
        }

        /// <summary>
        /// A texture: many tiny impacts (grit under a sole, grass blades, gravel, mail rings) scattered over
        /// <paramref name="len"/> seconds, <paramref name="perSecond"/> of them at the busiest, rising fast and thinning
        /// out; left and right have their own, so it fills the space between the speakers.
        /// </summary>
        static void Grit(Buf b, double at, double len, double perSecond, double hz, double q, double amp, double pan, Rng rng)
        {
            int start = (int)(at * Sr);
            if (start < 0 || start >= b.n) return;
            int n = (int)(len * Sr), total = Math.Min(b.n - start, n + (int)(0.03 * Sr));
            Pan(pan, out double gl, out double gr);
            var fl = new Svf(); fl.Set(hz * 0.94, q); var fr = new Svf(); fr.Set(hz * 1.06, q);
            double p = perSecond / Sr;
            for (int i = 0; i < total; i++)
            {
                double k = i / (double)n;
                double env = k >= 1 ? 0 : k < 0.12 ? k / 0.12 : Math.Pow(1 - (k - 0.12) / 0.88, 1.6);
                double il = rng.Next() < p * env ? (0.3 + 0.7 * rng.Next()) * (rng.Next() < 0.5 ? -1 : 1) : 0;
                double ir = rng.Next() < p * env ? (0.3 + 0.7 * rng.Next()) * (rng.Next() < 0.5 ? -1 : 1) : 0;
                b.l[start + i] += fl.Bp(il) * amp * gl * 8;
                b.r[start + i] += fr.Bp(ir) * amp * gr * 8;
            }
        }

        /// <summary>Filtered noise in a burst: <paramref name="attack"/> to its peak, then dying away (<paramref name="decay"/> s).</summary>
        static void Puff(Buf b, double at, double hz, double q, double attack, double decay, double amp, double pan, Rng rng, bool pink = true)
        {
            Pan(pan, out double gl, out double gr);
            var bpL = new Svf(); bpL.Set(hz * 0.97, q); var bpR = new Svf(); bpR.Set(hz * 1.03, q);
            var pl = new Pink(); var pr = new Pink();
            int start = (int)(at * Sr);
            if (start < 0 || start >= b.n) return;
            int n = Math.Min(b.n - start, (int)((attack + decay * 7) * Sr));
            for (int i = 0; i < n; i++)
            {
                double t = i / Sr;
                double env = (t < attack ? Smooth(t / attack) : Math.Exp(-(t - attack) / decay)) * amp;
                b.l[start + i] += bpL.Bp(pink ? pl.Next(rng) * 2.2 : rng.Bi()) * env * gl;
                b.r[start + i] += bpR.Bp(pink ? pr.Next(rng) * 2.2 : rng.Bi()) * env * gr;
            }
        }

        /// <summary>A scuff or a swish: noise that rises and falls over <paramref name="length"/> (a sole sliding, cloth moving).</summary>
        static void Scuff(Buf b, double at, double length, double hz, double q, double amp, double pan, Rng rng)
        {
            Pan(pan, out double gl, out double gr);
            var bpL = new Svf(); bpL.Set(hz * 0.95, q); var bpR = new Svf(); bpR.Set(hz * 1.05, q);
            var pl = new Pink(); var pr = new Pink();
            var wob = new Wander(rng, 30);
            int start = (int)(at * Sr), n = Math.Min(b.n - start, (int)(length * Sr));
            if (start < 0 || n <= 0) return;
            for (int i = 0; i < n; i++)
            {
                double k = i / (double)n;
                double env = Math.Sin(Math.PI * Math.Pow(k, 0.6)) * (0.75 + 0.25 * wob.Next()) * amp;
                b.l[start + i] += bpL.Bp(pl.Next(rng) * 2.2) * env * gl;
                b.r[start + i] += bpR.Bp(pr.Next(rng) * 2.2) * env * gr;
            }
        }

        static double Vary(Rng rng, double v, double by) => v * (1 + by * rng.Bi());
        static double[] Vary(Rng rng, double[] v, double by) { var o = new double[v.Length]; for (int i = 0; i < v.Length; i++) o[i] = Vary(rng, v[i], by); return o; }

        /// <summary>The instant of contact on a hard floor: a very short, bright tick (what makes a heel or a hoof sound hard).</summary>
        static void Contact(Buf b, double at, double hz, double amp, double pan, Rng rng) =>
            Puff(b, at, Vary(rng, hz, 0.12), 0.8, 0.00015, 0.0022, amp, pan, rng, false);

        /// <summary>The weight of a body landing: a short, deep thud (a soft, low strike).</summary>
        static void Weight(Buf b, double at, double hz, double amp, double pan, Rng rng, double softness = 1)
        {
            Strike(b, at, new[] { Vary(rng, hz, 0.06), Vary(rng, hz * 1.7, 0.06) }, new[] { 0.035 * softness, 0.022 * softness }, new[] { 1.0, 0.45 },
                700 / softness, 0.004 * softness, amp * 0.4, pan, rng, 0.5);
        }

        // ---------------- Footsteps ----------------

        /// <summary>The Knight: heavy boots on stone, and the armour answering each step (plates knocking, mail shivering).</summary>
        static void StepBoot(Buf b, Rng rng)
        {
            double p = 0.06 * rng.Bi(), hard = Vary(rng, 1, 0.2);
            Weight(b, 0.002, 95, 0.9, p, rng);
            Strike(b, 0.002, Vary(rng, new[] { 260.0, 540, 910, 1460, 2200 }, 0.05), new[] { 0.03, 0.02, 0.014, 0.01, 0.006 },
                new[] { 1.0, 0.8, 0.55, 0.35, 0.2 }, 3500 * hard, 0.0008, 0.9 * hard, p, rng);          // the boot's heel
            Contact(b, 0.002, 2600, 0.18 * hard, p, rng);
            double toe = Vary(rng, 0.06, 0.18);
            Strike(b, toe, Vary(rng, new[] { 300.0, 640, 1100 }, 0.05), new[] { 0.02, 0.013, 0.008 }, new[] { 1.0, 0.6, 0.3 }, 2500, 0.001, 0.45, p, rng);
            Grit(b, 0.003, 0.03, 1800, 3200, 1.2, 0.08, p, rng);                                         // grit under the sole
            // The armour: a plate knocks on a plate, and the mail shivers after it.
            Strike(b, Vary(rng, 0.014, 0.3), Vary(rng, new[] { 640.0, 1150, 1740, 2480, 3300 }, 0.04), new[] { 0.07, 0.055, 0.04, 0.03, 0.02 },
                new[] { 0.7, 1.0, 0.7, 0.45, 0.3 }, 6000, 0.0004, 0.14, p + 0.15, rng);
            Grit(b, 0.012, Vary(rng, 0.11, 0.2), 2600, 6500, 2.0, 0.05, p - 0.2, rng);
        }

        /// <summary>
        /// A soft footfall: filtered noise that swells over <paramref name="rise"/> and fades over <paramref name="fall"/>,
        /// with nothing ringing in it. (2026-12-02, the owner: the steps were harsh, metallic or wooden, too sharp a rise
        /// and fall. A struck resonance is exactly what wood and metal sound like; a foot meeting the ground is a soft,
        /// noisy push of air and give: this.)
        /// </summary>
        static void Pad(Buf b, double at, double hz, double rise, double fall, double amp, double pan, Rng rng, double q = 0.7) =>
            Puff(b, at, Vary(rng, hz, 0.08), q, rise, fall, amp, pan, rng);

        /// <summary>
        /// Dress shoes with rubber soles: the Suit (and, with a cape's whoosh, the Vampire). Third pass, 2026-12-02 (the
        /// owner: still loud, and not much like a footstep with a shoe on). What says "a shoe": a small, dry "tk" as the
        /// heel's edge meets the floor (a tiny burst of noise, over in a few milliseconds: no ring), the heel's soft
        /// body under it, the sole slapping down flat a moment later ("t-tup"), and the scuff of the sole's friction on
        /// the ground. Quieter than before.
        /// </summary>
        static void StepDress(Buf b, Rng rng, bool cape)
        {
            double p = 0.05 * rng.Bi(), firm = Vary(rng, 1, 0.15), dark = cape ? 0.9 : 1;
            Puff(b, 0.0, Vary(rng, 2100 * dark, 0.1), 0.9, 0.0005, 0.0035, 0.55 * firm, p, rng, false);   // the heel's edge: "tk"
            Pad(b, 0.0, 330 * dark, 0.003, 0.018, 0.5 * firm, p, rng, 0.9);                                 // the heel's body
            Pad(b, 0.0, 110, 0.004, 0.025, 0.3 * firm, p, rng);                                              // the weight
            Scuff(b, 0.004, Vary(rng, 0.05, 0.2), Vary(rng, 3000, 0.12), 0.6, 0.12, p, rng);                 // the sole's friction
            double sole = Vary(rng, 0.05, 0.2);
            Puff(b, sole, Vary(rng, 1600 * dark, 0.1), 0.9, 0.0007, 0.005, 0.3, p, rng, false);             // the sole slaps flat: "tup"
            Pad(b, sole, 420 * dark, 0.003, 0.016, 0.35, p, rng, 0.9);
            Grit(b, 0.003, Vary(rng, 0.04, 0.2), 1500, Vary(rng, 3600, 0.1), 1.2, 0.08, p, rng);            // a breath of grit under it
            if (cape) Scuff(b, 0.0, Vary(rng, 0.26, 0.15), Vary(rng, 650, 0.12), 0.55, 0.11, -p - 0.15, rng);   // the cape's whoosh
            else Scuff(b, 0.0, Vary(rng, 0.13, 0.15), Vary(rng, 1900, 0.12), 0.6, 0.02, -p, rng);               // the trousers' swish
        }

        /// <summary>
        /// The Cowboy: riding boots on the boardwalk, and spurs. Third pass, 2026-12-02 (the owner: cymbals, then a wind
        /// chime, then hollow metal tubes: they should go chink, chink, chink and not really resonate). Anything that
        /// rings, even briefly, is a bell or a tube; a chink is a tiny bright burst of metal knocking metal (keys, coins,
        /// a chain link), over in a few milliseconds, with only a hint of pitch. As the heel lands the spur chinks three
        /// times, quickly, each quieter: chink, chink, chink; each chink is two pieces knocking a hair apart. The boot is
        /// soft, with a little of the boardwalk's body.
        /// </summary>
        static void StepCowboy(Buf b, Rng rng)
        {
            double p = 0.05 * rng.Bi();
            Pad(b, 0.0, 110, 0.004, 0.035, 0.6, p, rng);                        // the weight
            Pad(b, 0.0, 300, 0.003, 0.03, 0.75, p, rng, 1.3);                   // the heel on the boards (a little of their body)
            Pad(b, 0.0, 900, 0.0025, 0.014, 0.25, p, rng);
            double toe = Vary(rng, 0.07, 0.2);
            Pad(b, toe, 340, 0.004, 0.022, 0.35, p, rng, 1.2);
            Pad(b, toe, 1000, 0.003, 0.01, 0.1, p, rng);
            double side = p + 0.2 * (rng.Next() < 0.5 ? -1 : 1);
            void Chink(double at, double amp)
            {
                double f = Vary(rng, 4300, 0.12);
                Puff(b, at, f, 3.5, 0.0003, 0.005, amp, side, rng, false);                         // the bright knock, a hint of pitch
                Puff(b, at, f * 1.55, 2.5, 0.0003, 0.0035, amp * 0.6, side, rng, false);
                Puff(b, at + Vary(rng, 0.005, 0.4), f * Vary(rng, 0.85, 0.05), 3.5, 0.0003, 0.004, amp * 0.55, side + 0.05, rng, false);   // the second piece
            }
            double t0 = Vary(rng, 0.01, 0.3), lvl = 1.3, gap = Vary(rng, 0.065, 0.1);
            for (int k = 0; k < 3; k++)
            {
                Chink(t0, lvl * Vary(rng, 1, 0.15));
                t0 += gap * Vary(rng, 1, 0.12);
                lvl *= 0.6;
            }
            Scuff(b, 0.02, Vary(rng, 0.09, 0.2), Vary(rng, 1100, 0.15), 2.5, 0.03, p, rng);   // leather creaking
        }

        /// <summary>The Inmate's canvas shoes: soft rubber, a muffled pat and a short brush (now and then a squeak), the jumpsuit moving.</summary>
        static void StepCanvas(Buf b, Rng rng, int variant)
        {
            double p = 0.05 * rng.Bi();
            Weight(b, 0.003, 105, 0.45, p, rng, 1.2);
            Strike(b, 0.003, Vary(rng, new[] { 210.0, 390, 690, 1100 }, 0.06), new[] { 0.018, 0.012, 0.008, 0.005 }, new[] { 1.0, 0.7, 0.4, 0.2 },
                1600, 0.0025, 0.8, p, rng);
            double toe = Vary(rng, 0.065, 0.2);
            Strike(b, toe, Vary(rng, new[] { 260.0, 480, 820 }, 0.06), new[] { 0.014, 0.009, 0.006 }, new[] { 1.0, 0.5, 0.25 }, 1400, 0.002, 0.4, p, rng);
            Scuff(b, toe - 0.02, Vary(rng, 0.07, 0.2), Vary(rng, 1900, 0.15), 0.8, 0.15, p, rng);
            Scuff(b, 0.0, Vary(rng, 0.15, 0.2), Vary(rng, 1500, 0.1), 0.6, 0.035, -p, rng);           // the jumpsuit
            if (variant == 4)
            {
                // A little rubber squeak.
                Pan(p, out double gl, out double gr);
                int s = (int)(0.04 * Sr), n = (int)(0.06 * Sr);
                double ph = 0;
                for (int i = 0; i < n && s + i < b.n; i++)
                {
                    double k = i / (double)n, f = 1900 + 500 * k;
                    ph += f / Sr;
                    double v = Math.Sin(TwoPi * ph) * Math.Sin(Math.PI * k) * 0.03 * (1 + 0.3 * Math.Sin(TwoPi * 60 * i / Sr));
                    b.l[s + i] += v * gl; b.r[s + i] += v * gr;
                }
            }
        }

        /// <summary>The Gladiator's sandals: a leather sole slapping up against the heel, a soft footfall, his leather kit creaking.</summary>
        static void StepSandal(Buf b, Rng rng)
        {
            double p = 0.05 * rng.Bi();
            Weight(b, 0.003, 100, 0.75, p, rng);
            Strike(b, 0.003, Vary(rng, new[] { 240.0, 470, 820 }, 0.06), new[] { 0.016, 0.011, 0.007 }, new[] { 1.0, 0.6, 0.3 }, 1800, 0.0018, 0.55, p, rng);
            double slap = Vary(rng, 0.02, 0.25);
            Strike(b, slap, Vary(rng, new[] { 700.0, 1250, 2100, 3100 }, 0.07), new[] { 0.009, 0.006, 0.004, 0.003 }, new[] { 1.0, 0.7, 0.4, 0.2 },
                5000, 0.0005, 0.65, p, rng);                                                   // the slap
            Strike(b, Vary(rng, 0.075, 0.15), Vary(rng, new[] { 280.0, 560 }, 0.06), new[] { 0.012, 0.008 }, new[] { 1.0, 0.5 }, 1500, 0.0015, 0.3, p, rng);
            Scuff(b, 0.01, Vary(rng, 0.1, 0.2), Vary(rng, 900, 0.15), 2.2, 0.03, -p, rng);    // leather creaks
        }

        /// <summary>
        /// The Footballer on grass: soft patters (2026-12-02, reworked twice: too loud, then too sharp). A light, rounded
        /// pat into springy turf, and the blades: a soft brush, a few of them ticking, hushed; nothing snaps or rings.
        /// </summary>
        static void StepGrass(Buf b, Rng rng)
        {
            double p = 0.05 * rng.Bi(), soft = Vary(rng, 1, 0.2);
            Pad(b, 0.0, 140, 0.007, 0.025, 1.2 * soft, p, rng);                  // the pat into the turf
            Pad(b, 0.0, 380, 0.006, 0.018, 0.75 * soft, p, rng);
            Scuff(b, 0.0, Vary(rng, 0.075, 0.2), Vary(rng, 2900, 0.12), 0.7, 0.3, p, rng);              // the blades brushing
            Grit(b, 0.004, Vary(rng, 0.06, 0.2), 900, Vary(rng, 3400, 0.12), 0.9, 0.22, p, rng);         // a few of them ticking
            Scuff(b, Vary(rng, 0.1, 0.15), Vary(rng, 0.05, 0.2), Vary(rng, 3600, 0.12), 0.7, 0.1, p - 0.1, rng);   // and brushing back
        }

        /// <summary>The zombie: a heavy, uneven footfall, the other foot dragged after it over grit, rags stirring.</summary>
        static void StepDrag(Buf b, Rng rng)
        {
            double p = 0.05 * rng.Bi();
            Weight(b, 0.004, 85, 0.9, p, rng, 1.2);
            Strike(b, 0.004, Vary(rng, new[] { 200.0, 380, 650 }, 0.07), new[] { 0.02, 0.013, 0.008 }, new[] { 1.0, 0.6, 0.3 }, 1500, 0.002, 0.6, p, rng);
            double drag = Vary(rng, 0.1, 0.2), len = Vary(rng, 0.32, 0.15);
            Scuff(b, drag, len, Vary(rng, 1300, 0.15), 0.7, 0.3, p - 0.1, rng);
            Grit(b, drag, len, 900, Vary(rng, 2600, 0.15), 1.1, 0.16, p - 0.1, rng);
            Scuff(b, 0.0, Vary(rng, 0.2, 0.2), Vary(rng, 1100, 0.1), 0.5, 0.03, -p, rng);
        }

        /// <summary>The alien: light, quick, shuffling feet (a soft brush and the faintest pat, never a thump).</summary>
        static void StepShuffle(Buf b, Rng rng)
        {
            double p = 0.05 * rng.Bi();
            Scuff(b, 0.0, Vary(rng, 0.11, 0.2), Vary(rng, 2600, 0.15), 0.75, 0.45, p, rng);
            Grit(b, 0.0, Vary(rng, 0.1, 0.2), 1400, Vary(rng, 3800, 0.12), 1.1, 0.1, p, rng);
            Strike(b, Vary(rng, 0.02, 0.3), Vary(rng, new[] { 380.0, 720 }, 0.06), new[] { 0.01, 0.007 }, new[] { 1.0, 0.5 }, 1800, 0.0015, 0.25, p, rng);
            Scuff(b, Vary(rng, 0.07, 0.2), Vary(rng, 0.06, 0.2), Vary(rng, 3400, 0.15), 0.8, 0.2, p, rng);
        }

        /// <summary>
        /// The Minotaur's hooves (2026-12-02, third pass: the owner liked the rhythm but not the material). A hoof is
        /// horn: thick, hard, dense keratin, like a very thick fingernail. It doesn't ring like wood or clink like metal;
        /// struck, it gives a dull, close "tok", a quick, muffled knock with a hint of the hollow cup's pitch, damped
        /// almost at once, over the heavy body landing on it. So: soft rounded swells (no instant edge), a short,
        /// broad knock for the horn, the cup's pitch only as a hint, heel then toe (the k-lop), a scrape of grit as it
        /// takes the weight. Left and right pitched apart: the clip-clop (even versions "clip", odd "clop").
        /// </summary>
        static void StepHoof(Buf b, Rng rng, int variant)
        {
            double p = 0.05 * rng.Bi(), hard = Vary(rng, 1, 0.12);
            double cup = Vary(rng, (variant & 1) == 0 ? 820 : 640, 0.04);   // the hoof's pitch: clip, or clop
            Pad(b, 0.0, 100, 0.004, 0.035, 0.35, p, rng);                        // the weight on it
            Pad(b, 0.0, cup * 0.92, 0.0015, 0.007, 1.3 * hard, p, rng, 2.2);   // the heel
            double toe = Vary(rng, 0.017, 0.2);
            Pad(b, toe, cup, 0.0012, 0.01, 2.8 * hard, p, rng, 2.6);           // the toe: the horn's knock, a hint of the cup
            Pad(b, toe, cup * 0.45, 0.002, 0.014, 1.2 * hard, p, rng, 1.2);    // its body
            Pad(b, toe, cup * 2.3, 0.001, 0.005, 0.8 * hard, p, rng, 1.2);    // the horn's hardness
            Scuff(b, toe + 0.004, Vary(rng, 0.04, 0.2), Vary(rng, 2600, 0.12), 1.2, 0.05, p, rng);   // a scrape as it takes the weight
            Grit(b, toe + 0.003, Vary(rng, 0.04, 0.2), 1000, Vary(rng, 3000, 0.12), 1.2, 0.04, p, rng);
        }

        /// <summary>A dragon dancer's soft cloth shoes: a light pat and a brush, with the costume's cloth flapping above (two dancers, each their own).</summary>
        static void StepSoftShoe(Buf b, Rng rng)
        {
            double p = 0.05 * rng.Bi();
            Weight(b, 0.003, 110, 0.35, p, rng, 1.3);
            Strike(b, 0.003, Vary(rng, new[] { 250.0, 450, 780 }, 0.07), new[] { 0.014, 0.009, 0.006 }, new[] { 1.0, 0.55, 0.25 }, 1300, 0.0025, 0.6, p, rng);
            Scuff(b, 0.012, Vary(rng, 0.05, 0.2), Vary(rng, 2200, 0.15), 0.8, 0.22, p, rng);
            Scuff(b, 0.0, Vary(rng, 0.16, 0.2), Vary(rng, 900, 0.12), 0.6, 0.06, -p - 0.2, rng);   // the costume's cloth
        }

        /// <summary>The astronaut landing a bound: both padded boots at once (a soft, deep thud) and the suit settling round him.</summary>
        static void StepMoon(Buf b, Rng rng)
        {
            double p = 0.04 * rng.Bi();
            Weight(b, 0.004, 72, 1.0, p, rng, 1.8);
            Strike(b, 0.004, Vary(rng, new[] { 150.0, 270, 460 }, 0.06), new[] { 0.03, 0.02, 0.012 }, new[] { 1.0, 0.5, 0.25 }, 600, 0.007, 0.6, p - 0.1, rng);
            Strike(b, 0.014, Vary(rng, new[] { 160.0, 290, 480 }, 0.06), new[] { 0.028, 0.018, 0.01 }, new[] { 1.0, 0.5, 0.25 }, 600, 0.007, 0.4, p + 0.1, rng);
            Scuff(b, 0.03, Vary(rng, 0.26, 0.15), Vary(rng, 1500, 0.15), 0.6, 0.2, p, rng);      // the suit's fabric
            Scuff(b, 0.05, Vary(rng, 0.18, 0.15), Vary(rng, 5200, 0.1), 0.9, 0.022, p, rng);     // a breath of the suit's air
        }

        /// <summary>
        /// The race car changing up a gear: the throttle lifts (an exhaust pop and a little crackle), and the gearbox
        /// clunks into the next gear. RunnerSounds drops the engine's revs and level with it.
        /// </summary>
        static void GearShift(Buf b, Rng rng)
        {
            double p = 0.05 * rng.Bi();
            Puff(b, 0.0, Vary(rng, 190, 0.1), 0.7, 0.003, 0.03, 0.55, p, rng);                    // the exhaust's pop as the throttle lifts
            Puff(b, 0.0, Vary(rng, 520, 0.1), 0.9, 0.002, 0.018, 0.25, p, rng);
            Grit(b, 0.015, Vary(rng, 0.09, 0.2), 700, Vary(rng, 1800, 0.12), 1.2, 0.12, p, rng); // crackle
            Strike(b, Vary(rng, 0.03, 0.2), Vary(rng, new[] { 620.0, 1180, 1900, 2700 }, 0.05), new[] { 0.035, 0.025, 0.016, 0.01 }, new[] { 0.8, 1.0, 0.6, 0.35 },
                4500, 0.0006, 0.35, p, rng);                                                      // the gearbox
            Weight(b, 0.03, 120, 0.35, p, rng);
        }

        // ---------------- Loops ----------------

        /// <summary>
        /// Make a loop seamless: rendered <paramref name="seconds"/> plus a tail, the tail is faded into the start, so
        /// the end runs straight on into the beginning. Then set to its loudness and held under the ceiling.
        /// </summary>
        static float[] Seamless(Buf b, double seconds, double lufs)
        {
            HighPass(b.l, 28); HighPass(b.r, 28);
            int n = (int)(seconds * Sr), xf = Math.Min(b.n - n, (int)(0.25 * Sr));
            var l = new double[n]; var r = new double[n];
            Array.Copy(b.l, l, n); Array.Copy(b.r, r, n);
            for (int i = 0; i < xf; i++)
            {
                double k = (i + 0.5) / xf, a = Math.Sin(0.5 * Math.PI * k), c = Math.Cos(0.5 * Math.PI * k);
                l[i] = l[i] * a + b.l[n + i] * c;
                r[i] = r[i] * a + b.r[n + i] * c;
            }
            double gain = Math.Pow(10, (lufs - Loudest(l, r, n)) / 20);
            double peak = 0;
            for (int i = 0; i < n; i++) { l[i] *= gain; r[i] *= gain; peak = Math.Max(peak, Math.Max(Math.Abs(l[i]), Math.Abs(r[i]))); }
            double over = peak > Ceiling ? Ceiling / peak : 1;   // (loops are steady: a plain trim is enough)
            var d = new float[n * 2];
            for (int i = 0; i < n; i++) { d[i * 2] = (float)(l[i] * over); d[i * 2 + 1] = (float)(r[i] * over); }
            return d;
        }

        /// <summary>A sine of whole cycles over the loop (so it lines up with itself at the seam).</summary>
        static double Cyc(double t, double seconds, int cycles, double offset = 0) => Math.Sin(TwoPi * cycles * t / seconds + offset);

        /// <summary>
        /// The ghost: a breath of wind through hollow places, with a far-off choir of soft voices in it (a few pure
        /// tones, each a pair a hair apart, swelling and fading slowly), all drifting gently.
        /// </summary>
        static Buf GhostLoop(double seconds)
        {
            var b = new Buf(seconds + 0.3);
            var rng = new Rng(401);
            var pl = new Pink(); var pr = new Pink();
            var v1 = new Svf(); var v2 = new Svf(); var v3 = new Svf(); var v4 = new Svf();
            var air = new Svf(); air.Set(3800, 0.7); var air2 = new Svf(); air2.Set(4400, 0.7);
            double[] voice = { 293.7, 349.2, 440.0, 523.3 };   // a soft minor colour
            double[] ph = new double[8];
            for (int i = 0; i < b.n; i++)
            {
                double t = i / Sr;
                // The wind: noise through two moving "vowel" bands, left and right a little different, with a breath of air on top.
                if ((i & 31) == 0)
                {
                    double m = 0.5 + 0.5 * Cyc(t, seconds, 1), m2 = 0.5 + 0.5 * Cyc(t, seconds, 2, 1.3);
                    v1.Set(380 + 260 * m, 5); v2.Set(820 + 380 * m2, 6);
                    v3.Set(420 + 220 * m2, 5); v4.Set(900 + 300 * m, 6);
                }
                double swell = 0.6 + 0.4 * Cyc(t, seconds, 3, 0.4);
                double nl = pl.Next(rng), nr = pr.Next(rng);
                double wl = (v1.Bp(nl) + 0.7 * v2.Bp(nl)) * swell + air.Bp(nl) * 0.18 * (0.5 + 0.5 * Cyc(t, seconds, 4));
                double wr = (v3.Bp(nr) + 0.7 * v4.Bp(nr)) * swell + air2.Bp(nr) * 0.18 * (0.5 + 0.5 * Cyc(t, seconds, 4, 2));
                // The voices.
                double cl = 0, cr = 0;
                for (int k = 0; k < voice.Length; k++)
                {
                    double vib = 1 + 0.004 * Math.Sin(TwoPi * (4.6 + k * 0.3) * t + k);
                    ph[2 * k] += voice[k] * vib / Sr;
                    ph[2 * k + 1] += voice[k] * 1.004 * vib / Sr;
                    double lvl = 0.5 + 0.5 * Cyc(t, seconds, 1 + (k % 3), k * 1.7);
                    lvl = lvl * lvl;
                    cl += Math.Sin(TwoPi * ph[2 * k]) * lvl;
                    cr += Math.Sin(TwoPi * ph[2 * k + 1]) * lvl;
                }
                b.l[i] = wl * 1.6 + cl * 0.05;
                b.r[i] = wr * 1.6 + cr * 0.05;
            }
            Space(b, 0.5, 1.6, 3600, 20, 1.2);
            return b;
        }

        /// <summary>The wisp: a soft airy hush with tiny bells sparkling in it here and there.</summary>
        static Buf WispLoop(double seconds)
        {
            var b = new Buf(seconds + 0.6);
            var rng = new Rng(433);
            var pl = new Pink(); var pr = new Pink();
            var hl = new Svf(); hl.Set(5200, 0.8); var hr = new Svf(); hr.Set(6100, 0.8);
            var ml = new Svf(); ml.Set(1600, 0.9); var mr = new Svf(); mr.Set(1800, 0.9);
            for (int i = 0; i < b.n; i++)
            {
                double t = i / Sr, s = 0.7 + 0.3 * Cyc(t, seconds, 2), s2 = 0.6 + 0.4 * Cyc(t, seconds, 3, 1);
                double nl = pl.Next(rng), nr = pr.Next(rng);
                b.l[i] += hl.Bp(nl) * 0.5 * s + ml.Bp(nl) * 0.12 * s2;
                b.r[i] += hr.Bp(nr) * 0.5 * s + mr.Bp(nr) * 0.12 * (1.2 - s2);
            }
            // Sparkles: little bells (a tone and its fifth, very quiet), anywhere across the loop.
            double[] notes = { 1760, 2093, 2349, 2637, 3136 };
            for (int k = 0; k < 22; k++)
            {
                double at = rng.Next() * seconds, f = notes[(int)(rng.Next() * notes.Length) % notes.Length];
                double pan = rng.Bi() * 0.7, a = 0.02 + 0.02 * rng.Next();
                Ring(b, at, f, a, 9, pan, 0.002);
                Ring(b, at, f * 1.5, a * 0.35, 14, pan, 0.002);
            }
            Space(b, 0.45, 1.4, 6000, 12, 1.0);
            return b;
        }

        /// <summary>
        /// The fairy's wings: soft whooshes, one per wing stroke (9 beats a second, the pace she flies at; slower
        /// hovering plays it lower), the lower wings a moment behind the upper, with a papery flutter on top.
        /// </summary>
        static Buf WingsLoop(double seconds)
        {
            const int beats = 18; // (9 a second over 2 s: a whole number, so the loop lines up)
            var b = new Buf(seconds + 0.3);
            var rng = new Rng(457);
            var pl = new Pink(); var pr = new Pink();
            var lo = new Svf(); var lo2 = new Svf(); var hi = new Svf(); hi.Set(4200, 1.1); var hi2 = new Svf(); hi2.Set(4700, 1.1);
            for (int i = 0; i < b.n; i++)
            {
                double t = i / Sr, beat = t * beats / seconds;
                double up = Math.Pow(0.5 - 0.5 * Math.Cos(TwoPi * beat), 2.2);              // the upper wings' stroke
                double low = Math.Pow(0.5 - 0.5 * Math.Cos(TwoPi * beat - 0.7), 2.2);       // the lower ones, a moment later
                if ((i & 15) == 0) { lo.Set(480 + 380 * up, 1.4); lo2.Set(560 + 380 * low, 1.4); }
                double nl = pl.Next(rng), nr = pr.Next(rng);
                double flutter = 0.6 + 0.4 * Math.Sin(TwoPi * beat * 4 + 1.1);
                b.l[i] = lo.Bp(nl) * (0.9 * up + 0.5 * low) + hi.Bp(nl) * 0.22 * up * flutter;
                b.r[i] = lo2.Bp(nr) * (0.5 * up + 0.9 * low) + hi2.Bp(nr) * 0.22 * low * flutter;
            }
            // The wings' edges: a fine papery crackle at the end of each stroke.
            for (int k = 0; k < beats; k++)
                Grit(b, (k + 0.42) * seconds / beats, 0.05, 2400, 6200, 1.3, 0.05, (k & 1) == 0 ? -0.3 : 0.3, rng);
            Space(b, 0.2, 0.45, 5000, 5, 0.55);
            return b;
        }

        /// <summary>
        /// Steel striking steel, thick and solid: a dense cluster of short, high-ish resonances (a solid block has many,
        /// close together, and they die fast: it clanks, where a hollow thing booms or pops at one low pitch, and a thin
        /// plate twangs on), struck hard, with the mass behind it as a dull, unpitched thud.
        /// </summary>
        static void Clank(Buf b, double at, double pitch, double amp, double pan, Rng rng, double thud = 0.5)
        {
            const int m = 11;
            var f = new double[m]; var len = new double[m]; var g = new double[m];
            for (int k = 0; k < m; k++)
            {
                double u = (k + 0.5 * rng.Next()) / m;
                f[k] = 750 * pitch * Math.Pow(5.2, u);            // (about 750 Hz to 3.9 kHz, spread unevenly)
                len[k] = 0.028 - 0.018 * u;                       // (the low ones last a little longer)
                g[k] = (1 - 0.55 * u) * (0.6 + 0.4 * rng.Next());
            }
            Strike(b, at, f, len, g, 9000, 0.0002, amp, pan, rng, 1.2);
            Contact(b, at, 3400 * pitch, amp * 0.25, pan, rng);
            if (thud > 0) Puff(b, at, Vary(rng, 95 * pitch, 0.1), 0.7, 0.003, 0.03, amp * thud, pan, rng);
        }

        /// <summary>
        /// Tracks (the tank; the excavator heavier and slower). Reworked 2026-12-02 (the owner: still poppy, as if
        /// they were hollow; they should sound heavy, solid metal tracks shifting and clacking together as they turn).
        /// Each link going over the sprocket: a solid steel clank with the weight under it, and its neighbours clacking
        /// against each other as the track bends round; between them the slack links chattering, metal grinding on
        /// metal at the road wheels, and the diesel's rumble under it all. Nothing in it rings low and alone (that was
        /// the hollow pop).
        /// </summary>
        static Buf TracksLoop(double seconds, int clunksPerSecond, double engineHz, int seed)
        {
            var b = new Buf(seconds + 0.4);
            var rng = new Rng(500 + seed);
            bool digger = seed == 2;
            double heavy = digger ? 0.84 : 1;
            int clunks = (int)Math.Round(clunksPerSecond * seconds);
            double gap = seconds / clunks;
            for (int k = 0; k < clunks; k++)
            {
                double at = (k + 0.04 * rng.Bi()) * gap;
                if (at < 0) at += seconds;
                double side = (k & 1) == 0 ? -0.3 : 0.3;    // (left track, right track)
                Clank(b, at, heavy * Vary(rng, 1, 0.04), Vary(rng, 0.9, 0.12), side, rng, 7);   // the link over the sprocket
                // Its neighbours clacking together as the track bends round.
                double t = at;
                int clacks = 2 + (int)(rng.Next() * 2);
                for (int j = 0; j < clacks; j++)
                {
                    t += Vary(rng, 0.022, 0.35);
                    Clank(b, t, heavy * Vary(rng, 1.12, 0.06), Vary(rng, 0.38, 0.3) * (1 - 0.2 * j), side * 0.8, rng, 0.15);
                }
                // The slack links chattering on along the top run (tiny steel ticks).
                for (int j = 0; j < 5; j++)
                    Clank(b, at + gap * (0.3 + 0.65 * rng.Next()), heavy * Vary(rng, 1.3, 0.1), Vary(rng, 0.08, 0.4), -side * 0.6, rng, 0);
            }
            // Metal grinding on metal at the road wheels: a faint, wavering pair of close tones in rough noise.
            {
                var ql = new Pink(); var qr = new Pink();
                var s1 = new Svf(); var s2 = new Svf(); var roughL = new Svf(); roughL.Set(1750 * heavy, 0.9); var roughR = new Svf(); roughR.Set(1900 * heavy, 0.9);
                var wob = new Wander(rng, 4);
                for (int i = 0; i < b.n; i++)
                {
                    double tt = i / Sr;
                    if ((i & 31) == 0) { double w = wob.Next(); s1.Set(2150 * heavy * (1 + 0.03 * w), 30); s2.Set(3050 * heavy * (1 - 0.02 * w), 30); }
                    double nl = ql.Next(rng), nr = qr.Next(rng);
                    double grind = 0.6 + 0.4 * (0.5 + 0.5 * Cyc(tt, seconds, 3, 0.7));
                    double v = (s1.Bp(nl + nr) * 0.5 + s2.Bp(nl - nr) * 0.3) * grind;
                    b.l[i] += v * 0.05 + roughL.Bp(nl) * 0.05 * grind;
                    b.r[i] += v * 0.045 + roughR.Bp(nr) * 0.05 * grind;
                }
            }
            // The road wheels' grind, and the diesel: firing pulses through the exhaust's resonances.
            var pl = new Pink(); var pr = new Pink();
            var gl = new Svf(); gl.Set(260, 0.8); var gr = new Svf(); gr.Set(300, 0.8);
            var e1 = new Svf(); e1.Set(engineHz * 2.1, 3); var e2 = new Svf(); e2.Set(engineHz * 5.3, 4); var eb = new Svf(); eb.Set(engineHz * 1.4, 0.8);
            var wan = new Wander(rng, 3);
            double ph = 0, amp = 1;
            for (int i = 0; i < b.n; i++)
            {
                double t = i / Sr;
                ph += engineHz * (1 + 0.01 * wan.Next()) / Sr;
                if (ph >= 1) { ph -= 1; amp = 1 + 0.15 * rng.Bi(); }
                double pulse = (Math.Exp(-ph * 10) - 0.1) * amp;
                double diesel = eb.Lp(pulse) * 0.5 + e1.Bp(pulse) * 0.35 + e2.Bp(pulse) * 0.12;
                double grind = 0.8 + 0.2 * Cyc(t, seconds, 6, 0.5);
                b.l[i] += diesel * 0.32 + gl.Bp(pl.Next(rng)) * 0.07 * grind;
                b.r[i] += diesel * 0.32 + gr.Bp(pr.Next(rng)) * 0.07 * grind;
            }
            Space(b, 0.14, 0.45, 3800, 5, 0.6);
            return b;
        }

        /// <summary>The race boat: an outboard motor's busy burble, the water rushing and slapping past the hull, spray hissing.</summary>
        static Buf BoatLoop(double seconds)
        {
            var b = new Buf(seconds + 0.4);
            var rng = new Rng(541);
            var pl = new Pink(); var pr = new Pink();
            var wl = new Svf(); wl.Set(900, 0.6); var wr = new Svf(); wr.Set(1050, 0.6);
            var m1 = new Svf(); m1.Set(380, 2.2); var m2 = new Svf(); m2.Set(1150, 3.5); var mb = new Svf(); mb.Set(170, 0.8);
            var wan = new Wander(rng, 2);
            const double fire = 64;   // the motor's firing rate
            double ph = 0;
            for (int i = 0; i < b.n; i++)
            {
                double t = i / Sr;
                ph += fire * (1 + 0.012 * wan.Next()) / Sr;
                double p = ph - Math.Floor(ph);
                double pulse = Math.Exp(-p * 6) - 0.16 + 0.15 * rng.Bi() * Math.Exp(-p * 12);
                double motor = mb.Lp(pulse) * 0.7 + m1.Bp(pulse) * 0.5 + m2.Bp(pulse) * 0.18;
                double surge = 0.7 + 0.3 * (0.5 + 0.5 * Cyc(t, seconds, 3)) * (0.5 + 0.5 * Cyc(t, seconds, 5, 1.1));
                b.l[i] += motor * 0.55 + wl.Bp(pl.Next(rng)) * 0.55 * surge;
                b.r[i] += motor * 0.55 + wr.Bp(pr.Next(rng)) * 0.55 * surge;
            }
            // Slaps of water on the hull, and the spray.
            for (int k = 0; k < 9; k++)
            {
                double at = rng.Next() * seconds, side = 0.5 * rng.Bi();
                Strike(b, at, Vary(rng, new[] { 240.0, 520, 900 }, 0.1), new[] { 0.03, 0.018, 0.01 }, new[] { 1.0, 0.5, 0.25 }, 900, 0.006, 0.3, side, rng);
                Grit(b, at + 0.01, Vary(rng, 0.25, 0.2), 3000, 5000, 0.8, 0.05, -side, rng);
            }
            Space(b, 0.12, 0.4, 5000, 6, 0.7);
            return b;
        }

        /// <summary>
        /// The race car: a high-revving V8 held at one pace (RunnerSounds sets its revs with the gears). Firing pulses,
        /// every cylinder a little different (the burble), ring the two exhausts' pipes, left and right; the intake roars
        /// in time with them; a faint gear whine rides on top.
        /// </summary>
        static Buf EngineLoop(double seconds)
        {
            var b = new Buf(seconds + 0.3);
            var rng = new Rng(577);
            const double fire = 110;   // firing pulses a second, at the loop's own pitch
            double[] cyl = { 1.0, 0.8, 0.95, 0.72, 1.0, 0.78, 0.9, 0.75 };
            var exL1 = new Svf(); exL1.Set(150, 2.5); var exL2 = new Svf(); exL2.Set(330, 3); var exL3 = new Svf(); exL3.Set(720, 3.5);
            var exR1 = new Svf(); exR1.Set(160, 2.5); var exR2 = new Svf(); exR2.Set(350, 3); var exR3 = new Svf(); exR3.Set(760, 3.5);
            var intake = new Svf(); intake.Set(1700, 1.2);
            var body = new Svf(); body.Set(fire * 1.2, 0.9);
            var pk = new Pink();
            var wan = new Wander(rng, 6);
            double ph = 0, amp = 1, whine = 0;
            int c = 0;
            for (int i = 0; i < b.n; i++)
            {
                double t = i / Sr, dt = fire * (1 + 0.004 * wan.Next()) / Sr;
                ph += dt;
                if (ph >= 1) { ph -= 1; c = (c + 1) % cyl.Length; amp = cyl[c] * (1 + 0.06 * rng.Bi()); }
                double pulse = (Math.Exp(-ph * 9) - 0.11) * amp;
                double roar = intake.Bp(pk.Next(rng)) * Math.Exp(-ph * 4) * amp;
                whine += fire * 9 / Sr;
                double gearWhine = Math.Sin(TwoPi * whine) * 0.012;
                double core = body.Lp(pulse) * 0.45 + roar * 0.35 + gearWhine;
                b.l[i] += core + exL1.Bp(pulse) * 0.5 + exL2.Bp(pulse) * 0.4 + exL3.Bp(pulse) * 0.22;
                b.r[i] += core + exR1.Bp(pulse) * 0.5 + exR2.Bp(pulse) * 0.4 + exR3.Bp(pulse) * 0.22;
            }
            for (int i = 0; i < b.n; i++) { b.l[i] = Math.Tanh(b.l[i] * 1.6); b.r[i] = Math.Tanh(b.r[i] * 1.6); }   // (warmth and grit)
            Space(b, 0.1, 0.35, 5000, 4, 0.6);
            return b;
        }

        /// <summary>Tyres in a drift: a wavering squeal (a few close tones) over scrubbing, chattering rubber.</summary>
        static Buf DriftLoop(double seconds)
        {
            var b = new Buf(seconds + 0.3);
            var rng = new Rng(599);
            var pl = new Pink(); var pr = new Pink();
            var sq1 = new Svf(); var sq2 = new Svf(); var scrub = new Svf(); scrub.Set(700, 0.7); var scrub2 = new Svf(); scrub2.Set(820, 0.7);
            var wan = new Wander(rng, 9); var wan2 = new Wander(rng, 5);
            for (int i = 0; i < b.n; i++)
            {
                double t = i / Sr;
                if ((i & 15) == 0)
                {
                    sq1.Set(1250 * (1 + 0.05 * wan.Next() + 0.02 * Cyc(t, seconds, 7)), 28);
                    sq2.Set(1870 * (1 + 0.04 * wan2.Next()), 24);
                }
                double nl = pl.Next(rng), nr = pr.Next(rng);
                double sq = sq1.Bp(nl + nr) * 0.9 + sq2.Bp(nl - nr) * 0.45;
                double level = 0.8 + 0.2 * Cyc(t, seconds, 5);
                b.l[i] += sq * level + scrub.Bp(nl) * 0.5;
                b.r[i] += sq * level * 0.9 + scrub2.Bp(nr) * 0.5;
            }
            Grit(b, 0.0, seconds + 0.25, 260, 900, 1.4, 0.12, 0, rng);   // the rubber chattering on the ground
            Space(b, 0.2, 0.5, 5000, 6, 0.7);
            return b;
        }

        /// <summary>The Catrina's skirt as she glides: a soft swish of layered cloth, swaying with her.</summary>
        static Buf SkirtLoop(double seconds)
        {
            var b = new Buf(seconds + 0.3);
            var rng = new Rng(613);
            var pl = new Pink(); var pr = new Pink();
            var fl = new Svf(); fl.Set(2600, 0.7); var fr = new Svf(); fr.Set(3000, 0.7);
            var ll = new Svf(); ll.Set(900, 0.6); var lr = new Svf(); lr.Set(1000, 0.6);
            for (int i = 0; i < b.n; i++)
            {
                double t = i / Sr;
                double sway = 0.35 + 0.65 * Math.Pow(0.5 + 0.5 * Cyc(t, seconds, 2), 1.5);
                double sway2 = 0.35 + 0.65 * Math.Pow(0.5 + 0.5 * Cyc(t, seconds, 2, Math.PI), 1.5);
                double nl = pl.Next(rng), nr = pr.Next(rng);
                b.l[i] = fl.Bp(nl) * sway + ll.Bp(nl) * 0.35 * sway;
                b.r[i] = fr.Bp(nr) * sway2 + lr.Bp(nr) * 0.35 * sway2;
            }
            Space(b, 0.2, 0.5, 5000, 6, 0.7);
            return b;
        }
    }
}
