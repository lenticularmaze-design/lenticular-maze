using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Something soft hanging from a moving body (the hem of a cape or a skirt). It follows where
    /// it would hang, a moment late, and swings a little past before it settles: so the cloth
    /// trails when the runner sets off, swings forward when they stop, and swings out round a
    /// turn. Carried along at a steady pace it hangs straight (the steady trailing of a walk is
    /// the animators' job); only changes of movement stir it.
    ///
    /// A weight on a spring, with the damping on its movement relative to the body. Give it the
    /// spot it would rest at each frame; it gives back how far off that spot it is.
    /// </summary>
    public struct ClothLag
    {
        Vector3 _pos, _vel, _prevRest;
        bool _started;

        /// <summary>
        /// Move on by dt seconds. rest = where it would hang right now (world); frequency = swings
        /// per second (lower = softer, later); damping = 0..1 (lower = swings on for longer);
        /// maxLag = the furthest it may be from rest, in metres. Returns its offset from rest (world).
        /// </summary>
        public Vector3 Step(Vector3 rest, float frequency, float damping, float maxLag, float dt)
        {
            // The first frame, or the body was put somewhere else (a restart, a new maze): hang still.
            if (!_started || (rest - _prevRest).sqrMagnitude > 2.25f)
            {
                _pos = _prevRest = rest;
                _vel = Vector3.zero;
                _started = true;
                return Vector3.zero;
            }
            if (dt > 1e-5f)
            {
                dt = Mathf.Min(dt, 0.1f);
                Vector3 restVel = (rest - _prevRest) / dt;
                float w = frequency * 2f * Mathf.PI, k = w * w, c = 2f * damping * w;
                int steps = Mathf.Clamp(Mathf.CeilToInt(dt / 0.01f), 1, 10); // (small steps: steady at any frame rate)
                float h = dt / steps;
                for (int i = 1; i <= steps; i++)
                {
                    Vector3 target = Vector3.Lerp(_prevRest, rest, (float)i / steps);
                    _vel += ((target - _pos) * k - (_vel - restVel) * c) * h;
                    _pos += _vel * h;
                }
                _prevRest = rest;
                Vector3 off = _pos - rest;
                if (off.sqrMagnitude > maxLag * maxLag)
                {
                    // Pulled taut: it's carried along from here, and can't run on outward.
                    Vector3 dir = off.normalized;
                    _pos = rest + dir * maxLag;
                    float outward = Vector3.Dot(_vel - restVel, dir);
                    if (outward > 0f) _vel -= dir * outward;
                }
            }
            return _pos - rest;
        }
    }

    /// <summary>The same for a turn: an angle that follows another late and swings past (a skirt's hem twisting after the waist).</summary>
    public struct TwistLag
    {
        float _angle, _vel, _prev;
        bool _started;

        /// <summary>Move on by dt seconds toward "rest" degrees; returns how far behind (or ahead) it is, at most maxLag degrees.</summary>
        public float Step(float rest, float frequency, float damping, float maxLag, float dt)
        {
            if (!_started || Mathf.Abs(Mathf.DeltaAngle(_prev, rest)) > 120f)
            {
                _angle = _prev = rest;
                _vel = 0f;
                _started = true;
                return 0f;
            }
            if (dt > 1e-5f)
            {
                dt = Mathf.Min(dt, 0.1f);
                float turn = Mathf.DeltaAngle(_prev, rest), restVel = turn / dt;
                float w = frequency * 2f * Mathf.PI, k = w * w, c = 2f * damping * w;
                int steps = Mathf.Clamp(Mathf.CeilToInt(dt / 0.01f), 1, 10);
                float h = dt / steps;
                for (int i = 1; i <= steps; i++)
                {
                    float target = _prev + turn * i / steps;
                    _vel += (Mathf.DeltaAngle(_angle, target) * k - (_vel - restVel) * c) * h;
                    _angle += _vel * h;
                }
                _prev = rest;
                float off = Mathf.DeltaAngle(rest, _angle);
                if (Mathf.Abs(off) > maxLag)
                {
                    off = Mathf.Sign(off) * maxLag;
                    _angle = rest + off;
                    if ((_vel - restVel) * off > 0f) _vel = restVel;
                }
            }
            return Mathf.DeltaAngle(rest, _angle);
        }
    }
}
