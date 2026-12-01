using System;

namespace Lenticular
{
    /// <summary>
    /// The arcade sounds themselves, synthesised in code (no audio files). Each one is built in
    /// layers (a low body, a voice in the middle, some air on top), moves as it sounds, sits in a
    /// little space (early echoes and a short tail) and is spread a touch between the speakers.
    /// Nothing here uses raw buzzy waves or hard edges: tones are band-limited, noise is filtered,
    /// loud parts are rounded off softly, and every sound starts and ends at silence.
    /// Pure C# with no Unity calls, so the sounds can be made on a background thread.
    /// </summary>
    public static partial class ArcadeSfx
    {
        public enum Sound { Roar, Snort, Smash, Grind, Clank, Clang, Door, Chime, Creak, Shimmer, Buzz, Found, Horn }

        /// <summary>The sounds are made at 48 kHz in stereo (interleaved left, right).</summary>
        public const int SampleRate = 48000;
        public const int Channels = 2;

        const double Sr = SampleRate, TwoPi = Math.PI * 2;

        /// <summary>The highest sample any sound reaches, so one at full volume over the music stays below full scale.</summary>
        const double Ceiling = 0.63;

        /// <summary>Make one sound: interleaved stereo samples at <see cref="SampleRate"/>.</summary>
        public static float[] Render(Sound s, double ceiling = Ceiling)
        {
            // Each sound is set to a loudness (its loudest 0.4 s, in LUFS) rather than to a peak, so
            // a volume of 1 means the same for every sound: calls and alarms sit well above the
            // music, chimes and creaks nearer it.
            switch (s)
            {
                case Sound.Roar: return Finish(Roar(), -12.0, ceiling);
                case Sound.Horn: return Finish(Horn(), -12.0, ceiling);
                case Sound.Snort: return Finish(Snort(), -15.0, ceiling);
                case Sound.Smash: return Finish(Smash(), -13.0, ceiling);
                case Sound.Grind: return Finish(Grind(), -14.0, ceiling);
                case Sound.Clank: return Finish(Clank(), -16.0, ceiling);
                case Sound.Clang: return Finish(Clang(), -14.0, ceiling);
                case Sound.Door: return Finish(Door(), -15.0, ceiling);
                case Sound.Chime: return Finish(Chime(880, 1320), -14.0, ceiling);
                case Sound.Creak: { var b = new Buf(0.75 + 0.5); Creak(b, 0, 0.75, 55, 120, 0.55); Space(b, 0.16, 0.45, 4200, 6, 0.7); return Finish(b, -15.5, ceiling); }
                case Sound.Shimmer: return Finish(Shimmer(), -14.0, ceiling);
                case Sound.Buzz: return Finish(Buzz(), -11.5, ceiling);
                default: return Finish(Chime(660, 990, 1320), -13.5, ceiling);
            }
        }

        // ---------------- The sounds ----------------

        /// <summary>
        /// The Minotaur's roar: a deep bellow that swells fast and falls away. A low voice (rough,
        /// each cycle a little different, every other one weaker, with a rolling growl) through a
        /// big throat whose mouth opens and closes, over a chest tone, with breath that outlasts the
        /// voice, in a stone hall.
        /// </summary>
        static Buf Roar()
        {
            const double len = 1.8;
            var b = new Buf(len + 1.1);
            var rng = new Rng(11);
            var pink = new Pink(); var pinkL = new Pink(); var pinkR = new Pink();
            var drift = new Wander(rng, 7); var growlDrift = new Wander(rng, 3);
            var chest = new Svf(); chest.Set(240, 0.7);
            var f1 = new Svf(); var f2 = new Svf(); var f3 = new Svf();
            var f4 = new Svf(); f4.Set(2350, 8);
            var f5 = new Svf(); f5.Set(3300, 8);
            var airL = new Svf(); airL.Set(2500, 1.1);
            var airR = new Svf(); airR.Set(2950, 1.1);
            double phase = 0, growlPhase = 0, cycAmp = 1, cycJit = 0, tilt = 0;
            int cycle = 0, n = (int)(len * Sr);
            for (int i = 0; i < n; i++)
            {
                double t = i / Sr, k = t / len;
                double env = Smooth(t / 0.16) * Math.Pow(1 - k, 1.3);
                double open = Smooth(t / 0.24) * (1 - 0.65 * Smooth((k - 0.4) / 0.6));   // the mouth: opens wide, then closes
                double rough = 0.35 + 0.65 * Math.Sin(Math.PI * Math.Min(1, k * 1.15));  // roughest in the middle

                // The pitch climbs as the roar swells, then sinks; it wavers and each cycle lands a little off.
                double f0 = (t < 0.2 ? 74 + 22 * Smooth(t / 0.2) : 96 - 40 * Math.Pow((t - 0.2) / (len - 0.2), 0.8))
                          * (1 + 0.035 * Math.Sin(TwoPi * 4.9 * t)) * (1 + 0.02 * drift.Next()) * (1 + cycJit);
                double dt = f0 / Sr;
                phase += dt;
                if (phase >= 1)
                {
                    phase -= 1; cycle++;
                    cycAmp = (1 + 0.16 * rough * rng.Bi()) * ((cycle & 1) == 1 ? 1 - 0.4 * rough : 1);
                    cycJit = 0.035 * rough * rng.Bi();
                }
                double saw = (2 * phase - 1 - PolyBlep(phase, dt)) * cycAmp;
                // The voice's own tilt: darker when soft, brighter when pushed.
                tilt += (saw - tilt) * (1 - Math.Exp(-TwoPi * (340 + 900 * env) / Sr));

                // The growl: a roll at about 27 a second, never quite regular.
                growlPhase += (27 + 4 * growlDrift.Next()) / Sr;
                double roll = 0.5 - 0.5 * Math.Cos(TwoPi * growlPhase);
                double voiced = tilt * (1 - 0.6 * rough * roll);

                double x = voiced + pink.Next(rng) * (0.09 + 0.1 * roll);
                if ((i & 31) == 0)
                {
                    f1.Set(250 + 330 * open, 4.5);
                    f2.Set(600 + 450 * open, 6);
                    f3.Set(1450 + 350 * open - 220 * Smooth((k - 0.6) / 0.4), 7);
                }
                double tract = f1.Bp(x) - 0.8 * f2.Bp(x) + 0.7 * f3.Bp(x) - 0.45 * f4.Bp(x) + 0.25 * f5.Bp(x);
                double y = Math.Tanh(1.25 * (chest.Lp(voiced) * 1.0 + tract * 3.0) + 0.06) - Math.Tanh(0.06);

                // Breath: there before the voice, and still going after it.
                double breath = 0.09 * Math.Pow(1 - k, 0.6) * Smooth(t / 0.05) * (0.5 + 0.5 * open);
                b.l[i] += y * env + airL.Bp(pinkL.Next(rng)) * breath;
                b.r[i] += y * env + airR.Bp(pinkR.Next(rng)) * breath;
            }
            Space(b, 0.30, 1.25, 3200, 18, 1.35);
            return b;
        }

        /// <summary>
        /// A war horn (The Minotaur: a runner is opening a door): a short blast, a breath, then a
        /// long note that rises into pitch, swells and dies away. Two horns a hair apart, brighter
        /// the harder they're blown, with the bell's ring, an octave underneath and breath on top;
        /// it comes back off the far walls.
        /// </summary>
        static Buf Horn()
        {
            const double len = 1.6;
            var b = new Buf(len + 1.4);
            var rng = new Rng(23);
            var pink = new Pink();
            var lpA = new Svf(); var lpB = new Svf();
            var bell = new Svf(); bell.Set(520, 2.2);
            var bell2 = new Svf(); bell2.Set(1150, 3);
            var breathF = new Svf(); breathF.Set(1900, 0.9);
            double pa = 0, pb = 0.37, ps = 0;
            int n = (int)(len * Sr);
            for (int i = 0; i < n; i++)
            {
                double t = i / Sr, env, tn;
                bool held = t >= 0.36;
                if (t < 0.28) { env = Smooth(t / 0.04) * Smooth((0.28 - t) / 0.05); tn = t; }
                else if (!held) { env = 0; tn = 0; }
                else { tn = t - 0.36; env = Smooth(tn / 0.12) * Smooth((len - t) / 0.45) * (0.85 + 0.15 * Smooth(tn / 0.5)); }

                double f = (held ? 110 + 37 * Smooth(tn / 0.1) : 98)
                         * (1 - 0.035 * Math.Exp(-tn / 0.025))                                              // the lips finding the note
                         * (1 + 0.006 * Math.Sin(TwoPi * 5.5 * t) * (held ? Smooth((tn - 0.2) / 0.4) : 0)); // a late vibrato
                double dt = f / Sr;
                pa += dt * 1.0017; if (pa >= 1) pa -= 1;
                pb += dt * 0.9983; if (pb >= 1) pb -= 1;
                ps += dt * 0.5; if (ps >= 1) ps -= 1;
                double sa = 2 * pa - 1 - PolyBlep(pa, dt), sb = 2 * pb - 1 - PolyBlep(pb, dt);
                if ((i & 15) == 0)
                {
                    double cut = 260 + 2300 * Math.Pow(env, 1.4);   // brassier the harder it's blown
                    lpA.Set(cut, 1.0); lpB.Set(cut * 1.06, 1.0);
                }
                double a = lpA.Lp(sa), c = lpB.Lp(sb), both = a + c;
                double centre = 0.55 * both + 0.5 * bell.Bp(both) + 0.25 * bell2.Bp(both)
                              + 0.12 * Math.Sin(TwoPi * ps) + breathF.Bp(pink.Next(rng)) * 0.22;
                double side = 0.25 * (a - c);
                b.l[i] += Math.Tanh(1.2 * (centre + side)) * env;
                b.r[i] += Math.Tanh(1.2 * (centre - side)) * env;
            }
            Echo(b, 0.21, 0.16, 2400);
            Space(b, 0.24, 1.5, 3000, 22, 1.5);
            return b;
        }

        /// <summary>
        /// Two hard snorts through the nose: breath through the nostrils' own resonances (falling
        /// as the breath runs out), a flutter at the start of each, and a low chuff underneath.
        /// </summary>
        static Buf Snort()
        {
            const double len = 0.75;
            var b = new Buf(len + 0.6);
            var rng = new Rng(5);
            var pink = new Pink(); var pinkL = new Pink(); var pinkR = new Pink();
            var n1 = new Svf(); var n2 = new Svf(); var n3 = new Svf();
            var aL = new Svf(); var aR = new Svf();
            var chuff = new Svf(); chuff.Set(170, 0.8);
            int n = (int)(len * Sr);
            for (int i = 0; i < n; i++)
            {
                double t = i / Sr;
                double u = t < 0.32 ? t : t - 0.32, length = t < 0.32 ? 0.16 : 0.22;
                double env = Burst(u, 0.02, length) * (t < 0.32 ? 1 : 1.2);
                double k = Math.Min(1, u / length);
                if ((i & 31) == 0)
                {
                    double fall = 1 - 0.18 * k;
                    n1.Set(450 * fall, 2.5); n2.Set(1100 * fall, 3); n3.Set(2400 * fall, 4);
                    aL.Set(2700 * fall, 2); aR.Set(3200 * fall, 2);
                }
                double flutter = 1 - 0.45 * (1 - k) * (0.5 - 0.5 * Math.Cos(TwoPi * 55 * u));
                double x = pink.Next(rng) * 0.85 + rng.Bi() * 0.15;
                double y = (0.5 * n1.Bp(x) + n2.Bp(x) + 0.35 * n3.Bp(x) + 0.2 * chuff.Lp(x)) * env * flutter;
                b.l[i] += y + aL.Bp(pinkL.Next(rng)) * env * 0.3;
                b.r[i] += y + aR.Bp(pinkR.Next(rng)) * env * 0.3;
            }
            Space(b, 0.18, 0.6, 3600, 8, 0.8);
            return b;
        }

        /// <summary>
        /// Stone bursting: a heavy thump, a crack, the wall crumbling, then chunks and pebbles
        /// pattering down all around (each its own little knock of stone) as the dust settles.
        /// </summary>
        static Buf Smash()
        {
            const double len = 1.3;
            var b = new Buf(len + 0.9);
            var rng = new Rng(7);
            var pink = new Pink(); var brown = new Svf(); brown.Set(260, 0.7);
            var crumble = new Svf(); crumble.Set(2400, 0.7);
            var crackL = new Svf(); crackL.Set(3300, 0.8);
            var crackR = new Svf(); crackR.Set(3900, 0.8);
            int n = (int)(len * Sr);
            double phase = 0;
            for (int i = 0; i < n; i++)
            {
                double t = i / Sr;
                phase += (46 + 110 * Math.Exp(-t / 0.03)) / Sr;
                double thump = (Math.Sin(TwoPi * phase) + 0.3 * Math.Sin(2 * TwoPi * phase) * Math.Exp(-t * 16)) * Math.Exp(-t * 7) * Smooth(t / 0.002);
                double noise = pink.Next(rng);
                double body = crumble.Lp(noise) * Math.Exp(-t * 9) * Smooth(t / 0.001);
                double dust = brown.Lp(noise) * Math.Exp(-t / 0.35) * Smooth(t / 0.05);
                double crack = Math.Exp(-t / 0.012) * Smooth(t / 0.0004);
                double mid = Math.Tanh(thump * 1.3) + body * 1.2 + dust * 0.5;
                b.l[i] += mid + crackL.Bp(rng.Bi()) * crack * 0.6;
                b.r[i] += mid + crackR.Bp(rng.Bi()) * crack * 0.6;
            }
            // The rubble: bigger lumps first and lower, pebbles later and higher, scattered left to right.
            for (int g = 0; g < 62; g++)
            {
                bool lump = g < 9;
                double at = lump ? 0.05 + rng.Next() * 0.5 : 0.07 + rng.Next() * rng.Next() * 1.0;
                double f = lump ? 170 + rng.Next() * 300 : 520 + rng.Next() * 2700;
                double decay = lump ? 0.03 + rng.Next() * 0.03 : 0.006 + 0.018 * (1 - (f - 520) / 2700) * (0.6 + 0.8 * rng.Next());
                double amp = (lump ? 0.3 : 0.36) * (1 - at / 1.2) * (0.5 + 0.5 * rng.Next());
                Knock(b, at, f, f * (1.41 + 0.2 * rng.Next()), decay, amp, rng.Bi() * 0.8, rng);
            }
            Space(b, 0.22, 1.0, 3400, 10, 1.1);
            return b;
        }

        /// <summary>
        /// Stone grinding back into place: a low scrape through the block's own resonances,
        /// juddering as it sticks and slips, with grit on top and a rumble below, sliding across.
        /// </summary>
        static Buf Grind()
        {
            const double len = 1.0;
            var b = new Buf(len + 0.6);
            var rng = new Rng(9);
            var pink = new Pink(); var pinkG = new Pink();
            var low = new Svf(); low.Set(520, 0.9);
            var r1 = new Svf(); r1.Set(140, 4);
            var r2 = new Svf(); r2.Set(235, 5);
            var r3 = new Svf(); r3.Set(390, 5);
            var r4 = new Svf(); r4.Set(610, 6);
            var grit = new Svf(); grit.Set(1900, 1.2);
            var rate = new Wander(rng, 5); var sway = new Wander(rng, 2);
            double jp = 0, rumble = 0, judder = 1;
            int n = (int)(len * Sr);
            for (int i = 0; i < n; i++)
            {
                double t = i / Sr;
                double env = Smooth(t / 0.1) * Smooth((len - t) / 0.25);
                // The judder: about 14 a second, each catch and release rounded (no edges to click).
                jp += 14 * (1 + 0.12 * rate.Next()) / Sr; if (jp >= 1) jp -= 1;
                double target = jp < 0.5 ? 1 : 0.22;
                judder += (target - judder) * 0.004;
                double slip = jp < 0.02 ? 1 - jp / 0.02 : 0;                   // a little knock as it catches
                double x = low.Lp(pink.Next(rng)) * 2.2 + slip * 0.5;
                double stone = x * 0.5 + r1.Bp(x) * 0.5 + r2.Bp(x) * 0.8 + r3.Bp(x) * 0.8 + r4.Bp(x) * 0.6;
                rumble += (52 + 5 * sway.Next()) / Sr;
                double y = (stone * judder + grit.Bp(pinkG.Next(rng)) * 0.45 * judder * judder + Math.Sin(TwoPi * rumble) * 0.08) * env;
                Pan(-0.3 + 0.6 * t / len, out double gl, out double gr);
                b.l[i] += y * gl; b.r[i] += y * gr;
            }
            Space(b, 0.2, 0.7, 2800, 9, 0.9);
            return b;
        }

        /// <summary>
        /// A lever thrown: the handle knocks home, then the iron rings (each tone a close pair,
        /// so the ring shimmers), with a smaller knock as it settles.
        /// </summary>
        static Buf Clank()
        {
            var b = new Buf(0.6 + 0.8);
            var rng = new Rng(3);
            double[] f = { 523, 1231, 1877, 2651, 3360, 4480, 6100 };
            double[] a = { 1, 0.6, 0.4, 0.25, 0.14, 0.09, 0.05 };
            double[] d = { 8, 12, 16, 20, 34, 48, 70 };
            for (int k = 0; k < f.Length; k++)
            {
                double pan = (k % 2 == 0 ? -1 : 1) * 0.2;
                Pair(b, 0, f[k], 0.0025, a[k], d[k], pan, 0.0004);
                // (The handle settling: the upper tones again, smaller.)
                if (k >= 1 && k <= 4) Ring(b, 0.055, f[k] * 1.012, a[k] * 0.3, d[k] * 2.2, -pan, 0.0004);
            }
            Ring(b, 0, 190, 0.7, 38, 0, 0.001);
            Ring(b, 0, 262, 0.35, 30, 0, 0.001);
            Tick(b, 0, 2800, 0.7, 0.006, 0.45, 0, rng);
            Tick(b, 0.055, 3400, 0.9, 0.004, 0.2, 0.15, rng);
            Space(b, 0.2, 0.8, 4200, 6, 0.9);
            return b;
        }

        /// <summary>
        /// A cage door slamming: a heavy iron clang (a deep body under a spread of ringing tones)
        /// that rattles on its hinges, each rattle a smaller strike, in a dungeon.
        /// </summary>
        static Buf Clang()
        {
            var b = new Buf(1.1 + 1.2);
            var rng = new Rng(17);
            double[] f = { 196, 467, 731, 1103, 1540, 2110, 2870, 3900 };
            double[] a = { 1, 0.7, 0.45, 0.3, 0.2, 0.13, 0.08, 0.05 };
            double[] d = { 3, 5, 7, 9, 12, 16, 22, 30 };
            for (int k = 0; k < f.Length; k++)
            {
                double pan = (k % 2 == 0 ? -1 : 1) * 0.12 * Math.Min(k, 3);
                Pair(b, 0, f[k], 0.002, a[k], d[k], pan, 0.0006, 11, 0.14);
            }
            Ring(b, 0, 98, 0.5, 9, 0, 0.002);
            Tick(b, 0, 2200, 0.6, 0.01, 0.5, 0, rng);
            // The rattle: quicker and quieter each time.
            double at = 0;
            for (int h = 0; h < 7; h++)
            {
                at += 0.11 * Math.Pow(0.88, h);
                double amp = 0.34 * Math.Pow(0.8, h);
                for (int k = 1; k < 6; k++)
                    Ring(b, at, f[k] * (1 + 0.004 * rng.Bi()), a[k] * amp, d[k] * 2.6, 0.35 * rng.Bi(), 0.0005);
                Tick(b, at, 2600, 0.8, 0.004, amp * 0.5, 0.3 * rng.Bi(), rng);
            }
            Space(b, 0.26, 1.4, 2800, 14, 1.3);
            return b;
        }

        /// <summary>
        /// A heavy door: a long creak, the latch giving, then it bangs open (a deep thud and the
        /// wood's own knock) and the hall answers.
        /// </summary>
        static Buf Door()
        {
            var b = new Buf(1.5 + 1.2);
            var rng = new Rng(29);
            Creak(b, 0, 1.1, 38, 70, 0.4);
            Bang(b, 0.85, 0.6, rng);
            Bang(b, 1.1, 1.2, rng);
            // (The latch: a small bright tick of iron as it gives, and again as the door hits home.)
            foreach (double at in new[] { 0.85, 1.1 })
            {
                Ring(b, at, 1900, 0.1, 34, 0.2, 0.0004);
                Ring(b, at, 2950, 0.07, 46, -0.2, 0.0004);
            }
            Space(b, 0.28, 1.3, 2900, 15, 1.4);
            return b;
        }

        /// <summary>A door banging: a deep thud that drops as it lands, and the knock of the wood itself.</summary>
        static void Bang(Buf b, double at, double amp, Rng rng)
        {
            int start = (int)(at * Sr), n = Math.Min(b.n - start, (int)(0.45 * Sr));
            double phase = 0;
            for (int i = 0; i < n; i++)
            {
                double t = i / Sr;
                phase += (64 + 60 * Math.Exp(-t / 0.025)) / Sr;
                double y = (Math.Sin(TwoPi * phase) + 0.25 * Math.Sin(2 * TwoPi * phase) * Math.Exp(-t * 22)) * Math.Exp(-t * 14) * Smooth(t / 0.0015) * amp;
                b.l[start + i] += y; b.r[start + i] += y;
            }
            Knock(b, at, 210, 340, 0.035, amp * 0.5, -0.1, rng);
            Knock(b, at + 0.004, 580, 890, 0.02, amp * 0.3, 0.15, rng);
        }

        /// <summary>
        /// Wood creaking (a disguise wobbling, a door): the stick and slip of wood on wood, a train
        /// of small soft knocks that speeds up and slows, ringing through the wood's resonances
        /// (which bend a little as the strain builds), with the rub of the grain underneath.
        /// </summary>
        static void Creak(Buf b, double at, double seconds, double fromHz, double toHz, double wobble)
        {
            var rng = new Rng(13);
            var pink = new Pink();
            double[] f = { 310, 520, 720, 1010, 1460, 2150, 3100 };
            double[] q = { 5, 7, 8, 9, 8, 10, 11 };
            double[] g = { 1.3, 0.8, 1.4, 0.6, 0.8, 0.6, 0.35 };
            var res = new Svf[f.Length];
            var gl = new double[f.Length]; var gr = new double[f.Length];
            for (int k = 0; k < f.Length; k++)
            {
                res[k] = new Svf();
                Pan((k % 2 == 0 ? -1 : 1) * 0.18, out gl[k], out gr[k]);
            }
            var rub = new Svf(); rub.Set(1200, 0.7);
            var jitter = new Wander(rng, 60);
            int start = (int)(at * Sr), n = (int)(seconds * Sr), width = (int)(0.00035 * Sr);
            double phase = 0, pulseAmp = 0;
            int pulseAt = -100000;
            for (int i = 0; i < n; i++)
            {
                double t = i / Sr, k = t / seconds, strain = Math.Sin(k * Math.PI);
                double rate = (fromHz + (toHz - fromHz) * strain) * (1 + wobble * 0.3 * Math.Sin(t * 23)) * (1 + 0.075 * jitter.Next());
                phase += rate / Sr;
                if (phase >= 1) { phase -= 1; pulseAt = i; pulseAmp = 0.55 + 0.45 * rng.Next(); }
                // Each slip is a small rounded knock (a third of a millisecond), not a single-sample click.
                int since = i - pulseAt;
                double x = since < width ? pulseAmp * (0.5 - 0.5 * Math.Cos(TwoPi * since / width)) * 0.16 : 0;
                x += rub.Bp(pink.Next(rng)) * 0.012 * (rate / toHz);
                if ((i & 63) == 0)
                    for (int m = 0; m < f.Length; m++) res[m].Set(f[m] * (1 + 0.025 * strain), q[m]);
                double env = Smooth(t / 0.05) * Smooth((seconds - t) / 0.12);
                double l = 0, r = 0;
                for (int m = 0; m < f.Length; m++)
                {
                    double y = res[m].Bp(x) * g[m];
                    l += y * gl[m]; r += y * gr[m];
                }
                b.l[start + i] += l * env * 6; b.r[start + i] += r * env * 6;
            }
        }

        /// <summary>
        /// A shimmer: a quick rising sweep of small bells, each a close pair of tones with a
        /// glassy edge and a soft octave underneath, crossing from left to right in a bright hall,
        /// with a dusting of sparkles.
        /// </summary>
        static Buf Shimmer()
        {
            var b = new Buf(0.9 + 1.1);
            var rng = new Rng(31);
            for (int k = 0; k < 6; k++)
            {
                double at = k * 0.06, f = 1200 + k * 260, pan = -0.6 + 1.2 * k / 5.0;
                Pair(b, at, f, 0.002, 0.52, 7, pan, 0.002);
                Ring(b, at, f * 0.5, 0.1, 8, pan, 0.004);
                Ring(b, at, f * 2.76, 0.07, 26, pan, 0.001);
            }
            for (int s = 0; s < 14; s++)
                Ring(b, 0.03 + rng.Next() * 0.55, 5200 + rng.Next() * 3800, 0.02 + 0.03 * rng.Next(), 60, rng.Bi() * 0.8, 0.0008);
            Space(b, 0.34, 1.3, 7000, 12, 1.1);
            return b;
        }

        /// <summary>
        /// A wrong guess: a low double buzz, soft-edged. Two reedy tones a hair apart over a round
        /// octave below, each buzz sagging a little, the fizz filtered off.
        /// </summary>
        static Buf Buzz()
        {
            var b = new Buf(0.45 + 0.35);
            var lp = new Svf();
            double pa = 0, pb = 0.3, ps = 0;
            int n = (int)(0.45 * Sr);
            for (int i = 0; i < n; i++)
            {
                double t = i / Sr;
                double u = t < 0.21 ? t : t - 0.24;
                double env = u < 0 ? 0 : Smooth(u / 0.008) * Smooth((0.18 - u) / 0.025);
                double f = 140 * (1 - 0.025 * Math.Min(1, Math.Max(0, u) / 0.18));
                double dt = f / Sr;
                pa += dt; if (pa >= 1) pa -= 1;
                pb += dt * 1.007; if (pb >= 1) pb -= 1;
                ps += dt * 0.5; if (ps >= 1) ps -= 1;
                // A square (two saws half a cycle apart), and a saw a hair sharp.
                double half = pa + 0.5; if (half >= 1) half -= 1;
                double square = (2 * pa - 1 - PolyBlep(pa, dt)) - (2 * half - 1 - PolyBlep(half, dt));
                double saw = 2 * pb - 1 - PolyBlep(pb, dt);
                if ((i & 15) == 0) lp.Set(1400 - 400 * Math.Min(1, Math.Max(0, u) / 0.18), 1.3);
                double y = Math.Tanh(1.3 * (lp.Lp(square * 0.5 + saw * 0.4) + 0.3 * Math.Sin(TwoPi * ps))) * env;
                b.l[i] += y; b.r[i] += y;
            }
            Space(b, 0.12, 0.35, 3000, 5, 0.6);
            return b;
        }

        /// <summary>
        /// A bright chime (two or three notes struck one after another): each a small struck bar,
        /// a close pair of tones either side of centre, with the bar's own overtones, a soft octave
        /// underneath and the tap of the mallet, ringing on in a bright room.
        /// </summary>
        static Buf Chime(params double[] notes)
        {
            var b = new Buf(0.9 + 1.0);
            var rng = new Rng(37);
            for (int k = 0; k < notes.Length; k++)
            {
                double at = k * 0.05, f = notes[k], pan = notes.Length == 1 ? 0 : -0.25 + 0.5 * k / (notes.Length - 1);
                Pair(b, at, f, 0.0012, 1.0, 5, pan, 0.0015);
                Ring(b, at, f * 0.5, 0.12, 4.5, pan, 0.004);
                Ring(b, at, f * 2, 0.11, 8, pan, 0.001);
                Ring(b, at, f * 2.756, 0.15, 20, pan, 0.0008);
                Ring(b, at, f * 5.404, 0.06, 50, pan, 0.0005);
                Tick(b, at, 3500, 0.9, 0.002, 0.07, pan, rng);
            }
            Space(b, 0.3, 1.1, 6000, 12, 1.0);
            return b;
        }

        // ---------------- Building blocks ----------------

        /// <summary>A stereo sound being built (64-bit while it's worked on).</summary>
        sealed class Buf
        {
            public readonly double[] l, r;
            public readonly int n;
            public Buf(double seconds) { n = (int)(seconds * Sr); l = new double[n]; r = new double[n]; }
        }

        /// <summary>Left and right gains for a place between the speakers (-1 left, 0 centre, 1 right), equal power.</summary>
        static void Pan(double pan, out double gl, out double gr)
        {
            double a = (Math.Max(-1, Math.Min(1, pan)) + 1) * Math.PI / 4;
            gl = Math.Cos(a); gr = Math.Sin(a);
        }

        /// <summary>
        /// A ringing tone with a little life in it: the tone itself, plus a quiet copy a hair flat
        /// to one side and another a hair sharp to the other, so it shimmers gently and differently
        /// in each ear (two equal tones would throb instead, and cancel when heard from one point).
        /// </summary>
        static void Pair(Buf b, double at, double f, double spread, double amp, double decay, double pan, double attack, double tremHz = 0, double tremDepth = 0)
        {
            Ring(b, at, f, amp * 0.76, decay, pan, attack, tremHz, tremDepth);
            Ring(b, at, f * (1 - spread), amp * 0.13, decay * 1.07, pan - 0.6, attack, tremHz, tremDepth);
            Ring(b, at, f * (1 + spread * 1.37), amp * 0.13, decay * 0.95, pan + 0.6, attack, tremHz, tremDepth);
        }

        /// <summary>
        /// One ringing tone that dies away (<paramref name="decay"/> per second), with a soft
        /// start so it never clicks; optionally trembling (a rattle) at <paramref name="tremHz"/>.
        /// </summary>
        static void Ring(Buf b, double at, double f, double amp, double decay, double pan, double attack, double tremHz = 0, double tremDepth = 0)
        {
            if (f >= Sr * 0.45) return;
            Pan(pan, out double gl, out double gr);
            int start = (int)(at * Sr);
            int n = Math.Min(b.n - start, (int)(Math.Min(7.5 / decay, 4) * Sr));   // (down by 65 dB: inaudible)
            // A sine made by rotation (no call to Sin for every sample).
            double w = TwoPi * f / Sr, c = 2 * Math.Cos(w), y1 = -Math.Sin(w), y0 = 0, e = 1, de = Math.Exp(-decay / Sr);
            for (int i = 0; i < n; i++)
            {
                double t = i / Sr;
                double v = y0 * e * amp;
                if (t < attack) v *= 0.5 - 0.5 * Math.Cos(Math.PI * t / attack);
                if (tremDepth > 0) v *= 1 - tremDepth * (0.5 - 0.5 * Math.Cos(TwoPi * tremHz * t));
                b.l[start + i] += v * gl; b.r[start + i] += v * gr;
                double y2 = c * y0 - y1; y1 = y0; y0 = y2;
                e *= de;
            }
        }

        /// <summary>A short burst of filtered noise: the tap or scrape at the start of a strike.</summary>
        static void Tick(Buf b, double at, double f, double q, double decay, double amp, double pan, Rng rng)
        {
            Pan(pan, out double gl, out double gr);
            var bp = new Svf(); bp.Set(f, q);
            int start = (int)(at * Sr), n = Math.Min(b.n - start, (int)(decay * 8 * Sr));
            for (int i = 0; i < n; i++)
            {
                double t = i / Sr;
                double v = bp.Bp(rng.Bi()) * Math.Exp(-t / decay) * Smooth(t / 0.0004) * amp;
                b.l[start + i] += v * gl; b.r[start + i] += v * gr;
            }
        }

        /// <summary>A knock on something solid (stone, wood): two tones that die fast, and the tap that set them off.</summary>
        static void Knock(Buf b, double at, double f1, double f2, double decay, double amp, double pan, Rng rng)
        {
            Ring(b, at, f1, amp, 1 / decay, pan, 0.0005);
            Ring(b, at, f2, amp * 0.5, 1.6 / decay, pan, 0.0004);
            Tick(b, at, Math.Min(6000, f1 * 2.4), 1.2, Math.Min(0.004, decay * 0.3), amp * 0.35, pan, rng);
        }

        /// <summary>One distinct echo coming back (duller, and from a little to one side).</summary>
        static void Echo(Buf b, double seconds, double gain, double lowPassHz)
        {
            int d = (int)(seconds * Sr);
            double a = 1 - Math.Exp(-TwoPi * lowPassHz / Sr), sl = 0, sr = 0;
            var dl = (double[])b.l.Clone(); var dr = (double[])b.r.Clone();
            for (int i = d; i < b.n; i++)
            {
                sl += (dl[i - d] - sl) * a; sr += (dr[i - d] - sr) * a;
                b.l[i] += sl * gain * 0.75; b.r[i] += sr * gain * 1.2;
            }
        }

        /// <summary>
        /// Put the sound in a space: a handful of early echoes off nearby walls, then a diffuse
        /// tail that dies over <paramref name="seconds"/> (the highs first). Left and right get
        /// different echoes, so the space is wide, but the sound itself stays where it was.
        /// <paramref name="wet"/> is the space's level against the sound's own (1 = equal).
        /// </summary>
        static void Space(Buf b, double wet, double seconds, double dampHz, double preMs, double size)
        {
            int n = b.n;
            // What's sent to the space: both sides together, without the lowest bass (which would only muddy it).
            var send = new double[n];
            double hp = 0, hpA = 1 - Math.Exp(-TwoPi * 110 / Sr), dry = 0;
            for (int i = 0; i < n; i++)
            {
                double m = 0.5 * (b.l[i] + b.r[i]);
                hp += (m - hp) * hpA;
                send[i] = m - hp;
                dry += b.l[i] * b.l[i] + b.r[i] * b.r[i];
            }
            if (dry <= 0) return;

            int pre = (int)(preMs * 0.001 * Sr);
            double[] tapL = { 7.1, 13.7, 19.3, 29.9, 41.3 }, tapR = { 8.9, 15.1, 23.3, 33.7, 46.7 };
            double[] tapG = { 0.7, -0.55, 0.45, -0.35, 0.28 };
            var tl = new int[5]; var tr = new int[5];
            for (int k = 0; k < 5; k++) { tl[k] = pre + (int)(tapL[k] * size * 0.001 * Sr); tr[k] = pre + (int)(tapR[k] * size * 0.001 * Sr); }

            // Three all-pass stages smear the sound before the tail, so a sharp knock doesn't come back as separate slaps.
            int[] apLen = { 229, 173, 113 };
            var ap = new double[3][]; var apPos = new int[3];
            for (int k = 0; k < 3; k++) ap[k] = new double[apLen[k]];

            // The tail: eight delay lines of unrelated lengths feeding one another.
            int[] baseLen = { 1423, 1637, 1877, 2083, 2309, 2579, 2801, 3089 };
            const int lines = 8;
            var line = new double[lines][]; var pos = new int[lines];
            var gain = new double[lines]; var lp = new double[lines]; var o = new double[lines];
            for (int j = 0; j < lines; j++)
            {
                int len = Math.Max(16, (int)(baseLen[j] * size));
                line[j] = new double[len];
                gain[j] = Math.Pow(10, -3.0 * len / (seconds * Sr));
            }
            double damp = 1 - Math.Exp(-TwoPi * dampHz / Sr), earlyLp = 1 - Math.Exp(-TwoPi * 5200 / Sr);
            var wl = new double[n]; var wr = new double[n];
            double el = 0, er = 0, tail = 0;
            for (int i = 0; i < n; i++)
            {
                double x = i >= pre ? send[i - pre] : 0;
                for (int k = 0; k < 3; k++)
                {
                    double buffered = ap[k][apPos[k]], v = x + buffered * 0.6;
                    ap[k][apPos[k]] = v;
                    if (++apPos[k] >= apLen[k]) apPos[k] = 0;
                    x = buffered - v * 0.6;
                }
                double sum = 0;
                for (int j = 0; j < lines; j++) { o[j] = line[j][pos[j]]; sum += o[j]; }
                sum *= 2.0 / lines;
                double outL = 0, outR = 0;
                for (int j = 0; j < lines; j++)
                {
                    double fb = o[j] - sum;
                    lp[j] += (fb - lp[j]) * damp;
                    line[j][pos[j]] = lp[j] * gain[j] + ((j & 2) == 0 ? x : -x);
                    if (++pos[j] >= line[j].Length) pos[j] = 0;
                    if ((j & 1) == 0) outL += (j & 4) == 0 ? o[j] : -o[j]; else outR += (j & 4) == 0 ? o[j] : -o[j];
                }
                double al = 0, ar = 0;
                for (int k = 0; k < 5; k++)
                {
                    if (i >= tl[k]) al += send[i - tl[k]] * tapG[k];
                    if (i >= tr[k]) ar += send[i - tr[k]] * tapG[k];
                }
                el += (al - el) * earlyLp; er += (ar - er) * earlyLp;
                wl[i] = el * 0.9 + outL * 0.5; wr[i] = er * 0.9 + outR * 0.5;
                tail += wl[i] * wl[i] + wr[i] * wr[i];
            }
            if (tail <= 0) return;
            double g = wet * Math.Sqrt(dry / tail);
            for (int i = 0; i < n; i++) { b.l[i] += wl[i] * g; b.r[i] += wr[i] * g; }
        }

        /// <summary>
        /// The last touches: take out anything below hearing, trim the silence off the end, set
        /// the loudness, hold the peaks under the ceiling (gently, looking ahead, never by
        /// clipping), and fade the very start and end to nothing.
        /// </summary>
        static float[] Finish(Buf b, double loudness, double ceiling)
        {
            int n = b.n;
            HighPass(b.l, 28); HighPass(b.r, 28);

            // Trim: the end is where the sound last stands above 66 dB below its peak (plus a short fade).
            double peak = 0;
            for (int i = 0; i < n; i++) peak = Math.Max(peak, Math.Max(Math.Abs(b.l[i]), Math.Abs(b.r[i])));
            if (peak <= 0) return new float[2];
            int last = n - 1;
            while (last > 0 && Math.Abs(b.l[last]) < peak * 0.0005 && Math.Abs(b.r[last]) < peak * 0.0005) last--;
            n = Math.Min(n, last + (int)(0.05 * Sr));

            for (int pass = 0; pass < 2; pass++)
            {
                double gain = Math.Pow(10, (loudness - Loudest(b.l, b.r, n)) / 20);
                for (int i = 0; i < n; i++) { b.l[i] *= gain; b.r[i] *= gain; }
                if (!Limit(b.l, b.r, n, ceiling)) break;   // (limiting takes a little loudness away: one more round puts it back)
            }

            int fadeIn = (int)(0.002 * Sr), fadeOut = (int)(0.04 * Sr);
            var d = new float[n * 2];
            for (int i = 0; i < n; i++)
            {
                double g = 1;
                if (i < fadeIn) g = 0.5 - 0.5 * Math.Cos(Math.PI * i / fadeIn);
                if (i >= n - fadeOut) g *= 0.5 + 0.5 * Math.Cos(Math.PI * (i - (n - fadeOut)) / (double)fadeOut);
                d[i * 2] = (float)(b.l[i] * g); d[i * 2 + 1] = (float)(b.r[i] * g);
            }
            return d;
        }

        static void HighPass(double[] x, double hz)
        {
            var f = new Svf(); f.Set(hz, 0.707);
            for (int i = 0; i < x.Length; i++) x[i] = f.Hp(x[i]);
        }

        /// <summary>
        /// Hold the peaks at the ceiling: where the sound would go over, the level is eased down
        /// from 8 ms before to 8 ms after, so the wave keeps its shape. Returns whether it had to.
        /// </summary>
        static bool Limit(double[] l, double[] r, int n, double ceiling)
        {
            int w = (int)(0.008 * Sr);
            var need = new double[n];
            bool any = false;
            for (int i = 0; i < n; i++)
            {
                double p = Math.Max(Math.Abs(l[i]), Math.Abs(r[i]));
                need[i] = p > ceiling ? ceiling / p : 1;
                any |= p > ceiling;
            }
            if (!any) return false;
            // The lowest gain needed anywhere within w either side...
            var low = new double[n];
            var queue = new int[n];
            int head = 0, tailQ = 0;
            for (int i = 0, read = 0; i < n; i++)
            {
                for (; read < n && read <= i + w; read++)
                {
                    while (tailQ > head && need[queue[tailQ - 1]] >= need[read]) tailQ--;
                    queue[tailQ++] = read;
                }
                while (queue[head] < i - w) head++;
                low[i] = need[queue[head]];
            }
            // ...then averaged over the same span, which turns the steps into slopes.
            double sum = 0;
            int count = 0;
            for (int i = 0; i < Math.Min(n, w + 1); i++) { sum += low[i]; count++; }
            for (int i = 0; i < n; i++)
            {
                double g = sum / count;
                l[i] *= g; r[i] *= g;
                int add = i + w + 1, drop = i - w;
                if (add < n) { sum += low[add]; count++; }
                if (drop >= 0) { sum -= low[drop]; count--; }
            }
            return true;
        }

        /// <summary>How loud the loudest 0.4 s is, in LUFS (the broadcast loudness measure, ITU-R BS.1770).</summary>
        static double Loudest(double[] l, double[] r, int n)
        {
            var a = new double[n]; var c = new double[n];
            Array.Copy(l, a, n); Array.Copy(r, c, n);
            KWeight(a); KWeight(c);
            int block = Math.Min(n, (int)(0.4 * Sr));
            double sum = 0, best = 0;
            for (int i = 0; i < n; i++)
            {
                sum += a[i] * a[i] + c[i] * c[i];
                if (i >= block) sum -= a[i - block] * a[i - block] + c[i - block] * c[i - block];
                if (i >= block - 1) best = Math.Max(best, sum);
            }
            return -0.691 + 10 * Math.Log10(Math.Max(1e-12, best / block));
        }

        /// <summary>The loudness measure's weighting: the ear's extra sensitivity to the upper middle, and its deafness to deep bass.</summary>
        static void KWeight(double[] x)
        {
            double k = Math.Tan(Math.PI * 1681.974450955533 / Sr), q = 0.7071752369554196;
            double vh = Math.Pow(10, 3.999843853973347 / 20), vb = Math.Pow(vh, 0.4996667741545416), a0 = 1 + k / q + k * k;
            Biquad(x, (vh + vb * k / q + k * k) / a0, 2 * (k * k - vh) / a0, (vh - vb * k / q + k * k) / a0, 2 * (k * k - 1) / a0, (1 - k / q + k * k) / a0);
            k = Math.Tan(Math.PI * 38.13547087602444 / Sr); q = 0.5003270373238773; a0 = 1 + k / q + k * k;
            Biquad(x, 1, -2, 1, 2 * (k * k - 1) / a0, (1 - k / q + k * k) / a0);
        }

        static void Biquad(double[] x, double b0, double b1, double b2, double a1, double a2)
        {
            double x1 = 0, x2 = 0, y1 = 0, y2 = 0;
            for (int i = 0; i < x.Length; i++)
            {
                double v = x[i], y = b0 * v + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = v; y2 = y1; y1 = y; x[i] = y;
            }
        }

        static double Smooth(double x) { x = x < 0 ? 0 : x > 1 ? 1 : x; return x * x * (3 - 2 * x); }

        /// <summary>A burst: a quick rise, then falling away to nothing by <paramref name="length"/>.</summary>
        static double Burst(double t, double attack, double length)
        {
            if (t < 0 || t > length) return 0;
            double fall = 1 - t / length;
            return Smooth(t / attack) * fall * fall;
        }

        /// <summary>Rounds off the jump in a saw or square wave, so it has no harmonics above what the sample rate can hold (no harsh fold-back).</summary>
        static double PolyBlep(double phase, double dt)
        {
            if (phase < dt) { double t = phase / dt; return t + t - t * t - 1; }
            if (phase > 1 - dt) { double t = (phase - 1) / dt; return t * t + t + t + 1; }
            return 0;
        }

        /// <summary>
        /// A two-pole filter that stays stable while its frequency is moved (a state-variable
        /// filter): low-pass, band-pass (level 1 at its centre) and high-pass from the same state.
        /// </summary>
        sealed class Svf
        {
            double _ic1, _ic2, _a1, _a2, _a3, _k;

            public void Set(double hz, double q)
            {
                double g = Math.Tan(Math.PI * Math.Min(hz, Sr * 0.45) / Sr);
                _k = 1 / q; _a1 = 1 / (1 + g * (g + _k)); _a2 = g * _a1; _a3 = g * _a2;
            }

            public double Lp(double x) { Run(x, out _, out double v2); return v2; }
            public double Bp(double x) { Run(x, out double v1, out _); return v1 * _k; }
            public double Hp(double x) { Run(x, out double v1, out double v2); return x - _k * v1 - v2; }

            void Run(double x, out double v1, out double v2)
            {
                double v3 = x - _ic2;
                v1 = _a1 * _ic1 + _a2 * v3;
                v2 = _ic2 + _a2 * _ic1 + _a3 * v3;
                _ic1 = 2 * v1 - _ic1; _ic2 = 2 * v2 - _ic2;
            }
        }

        /// <summary>Random numbers that are the same every time (so a sound is always the same sound).</summary>
        sealed class Rng
        {
            uint _s;
            public Rng(int seed) { _s = (uint)seed * 2654435761u + 0x9E3779B9u; if (_s == 0) _s = 1; for (int i = 0; i < 8; i++) Next(); }
            public double Next() { _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5; return _s / 4294967296.0; }
            public double Bi() => Next() * 2 - 1;
        }

        /// <summary>Pink noise (equal energy in every octave: softer on the ear than white), roughly -1 to 1.</summary>
        sealed class Pink
        {
            double _b0, _b1, _b2, _b3, _b4, _b5, _b6;
            public double Next(Rng rng)
            {
                double w = rng.Bi();
                _b0 = 0.99886 * _b0 + w * 0.0555179; _b1 = 0.99332 * _b1 + w * 0.0750759; _b2 = 0.96900 * _b2 + w * 0.1538520;
                _b3 = 0.86650 * _b3 + w * 0.3104856; _b4 = 0.55000 * _b4 + w * 0.5329522; _b5 = -0.7616 * _b5 - w * 0.0168980;
                double y = (_b0 + _b1 + _b2 + _b3 + _b4 + _b5 + _b6 + w * 0.5362) * 0.2;
                _b6 = w * 0.115926;
                return y;
            }
        }

        /// <summary>A value that wanders smoothly between -1 and 1 (for the small unevenness living things and old hinges have).</summary>
        sealed class Wander
        {
            readonly Rng _rng; readonly double _step;
            double _a, _b, _c, _d, _t;
            public Wander(Rng rng, double hz) { _rng = rng; _step = hz / Sr; _a = rng.Bi(); _b = rng.Bi(); _c = rng.Bi(); _d = rng.Bi(); }
            public double Next()
            {
                _t += _step;
                if (_t >= 1) { _t -= 1; _a = _b; _b = _c; _c = _d; _d = _rng.Bi(); }
                double t = _t;
                return 0.5 * (2 * _b + (_c - _a) * t + (2 * _a - 5 * _b + 4 * _c - _d) * t * t + (3 * _b - _a - 3 * _c + _d) * t * t * t);
            }
        }
    }
}
