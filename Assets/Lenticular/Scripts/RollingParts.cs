using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Wheels and treads seen at a frame rate (2026-12-02: the owner saw the race car stutter, worse the faster it went).
    /// A wheel with five spokes looks the same every 72 degrees, a tread every bar; once it turns more than about a third of
    /// that in one frame, the eye can't follow it from frame to frame and it strobes (the wagon-wheel effect: it flickers,
    /// stalls or seems to run backwards). So what's drawn turns at most <see cref="Share"/> of its repeat a frame: at those
    /// speeds it reads as a fast blur either way, and it never strobes. (The car's burnouts turned its rear wheels about
    /// 67 of their 72 degrees a frame at 60 fps; the tank's treads moved about nine tenths of a bar.)
    /// </summary>
    public static class RollingParts
    {
        /// <summary>The most of its repeat a rolling part shows turning in one frame.</summary>
        public const float Share = 0.35f;

        /// <summary>This frame's turn (or slide), held under <see cref="Share"/> of <paramref name="repeat"/>.</summary>
        public static float Step(float step, float repeat) => Mathf.Clamp(step, -repeat * Share, repeat * Share);

        /// <summary>How fast the runner really moves (momentum included); its base pace while it eases to a stop.</summary>
        public static float Speed(CardinalMover mover, RemoteRunner remote, float preview)
        {
            if (mover != null) return mover.IsMoving ? mover.CurrentSpeed : mover.moveSpeed;
            return remote != null ? remote.moveSpeed : preview;
        }
    }
}
