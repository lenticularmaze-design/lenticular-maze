using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Rolls a tumbleweed along a straight track across the desert (Wild West skin): it spins as
    /// it rolls, hops over bumps now and then, and starts again from the far end once it's
    /// blown past the other.
    /// </summary>
    public class TumbleweedRoller : MonoBehaviour
    {
        public Vector3 from, to;
        public float speed = 3f;     // metres per second
        public float radius = 0.35f;
        [Range(0f, 1f)] public float progress;

        float _spin;

        void Update()
        {
            float length = Vector3.Distance(from, to);
            if (length < 0.01f) return;
            // Gusty wind: the speed rises and falls.
            float gust = 0.75f + 0.5f * Mathf.PerlinNoise(Time.time * 0.4f, transform.GetSiblingIndex() * 3.7f);
            float step = speed * gust * Time.deltaTime;
            progress = Mathf.Repeat(progress + step / length, 1f);

            var dir = (to - from) / length;
            // Hops: a bounce every few metres, higher on gusts.
            float travelled = progress * length;
            float hop = Mathf.Abs(Mathf.Sin(travelled * 0.9f)) * 0.35f * gust;
            transform.localPosition = Vector3.Lerp(from, to, progress) + Vector3.up * hop;

            _spin += step / Mathf.Max(0.05f, radius) * Mathf.Rad2Deg;
            transform.localRotation = Quaternion.AngleAxis(_spin, Vector3.Cross(Vector3.up, dir));
        }
    }
}
