using System;
using System.Collections.Generic;

namespace Lenticular
{
    /// <summary>Which loop: the home screen, or one per maze skin (same order as MazeWorld.MazeSkinNames, after Home).</summary>
    public enum MusicTheme { Home, Plain, Castle, Woods, Neon, Haunted, Enchanted, Western, Space, Vampiric, Raceway, Prison, Alien, Battlefield, Hydro, Colosseum, Construction, Pitch, Labyrinth, GreatWall, Muertos }

    /// <summary>
    /// A rendered loop: a calm base layer and a "gallop" layer that plays while the clock runs.
    /// Both are stereo (interleaved left, right) and the same length.
    /// </summary>
    public sealed class LofiTrack
    {
        public string name;
        public float[] baseStem;
        public float[] gallopStem;
        public int sampleRate;
        public int channels;
    }

    /// <summary>
    /// Composes and renders the game's lofi loops entirely in code (no audio files): soft
    /// synthesized instruments, a warm low-pass, gentle tape saturation and vinyl crackle.
    /// Every loop is 16 bars: the tune played twice. The first time is the tune as it always was
    /// (keys, bass, melody), now spread between the speakers and set in a room; from the second
    /// phrase the bass starts to move and quiet percussion comes in; the second time round each
    /// skin's own extra parts join (a voice answering the melody in its gaps, a second voice
    /// singing along under it, held notes above and below, an accompaniment figure, fills into
    /// each new section). The melody itself is note for note what it was.
    /// On top is a "gallop" layer: percussion and plucks in a da-ga-DUM rhythm (an eighth then two
    /// sixteenths) that rides along while the clock is running, nudging the player to keep moving.
    /// Pure C# with no Unity calls, so it can render on a background thread.
    /// </summary>
    public static class LofiSynth
    {
        public const int SampleRate = 22050; // lofi: plenty for warm, filtered music, and half the memory
        public const int Channels = 2;
        const double TwoPi = Math.PI * 2.0;

        enum Inst { None, EPiano, Bell, MusicBox, Kalimba, Lute, Harpsichord, PizzBass, SineBass, WarmPad, SawPad, Flute, Theremin, SynthPluck, Harp, Guitar, Harmonica, SpaceLead, Organ, SquareLead, Strings, Brass, Bubble, Aulos, Guzheng, Erhu, Toll, Chop }

        /// <summary>An accompaniment figure for the second time round.</summary>
        enum Figure { None, Broken, Arp, Stabs, Chug }
        enum Perc { None, Kick, Rim, Hat, Shaker, Hoof, Brush, Tick, Tock, Chime, Jingle, Blip, Heartbeat, Rev, Clank, Warble, Snare, Boom, Splash, WarDrum, Clash, Hammer, Jackhammer, Surdo, Agogo, Whistle, Cymbal, Woodblock, Gong, Guiro }

        /// <summary>Everything that makes one theme's loop.</summary>
        sealed class Spec
        {
            public string name;
            public float bpm;
            public int[][] chords;       // 4 chords (MIDI notes), one per bar, repeated
            public int[] bassRoots;      // one per chord
            public Inst keys, bass, lead, arp;
            public bool keysHeld;        // pads hold the bar; others strike twice
            public bool strum;           // stagger chord notes like a strummed lute
            public Perc gallopA, gallopB;// gallop percussion (B layered softly on the DUM)
            public bool drums;           // soft kick + rim in the base layer
            public bool gallop = true;   // home has none
            public double cutoff = 4200; // master low-pass (Hz)
            public float crackle = 1f;
            public int seed;
            public bool harpRoll;        // keys roll up the chord in flowing eighths (a harp) instead of striking
            public bool padUnder;        // a soft held pad under the keys
            public double echo;          // >0: a spacey echo on the base layer (delay in beats)
            public bool crowd;           // a distant crowd roaring in the stands, swelling and falling
            public bool fanfare;         // the lead plays a held fanfare call at the start of each phrase
            public bool gong;            // a big gong rings in each phrase
            public bool samba;           // a samba groove in the base: surdo on the backbeat, a busy shaker; a whistle call in the gallop layer

            // ---- Depth and detail (the tune is played twice; most of these join the second time round) ----
            public Inst answer;          // a second voice that answers the melody in its gaps
            public int answerOct;        // ...moved up or down by octaves
            public Inst duet;            // a second voice singing along a few notes under the melody, in the last phrase
            public Inst air;             // a soft held note high above everything
            public Inst drone;           // the home note (and its fifth, where they fit the chord) held low
            public Inst pedal;           // each chord's root held under the bass
            public bool bed;             // a soft pad under the keys (for skins that had none)
            public Inst figure;          // an accompaniment figure...
            public Figure figureKind;    // ...of this kind...
            public int figureOct;        // ...moved up or down by octaves
            public int bassMove;         // 0: pickups into each bar; 1: also walks up the chord; 2: bounces between octaves
            public Perc ghost;           // quiet off-beat percussion, from the second phrase
            public Perc fill;            // a little run into each new section
            public Perc sprinkle;        // a few scattered hits, placed wide
            public Perc accent;          // one hit to mark the start of each section
            public bool toll;            // a bell tolling at the start of a phrase
            public bool roll;            // a snare roll swelling into each new section
            public float more = 1f;      // the level of all the added parts together (set so they sit about 8 dB under the tune)
            public Inst gliss;           // a run up the strings into each new section
            public double room = 0.2, roomSeconds = 1.2, roomDamp = 3000, roomSize = 1.0; // the space the band plays in: its level, how long it rings, how dull, how big
        }

        static Spec SpecFor(MusicTheme theme)
        {
            switch (theme)
            {
                case MusicTheme.Home: // dreamy, unhurried: Rhodes, warm pad, music-box melody
                    return new Spec
                    {
                        name = "Home", bpm = 80, seed = 11,
                        chords = new[] { new[] { 62, 66, 69, 73 }, new[] { 59, 62, 66, 69 }, new[] { 55, 59, 62, 66 }, new[] { 57, 61, 64, 66 } },
                        bassRoots = new[] { 38, 35, 31, 33 },
                        keys = Inst.EPiano, bass = Inst.SineBass, lead = Inst.Bell, arp = Inst.Kalimba,
                        drums = true, gallop = false, cutoff = 3200, crackle = 1.4f,
                    };
                case MusicTheme.Castle: // a lute, a recorder and hooves: a knight's gentle canter
                    return new Spec
                    {
                        name = "Castle", bpm = 96, seed = 23,
                        chords = new[] { new[] { 62, 65, 69 }, new[] { 60, 64, 67 }, new[] { 58, 62, 65 }, new[] { 60, 64, 67 } },
                        bassRoots = new[] { 38, 36, 34, 36 },
                        keys = Inst.Lute, bass = Inst.SineBass, lead = Inst.Flute, arp = Inst.Lute, strum = true,
                        gallopA = Perc.Hoof, gallopB = Perc.Kick, drums = false, cutoff = 3800, crackle = 0.9f,
                        // Second time round: a second lute answers the recorder, a soft viol holds the home note and its fifth, a tambourine and a tabor join. A stone hall.
                        answer = Inst.Lute, drone = Inst.WarmPad, ghost = Perc.Jingle, fill = Perc.WarDrum, more = 1.1f, room = 0.26, roomSeconds = 1.6, roomDamp = 2800, roomSize = 1.2,
                    };
                case MusicTheme.Woods: // misty and sparkling: pad, celesta, kalimba, brushes
                    return new Spec
                    {
                        name = "Wisp Woods", bpm = 92, seed = 37,
                        chords = new[] { new[] { 64, 67, 71, 74 }, new[] { 60, 64, 67, 71 }, new[] { 59, 62, 67, 71 }, new[] { 57, 62, 66, 69 } },
                        bassRoots = new[] { 40, 36, 31, 42 },
                        keys = Inst.WarmPad, keysHeld = true, bass = Inst.SineBass, lead = Inst.Bell, arp = Inst.Kalimba,
                        gallopA = Perc.Brush, gallopB = Perc.Shaker, drums = true, cutoff = 4000, crackle = 0.8f,
                        // Second time round: a flute answers the bells, a harp ripples quietly up and down the chord, wisps of chime drift across. Deep woods.
                        answer = Inst.Flute, figure = Inst.Harp, figureKind = Figure.Arp, sprinkle = Perc.Chime, ghost = Perc.Shaker, fill = Perc.Brush, room = 0.3, roomSeconds = 2.0, roomDamp = 3600, roomSize = 1.3,
                    };
                case MusicTheme.Neon: // late-night synthwave lofi: hazy saw pad, soft arps, rain-like hiss
                    return new Spec
                    {
                        name = "Neon City", bpm = 104, seed = 41,
                        chords = new[] { new[] { 56, 60, 63, 67 }, new[] { 56, 60, 63, 65 }, new[] { 55, 58, 60, 63 }, new[] { 55, 58, 63, 67 } },
                        bassRoots = new[] { 41, 37, 39, 36 },
                        keys = Inst.SawPad, keysHeld = true, bass = Inst.SineBass, lead = Inst.EPiano, arp = Inst.SynthPluck,
                        gallopA = Perc.Hat, gallopB = Perc.Shaker, drums = true, cutoff = 4600, crackle = 1.2f,
                        // Second time round: a pluck arpeggio bounces from side to side, a second Rhodes sings under the melody, the bass bounces between octaves, a high pad glows. A wide, wet street.
                        figure = Inst.SynthPluck, figureKind = Figure.Arp, figureOct = 1, duet = Inst.EPiano, air = Inst.WarmPad, bassMove = 2, ghost = Perc.Hat, fill = Perc.Rim, room = 0.24, roomSeconds = 1.5, roomDamp = 3800, roomSize = 1.1,
                    };
                case MusicTheme.Haunted: // a wind-up music box, plucked bass, clock ticks, a wobbly theremin
                    return new Spec
                    {
                        name = "Haunted House", bpm = 90, seed = 53,
                        chords = new[] { new[] { 57, 60, 64 }, new[] { 57, 60, 65 }, new[] { 57, 62, 65 }, new[] { 56, 59, 62, 64 } },
                        bassRoots = new[] { 45, 41, 38, 40 },
                        keys = Inst.MusicBox, bass = Inst.PizzBass, lead = Inst.Theremin, arp = Inst.Harpsichord,
                        gallopA = Perc.Tick, gallopB = Perc.Tock, drums = false, cutoff = 3600, crackle = 1.3f,
                        // Second time round: a second music box an octave up answers the theremin, an organ holds each chord low, a bell tolls, the bass walks, the clock ticks on. An old house.
                        answer = Inst.MusicBox, answerOct = 1, pedal = Inst.Organ, toll = true, bassMove = 1, ghost = Perc.Tick, fill = Perc.Tock, more = 0.87f, room = 0.28, roomSeconds = 1.8, roomDamp = 2400, roomSize = 1.2,
                    };
                case MusicTheme.Enchanted: // elegant and enchanted: rolling harp, a gentle flute, celesta sparkles, fairy chimes
                    return new Spec
                    {
                        name = "Enchanted Forest", bpm = 84, seed = 67,
                        // D major with a Lydian lift: Dmaj7, E/D (the raised fourth), Bm7, Gmaj7.
                        chords = new[] { new[] { 62, 66, 69, 73 }, new[] { 62, 64, 68, 71 }, new[] { 59, 62, 66, 69 }, new[] { 55, 59, 62, 66 } },
                        bassRoots = new[] { 38, 38, 35, 31 },
                        keys = Inst.Harp, harpRoll = true, padUnder = true, bass = Inst.SineBass, lead = Inst.Flute, arp = Inst.Bell,
                        gallopA = Perc.Chime, gallopB = Perc.Shaker, drums = false, cutoff = 5200, crackle = 0.45f,
                        // Second time round: a second flute joins the first in harmony, a celesta answers, a high pad shimmers, fairy chimes scatter, the harp sweeps up into each section. A glade.
                        duet = Inst.Flute, answer = Inst.Bell, air = Inst.WarmPad, sprinkle = Perc.Chime, gliss = Inst.Harp, fill = Perc.Chime, room = 0.32, roomSeconds = 2.2, roomDamp = 4200, roomSize = 1.4,
                    };
                case MusicTheme.Western: // dusty spaghetti-western lofi: twangy guitar, harmonica, upright bass, hooves and spurs
                    return new Spec
                    {
                        name = "Wild West", bpm = 96, seed = 79,
                        // A minor, falling to E: Am, G, F, E7 (the classic desert-showdown cadence).
                        chords = new[] { new[] { 57, 60, 64 }, new[] { 55, 59, 62 }, new[] { 53, 57, 60 }, new[] { 52, 56, 59, 62 } },
                        bassRoots = new[] { 45, 43, 41, 40 },
                        keys = Inst.Guitar, strum = true, bass = Inst.PizzBass, lead = Inst.Harmonica, arp = Inst.Guitar,
                        gallopA = Perc.Hoof, gallopB = Perc.Jingle, drums = true, cutoff = 3900, crackle = 1.25f,
                        // Second time round: a low twangy guitar answers the harmonica, the bass walks, a mission bell tolls, brushes shuffle. Dry desert air.
                        answer = Inst.Guitar, answerOct = -1, toll = true, bassMove = 1, ghost = Perc.Brush, fill = Perc.Tock, more = 0.8f, room = 0.19, roomSeconds = 0.9, roomDamp = 2800, roomSize = 0.9,
                    };
                case MusicTheme.Raceway: // race day: up-tempo synth chords, a bright square lead, punchy drums, engine revs
                    return new Spec
                    {
                        name = "Raceway", bpm = 118, seed = 131,
                        // E minor, driving: Em, C, G, D.
                        chords = new[] { new[] { 64, 67, 71 }, new[] { 60, 64, 67, 71 }, new[] { 55, 59, 62, 67 }, new[] { 62, 66, 69 } },
                        bassRoots = new[] { 40, 36, 31, 38 },
                        keys = Inst.SawPad, keysHeld = true, bass = Inst.SineBass, lead = Inst.SquareLead, arp = Inst.SynthPluck,
                        gallopA = Perc.Hat, gallopB = Perc.Rev, drums = true, cutoff = 5000, crackle = 0.7f,
                        // Second time round: a second lead in harmony, a pluck arpeggio bouncing side to side, the bass driving in octaves, a snare fill into each section. Open air.
                        duet = Inst.SquareLead, figure = Inst.SynthPluck, figureKind = Figure.Arp, figureOct = 1, bassMove = 2, ghost = Perc.Hat, fill = Perc.Snare, room = 0.17, roomSeconds = 0.8, roomDamp = 3600, roomSize = 0.9,
                    };
                case MusicTheme.Hydro: // a powerboat race on a sunny day: bright pad, a racing square lead, bubbly arps, splashy hats, a watery shimmer
                    return new Spec
                    {
                        name = "Hydro Race", bpm = 122, seed = 199,
                        // E major, upbeat and open: Emaj7, C#m7, Amaj7, B6 (sunny, with a lift into the turnaround).
                        chords = new[] { new[] { 64, 68, 71, 75 }, new[] { 61, 64, 68, 71 }, new[] { 57, 61, 64, 68 }, new[] { 59, 63, 66, 68 } },
                        bassRoots = new[] { 40, 37, 33, 35 },
                        keys = Inst.SawPad, keysHeld = true, bass = Inst.SineBass, lead = Inst.SquareLead, arp = Inst.Bubble,
                        gallopA = Perc.Splash, gallopB = Perc.Hat, drums = true, cutoff = 5300, crackle = 0.45f, echo = 0.25,
                        // Second time round: a kalimba answers the lead (like steel pans), bubbles arpeggiate from side to side, the bass bounces, a shaker and splash fills. Sunny and open.
                        answer = Inst.Kalimba, figure = Inst.Bubble, figureKind = Figure.Arp, figureOct = 1, bassMove = 2, ghost = Perc.Shaker, fill = Perc.Splash, more = 0.65f, room = 0.19, roomSeconds = 0.9, roomDamp = 4200, roomSize = 0.9,
                    };
                case MusicTheme.Construction: // a busy building site at full tilt: chunky strummed guitar, a punchy square lead, hammer clangs and jackhammer rattles
                    return new Spec
                    {
                        name = "Construction Site", bpm = 126, seed = 227,
                        // G minor, driving and bright: Gm, E flat, B flat, F (rock-steady and upbeat).
                        chords = new[] { new[] { 55, 58, 62 }, new[] { 51, 55, 58, 62 }, new[] { 58, 62, 65 }, new[] { 53, 57, 60 } },
                        bassRoots = new[] { 43, 39, 46, 41 },
                        keys = Inst.Guitar, strum = true, bass = Inst.SineBass, lead = Inst.SquareLead, arp = Inst.SynthPluck,
                        gallopA = Perc.Hammer, gallopB = Perc.Jackhammer, drums = true, cutoff = 5000, crackle = 0.8f,
                        // Second time round: a muted guitar chugs eighths, a second lead in harmony, the bass bounces between octaves, knocks of timber and a run of hammers into each section. A tight yard.
                        figure = Inst.Chop, figureKind = Figure.Chug, duet = Inst.SquareLead, bassMove = 2, ghost = Perc.Tock, fill = Perc.Hammer, room = 0.16, roomSeconds = 0.7, roomDamp = 3400, roomSize = 0.8,
                    };
                case MusicTheme.Pitch: // a World Cup match day: sunny strummed nylon guitar, stadium brass, a samba groove of surdo and agogo, a whistle, the crowd singing
                    return new Spec
                    {
                        name = "The Pitch", bpm = 112, seed = 241,
                        // F major, bright and celebratory: F, Dm, B flat, C7 (a terrace anthem's I-vi-IV-V).
                        chords = new[] { new[] { 60, 65, 69 }, new[] { 62, 65, 69 }, new[] { 58, 62, 65 }, new[] { 60, 64, 67, 70 } },
                        bassRoots = new[] { 41, 38, 34, 36 },
                        keys = Inst.Guitar, strum = true, padUnder = true, bass = Inst.SineBass, lead = Inst.Brass, arp = Inst.Kalimba,
                        gallopA = Perc.Agogo, gallopB = Perc.Surdo, drums = true, cutoff = 5000, crackle = 0.6f,
                        crowd = true, fanfare = true, samba = true,
                        // Second time round: a second trumpet in harmony, a little guitar chopping the off-beats, agogo bells and a tamborim run, the bass walking. A stadium.
                        duet = Inst.Brass, figure = Inst.Chop, figureKind = Figure.Stabs, figureOct = 1, bassMove = 1, ghost = Perc.Agogo, fill = Perc.Woodblock, room = 0.2, roomSeconds = 1.2, roomDamp = 3200, roomSize = 1.4,
                    };
                case MusicTheme.Muertos: // Día de los Muertos: a mariachi celebration in lofi: strummed guitar, trumpets calling out, a plucked guitarrón, a harp, güiro and maracas
                    return new Spec
                    {
                        name = "Dia De Los Muertos", bpm = 106, seed = 283,
                        // A minor, festive and bittersweet: Am, Dm, G7, E7 (the turnaround pulling home to Am).
                        chords = new[] { new[] { 57, 60, 64 }, new[] { 62, 65, 69 }, new[] { 55, 59, 62, 65 }, new[] { 52, 56, 59, 62 } },
                        bassRoots = new[] { 45, 38, 43, 40 },
                        keys = Inst.Guitar, strum = true, bass = Inst.PizzBass, lead = Inst.Brass, arp = Inst.Harp,
                        gallopA = Perc.Guiro, gallopB = Perc.Shaker, drums = true, cutoff = 4600, crackle = 0.9f,
                        fanfare = true,
                        // Second time round: a second trumpet in harmony, a violin answering, a vihuela chopping the off-beats, the bass walking, maracas, harp runs into each section. A plaza.
                        duet = Inst.Brass, answer = Inst.Erhu, figure = Inst.Chop, figureKind = Figure.Stabs, figureOct = 1, gliss = Inst.Harp, bassMove = 1, ghost = Perc.Shaker, fill = Perc.Guiro, room = 0.2, roomSeconds = 1.0, roomDamp = 3200, roomSize = 1.0,
                    };
                case MusicTheme.GreatWall: // an evening in the hills by the palace: a guzheng rolling glissandos, a singing erhu, woodblocks and a gong
                    return new Spec
                    {
                        name = "Great Wall", bpm = 88, seed = 271,
                        // D major pentatonic only (D E F# A B), no half-steps: D6, A/E-ish sus, Bm7, A sus4.
                        chords = new[] { new[] { 62, 66, 69, 71 }, new[] { 64, 69, 71, 74 }, new[] { 59, 62, 66, 69 }, new[] { 57, 62, 64, 69 } },
                        bassRoots = new[] { 38, 40, 35, 33 },
                        keys = Inst.Guzheng, harpRoll = true, padUnder = true, bass = Inst.SineBass, lead = Inst.Erhu, arp = Inst.Guzheng,
                        gallopA = Perc.Woodblock, gallopB = Perc.Cymbal, drums = true, cutoff = 4400, crackle = 0.8f, echo = 0.5, gong = true,
                        // Second time round: a bamboo flute answers the erhu, the guzheng sweeps up into each section, a soft pad holds the home note and its fifth, woodblocks tap. Hills at dusk.
                        answer = Inst.Flute, gliss = Inst.Guzheng, drone = Inst.WarmPad, ghost = Perc.Woodblock, fill = Perc.Woodblock, more = 1.25f, room = 0.28, roomSeconds = 2.0, roomDamp = 3400, roomSize = 1.4,
                    };
                case MusicTheme.Labyrinth: // deep in the Minotaur's maze: a rolling harp like a lyre, a haunting aulos, plucked lute, finger cymbals and the bull's hooves
                    return new Spec
                    {
                        name = "The Labyrinth", bpm = 92, seed = 257,
                        // E Phrygian, ancient and uneasy: Em, F (the dark flat second), Dm, then E major (the sting of the Phrygian dominant).
                        chords = new[] { new[] { 64, 67, 71 }, new[] { 65, 69, 72 }, new[] { 62, 65, 69 }, new[] { 64, 68, 71 } },
                        bassRoots = new[] { 40, 41, 38, 40 },
                        keys = Inst.Harp, harpRoll = true, padUnder = true, bass = Inst.PizzBass, lead = Inst.Aulos, arp = Inst.Lute,
                        gallopA = Perc.Hoof, gallopB = Perc.Cymbal, drums = true, cutoff = 4200, crackle = 0.9f, echo = 0.5,
                        // Second time round: a lute answers the aulos, a second pipe drones on the home note, a rattle keeps time, a frame drum and finger cymbals mark each section, the bass walks. A cavern.
                        answer = Inst.Lute, drone = Inst.Aulos, bassMove = 1, ghost = Perc.Shaker, fill = Perc.WarDrum, accent = Perc.Cymbal, more = 0.88f, room = 0.3, roomSeconds = 2.2, roomDamp = 2600, roomSize = 1.4,
                    };
                case MusicTheme.Colosseum: // games day in the arena: a strummed lyre, brass fanfares, war drums and clashing swords, the crowd roaring
                    return new Spec
                    {
                        name = "Colosseum", bpm = 104, seed = 211,
                        // D Phrygian dominant, the sound of an ancient arena: Dm, E flat, C, A (the flat second against the bright fifth).
                        chords = new[] { new[] { 62, 65, 69 }, new[] { 63, 67, 70 }, new[] { 60, 64, 67 }, new[] { 57, 61, 64, 67 } },
                        bassRoots = new[] { 38, 39, 36, 33 },
                        keys = Inst.Harp, strum = true, padUnder = true, bass = Inst.PizzBass, lead = Inst.Brass, arp = Inst.Lute,
                        gallopA = Perc.WarDrum, gallopB = Perc.Clash, drums = true, cutoff = 4400, crackle = 0.9f,
                        crowd = true, fanfare = true,
                        // Second time round: a second horn in harmony, a reed pipe answering, big drums marking each section, finger cymbals, the bass walking. An arena.
                        duet = Inst.Brass, answer = Inst.Aulos, bassMove = 1, ghost = Perc.Cymbal, fill = Perc.WarDrum, accent = Perc.WarDrum, more = 0.85f, room = 0.24, roomSeconds = 1.4, roomDamp = 3000, roomSize = 1.5,
                    };
                case MusicTheme.Battlefield: // a tank battle: tense tremolo strings, a heroic brass horn, plucked bass, a marching snare and distant booms
                    return new Spec
                    {
                        name = "Battlefield", bpm = 100, seed = 181,
                        // D minor, driving and grim: Dm, B flat, C, A (the minor-key battle cadence).
                        chords = new[] { new[] { 62, 65, 69 }, new[] { 58, 62, 65 }, new[] { 60, 64, 67 }, new[] { 57, 61, 64 } },
                        bassRoots = new[] { 38, 34, 36, 33 },
                        keys = Inst.Strings, keysHeld = true, bass = Inst.SineBass, lead = Inst.Brass, arp = Inst.PizzBass,
                        gallopA = Perc.Snare, gallopB = Perc.Boom, drums = true, cutoff = 4300, crackle = 1.0f,
                        // Second time round: a second horn in harmony, low plucked strings marching in eighths, quiet snare taps and a roll swelling into each section, a big drum on the downbeat, the bass walking. Open ground.
                        duet = Inst.Brass, figure = Inst.PizzBass, figureKind = Figure.Broken, figureOct = -1, roll = true, accent = Perc.WarDrum, bassMove = 1, ghost = Perc.Snare, more = 0.72f, room = 0.24, roomSeconds = 1.6, roomDamp = 2600, roomSize = 1.4,
                    };
                case MusicTheme.Alien: // another world: hazy pads, an eerie theremin, celesta sparkles, warbling alien chirps, a long echo
                    return new Spec
                    {
                        name = "Other Worldly", bpm = 82, seed = 163,
                        // Mysterious and unresolved: Am(add9), Fmaj7#11, Dm9, then E augmented (the chord that never settles).
                        chords = new[] { new[] { 57, 60, 64, 71 }, new[] { 53, 57, 64, 71 }, new[] { 50, 53, 57, 64 }, new[] { 52, 56, 60, 64 } },
                        bassRoots = new[] { 45, 41, 38, 40 },
                        keys = Inst.SawPad, keysHeld = true, padUnder = true, bass = Inst.SineBass, lead = Inst.Theremin, arp = Inst.Bell,
                        gallopA = Perc.Warble, gallopB = Perc.Shaker, drums = true, cutoff = 4600, crackle = 0.6f, echo = 0.5,
                        // Second time round: a glassy second voice shadows the theremin, bubbling notes answer, a high pad and a deep held bass open the space out, blips scatter wide. Vast and strange.
                        duet = Inst.SpaceLead, answer = Inst.Bubble, air = Inst.WarmPad, pedal = Inst.SineBass, sprinkle = Perc.Blip, ghost = Perc.Shaker, fill = Perc.Warble, more = 0.8f, room = 0.34, roomSeconds = 2.6, roomDamp = 3400, roomSize = 1.5,
                    };
                case MusicTheme.Prison: // a breakout at night: tense tremolo strings, a sparse Rhodes motif, low thumps, cell-door clanks
                    return new Spec
                    {
                        name = "Prison Break", bpm = 88, seed = 149,
                        // C minor, creeping: Cm, Ab, Fm, G7 (the dominant hangs, so the loop never quite rests).
                        chords = new[] { new[] { 60, 63, 67 }, new[] { 56, 60, 63 }, new[] { 53, 56, 60 }, new[] { 55, 59, 62, 65 } },
                        bassRoots = new[] { 36, 32, 29, 31 },
                        keys = Inst.Strings, keysHeld = true, padUnder = true, bass = Inst.SineBass, lead = Inst.EPiano, arp = Inst.PizzBass,
                        gallopA = Perc.Clank, gallopB = Perc.Kick, drums = true, cutoff = 3700, crackle = 1.15f,
                        // Second time round: a harmonica answers the Rhodes from down the block, low plucked strings creep in eighths, a drip ticks. A concrete corridor.
                        answer = Inst.Harmonica, figure = Inst.PizzBass, figureKind = Figure.Broken, figureOct = -1, ghost = Perc.Tick, fill = Perc.Tock, more = 1.1f, room = 0.26, roomSeconds = 1.7, roomDamp = 2200, roomSize = 1.2,
                    };
                case MusicTheme.Vampiric: // a gothic castle at midnight: pipe organ, harpsichord, a slow heartbeat
                    return new Spec
                    {
                        name = "Vampiric", bpm = 80, seed = 113,
                        // D minor, down through B flat and G minor to a tense A7 (the classic gothic minor descent).
                        chords = new[] { new[] { 62, 65, 69 }, new[] { 58, 62, 65 }, new[] { 55, 58, 62 }, new[] { 57, 61, 64, 67 } },
                        bassRoots = new[] { 38, 34, 31, 33 },
                        keys = Inst.Organ, keysHeld = true, bass = Inst.PizzBass, lead = Inst.Harpsichord, arp = Inst.Harpsichord,
                        gallopA = Perc.Heartbeat, gallopB = Perc.Tock, drums = false, cutoff = 3700, crackle = 1.4f,
                        // Second time round: the harpsichord runs broken chords under the tune, high strings shiver, the organ pedals hold each chord, a church bell tolls, the bass walks. A cathedral.
                        figure = Inst.Harpsichord, figureKind = Figure.Broken, air = Inst.Strings, pedal = Inst.Organ, toll = true, bassMove = 1, more = 0.8f, room = 0.36, roomSeconds = 3.0, roomDamp = 2600, roomSize = 1.6,
                    };
                case MusicTheme.Space: // drifting in orbit: hazy synth pads, an echoing synth lead, a sci-fi arpeggio, blips
                    return new Spec
                    {
                        name = "Space Station", bpm = 78, seed = 97,
                        // Fmaj7, G6, Em7, Am9: open, floating chords.
                        chords = new[] { new[] { 53, 57, 60, 64 }, new[] { 55, 59, 62, 64 }, new[] { 52, 55, 59, 62 }, new[] { 57, 60, 64, 71 } },
                        bassRoots = new[] { 41, 43, 40, 45 },
                        keys = Inst.SawPad, keysHeld = true, padUnder = true, bass = Inst.SineBass, lead = Inst.SpaceLead, arp = Inst.SynthPluck,
                        gallopA = Perc.Blip, gallopB = Perc.Hat, drums = true, cutoff = 4800, crackle = 0.6f, echo = 0.75,
                        // Second time round: slow glassy bells answer the lead, a high pad and a deep held bass open the space out, blips scatter wide. A long, wide room.
                        answer = Inst.Bell, air = Inst.WarmPad, pedal = Inst.SineBass, sprinkle = Perc.Blip, fill = Perc.Blip, room = 0.34, roomSeconds = 2.8, roomDamp = 3600, roomSize = 1.6,
                    };
                default: // Plain: classic lofi: Rhodes, round bass, soft hats
                    return new Spec
                    {
                        name = "Plain", bpm = 100, seed = 7,
                        chords = new[] { new[] { 60, 64, 67, 71 }, new[] { 57, 60, 64, 67 }, new[] { 53, 57, 60, 64 }, new[] { 55, 59, 62, 64 } },
                        bassRoots = new[] { 36, 33, 29, 31 },
                        keys = Inst.EPiano, bass = Inst.SineBass, lead = Inst.EPiano, arp = Inst.SynthPluck,
                        gallopA = Perc.Hat, gallopB = Perc.Shaker, drums = true, cutoff = 4200, crackle = 1f,
                        // Second time round: a kalimba answers the Rhodes, a warm pad comes in under the keys with a high note above, the bass walks, ghost hats and a brushed fill. A small room.
                        answer = Inst.Kalimba, bed = true, air = Inst.WarmPad, bassMove = 1, ghost = Perc.Hat, fill = Perc.Brush, room = 0.19, roomSeconds = 0.9, roomDamp = 3200, roomSize = 0.8,
                    };
            }
        }

        // ---------------- Arrangement ----------------

        /// <summary>Every skin's loop is set to this loudness with the gallop layer in (LUFS), so one music volume suits them all.</summary>
        const double Loudness = -15.5;

        /// <summary>...and its highest sample is never above this.</summary>
        const float MaxPeak = 0.75f;

        /// <summary>
        /// Render one theme's loop. <paramref name="additions"/> false leaves out what the tune
        /// gained when it was enriched (the second time round and the added parts): just the
        /// original eight bars, for comparing.
        /// </summary>
        public static LofiTrack Render(MusicTheme theme, bool additions = true)
        {
            var s = SpecFor(theme);
            const int stepsPerBar = 16;
            double stepSec = 60.0 / s.bpm / 4.0;
            int tuneLen = (int)Math.Round(8 * stepsPerBar * stepSec * SampleRate);   // the tune: eight bars
            var rng = new Random(s.seed);

            // Lofi swing: the off-beat sixteenths land a touch late. (Bar 8 starts exactly one tune's length in.)
            int At(int bar, int step)
            {
                double t = (bar % 8 * stepsPerBar + step) * stepSec;
                if (step % 2 == 1) t += stepSec * 0.16;
                return bar / 8 * tuneLen + (int)(t * SampleRate);
            }
            double beat = stepSec * 4;

            // ---- The tune itself: eight bars, exactly the notes it always had (now placed between the speakers) ----
            var tuneBuf = new Stem(tuneLen);
            var gallopTune = new Stem(tuneLen);

            // Melody rhythm motifs (8th-note grid), shared across bars so the tune hangs together.
            bool[] motifA = Motif(rng), motifB = Motif(rng);
            int prevLead = s.chords[0][0] + 12;
            var tune = new int[8, 8];       // the melody's notes, for the voice that sings along under it later

            for (int bar = 0; bar < 8; bar++)
            {
                var chord = s.chords[bar % 4];
                int root = s.bassRoots[bar % 4];

                if (s.padUnder)
                    foreach (int n in chord) Note(tuneBuf, Inst.WarmPad, At(bar, 0), beat * 4.0, n - 12, 0.45f);

                // Keys: pads hold the bar; a harp rolls up the chord over two octaves and back down
                // (low strings to the left, high to the right); others strike on 1 and the "and" of 2.
                if (s.harpRoll)
                    for (int e = 0; e < 8; e++)
                    {
                        int k = e < 6 ? e : 10 - e; // up six notes, then two back down
                        int note = chord[k % chord.Length] + 12 * (k / chord.Length) - 12;
                        Note(tuneBuf, s.keys, At(bar, e * 2), beat * 2.0, note, e == 0 ? 0.85f : 0.6f, -0.4f + 0.16f * k);
                    }
                else if (s.keysHeld)
                    for (int k = 0; k < chord.Length; k++) Note(tuneBuf, s.keys, At(bar, 0), beat * 4.0, chord[k], 0.8f, Spread(k, chord.Length, 0.35f));
                else
                    for (int k = 0; k < chord.Length; k++)
                    {
                        int strum = s.strum ? (int)(k * 0.018 * SampleRate) : 0;
                        float pan = Spread(k, chord.Length, 0.45f);
                        Note(tuneBuf, s.keys, At(bar, 0) + strum, beat * 1.4, chord[k], 0.8f, pan);
                        Note(tuneBuf, s.keys, At(bar, 6) + strum, beat * 2.2, chord[k], 0.5f, pan);
                    }

                // Bass: beats 1 and 3 in the base; the gallop layer adds the two quick notes after each.
                Note(tuneBuf, s.bass, At(bar, 0), beat * 0.9, root, 0.9f);
                Note(tuneBuf, s.bass, At(bar, 8), beat * 0.9, root + (bar % 2 == 1 ? 7 : 0), 0.75f);

                if (s.drums)
                {
                    Hit(tuneBuf, Perc.Kick, At(bar, 0), 0.8f);
                    Hit(tuneBuf, Perc.Kick, At(bar, 8), 0.6f);
                    Hit(tuneBuf, Perc.Rim, At(bar, 4), 0.6f, 0.15f);
                    Hit(tuneBuf, Perc.Rim, At(bar, 12), 0.7f, 0.15f);
                }

                // Samba: the big surdo answers on the backbeat (the second one louder), a shaker keeps
                // the sixteenths busy, and a light snare rolls in before each phrase turns over.
                if (s.samba)
                {
                    Hit(tuneBuf, Perc.Surdo, At(bar, 4), 0.55f, -0.15f);
                    Hit(tuneBuf, Perc.Surdo, At(bar, 12), 0.85f, -0.15f);
                    Hit(tuneBuf, Perc.Surdo, At(bar, 15), 0.35f, -0.15f);
                    for (int st = 0; st < 16; st++) Hit(tuneBuf, Perc.Shaker, At(bar, st), st % 4 == 2 ? 0.7f : 0.38f, 0.4f);
                    if (bar % 4 == 3)
                        for (int st = 12; st < 16; st++) Hit(tuneBuf, Perc.Snare, At(bar, st), 0.18f + 0.06f * (st - 12), 0.2f);
                }

                // Gong: a big gong rings in every phrase.
                if (s.gong && bar % 4 == 0) Hit(tuneBuf, Perc.Gong, At(bar, 0), 0.7f, -0.1f);

                // Fanfare: at the start of each phrase the horns call out (a rising root-fifth-octave,
                // the last note held), in place of the melody for that bar.
                bool fanfareBar = s.fanfare && bar % 4 == 0;
                if (fanfareBar)
                {
                    int r = chord[0] + 12;
                    Note(tuneBuf, s.lead, At(bar, 0), stepSec * 1.6, r, 0.75f);
                    Note(tuneBuf, s.lead, At(bar, 2), stepSec * 1.6, r + 7, 0.7f);
                    Note(tuneBuf, s.lead, At(bar, 4), stepSec * 7.0, r + 12, 0.85f);
                    Note(tuneBuf, s.lead, At(bar, 4), stepSec * 7.0, r + 7, 0.45f, -0.3f); // a second horn a fifth below
                    prevLead = r + 12;
                }

                // Lead melody on the 8th-note grid: chord tones an octave up, moving by small steps.
                var motif = (bar / 2) % 2 == 0 ? motifA : motifB;
                for (int e = 0; e < 8 && !fanfareBar; e++)
                {
                    if (!motif[e]) continue;
                    if (bar % 4 == 3 && e >= 6) continue; // breathe at the end of each phrase
                    int note = NearestChordTone(chord, prevLead, rng);
                    prevLead = note;
                    tune[bar, e] = note;
                    float vel = e % 2 == 0 ? 0.7f : 0.5f;
                    Note(tuneBuf, s.lead, At(bar, e * 2), stepSec * 2 * 1.6, note, vel);
                }

                if (!s.gallop) continue;

                // ---- Gallop layer: da-ga-DUM on every beat (steps 0, 2, 3 of each beat), stepping from side to side ----
                for (int b = 0; b < 4; b++)
                {
                    int st = b * 4;
                    Hit(gallopTune, s.gallopA, At(bar, st), 0.75f, -0.3f);
                    Hit(gallopTune, s.gallopA, At(bar, st + 2), 0.45f, 0.3f);
                    Hit(gallopTune, s.gallopA, At(bar, st + 3), 0.6f);
                    if (s.gallopB != Perc.None) Hit(gallopTune, s.gallopB, At(bar, st + 3), 0.35f, 0.35f);
                }
                // Samba whistle: the leader's call (short, short, long) at the end of each phrase.
                if (s.samba && bar % 4 == 3)
                {
                    Hit(gallopTune, Perc.Whistle, At(bar, 8), 0.55f, -0.3f);
                    Hit(gallopTune, Perc.Whistle, At(bar, 10), 0.55f, -0.3f);
                    Hit(gallopTune, Perc.Whistle, At(bar, 12), 0.7f, -0.3f);
                }
                // Bass completes its gallop: two quick notes after beats 1 and 3.
                foreach (int st in new[] { 2, 3, 10, 11 })
                    Note(gallopTune, s.bass, At(bar, st), stepSec * 0.9, root + (st % 2 == 1 ? 12 : 0), 0.55f);
                // Plucked arpeggio galloping up the chord on beats 2 and 4, crossing from one side to the other.
                foreach (int st0 in new[] { 4, 12 })
                    for (int k = 0; k < 3; k++)
                    {
                        int st = st0 + (k == 0 ? 0 : k + 1);
                        int n = chord[(k + bar) % chord.Length] + 12;
                        Note(gallopTune, s.arp, At(bar, st), stepSec * 1.5, n, k == 0 ? 0.55f : 0.4f, (st0 == 4 ? 1 : -1) * 0.35f * (k - 1));
                    }
            }

            // ---- The loop: the tune twice over, and on top of it the parts that make the second time fuller ----
            Stem baseBuf = additions ? tuneBuf.Twice() : tuneBuf, gallopBuf = additions ? gallopTune.Twice() : gallopTune;
            int len = baseBuf.n;

            if (additions)
            {
                // The added parts roll their own dice, so the melody (which came from the first) is note for note what it always was.
                var dice = new Random(s.seed * 31 + 7);
                var extra = new Stem(len);          // the added parts on their own, mixed in at the end at this skin's level
                int answerMid = 64 + 12 * s.answerOct, prevAnswer = answerMid;

                for (int bar = 0; bar < 16; bar++)
                {
                    var chord = s.chords[bar % 4];
                    int root = s.bassRoots[bar % 4], nextRoot = s.bassRoots[(bar + 1) % 4];
                    bool second = bar >= 8;         // the second time round
                    bool lastPhrase = bar >= 12;
                    bool turn = bar % 8 == 7;       // the bar that leads into a new section
                    bool fanfareBar = s.fanfare && bar % 4 == 0;
                    var motif = (bar / 2) % 2 == 0 ? motifA : motifB;

                    // The bass starts to move: from the second phrase a pickup leads into each bar; the
                    // second time round it walks up the chord or bounces between octaves.
                    if (second && s.bassMove == 2)
                        foreach (int st in new[] { 2, 6, 10, 14 }) Note(extra, s.bass, At(bar, st), stepSec * 1.3, root + 12, 0.3f);
                    else
                    {
                        if (second && s.bassMove == 1)
                        {
                            Note(extra, s.bass, At(bar, 4), beat * 0.8, Above(chord, root), 0.5f);
                            Note(extra, s.bass, At(bar, 12), stepSec * 1.8, bar % 2 == 1 ? root + 12 : Fits(chord, root + 7) ? root + 7 : Above(chord, root), 0.46f);
                        }
                        if (bar >= 4) Note(extra, s.bass, At(bar, 14), stepSec * 1.8, Approach(chord, root, nextRoot), 0.46f);
                    }

                    if (second)
                    {
                        // Held notes: a pad under the keys, each chord's root under the bass, the home note
                        // (and its fifth) as a drone, a soft note high above.
                        if (s.bed && !s.padUnder)
                            foreach (int n in chord) Note(extra, Inst.WarmPad, At(bar, 0), beat * 4.0, n - 12, 0.38f);
                        if (s.pedal != Inst.None) Note(extra, s.pedal, At(bar, 0), beat * 4.0, root, 0.42f);
                        if (s.drone != Inst.None)
                        {
                            int home = s.bassRoots[0] + 12;
                            if (Sits(chord, home)) Note(extra, s.drone, At(bar, 0), beat * 4.0, home, 0.5f, -0.25f);
                            if (Sits(chord, home + 7)) Note(extra, s.drone, At(bar, 0), beat * 4.0, home + 7, 0.4f, 0.25f);
                        }
                        if (s.air != Inst.None)
                        {
                            Note(extra, s.air, At(bar, 0), beat * 4.0, Raise(chord[1 % chord.Length], 74), lastPhrase ? 0.36f : 0.28f);
                            if (lastPhrase) Note(extra, s.air, At(bar, 0), beat * 4.0, Raise(chord[2 % chord.Length], 69), 0.26f);
                        }

                        // The accompaniment figure.
                        int lift = 12 * s.figureOct;
                        switch (s.figureKind)
                        {
                            case Figure.Broken: // the chord broken into running eighths: low, high, middle, high
                            {
                                int[] order = chord.Length > 3 ? new[] { 0, 2, 1, 3 } : new[] { 0, 2, 1, 2 };
                                for (int e = 0; e < 8; e++)
                                    Note(extra, s.figure, At(bar, e * 2), stepSec * 1.9, chord[order[e % 4]] + lift, e % 2 == 0 ? 0.32f : 0.26f, -0.4f);
                                break;
                            }
                            case Figure.Arp: // up the chord and back down in eighths, bouncing from side to side
                            {
                                int[] order = { 0, 1, 2, 3, 2, 1, 0, 1 };
                                for (int e = 0; e < 8; e++)
                                {
                                    int k = order[e];
                                    Note(extra, s.figure, At(bar, e * 2), stepSec * 1.9, chord[k % chord.Length] + 12 * (k / chord.Length) + lift, e % 4 == 0 ? 0.28f : 0.23f, e % 2 == 0 ? -0.6f : 0.6f);
                                }
                                break;
                            }
                            case Figure.Stabs: // the chord chopped short on the off-beats
                                foreach (int st in new[] { 2, 6, 10, 14 })
                                    for (int k = Math.Max(0, chord.Length - 3); k < chord.Length; k++)
                                        Note(extra, s.figure, At(bar, st) + (int)(k * 0.012 * SampleRate), stepSec, chord[k] + lift, st % 8 == 6 ? 0.32f : 0.26f, -0.5f + 0.08f * k);
                                break;
                            case Figure.Chug: // the root and its fifth chugging in eighths
                                for (int e = 0; e < 8; e++)
                                {
                                    float v = e % 2 == 0 ? 0.34f : 0.24f;
                                    Note(extra, s.figure, At(bar, e * 2), stepSec, root + 12 + lift, v, -0.35f);
                                    if (Fits(chord, root + 7)) Note(extra, s.figure, At(bar, e * 2), stepSec, root + 19 + lift, v * 0.8f, -0.3f);
                                }
                                break;
                        }

                        // A few scattered hits, placed wide.
                        if (s.sprinkle != Perc.None)
                            for (int k = 0; k < 2; k++)
                                Hit(extra, s.sprinkle, At(bar, dice.Next(16)), 0.2f + 0.25f * (float)dice.NextDouble(), (float)(dice.NextDouble() * 1.6 - 0.8));

                        // In the last phrase a second voice sings along under the melody.
                        if (lastPhrase && s.duet != Inst.None && !fanfareBar)
                            for (int e = 0; e < 8; e++)
                            {
                                int under = tune[bar - 8, e] > 0 ? Under(chord, tune[bar - 8, e]) : 0;
                                if (under > 0) Note(extra, s.duet, At(bar, e * 2), stepSec * 2 * 1.6, under, (e % 2 == 0 ? 0.7f : 0.5f) * 0.55f, -0.35f);
                            }

                        // The answering voice: it speaks where the melody rests, a few notes a bar at most,
                        // moving by small steps of its own, and leaves the turn-around clear.
                        if (s.answer != Inst.None)
                        {
                            int count = 0, lastSlot = -9;
                            for (int e = 0; e < 8; e++)
                            {
                                bool taken = fanfareBar ? e < 6 : tune[bar - 8, e] > 0;
                                if (taken || e - lastSlot < 2 || count >= 3 || (turn && e >= 6)) continue;
                                int gap = 1;
                                while (gap < 3 && e + gap < 8 && !(fanfareBar ? e + gap < 6 : tune[bar - 8, e + gap] > 0)) gap++;
                                prevAnswer = AnswerNote(chord, prevAnswer, answerMid, dice);
                                Note(extra, s.answer, At(bar, e * 2), stepSec * 2 * gap * 0.95, prevAnswer, 0.42f + 0.08f * (float)dice.NextDouble(), 0.4f);
                                lastSlot = e; count++;
                            }
                        }
                    }

                    // Quiet off-beat percussion from the second phrase on (not every off-beat, and never twice the same).
                    if (bar >= 4 && s.ghost != Perc.None)
                    {
                        foreach (int st in new[] { 2, 6, 10, 14 })
                            if (dice.NextDouble() < 0.78) Hit(extra, s.ghost, At(bar, st), 0.14f + 0.12f * (float)dice.NextDouble(), -0.45f);
                        if (second && dice.NextDouble() < 0.5) Hit(extra, s.ghost, At(bar, 7), 0.12f, -0.45f);
                    }

                    // Into each new section: a little run (longer the second time), a snare roll swelling, a sweep up the strings.
                    if (turn && s.fill != Perc.None)
                    {
                        int from = bar == 15 ? 10 : 12;
                        for (int st = from; st < 16; st++)
                            Hit(extra, s.fill, At(bar, st), (0.2f + 0.05f * (st - from)) * (bar == 15 ? 1.15f : 1f), -0.4f + 0.8f * (st - from) / (15 - from));
                    }
                    if (turn && s.roll)
                        for (int k = 0; k < 16; k++)
                            Hit(extra, Perc.Snare, At(bar, 8) + (int)(k * stepSec * 0.5 * SampleRate), 0.07f + 0.016f * k, 0.15f);
                    if (turn && s.gliss != Inst.None)
                        for (int k = 0; k < 8; k++)
                            Note(extra, s.gliss, At(bar, 12) + (int)(k * stepSec * 0.5 * SampleRate), beat, chord[k % chord.Length] + 12 * (k / chord.Length), 0.22f + 0.03f * k, -0.5f + k / 7f);

                    // The start of a section: one hit to mark it; from the second phrase, a bell tolls on the home note.
                    if (bar % 8 == 0 && s.accent != Perc.None) Hit(extra, s.accent, At(bar, 0), 0.5f, 0.15f);
                    if (s.toll && bar % 4 == 0 && bar >= 4) Note(extra, Inst.Toll, At(bar, 0), beat * 4.0, s.bassRoots[0] + 12, 0.5f, -0.15f);
                }
                for (int i = 0; i < len; i++) { baseBuf.l[i] += extra.l[i] * s.more; baseBuf.r[i] += extra.r[i] * s.more; }
            }

            if (s.crowd) Crowd(baseBuf, beat * 16, rng);
            if (s.echo > 0) Echo(baseBuf, (int)(s.echo * beat * SampleRate), 0.38f);
            Room(baseBuf, s.room, s.roomSeconds, s.roomDamp, s.roomSize);
            Room(gallopBuf, s.room * 0.6, s.roomSeconds, s.roomDamp, s.roomSize);
            Vinyl(baseBuf, s.crackle, rng);
            Master(baseBuf, s.cutoff);
            Master(gallopBuf, s.cutoff);

            // Level both layers together: the full mix at the same loudness for every skin, its peaks comfortably below clipping.
            float peak = 0f;
            for (int i = 0; i < len; i++)
                peak = Math.Max(peak, Math.Max(Math.Abs(baseBuf.l[i] + gallopBuf.l[i]), Math.Abs(baseBuf.r[i] + gallopBuf.r[i])));
            float scale = peak > 0f ? (float)Math.Pow(10, (Loudness - Lufs(baseBuf, gallopBuf)) / 20) : 1f;
            if (peak * scale > MaxPeak) scale = MaxPeak / peak;

            return new LofiTrack { name = s.name, baseStem = baseBuf.Interleaved(scale), gallopStem = s.gallop ? gallopBuf.Interleaved(scale) : null, sampleRate = SampleRate, channels = Channels };
        }

        /// <summary>One layer of a loop being built: left and right.</summary>
        sealed class Stem
        {
            public readonly float[] l, r;
            public readonly int n;
            public Stem(int n) { this.n = n; l = new float[n]; r = new float[n]; }

            /// <summary>This layer played twice over, end to end.</summary>
            public Stem Twice()
            {
                var d = new Stem(n * 2);
                Array.Copy(l, 0, d.l, 0, n); Array.Copy(l, 0, d.l, n, n);
                Array.Copy(r, 0, d.r, 0, n); Array.Copy(r, 0, d.r, n, n);
                return d;
            }

            public float[] Interleaved(float scale)
            {
                var d = new float[n * 2];
                for (int i = 0; i < n; i++) { d[i * 2] = l[i] * scale; d[i * 2 + 1] = r[i] * scale; }
                return d;
            }
        }

        /// <summary>Where the k-th of several notes sits between the speakers, spread evenly from -width (left) to +width (right).</summary>
        static float Spread(int k, int count, float width) => count <= 1 ? 0f : -width + 2f * width * k / (count - 1);

        /// <summary>Is this note one of the chord's (in any octave)?</summary>
        static bool Fits(int[] chord, int note)
        {
            foreach (int c in chord) if ((c - note) % 12 == 0) return true;
            return false;
        }

        /// <summary>Can this note be held against the chord without grating (no chord note a semitone from it)?</summary>
        static bool Sits(int[] chord, int note)
        {
            foreach (int c in chord)
            {
                int d = ((c - note) % 12 + 12) % 12;
                if (d == 1 || d == 11) return false;
            }
            return true;
        }

        /// <summary>The chord note next above this one.</summary>
        static int Above(int[] chord, int note)
        {
            int best = note + 12;
            foreach (int c in chord)
            {
                int d = ((c - note) % 12 + 12) % 12;
                if (d > 0 && note + d < best) best = note + d;
            }
            return best;
        }

        /// <summary>A bass note leading into the next bar: the chord note nearest the next root (not that root itself, nor the one just played).</summary>
        static int Approach(int[] chord, int root, int nextRoot)
        {
            int best = root + 7, bestDist = int.MaxValue;
            foreach (int c in chord)
                for (int o = -12; o <= 12; o += 12)
                {
                    int p = root + ((c - root) % 12 + 12) % 12 + o;
                    if (p == nextRoot || p == root || p < root - 7 || p > root + 12) continue;
                    int dist = Math.Abs(p - nextRoot);
                    if (dist < bestDist) { bestDist = dist; best = p; }
                }
            return best;
        }

        /// <summary>The same note, moved up by octaves until it is at least <paramref name="floor"/>.</summary>
        static int Raise(int note, int floor)
        {
            while (note < floor) note += 12;
            return note;
        }

        /// <summary>A harmony note under a melody note: the nearest chord note at least a minor third below it (0: none within a sixth).</summary>
        static int Under(int[] chord, int note)
        {
            int best = 0;
            foreach (int c in chord)
            {
                int d = ((note - c) % 12 + 12) % 12;
                if (d >= 3 && d <= 9 && note - d > best) best = note - d;
            }
            return best;
        }

        /// <summary>The next note of an answering line: a chord note close to its last one (usually the closest), kept near its own register.</summary>
        static int AnswerNote(int[] chord, int prev, int mid, Random dice)
        {
            var options = new List<int>();
            foreach (int c in chord)
                for (int p = c - 36; p <= c + 36; p += 12)
                    if (p >= mid - 9 && p <= mid + 9 && p != prev) options.Add(p);
            if (options.Count == 0) return prev;
            options.Sort((a, b) => Math.Abs(a - prev).CompareTo(Math.Abs(b - prev)));
            return options[dice.NextDouble() < 0.6 ? 0 : Math.Min(1, options.Count - 1)];
        }

        /// <summary>
        /// A crowd far off in the stands, all around: a bed of soft, band-limited noise with a hint
        /// of voices (two vowel-like resonances), swelling into a roar over the first two bars of
        /// each phrase and settling back to a murmur. Each side has its own crowd. It wraps round
        /// the loop, so it stays seamless.
        /// </summary>
        static void Crowd(Stem buf, double phraseSeconds, Random rng)
        {
            int n = buf.n;
            int phrase = (int)(phraseSeconds * SampleRate); // 4 bars
            // Two resonators (around 500 Hz and 1100 Hz: "ah" and "eh" from many voices).
            double w1 = TwoPi * 520 / SampleRate, w2 = TwoPi * 1150 / SampleRate;
            foreach (var side in new[] { buf.l, buf.r })
            {
                double lp = 0, lp2 = 0, b1 = 0, b1v = 0, b2 = 0, b2v = 0;
                for (int i = 0; i < n + 2000; i++)
                {
                    double w = rng.NextDouble() * 2 - 1;
                    lp += (w - lp) * 0.25;
                    lp2 += (lp - lp2) * 0.25;
                    // Simple resonators (damped springs driven by the noise).
                    b1v += (lp - b1) * w1 * w1 - b1v * 0.06; b1 += b1v;
                    b2v += (lp - b2) * w2 * w2 - b2v * 0.09; b2 += b2v;
                    if (i < 2000) continue; // (let the filters settle first)
                    int k = i - 2000;
                    double pos = (k % phrase) / (double)phrase;     // 0..1 through the phrase
                    double swell = pos < 0.5 ? Math.Sin(pos / 0.5 * Math.PI) : 0;
                    double level = 0.35 + 0.9 * swell * swell;
                    side[k % n] += (float)((lp2 * 0.6 + b1 * 0.5 + b2 * 0.3) * level * 0.05);
                }
            }
        }

        static bool[] Motif(Random rng)
        {
            var m = new bool[8];
            m[0] = true;
            for (int i = 1; i < 8; i++) m[i] = rng.NextDouble() < 0.45;
            return m;
        }

        static int NearestChordTone(int[] chord, int prev, Random rng)
        {
            // Candidates: chord tones in the lead's octave; pick close to the last note, sometimes a leap.
            var options = new List<int>();
            foreach (int c in chord) { options.Add(c + 12); options.Add(c + 24); }
            options.Sort((a, b) => Math.Abs(a - prev).CompareTo(Math.Abs(b - prev)));
            int pick = rng.NextDouble() < 0.7 ? rng.Next(Math.Min(2, options.Count)) : rng.Next(Math.Min(4, options.Count));
            return Math.Max(64, Math.Min(86, options[pick]));
        }

        // ---------------- Instruments ----------------

        static double Mtof(double m) => 440.0 * Math.Pow(2.0, (m - 69.0) / 12.0);

        /// <summary>
        /// Left and right gains for a place between the speakers (-1 left, 0 centre, 1 right).
        /// A note in the centre is at full level on both sides (as loud in each as the mono mix
        /// used to be, so the tape saturation bites as it always did).
        /// </summary>
        static void Pan(float pan, out float gl, out float gr)
        {
            double a = (Math.Max(-1f, Math.Min(1f, pan)) + 1) * Math.PI / 4;
            gl = (float)(Math.Sqrt(2) * Math.Cos(a)); gr = (float)(Math.Sqrt(2) * Math.Sin(a));
        }

        /// <summary>
        /// Add one note, at a place between the speakers. The buffer wraps, so tails ring on into
        /// the start of the loop (seamless). Pads are wide by nature: their three detuned voices
        /// sit left, centre and right.
        /// </summary>
        static void Note(Stem buf, Inst inst, int start, double dur, int midi, float vel, float pan = 0f)
        {
            double f = Mtof(midi);
            int n = buf.n;
            switch (inst)
            {
                case Inst.None: return;
                case Inst.Lute: Pluck(buf, start, f, vel * 0.32f, 0.996, 0.45, 2.2, pan); return;
                case Inst.Harpsichord: Pluck(buf, start, f, vel * 0.22f, 0.994, 0.85, 1.6, pan); return;
                case Inst.PizzBass: Pluck(buf, start, f, vel * 0.55f, 0.985, 0.35, 0.9, pan); return;
                case Inst.Harp: Pluck(buf, start, f, vel * 0.3f, 0.9985, 0.55, 2.6, pan); return; // bright, long-ringing strings
                case Inst.Guitar: Pluck(buf, start, f, vel * 0.3f, 0.9975, 0.8, 2.2, pan); return; // twangy steel-string guitar
                case Inst.Guzheng: Pluck(buf, start, f, vel * 0.26f, 0.9982, 0.95, 2.6, pan); Pluck(buf, start, f * 2.0, vel * 0.06f, 0.997, 0.9, 1.2, pan); return; // the guzheng: bright silk-and-steel strings that ring
                case Inst.Chop: Pluck(buf, start, f, vel * 0.3f, 0.972, 0.75, 0.4, pan); return; // a guitar string choked straight after it's struck
            }

            double release = inst == Inst.WarmPad || inst == Inst.SawPad ? 0.7 : inst == Inst.Strings ? 0.5 : inst == Inst.Brass ? 0.15 : inst == Inst.SpaceLead ? 0.35 : inst == Inst.Organ ? 0.25 : inst == Inst.SquareLead ? 0.1
                : inst == Inst.Flute || inst == Inst.Theremin || inst == Inst.Harmonica || inst == Inst.Aulos || inst == Inst.Erhu ? 0.12 : 0.08;
            double ring = inst == Inst.Bell || inst == Inst.MusicBox || inst == Inst.Kalimba || inst == Inst.EPiano ? 2.5 : inst == Inst.Bubble ? 0.35 : inst == Inst.Toll ? 3.4 : dur + release;
            int total = (int)(Math.Min(ring, dur + release + 2.0) * SampleRate);
            double phase = 0, lp = 0, lp2 = 0, sd = 0, sd2 = 0;
            double pianoDecay = 1.6 * Math.Pow(220.0 / f, 0.3);   // (the Rhodes rings longer the lower the note)
            var noise = new Random(midi * 7919 + start);
            Pan(pan, out float gl, out float gr);
            float[] left = buf.l, right = buf.r;
            int idx = start % n;

            for (int k = 0; k < total; k++)
            {
                double t = (double)k / SampleRate;
                double rel = t > dur ? Math.Exp(-(t - dur) / release) : 1.0;
                double y, side = 0;   // (side: what differs between left and right, for the wide instruments)
                switch (inst)
                {
                    case Inst.EPiano: // soft Rhodes: FM with a fading bell-like edge, gentle tremolo
                    {
                        double env = Atk(t, 0.006) * Math.Exp(-t / pianoDecay);
                        double fmIndex = 1.1 * Math.Exp(-t / 0.25) + 0.2;
                        y = Math.Sin(TwoPi * f * t + fmIndex * Math.Sin(TwoPi * f * t)) * env * (1 + 0.07 * Math.Sin(TwoPi * 4.5 * t)) * 0.2;
                        break;
                    }
                    case Inst.Bell: // celesta-ish
                    {
                        double env = Atk(t, 0.002) * Math.Exp(-t / 1.1);
                        y = Math.Sin(TwoPi * f * t + 1.5 * Math.Exp(-t / 0.35) * Math.Sin(TwoPi * 3.5 * f * t)) * env * 0.13;
                        rel = 1.0;
                        break;
                    }
                    case Inst.MusicBox: // wind-up music box: bright, short, a little metallic
                    {
                        double env = Atk(t, 0.001) * Math.Exp(-t / 0.7);
                        y = (Math.Sin(TwoPi * f * t + 1.2 * Math.Exp(-t / 0.15) * Math.Sin(TwoPi * 4.0 * f * t)) + 0.2 * Math.Sin(TwoPi * 2 * f * t)) * env * 0.14;
                        rel = 1.0;
                        break;
                    }
                    case Inst.Kalimba: // thumb piano: round tone with a brief clicky overtone
                    {
                        double env = Atk(t, 0.002) * Math.Exp(-t / 0.55);
                        y = (Math.Sin(TwoPi * f * t) + 0.3 * Math.Sin(TwoPi * 5.4 * f * t) * Math.Exp(-t / 0.03)) * env * 0.2;
                        rel = 1.0;
                        break;
                    }
                    case Inst.SineBass: // round bass with a touch of harmonics
                    {
                        phase += TwoPi * f / SampleRate;
                        double env = Atk(t, 0.008) * (0.6 + 0.4 * Math.Exp(-t / 0.3));
                        y = (Math.Sin(phase) + 0.22 * Math.Sin(2 * phase) + 0.08 * Math.Sin(3 * phase)) * env * 0.3;
                        break;
                    }
                    case Inst.WarmPad: // three detuned triangles, slow swell, softened
                    {
                        double env = Atk(t, 0.45);
                        double v = 0, low = 0, high = 0;
                        for (int d = -1; d <= 1; d++) { double o = Tri(f * (1 + d * 0.004) * t); v += o; if (d < 0) low = o; else if (d > 0) high = o; }
                        lp += (v / 3 - lp) * 0.12;
                        sd += ((low - high) / 3 - sd) * 0.12;   // (the flat voice leans left, the sharp one right)
                        y = lp * env * 0.08;
                        side = sd * env * 0.08 * Wide;
                        break;
                    }
                    case Inst.SawPad: // hazy synth pad: detuned saws through a soft low-pass
                    {
                        double env = Atk(t, 0.35);
                        double v = 0, low = 0, high = 0;
                        for (int d = -1; d <= 1; d++) { double o = Saw(f * (1 + d * 0.005) * t); v += o; if (d < 0) low = o; else if (d > 0) high = o; }
                        lp += (v / 3 - lp) * 0.09;
                        lp2 += (lp - lp2) * 0.09;
                        sd += ((low - high) / 3 - sd) * 0.09;
                        sd2 += (sd - sd2) * 0.09;
                        y = lp2 * env * 0.1;
                        side = sd2 * env * 0.1 * Wide;
                        break;
                    }
                    case Inst.Flute: // breathy recorder with a late, gentle vibrato
                    {
                        double vib = 1 + 0.004 * Math.Sin(TwoPi * 5 * t) * Math.Min(1, t / 0.2);
                        phase += TwoPi * f * vib / SampleRate;
                        lp += ((noise.NextDouble() * 2 - 1) - lp) * 0.1;
                        double env = Atk(t, 0.04);
                        y = (Math.Sin(phase) + 0.12 * Math.Sin(2 * phase) + lp * 0.12) * env * 0.12;
                        break;
                    }
                    case Inst.Harmonica: // reedy harmonica: a soft square-ish tone, a breathy edge, a bent-up attack and gentle vibrato
                    {
                        double bend = 1 - 0.02 * Math.Exp(-t / 0.06);                 // the note "bends" up into pitch
                        double vib = 1 + 0.006 * Math.Sin(TwoPi * 5.5 * t) * Math.Min(1, t / 0.25);
                        phase += TwoPi * f * bend * vib / SampleRate;
                        double reed = Math.Tanh(2.2 * Math.Sin(phase)) + 0.25 * Math.Sin(2 * phase) + 0.12 * Math.Sin(3 * phase);
                        lp += ((noise.NextDouble() * 2 - 1) - lp) * 0.2;
                        lp2 += (reed - lp2) * 0.35;                                   // takes the edge off the reed
                        double env = Atk(t, 0.03) * (0.85 + 0.15 * Math.Exp(-t / 0.2));
                        y = (lp2 + lp * 0.06) * env * 0.075;
                        break;
                    }
                    case Inst.Aulos: // the aulos, the ancient Greek double pipe: two reedy, nasal pipes a hair apart, a breathy edge, a slow vibrato
                    {
                        double bend = 1 - 0.015 * Math.Exp(-t / 0.05);
                        double vib = 1 + 0.005 * Math.Sin(TwoPi * 4.6 * t) * Math.Min(1, t / 0.3);
                        phase += TwoPi * f * bend * vib / SampleRate;
                        double reed = Math.Tanh(1.8 * Math.Sin(phase)) + 0.35 * Math.Sin(3 * phase) + 0.18 * Math.Sin(2 * phase);
                        double pipe2 = Math.Tanh(1.8 * Math.Sin(phase * 1.003 + 0.5));
                        lp += (reed + 0.7 * pipe2 - lp) * 0.3;                         // softened, like playing in a stone hall
                        lp2 += ((noise.NextDouble() * 2 - 1) - lp2) * 0.15;
                        double env = Atk(t, 0.035) * (0.88 + 0.12 * Math.Exp(-t / 0.18));
                        y = (lp + lp2 * 0.1) * env * 0.05;
                        break;
                    }
                    case Inst.Erhu: // the erhu, a two-string fiddle: a bowed, nasal, singing tone that slides up into each note, with a deep vibrato
                    {
                        double slide = 1 - 0.045 * Math.Exp(-t / 0.09);
                        double vib = 1 + 0.009 * Math.Sin(TwoPi * 5.6 * t) * Math.Min(1, Math.Max(0, (t - 0.12) / 0.25));
                        phase += TwoPi * f * slide * vib / SampleRate;
                        double saw = 2 * (phase / TwoPi - Math.Floor(phase / TwoPi)) - 1;
                        double nasal = saw + 0.5 * Math.Sin(3 * phase) + 0.3 * Math.Sin(5 * phase);
                        lp += (nasal - lp) * 0.22;
                        lp2 += ((noise.NextDouble() * 2 - 1) - lp2) * 0.3;              // the bow's rosin hiss
                        double env = Atk(t, 0.06) * (0.9 + 0.1 * Math.Sin(TwoPi * 1.7 * t));
                        y = (lp + lp2 * 0.08) * env * 0.07;
                        break;
                    }
                    case Inst.SquareLead: // a bright, soft-edged square lead, like a classic racing game
                    {
                        double vib = 1 + 0.004 * Math.Sin(TwoPi * 6 * t) * Math.Min(1, t / 0.15);
                        phase += TwoPi * f * vib / SampleRate;
                        double sq = Math.Tanh(4.0 * Math.Sin(phase)) * 0.8 + 0.2 * Math.Sin(2 * phase);
                        lp += (sq - lp) * 0.28;
                        double env = Atk(t, 0.01) * (0.75 + 0.25 * Math.Exp(-t / 0.15));
                        y = lp * env * 0.07;
                        break;
                    }
                    case Inst.Organ: // pipe organ: stacked pipes (8', 4', 2 2/3', 16'), a slow swell and a gentle tremolo
                    {
                        phase += TwoPi * f / SampleRate;
                        double pipes = Math.Sin(phase) + 0.55 * Math.Sin(2 * phase) + 0.3 * Math.Sin(3 * phase)
                                     + 0.35 * Math.Sin(0.5 * phase) + 0.12 * Math.Sin(4 * phase);
                        double env = Atk(t, 0.08) * (1 + 0.05 * Math.Sin(TwoPi * 5.2 * t));
                        lp += (pipes - lp) * 0.3; // a little softening, like air in a stone hall
                        y = lp * env * 0.045;
                        break;
                    }
                    case Inst.Bubble: // a bubble "bloop": a round tone whose pitch swoops up into the note, short and wet
                    {
                        double swoop = 0.55 + 0.45 * (1 - Math.Exp(-t / 0.025));
                        phase += TwoPi * f * swoop / SampleRate;
                        double env = Atk(t, 0.003) * Math.Exp(-t / 0.11);
                        y = (Math.Sin(phase) + 0.15 * Math.Sin(2 * phase)) * env * 0.2;
                        rel = 1.0;
                        break;
                    }
                    case Inst.Brass: // a horn: a saw whose brightness swells in as the note is blown, with a late vibrato
                    {
                        double vib = 1 + 0.005 * Math.Sin(TwoPi * 5.2 * t) * Math.Min(1, Math.Max(0, (t - 0.15) / 0.3));
                        phase += TwoPi * f * vib / SampleRate;
                        double saw = 2 * (phase / TwoPi - Math.Floor(phase / TwoPi)) - 1;
                        double bright = 0.06 + 0.22 * Math.Min(1, t / 0.12);  // the "blat" opening up
                        lp += (saw - lp) * bright;
                        lp2 += (lp - lp2) * 0.35;
                        y = lp2 * Atk(t, 0.03) * 0.13;
                        break;
                    }
                    case Inst.Strings: // a string section bowing tremolo: detuned saws, a fast shiver in the volume, a slow swell
                    {
                        double env = Atk(t, 0.5) * (0.78 + 0.22 * Math.Sin(TwoPi * 9.5 * t));
                        double v = 0, low = 0, high = 0;
                        for (int d = -1; d <= 1; d++) { double o = Saw(f * (1 + d * 0.0035) * t * (1 + 0.003 * Math.Sin(TwoPi * 5 * t + d))); v += o; if (d < 0) low = o; else if (d > 0) high = o; }
                        lp += (v / 3 - lp) * 0.07;   // dark, like strings heard down a corridor
                        lp2 += (lp - lp2) * 0.07;
                        sd += ((low - high) / 3 - sd) * 0.07;
                        sd2 += (sd - sd2) * 0.07;
                        y = lp2 * env * 0.11;
                        side = sd2 * env * 0.11 * Wide;
                        break;
                    }
                    case Inst.SpaceLead: // a soft, glassy synth lead: two slightly detuned sines that glide into pitch, slow vibrato
                    {
                        double glide = 1 + 0.03 * Math.Exp(-t / 0.08);               // swoops down into the note
                        double vib = 1 + 0.004 * Math.Sin(TwoPi * 4.2 * t) * Math.Min(1, t / 0.4);
                        phase += TwoPi * f * glide * vib / SampleRate;
                        lp += TwoPi * f * 1.004 * glide * vib / SampleRate;           // (second oscillator's phase)
                        double env = Atk(t, 0.06);
                        y = (Math.Sin(phase) + 0.6 * Math.Sin(lp) + 0.15 * Math.Sin(2 * phase)) * env * 0.075;
                        break;
                    }
                    case Inst.Theremin: // eerie sine with a wide, wobbly vibrato
                    {
                        double vib = 1 + 0.012 * Math.Sin(TwoPi * 6 * t);
                        phase += TwoPi * f * vib / SampleRate;
                        y = Math.Sin(phase) * Atk(t, 0.07) * 0.1;
                        break;
                    }
                    case Inst.Toll: // a big bell far off: a hum an octave down, the strike note, the minor third above it that makes a bell sound solemn, and higher tones that die sooner
                    {
                        double w = TwoPi * f * t;
                        y = (0.5 * Math.Sin(0.5 * w) * Math.Exp(-t / 2.4) + Math.Sin(w) * Math.Exp(-t / 1.7) + 0.55 * Math.Sin(1.19 * w) * Math.Exp(-t / 1.2)
                           + 0.3 * Math.Sin(1.5 * w) * Math.Exp(-t / 0.9) + 0.4 * Math.Sin(2 * w) * Math.Exp(-t / 0.7)
                           + 0.2 * Math.Sin(2.51 * w + 1) * Math.Exp(-t / 0.4) + 0.14 * Math.Sin(3.01 * w + 2) * Math.Exp(-t / 0.28)) * Atk(t, 0.004) * 0.06;
                        rel = 1.0;
                        break;
                    }
                    default: // SynthPluck: soft filtered saw blip
                    {
                        double env = Atk(t, 0.003) * Math.Exp(-t / 0.22);
                        double cut = 0.03 + 0.25 * Math.Exp(-t / 0.08);
                        lp += (Saw(f * t) - lp) * cut;
                        y = lp * env * 0.16;
                        break;
                    }
                }
                float mid = (float)(y * rel * vel), wide = (float)(side * rel * vel);
                left[idx] += mid * gl + wide;
                right[idx] += mid * gr - wide;
                if (++idx >= n) idx = 0;
            }
        }

        /// <summary>How far the pads' outer voices lean to their own sides (0: all three in the middle).</summary>
        const double Wide = 0.9;

        /// <summary>Plucked string (Karplus-Strong). Lower brightness = mellower attack.</summary>
        static void Pluck(Stem buf, int start, double f, float amp, double damp, double brightness, double seconds, float pan)
        {
            int p = Math.Max(2, (int)Math.Round(SampleRate / f));
            var line = new double[p];
            var rng = new Random(start ^ p);
            double lp = 0;
            for (int i = 0; i < p; i++)
            {
                lp += ((rng.NextDouble() * 2 - 1) - lp) * brightness;
                line[i] = lp;
            }
            int total = (int)(seconds * SampleRate), n = buf.n, idx = start % n;
            Pan(pan, out float gl, out float gr);
            for (int k = 0; k < total; k++)
            {
                int i = k % p;
                double y = line[i];
                line[i] = damp * 0.5 * (y + line[(i + 1) % p]);
                float v = (float)(y * amp * Atk((double)k / SampleRate, 0.002));
                buf.l[idx] += v * gl;
                buf.r[idx] += v * gr;
                if (++idx >= n) idx = 0;
            }
        }

        static double Atk(double t, double a) => t < a ? t / a : 1.0;
        static double Tri(double cycles) { double x = cycles - Math.Floor(cycles); return 4 * Math.Abs(x - 0.5) - 1; }
        static double Saw(double cycles) => 2 * (cycles - Math.Floor(cycles)) - 1;

        // ---------------- Percussion (all soft) ----------------

        static void Hit(Stem buf, Perc perc, int start, float vel, float pan = 0f)
        {
            if (perc == Perc.None) return;
            int n = buf.n, idx = start % n;
            Pan(pan, out float gl, out float gr);
            var rng = new Random(start * 31 + (int)perc);
            double phase = 0, lp = 0, hp = 0, prev = 0;
            double len = perc == Perc.Surdo ? 0.6 : perc == Perc.Agogo ? 0.3 : perc == Perc.Whistle ? (vel > 0.65f ? 0.42 : 0.16) : // (the louder call is the long one)
                perc == Perc.Kick || perc == Perc.Heartbeat ? 0.4 : perc == Perc.Rev ? 0.2 : perc == Perc.Clank ? 0.35 : perc == Perc.Warble ? 0.2 : perc == Perc.Boom ? 0.7 : perc == Perc.WarDrum ? 0.45 : perc == Perc.Clash ? 0.4 : perc == Perc.Hammer ? 0.3 : perc == Perc.Jackhammer ? 0.16 : perc == Perc.Snare ? 0.18 : perc == Perc.Splash ? 0.16 : perc == Perc.Chime ? 0.5 : perc == Perc.Cymbal ? 0.7 : perc == Perc.Gong ? 2.6 : perc == Perc.Guiro ? 0.16 : perc == Perc.Woodblock ? 0.1 : perc == Perc.Jingle ? 0.25 : perc == Perc.Hoof || perc == Perc.Brush ? 0.18 : 0.12;
            int total = (int)(len * SampleRate);
            for (int k = 0; k < total; k++)
            {
                double t = (double)k / SampleRate;
                double w = rng.NextDouble() * 2 - 1;
                double y;
                switch (perc)
                {
                    case Perc.Kick: // muffled kick
                        phase += TwoPi * (45 + 70 * Math.Exp(-t / 0.035)) / SampleRate;
                        y = Math.Sin(phase) * Math.Exp(-t / 0.18) * 0.5;
                        break;
                    case Perc.Rim: // soft lofi snare: filtered noise plus a little body
                        lp += (w - lp) * 0.35;
                        y = (lp * Math.Exp(-t / 0.07) * 0.22 + Math.Sin(TwoPi * 190 * t) * Math.Exp(-t / 0.04) * 0.1);
                        break;
                    case Perc.Hat: // closed hat, kept quiet and dull
                        hp = w - prev; prev = w;
                        lp += (hp - lp) * 0.5;
                        y = lp * Math.Exp(-t / 0.025) * 0.09;
                        break;
                    case Perc.Shaker:
                        hp = w - prev; prev = w;
                        y = hp * Atk(t, 0.012) * Math.Exp(-t / 0.045) * 0.05;
                        break;
                    case Perc.Hoof: // hollow wooden "clop", like coconut-shell hooves
                        lp += (w - lp) * 0.2;
                        y = (Math.Sin(TwoPi * 480 * t) * 0.6 + Math.Sin(TwoPi * 730 * t) * 0.4) * Math.Exp(-t / 0.035) * 0.16
                            + lp * Math.Exp(-t / 0.02) * 0.08;
                        break;
                    case Perc.Brush: // brushed swish
                        lp += (w - lp) * 0.25;
                        y = lp * Atk(t, 0.03) * Math.Exp(-t / 0.08) * 0.1;
                        break;
                    case Perc.Tick: // clock tick
                        y = (Math.Sin(TwoPi * 1250 * t) + 0.5 * Math.Sin(TwoPi * 1880 * t)) * Math.Exp(-t / 0.012) * 0.07;
                        break;
                    case Perc.Chime: // a tiny glass chime / triangle, like fairy dust
                    {
                        // Each hit picks one of a few bright pitches, so the chimes sparkle rather than tick.
                        double pf = 2349.3 * (1 + (start / 997 % 3) * 0.12246); // D7, E7, F#7-ish
                        y = (Math.Sin(TwoPi * pf * t) + 0.35 * Math.Sin(TwoPi * pf * 2.76 * t) * Math.Exp(-t / 0.05))
                            * Atk(t, 0.001) * Math.Exp(-t / 0.16) * 0.045;
                        break;
                    }
                    case Perc.Rev: // a quick engine "vroom": a buzzy tone sweeping up, with a little grit
                    {
                        double f0 = 90 + 260 * (t / 0.2);
                        phase += TwoPi * f0 / SampleRate;
                        double buzz = Math.Tanh(3 * Math.Sin(phase)) + 0.4 * Math.Sin(2 * phase);
                        lp += (w - lp) * 0.3;
                        y = (buzz * 0.8 + lp * 0.4) * Atk(t, 0.02) * Math.Exp(-t / 0.08) * 0.05;
                        break;
                    }
                    case Perc.Splash: // a little water splash: a bright, hissing burst that fizzes away, with a tiny droplet "plip"
                    {
                        hp = w - prev; prev = w;
                        lp += (hp - lp) * 0.45;
                        double fizz = lp * (0.6 + 0.4 * Math.Sin(TwoPi * 37 * t)) * Math.Exp(-t / 0.07);
                        double plip = Math.Sin(TwoPi * (1500 + 900 * t / 0.05) * t) * Math.Exp(-t / 0.02) * 0.3;
                        y = (fizz * 0.11 + plip * 0.05) * Atk(t, 0.002);
                        break;
                    }
                    case Perc.Snare: // a crisp military snare: a tight drum tone under a burst of bright rattle
                    {
                        hp = w - prev; prev = w;
                        lp += (hp - lp) * 0.6;
                        y = (lp * Math.Exp(-t / 0.06) * 0.22 + Math.Sin(TwoPi * 210 * t) * Math.Exp(-t / 0.03) * 0.12) * Atk(t, 0.001);
                        break;
                    }
                    case Perc.Boom: // a distant explosion: a deep falling thump and a rumble that rolls away
                    {
                        phase += TwoPi * (34 + 60 * Math.Exp(-t / 0.05)) / SampleRate;
                        lp += (w - lp) * 0.04;
                        y = (Math.Sin(phase) * Math.Exp(-t / 0.22) * 0.4 + lp * Math.Exp(-t / 0.35) * 0.9) * Atk(t, 0.006);
                        break;
                    }
                    case Perc.Hammer: // a hammer on steel: a sharp metallic clang with a short, bright ring
                    {
                        double ring = Math.Sin(TwoPi * 1180 * t) * 0.5 + Math.Sin(TwoPi * 2730 * t + 0.4) * 0.35 + Math.Sin(TwoPi * 4410 * t + 1.7) * 0.2;
                        lp += (w - lp) * 0.5;
                        y = (ring * Math.Exp(-t / 0.07) + lp * Math.Exp(-t / 0.008) * 0.9) * Atk(t, 0.001) * 0.06;
                        break;
                    }
                    case Perc.Jackhammer: // a jackhammer burst: a quick rattle of gritty knocks
                    {
                        double knocks = Math.Max(0, Math.Sin(TwoPi * 42 * t));
                        lp += (w - lp) * 0.35;
                        y = (knocks * knocks * (lp * 0.8 + Math.Sin(TwoPi * 160 * t) * 0.4)) * Atk(t, 0.003) * Math.Exp(-t / 0.07) * 0.09;
                        break;
                    }
                    case Perc.WarDrum: // a big frame drum: a deep, round boom with a slap of skin on top
                    {
                        phase += TwoPi * (62 + 55 * Math.Exp(-t / 0.04)) / SampleRate;
                        lp += (w - lp) * 0.2;
                        y = (Math.Sin(phase) * Math.Exp(-t / 0.2) * 0.42 + lp * Math.Exp(-t / 0.025) * 0.35) * Atk(t, 0.002);
                        break;
                    }
                    case Perc.Clash: // swords meeting: a bright, ringing clang of steel on steel
                    {
                        double ring = Math.Sin(TwoPi * 1730 * t) * 0.5 + Math.Sin(TwoPi * 2610 * t + 0.9) * 0.4
                                    + Math.Sin(TwoPi * 3920 * t + 2.1) * 0.3 + Math.Sin(TwoPi * 5240 * t + 0.3) * 0.2;
                        hp = w - prev; prev = w;
                        y = (ring * Math.Exp(-t / 0.13) + hp * Math.Exp(-t / 0.01) * 0.8) * Atk(t, 0.001) * 0.045;
                        break;
                    }
                    case Perc.Warble: // an alien chirp: a soft tone whose pitch wobbles fast and falls away
                    {
                        double pf = 820 + 380 * Math.Sin(TwoPi * 26 * t) - 900 * t;
                        phase += TwoPi * pf / SampleRate;
                        y = Math.Sin(phase) * Atk(t, 0.004) * Math.Exp(-t / 0.06) * 0.055;
                        break;
                    }
                    case Perc.Clank: // a distant cell door or chain: a dull metallic clank with a short ring
                    {
                        double ring = Math.Sin(TwoPi * 310 * t) * 0.5 + Math.Sin(TwoPi * 847 * t + 0.7) * 0.35 + Math.Sin(TwoPi * 1390 * t + 1.9) * 0.2;
                        lp += (w - lp) * 0.3;
                        y = (ring * Math.Exp(-t / 0.09) * 0.9 + lp * Math.Exp(-t / 0.015) * 0.6) * Atk(t, 0.002) * 0.07;
                        break;
                    }
                    case Perc.Heartbeat: // a low, soft heartbeat thump
                    {
                        phase += TwoPi * (48 + 30 * Math.Exp(-t / 0.03)) / SampleRate;
                        y = Math.Sin(phase) * Atk(t, 0.004) * Math.Exp(-t / 0.09) * 0.35;
                        break;
                    }
                    case Perc.Blip: // a sci-fi blip: a quick, soft downward chirp
                    {
                        phase += TwoPi * (600 + 1500 * Math.Exp(-t / 0.025)) / SampleRate;
                        y = Math.Sin(phase) * Atk(t, 0.002) * Math.Exp(-t / 0.05) * 0.06;
                        break;
                    }
                    case Perc.Surdo: // the samba's big bass drum: a deep, round, open boom that sings on a little
                    {
                        phase += TwoPi * (58 + 38 * Math.Exp(-t / 0.05)) / SampleRate;
                        lp += (w - lp) * 0.15;
                        y = (Math.Sin(phase) * Math.Exp(-t / 0.3) * 0.45 + lp * Math.Exp(-t / 0.02) * 0.25) * Atk(t, 0.003);
                        break;
                    }
                    case Perc.Agogo: // two-tone agogo bells: a bright metallic "ting", high or low by turns
                    {
                        double pf = (start / 101 % 2 == 0) ? 1180 : 890;
                        double ring = Math.Sin(TwoPi * pf * t) + 0.45 * Math.Sin(TwoPi * pf * 2.71 * t) * Math.Exp(-t / 0.04) + 0.25 * Math.Sin(TwoPi * pf * 4.2 * t) * Math.Exp(-t / 0.02);
                        y = ring * Atk(t, 0.001) * Math.Exp(-t / 0.09) * 0.06;
                        break;
                    }
                    case Perc.Whistle: // a samba whistle: a bright, breathy tone with a fast trill
                    {
                        double trill = 1 + 0.06 * Math.Sign(Math.Sin(TwoPi * 28 * t));
                        phase += TwoPi * 2650 * trill / SampleRate;
                        lp += (w - lp) * 0.3;
                        double env = Atk(t, 0.012) * Math.Min(1.0, Math.Max(0.0, (len - t) / 0.03));
                        y = (Math.Sin(phase) * 0.8 + lp * 0.25) * env * 0.045;
                        break;
                    }
                    case Perc.Guiro: // a güiro: a stick scraped along a ridged gourd, a quick raspy zip
                    {
                        double teeth = 0.5 + 0.5 * Math.Sign(Math.Sin(TwoPi * (90 + 60 * t / 0.16) * t));
                        hp = w - prev; prev = w;
                        lp += (hp - lp) * 0.6;
                        y = lp * teeth * Atk(t, 0.01) * Math.Exp(-t / 0.07) * 0.12;
                        break;
                    }
                    case Perc.Woodblock: // a temple woodblock: a hollow, knocking "tok", high or low by turns
                    {
                        double pf = (start / 103 % 2 == 0) ? 1050 : 820;
                        y = (Math.Sin(TwoPi * pf * t) + 0.3 * Math.Sin(TwoPi * pf * 2.3 * t)) * Atk(t, 0.0008) * Math.Exp(-t / 0.028) * 0.12;
                        break;
                    }
                    case Perc.Gong: // a big bronze gong: a deep shimmering bloom that swells and slowly fades
                    {
                        double bloom = Atk(t, 0.12) * Math.Exp(-t / 1.1);
                        double tone = Math.Sin(TwoPi * 98 * t) + 0.6 * Math.Sin(TwoPi * 151 * t + 0.4) + 0.4 * Math.Sin(TwoPi * 223 * t * (1 + 0.004 * t)) + 0.25 * Math.Sin(TwoPi * 317 * t);
                        lp += (w - lp) * 0.04;
                        y = (tone * 0.8 + lp * 2.0) * bloom * 0.09 + Math.Sin(TwoPi * 70 * t) * Math.Exp(-t / 0.08) * 0.12;
                        break;
                    }
                    case Perc.Cymbal: // finger cymbals: two small bronze discs touched together, a pure shimmering ring
                    {
                        double ring = Math.Sin(TwoPi * 2490 * t) + 0.6 * Math.Sin(TwoPi * 2512 * t + 0.7) + 0.35 * Math.Sin(TwoPi * 6130 * t) * Math.Exp(-t / 0.08);
                        hp = w - prev; prev = w;
                        y = (ring * 0.8 + hp * 0.3 * Math.Exp(-t / 0.006)) * Atk(t, 0.001) * Math.Exp(-t / 0.22) * 0.03;
                        break;
                    }
                    case Perc.Jingle: // spurs: a few small metal rings shaking together
                    {
                        double ring = Math.Sin(TwoPi * 3150 * t) * 0.5 + Math.Sin(TwoPi * 4420 * t + 1.3) * 0.35 + Math.Sin(TwoPi * 5870 * t + 0.4) * 0.25;
                        hp = w - prev; prev = w;
                        y = (ring * 0.6 + hp * 0.5) * Atk(t, 0.003) * Math.Exp(-t / 0.07) * 0.035;
                        break;
                    }
                    default: // Tock: the lower half of tick-tock
                        y = Math.Sin(TwoPi * 640 * t) * Math.Exp(-t / 0.03) * 0.1;
                        break;
                }
                float v = (float)(y * vel);
                buf.l[idx] += v * gl;
                buf.r[idx] += v * gr;
                if (++idx >= n) idx = 0;
            }
        }

        // ---------------- Lofi finish ----------------

        /// <summary>
        /// A soft feedback echo (each repeat quieter and duller), bouncing from one side to the
        /// other. It wraps round the loop, so the echoes from the end ring on into the start and
        /// the loop stays seamless.
        /// </summary>
        static void Echo(Stem buf, int delay, float feedback)
        {
            int n = buf.n;
            if (delay <= 0 || delay >= n) return;
            var dry = new float[n];
            for (int i = 0; i < n; i++) dry[i] = 0.5f * (buf.l[i] + buf.r[i]);
            var wetL = new float[n]; var wetR = new float[n];
            // Two passes round the loop so the echo settles into a seamless, steady state.
            double lpL = 0, lpR = 0;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < n; i++)
                {
                    int j = (i - delay + n) % n;
                    lpL += (dry[j] + wetR[j] * feedback - lpL) * 0.35; // each repeat a little darker
                    lpR += (wetL[j] * feedback - lpR) * 0.35;
                    wetL[i] = (float)lpL;
                    wetR[i] = (float)lpR;
                }
            // (Mostly to its own side, a little to the other, so the bounce is soft rather than hard left and right.)
            for (int i = 0; i < n; i++)
            {
                buf.l[i] += (wetL[i] * 1.3f + wetR[i] * 0.4f) * 0.45f;
                buf.r[i] += (wetR[i] * 1.3f + wetL[i] * 0.4f) * 0.45f;
            }
        }

        /// <summary>
        /// The room the band plays in: a few early echoes off the walls, then a soft tail that dies
        /// away over <paramref name="seconds"/> (the highs first), different on each side so the
        /// music has width and depth. Only the middle and top of the mix is sent to it (the bass
        /// and kick stay dry and firm). <paramref name="wet"/> is the room's level against the
        /// music's own. It wraps round the loop, so the end of the loop rings on into its start.
        /// </summary>
        static void Room(Stem buf, double wet, double seconds, double dampHz, double size)
        {
            int n = buf.n;
            if (wet <= 0 || n < 4096) return;
            // What goes to the room: both sides together, without the bass (two passes, so the filter is settled at the loop point).
            var send = new float[n];
            double hp = 0, hpA = 1 - Math.Exp(-TwoPi * 180 / SampleRate), dry = 0;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < n; i++)
                {
                    double m = 0.5 * (buf.l[i] + buf.r[i]);
                    hp += (m - hp) * hpA;
                    if (pass == 0) continue;
                    send[i] = (float)(m - hp);
                    dry += (double)buf.l[i] * buf.l[i] + (double)buf.r[i] * buf.r[i];
                }
            if (dry <= 0) return;

            // The room is worked out at half the sample rate (its tail holds nothing bright enough to
            // need more), which halves the work: soften the send, then keep every other sample.
            int h = n / 2;
            double rate = SampleRate * 0.5;
            var half = new float[h];
            double f1 = 0, f2 = 0, fA = 1 - Math.Exp(-TwoPi * 4000 / SampleRate);
            for (int i = n - 256; i < n; i++) { f1 += (send[i] - f1) * fA; f2 += (f1 - f2) * fA; }
            for (int j = 0; j < h; j++)
            {
                f1 += (send[j * 2] - f1) * fA; f2 += (f1 - f2) * fA;
                double first = f2;
                f1 += (send[j * 2 + 1] - f1) * fA; f2 += (f1 - f2) * fA;
                half[j] = (float)(0.5 * (first + f2));
            }

            // Two all-pass stages smear the sound before the tail, so a drum doesn't come back as separate slaps.
            int[] apLen = { 55, 39 };
            var ap = new double[2][]; var apPos = new int[2];
            for (int k = 0; k < 2; k++) ap[k] = new double[apLen[k]];

            // The tail: eight delay lines of unrelated lengths feeding one another.
            int[] baseLen = { 327, 373, 431, 479, 523, 593, 647, 709 };
            const int lines = 8;
            var line = new double[lines][]; var pos = new int[lines];
            var gain = new double[lines]; var lp = new double[lines]; var o = new double[lines];
            for (int j = 0; j < lines; j++)
            {
                int len = Math.Max(8, (int)(baseLen[j] * size));
                line[j] = new double[len];
                gain[j] = Math.Pow(10, -3.0 * len / (seconds * rate));
            }
            double[] tapL = { 11.3, 19.7, 31.1, 43.9 }, tapR = { 13.9, 23.3, 36.7, 49.1 }, tapG = { 0.6, -0.45, 0.35, -0.25 };
            var tl = new int[4]; var tr = new int[4];
            for (int k = 0; k < 4; k++) { tl[k] = (int)(tapL[k] * size * 0.001 * rate); tr[k] = (int)(tapR[k] * size * 0.001 * rate); }

            double damp = 1 - Math.Exp(-TwoPi * dampHz / rate), earlyA = 1 - Math.Exp(-TwoPi * 3500 / rate);
            var wl = new float[h]; var wr = new float[h];
            double el = 0, er = 0;
            // (Start a tail's length before the loop point, unheard, so the room is already ringing when the loop begins.)
            int warm = Math.Min(h, (int)(seconds * 1.5 * rate));
            for (int step = -warm; step < h; step++)
            {
                int i = step < 0 ? step + h : step;
                double x = half[i];
                for (int k = 0; k < 2; k++)
                {
                    double held = ap[k][apPos[k]], v = x + held * 0.6;
                    ap[k][apPos[k]] = v;
                    if (++apPos[k] >= apLen[k]) apPos[k] = 0;
                    x = held - v * 0.6;
                }
                double sum = 0;
                for (int j = 0; j < lines; j++) { o[j] = line[j][pos[j]]; sum += o[j]; }
                sum *= 2.0 / lines;
                double outL = 0, outR = 0;
                for (int j = 0; j < lines; j++)
                {
                    lp[j] += (o[j] - sum - lp[j]) * damp;
                    line[j][pos[j]] = lp[j] * gain[j] + ((j & 2) == 0 ? x : -x);
                    if (++pos[j] >= line[j].Length) pos[j] = 0;
                    if ((j & 1) == 0) outL += (j & 4) == 0 ? o[j] : -o[j]; else outR += (j & 4) == 0 ? o[j] : -o[j];
                }
                double al = 0, ar = 0;
                for (int k = 0; k < 4; k++)
                {
                    int a = i - tl[k]; if (a < 0) a += h;
                    int b = i - tr[k]; if (b < 0) b += h;
                    al += half[a] * tapG[k]; ar += half[b] * tapG[k];
                }
                el += (al - el) * earlyA; er += (ar - er) * earlyA;
                if (step < 0) continue;
                wl[i] = (float)(el * 0.8 + outL * 0.5); wr[i] = (float)(er * 0.8 + outR * 0.5);
            }

            // Back up to the full rate (each in-between sample halfway between its neighbours), at the level asked for.
            double tail = 0;
            for (int j = 0; j < h; j++) tail += (double)wl[j] * wl[j] + (double)wr[j] * wr[j];
            if (tail <= 0) return;
            float g = (float)(wet * Math.Sqrt(dry / (tail * 2)));
            for (int i = 0; i < n; i++)
            {
                int j = Math.Min(h - 1, i >> 1), next = j + 1 < h ? j + 1 : 0;
                bool between = (i & 1) == 1;
                buf.l[i] += (between ? 0.5f * (wl[j] + wl[next]) : wl[j]) * g;
                buf.r[i] += (between ? 0.5f * (wr[j] + wr[next]) : wr[j]) * g;
            }
        }

        /// <summary>Record-surface hiss (each side its own) and the occasional soft crackle, here and there across the record.</summary>
        static void Vinyl(Stem buf, float amount, Random rng)
        {
            var other = new Random(rng.Next());
            double hissL = 0, hissR = 0;
            for (int i = 0; i < buf.n; i++)
            {
                hissL += ((rng.NextDouble() * 2 - 1) - hissL) * 0.08;
                hissR += ((other.NextDouble() * 2 - 1) - hissR) * 0.08;
                buf.l[i] += (float)(hissL * 0.012 * amount);
                buf.r[i] += (float)(hissR * 0.012 * amount);
                if (rng.NextDouble() < 5.0 / SampleRate * amount)
                {
                    float pop = (float)((rng.NextDouble() * 2 - 1) * 0.05 * amount);
                    Pan((float)(other.NextDouble() * 1.2 - 0.6), out float gl, out float gr);
                    for (int k = 0; k < 6 && i + k < buf.n; k++)
                    {
                        float v = pop * (float)Math.Exp(-k * 0.8);
                        buf.l[i + k] += v * gl; buf.r[i + k] += v * gr;
                    }
                }
            }
        }

        /// <summary>
        /// Warm two-pole low-pass and gentle tape saturation. The filter is settled on the end of
        /// the loop before it starts, so the loop point is seamless.
        /// </summary>
        static void Master(Stem buf, double cutoff)
        {
            double a = 1 - Math.Exp(-TwoPi * cutoff / SampleRate);
            foreach (var side in new[] { buf.l, buf.r })
            {
                double s1 = 0, s2 = 0;
                for (int i = Math.Max(0, side.Length - 2048); i < side.Length; i++)
                {
                    s1 += (side[i] - s1) * a;
                    s2 += (s1 - s2) * a;
                }
                for (int i = 0; i < side.Length; i++)
                {
                    s1 += (side[i] - s1) * a;
                    s2 += (s1 - s2) * a;
                    side[i] = (float)Math.Tanh(s2 * 1.3) / 1.3f;
                }
            }
        }

        /// <summary>
        /// How loud two layers are together over the whole loop, in LUFS (the broadcast loudness
        /// measure, ITU-R BS.1770: weighted towards what the ear hears most).
        /// </summary>
        static double Lufs(Stem one, Stem two)
        {
            // The weighting: a high shelf (the ear's extra sensitivity to the upper middle), then a high-pass (its deafness to deep bass).
            double k = Math.Tan(Math.PI * 1681.974450955533 / SampleRate), q = 0.7071752369554196;
            double vh = Math.Pow(10, 3.999843853973347 / 20), vb = Math.Pow(vh, 0.4996667741545416), a0 = 1 + k / q + k * k;
            double s0 = (vh + vb * k / q + k * k) / a0, s1 = 2 * (k * k - vh) / a0, s2 = (vh - vb * k / q + k * k) / a0, sa1 = 2 * (k * k - 1) / a0, sa2 = (1 - k / q + k * k) / a0;
            k = Math.Tan(Math.PI * 38.13547087602444 / SampleRate); q = 0.5003270373238773; a0 = 1 + k / q + k * k;
            double ha1 = 2 * (k * k - 1) / a0, ha2 = (1 - k / q + k * k) / a0;
            double total = 0;
            for (int side = 0; side < 2; side++)
            {
                float[] x = side == 0 ? one.l : one.r, y = side == 0 ? two.l : two.r;
                double x1 = 0, x2 = 0, y1 = 0, y2 = 0, u1 = 0, u2 = 0, v1 = 0, v2 = 0, sum = 0;
                for (int i = 0; i < one.n; i++)
                {
                    double input = x[i] + y[i];
                    double shelf = s0 * input + s1 * x1 + s2 * x2 - sa1 * y1 - sa2 * y2;
                    x2 = x1; x1 = input; y2 = y1; y1 = shelf;
                    double v = shelf - 2 * u1 + u2 - ha1 * v1 - ha2 * v2;
                    u2 = u1; u1 = shelf; v2 = v1; v1 = v;
                    sum += v * v;
                }
                total += sum / one.n;
            }
            return -0.691 + 10 * Math.Log10(Math.Max(1e-12, total));
        }
    }
}
