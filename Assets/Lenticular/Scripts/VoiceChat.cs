using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    /// <summary>How your own microphone works. Unset = not chosen yet (off, and the lobby asks).</summary>
    public enum VoiceMode { Unset, OpenMic, PushToTalk, Off }

    /// <summary>
    /// Dimension voice chat: what the player chose (microphone mode, voice volume, who is muted) and
    /// what's being heard right now (who is talking, and whether you can hear them). The sending and
    /// receiving is in MultiplayerVoice.cs (part of <see cref="MultiplayerSession"/>); the sound comes
    /// out of one <see cref="VoiceSpeaker"/> per player.
    ///
    /// Who hears whom (user's rules, MultiplayerSession.VoiceRules). Ranked races: only the lobby, the
    /// results and players who've finished (watching) talk to each other; racers' microphones are off
    /// and they hear nobody. Unranked races (matchmaking and private lobbies): everyone hears everyone
    /// all the time, in every dimension. Multiplayer Arcade (for now): in a round you hear the players
    /// in your own dimension, louder the closer they are; out of the round everyone hears each other,
    /// and a finished player watching also hears the dimension on screen.
    /// </summary>
    public static class VoiceChat
    {
        const string ModeKey = "Lenticular.Settings.VoiceMode", VolumeKey = "Lenticular.Settings.VoiceVolume", MutedKey = "Lenticular.Voice.Muted";
        const int MaxMuted = 500;

        /// <summary>A speaker icon stays lit this long after the last sound arrived.</summary>
        public const float TalkHold = 0.35f;

        static bool s_loaded;
        static VoiceMode s_mode;
        static int s_volume = 100;
        static readonly List<ulong> s_muted = new List<ulong>(); // oldest first

        class Voice { public float heardAt = -100f; public int room; public float gain; }
        static readonly Dictionary<ulong, Voice> s_voices = new Dictionary<ulong, Voice>();
        static float s_sentAt = -100f;

        /// <summary>Your own microphone, switched off for now (click your own icon). Not saved.</summary>
        public static bool MicMuted;

        /// <summary>Test only: also play your own voice back to you.</summary>
        public static bool Loopback;

        // Domain reload is off in the editor, so reset between Play sessions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_loaded = false;
            s_muted.Clear();
            s_voices.Clear();
            s_sentAt = -100f;
            MicMuted = false;
            Loopback = false;
        }

        static void Load()
        {
            if (s_loaded) return;
            s_loaded = true;
            s_mode = (VoiceMode)Mathf.Clamp(PlayerPrefs.GetInt(ModeKey, 0), 0, 3);
            s_volume = Mathf.Clamp(PlayerPrefs.GetInt(VolumeKey, 100), 0, 200);
            s_muted.Clear();
            foreach (var part in PlayerPrefs.GetString(MutedKey, "").Split(','))
                if (ulong.TryParse(part, out ulong id) && !s_muted.Contains(id)) s_muted.Add(id);
        }

        /// <summary>Settings were changed behind our back (Reset to defaults): read them again.</summary>
        public static void Reload() => s_loaded = false;

        // ---------------- What the player chose ----------------

        public static VoiceMode Mode
        {
            get { Load(); return s_mode; }
            set { Load(); s_mode = value; PlayerPrefs.SetInt(ModeKey, (int)value); PlayerPrefs.Save(); }
        }

        /// <summary>How loud other players' voices are, 0-200 % (0 = you hear nobody).</summary>
        public static int Volume
        {
            get { Load(); return s_volume; }
            set { Load(); s_volume = Mathf.Clamp(value, 0, 200); PlayerPrefs.SetInt(VolumeKey, s_volume); }
        }

        /// <summary>The mode's name, in English: translated where it's drawn, with Loc.T.</summary>
        public static string ModeName(VoiceMode m) => m switch
        {
            VoiceMode.OpenMic => Loc.Mark("Open mic"),
            VoiceMode.PushToTalk => Loc.Mark("Push to talk"),
            _ => Loc.Mark("Off"),
        };

        /// <summary>Would your microphone be live right now if you were in a lobby (ignoring the push-to-talk key)?</summary>
        public static bool MicOn => !MicMuted && (Mode == VoiceMode.OpenMic || Mode == VoiceMode.PushToTalk);

        public static bool IsMuted(ulong id) { Load(); return s_muted.Contains(id); }

        /// <summary>Mute or unmute a player (remembered by their Steam ID, on this PC).</summary>
        public static void SetMuted(ulong id, bool muted)
        {
            Load();
            s_muted.Remove(id);
            if (muted)
            {
                s_muted.Add(id);
                while (s_muted.Count > MaxMuted) s_muted.RemoveAt(0);
            }
            PlayerPrefs.SetString(MutedKey, string.Join(",", s_muted));
            PlayerPrefs.Save();
        }

        // ---------------- What's being heard ----------------

        /// <summary>Your own voice is going out right now.</summary>
        public static bool Transmitting => Time.unscaledTime - s_sentAt < TalkHold;
        internal static void MarkSent() => s_sentAt = Time.unscaledTime;

        static Voice Get(ulong id)
        {
            if (!s_voices.TryGetValue(id, out var v)) { v = new Voice(); s_voices[id] = v; }
            return v;
        }

        /// <summary>A piece of this player's voice just arrived (whether or not you can hear it).</summary>
        internal static void Heard(ulong id, int room)
        {
            var v = Get(id);
            v.heardAt = Time.unscaledTime;
            v.room = room;
        }

        /// <summary>Is this player talking right now (anywhere)?</summary>
        public static bool IsTalking(ulong id) => s_voices.TryGetValue(id, out var v) && Time.unscaledTime - v.heardAt < TalkHold;

        /// <summary>Where they last spoke from: 0 = out of the race (lobby, results, finished), 1 + dimension = racing there.</summary>
        public static int RoomOf(ulong id) => s_voices.TryGetValue(id, out var v) ? v.room : 0;

        /// <summary>How loud you hear them right now, 0..1 (0 = not at all: another dimension, muted...).</summary>
        public static float GainOf(ulong id) => s_voices.TryGetValue(id, out var v) ? v.gain : 0f;
        public static bool IsAudible(ulong id) => GainOf(id) > 0.01f;
        internal static void SetGain(ulong id, float gain) => Get(id).gain = gain;

        internal static void Forget(ulong id) => s_voices.Remove(id);
        internal static void ForgetAll() { s_voices.Clear(); s_sentAt = -100f; }
    }

    /// <summary>
    /// One player's voice coming out of the speakers. Decoded sound is pushed in as it arrives and
    /// played from a short queue (about 60 ms, to ride out uneven arrival). The AudioSource plays a
    /// constant "carrier" and this multiplies the voice into it, so the source's volume and
    /// left/right pan apply to the voice with no extra delay.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class VoiceSpeaker : MonoBehaviour
    {
        const int Capacity = 48000; // (a second at the highest rate)
        readonly float[] _ring = new float[Capacity];
        readonly object _gate = new object();
        int _read, _count;
        bool _priming = true;
        int _primeSamples = 2880, _maxSamples = 14400, _trimTo = 4800;
        float _step = 1f, _frac;     // decoded samples per output sample
        float _boost = 1f, _boostNow = 1f;
        AudioSource _source;

        /// <summary>How many samples have been played (tests).</summary>
        public long Played { get; private set; }
        public int Queued { get { lock (_gate) return _count; } }
        /// <summary>The loudest sample sent out, and the loudest carrier level seen, since last read (tests).</summary>
        public float OutPeak { get { lock (_gate) { float p = _outPeak; _outPeak = 0f; return p; } } }
        public float CarrierPeak { get { lock (_gate) { float p = _carrierPeak; _carrierPeak = 0f; return p; } } }
        float _outPeak, _carrierPeak;

        static AudioClip s_carrier;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_carrier = null;

        static AudioClip Carrier()
        {
            if (s_carrier != null) return s_carrier;
            const int n = 4096;
            var ones = new float[n];
            for (int i = 0; i < n; i++) ones[i] = 1f;
            s_carrier = AudioClip.Create("VoiceCarrier", n, 1, AudioSettings.outputSampleRate, false);
            s_carrier.SetData(ones, 0);
            return s_carrier;
        }

        /// <summary>A speaker for one player; decodeRate = the sample rate of the sound that will be pushed in.</summary>
        public static VoiceSpeaker Create(Transform parent, string name, int decodeRate)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sp = go.AddComponent<VoiceSpeaker>();
            sp._primeSamples = Mathf.RoundToInt(decodeRate * 0.06f);
            sp._maxSamples = Mathf.RoundToInt(decodeRate * 0.30f);
            sp._trimTo = Mathf.RoundToInt(decodeRate * 0.10f);
            sp._step = decodeRate / (float)Mathf.Max(1, AudioSettings.outputSampleRate);
            var src = go.GetComponent<AudioSource>();
            src.clip = Carrier();
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.dopplerLevel = 0f;
            src.priority = 16;
            // (Never bypassEffects: that sends the carrier round this script's own filter, straight to the
            // speakers, and the voice is lost.)
            src.bypassListenerEffects = src.bypassReverbZones = true;
            src.volume = 0f;
            sp._source = src;
            src.Play();
            return sp;
        }

        /// <summary>Add decoded sound: 16-bit mono, little-endian.</summary>
        public void Push(byte[] pcm16, int bytes)
        {
            int n = bytes / 2;
            lock (_gate)
            {
                for (int i = 0; i < n; i++)
                {
                    if (_count == Capacity) { _read = (_read + 1) % Capacity; _count--; } // (full: the oldest goes)
                    short s = (short)(pcm16[i * 2] | (pcm16[i * 2 + 1] << 8));
                    _ring[(_read + _count) % Capacity] = s / 32768f;
                    _count++;
                }
            }
        }

        /// <summary>Add decoded sound as samples (tests).</summary>
        public void Push(float[] samples)
        {
            lock (_gate)
                foreach (float s in samples)
                {
                    if (_count == Capacity) { _read = (_read + 1) % Capacity; _count--; }
                    _ring[(_read + _count) % Capacity] = s;
                    _count++;
                }
        }

        /// <summary>Drop whatever is waiting (they went out of earshot: nothing stale plays when they're back).</summary>
        public void Clear()
        {
            lock (_gate) { _count = 0; _priming = true; _frac = 0f; }
        }

        /// <summary>Loudness (1 = full; above 1 boosts) and left/right pan (-1..1).</summary>
        public void SetMix(float gain, float pan)
        {
            if (_source == null) return;
            _source.volume = Mathf.Clamp01(gain);
            _source.panStereo = Mathf.Clamp(pan, -1f, 1f);
            _boost = Mathf.Max(1f, gain);
        }

        // (Runs on the audio thread.)
        void OnAudioFilterRead(float[] data, int channels)
        {
            int frames = data.Length / channels;
            lock (_gate)
            {
                if (_priming && _count >= _primeSamples) _priming = false;
                if (!_priming && _count > _maxSamples)
                {
                    // Fallen behind (a burst arrived): skip ahead so the voice stays current.
                    int drop = _count - _trimTo;
                    _read = (_read + drop) % Capacity;
                    _count -= drop;
                }
                float boost = _boost;
                for (int f = 0; f < frames; f++)
                {
                    float s = 0f;
                    if (!_priming && _count > 0)
                    {
                        s = _ring[_read];
                        _frac += _step;
                        while (_frac >= 1f && _count > 0)
                        {
                            _read = (_read + 1) % Capacity;
                            _count--;
                            _frac -= 1f;
                            Played++;
                        }
                        if (_count == 0) { _priming = true; _frac = 0f; } // ran dry: wait for a little before starting again
                    }
                    _boostNow += (boost - _boostNow) * 0.002f;
                    s *= _boostNow;
                    if (s > 1f) s = 1f; else if (s < -1f) s = -1f;
                    int at = f * channels;
                    for (int c = 0; c < channels; c++)
                    {
                        float carrier = data[at + c];
                        float o = carrier * s;
                        data[at + c] = o;
                        if (carrier > _carrierPeak) _carrierPeak = carrier;
                        if (o > _outPeak) _outPeak = o; else if (-o > _outPeak) _outPeak = -o;
                    }
                }
            }
        }
    }
}
