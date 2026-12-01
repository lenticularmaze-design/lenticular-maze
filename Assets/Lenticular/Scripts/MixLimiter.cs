using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Sits on the audio listener and catches the whole mix when sounds pile up past full scale
    /// (a roar, a horn and a slamming door over the music, say), which would otherwise clip: a
    /// harsh crackle. It looks a millisecond and a half ahead, eases the level down just before a
    /// peak that would go over, holds it until the peak has passed, and lets it back up over a
    /// tenth of a second. Below the ceiling it changes nothing at all (the sound just passes
    /// through, that millisecond and a half late).
    /// The music and each sound effect are levelled so that one sound over the music stays under
    /// the ceiling on its own; this is the safety net for several at once.
    /// <see cref="MusicDirector"/> adds it when the game starts.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MixLimiter : MonoBehaviour
    {
        const float Ceiling = 0.92f;
        const int Ahead = 64;          // frames of look-ahead (about 1.3 ms at 48 kHz)

        float[] _held;                 // the last Ahead frames, waiting to go out
        int _at, _channels, _holdFor;
        float _gain = 1f, _target = 1f, _attack, _release;
        volatile float _peakIn, _peakOut, _lowestGain = 1f;

        /// <summary>
        /// The highest level the mix has reached going in and coming out, and the most the limiter
        /// has turned it down (1 = not at all), since this was last asked. For checking the mix.
        /// </summary>
        public (float peakIn, float peakOut, float gain) TakeReadings()
        {
            var r = (_peakIn, _peakOut, _lowestGain);
            _peakIn = 0f; _peakOut = 0f; _lowestGain = 1f;
            return r;
        }

        void Awake()
        {
            float rate = Mathf.Max(8000, AudioSettings.outputSampleRate);
            _attack = 1f - Mathf.Exp(-10f / Ahead);           // (there, to within a hair, well before the peak comes out)
            _release = 1f - Mathf.Exp(-1f / (0.1f * rate));
        }

        // Runs on the audio thread, on the finished mix (every source, the music included).
        void OnAudioFilterRead(float[] data, int channels)
        {
            if (_held == null || _channels != channels)
            {
                _held = new float[Ahead * channels];
                _channels = channels; _at = 0; _gain = 1f; _target = 1f; _holdFor = 0;
            }
            int frames = data.Length / channels;
            for (int f = 0; f < frames; f++)
            {
                int i = f * channels;
                float peak = 0f;
                for (int c = 0; c < channels; c++)
                {
                    float a = data[i + c];
                    if (a < 0f) a = -a;
                    if (a > peak) peak = a;
                }
                // What this frame needs, held until it has gone out (a deeper need takes over and starts the hold again).
                float need = peak > Ceiling ? Ceiling / peak : 1f;
                if (need <= _target) { _target = need; _holdFor = Ahead + 1; }
                else if (--_holdFor <= 0) { _target = need; _holdFor = 0; }
                _gain += (_target - _gain) * (_target < _gain ? _attack : _release);
                if (peak > _peakIn) _peakIn = peak;
                if (_gain < _lowestGain) _lowestGain = _gain;

                // Out goes the frame from Ahead ago, at the level the frames since have asked for.
                for (int c = 0; c < channels; c++)
                {
                    float held = _held[_at + c];
                    _held[_at + c] = data[i + c];
                    float y = held * _gain;
                    y = y > 1f ? 1f : y < -1f ? -1f : y;
                    data[i + c] = y;
                    if (y < 0f) y = -y;
                    if (y > _peakOut) _peakOut = y;
                }
                _at += channels;
                if (_at >= _held.Length) _at = 0;
            }
        }
    }
}
