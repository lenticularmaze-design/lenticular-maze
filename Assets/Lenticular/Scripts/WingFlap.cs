using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Two wings beating slowly: the left and right wing joints of a sculpted flier are rocked up
    /// and down about its long axis (Daedalus and Icarus over the Labyrinth; see
    /// MazeGeometryKnossos.cs). The flier itself is carried round the sky by an
    /// <see cref="OrbitDrift"/>. Nothing is posed while it is out of sight.
    /// </summary>
    public class WingFlap : MonoBehaviour
    {
        public Transform left, right;
        /// <summary>How far the wings swing either side of "rest" (degrees), how fast (radians a second), and where in the beat it starts.</summary>
        public float angle = 12f, speed = 2.2f, phase;
        /// <summary>The wings' easy angle above level (degrees).</summary>
        public float rest = 5f;

        Renderer _shown;

        void Update()
        {
            if (left == null || right == null) return;
            if (_shown == null) _shown = GetComponentInChildren<Renderer>();
            if (_shown != null && !_shown.isVisible) return;
            // (A slow down-stroke and a quicker lift, like a big soaring bird.)
            float beat = Mathf.Sin(Time.time * speed + phase);
            float a = rest + (beat + 0.25f * Mathf.Sin(2f * (Time.time * speed + phase))) * angle;
            left.localRotation = Quaternion.Euler(0f, 0f, -a);
            right.localRotation = Quaternion.Euler(0f, 0f, a);
        }
    }
}
