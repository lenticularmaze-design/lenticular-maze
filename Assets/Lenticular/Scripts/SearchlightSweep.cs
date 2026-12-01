using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Prison Break: a searchlight. A soft cone of light runs from the lamp down to a bright spot
    /// on the ground, and the spot wanders slowly in a looping sweep: across the maze from a guard
    /// tower, or (with a "source" that moves) from the helicopter overhead or a patrol boat, over
    /// whatever patch of ground or water it is given to search.
    /// </summary>
    public class SearchlightSweep : MonoBehaviour
    {
        public Transform head, beam, spot;
        public Vector3 lamp;          // where the light comes from (top of the tower), in the parent's space
        /// <summary>A lamp that moves (a helicopter, a boat): the light comes from it instead, "lamp" being where on it.</summary>
        public Transform source;
        /// <summary>The middle of the patch the spot wanders over (in the parent's space; the middle of the maze when left alone).</summary>
        public Vector3 centre;
        /// <summary>With a moving lamp: the patch goes along with it (the boat lights the water off its own bow).</summary>
        public bool follow;
        public float reach = 10f;     // how far from the middle of the patch the spot wanders
        public float speed = 0.25f;   // sweep speed
        public float phase;
        public float spotRadius = 2.2f;

        void LateUpdate()
        {
            float a = Time.time * speed + phase;
            var parentPos = transform.parent != null ? transform.parent.position : Vector3.zero;
            var lampWorld = source != null ? source.TransformPoint(lamp) : parentPos + lamp;
            // A slow figure-of-eight, so every light covers different ground.
            var target = new Vector3(Mathf.Sin(a) * reach, 0.03f, Mathf.Sin(a * 0.71f + phase * 2f) * reach * 0.85f);
            if (follow && source != null) target = source.TransformPoint(centre) + new Vector3(target.x, 0f, target.z);
            else target += parentPos + centre;
            if (follow) target.y = parentPos.y + 0.03f;

            var toLamp = lampWorld - target;
            float len = toLamp.magnitude;
            if (len < 0.01f) return;
            if (beam != null)
            {
                // The cone's base sits on the spot, its point at the lamp.
                beam.position = target;
                beam.rotation = Quaternion.FromToRotation(Vector3.up, toLamp / len);
                beam.localScale = new Vector3(spotRadius, len, spotRadius);
            }
            if (spot != null)
            {
                spot.position = target;
                spot.rotation = Quaternion.identity;
                spot.localScale = new Vector3(spotRadius * 2f, 0.01f, spotRadius * 2f);
            }
            if (head != null)
            {
                head.position = lampWorld;
                head.rotation = Quaternion.FromToRotation(Vector3.up, -toLamp / len);
            }
        }
    }
}
