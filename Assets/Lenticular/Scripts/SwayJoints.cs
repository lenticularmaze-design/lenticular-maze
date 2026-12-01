using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Joints that hang from a moving body and swing a moment behind it: a tail, locks of fur. Each joint points at its
    /// tip (a spot a little way along it, in its own space). Every frame, after the animator has posed the body, the
    /// tip follows where it would hang, late, and swings past (<see cref="ClothLag"/>), and the joint turns to point at
    /// it. Joints listed root first make a chain: each swings on from where the one before it has swung to, so a flick
    /// at the root runs down to the end as a wave. Carried along steadily they hang as posed; starts, stops, turns,
    /// the bounce of a stride and the animator's own swishes set them swinging.
    /// </summary>
    [DefaultExecutionOrder(50)]   // (after the animators have posed the body)
    public class SwayJoints : MonoBehaviour
    {
        public Transform[] joints;
        public Vector3[] tips;              // each joint's tip, in its own space
        [Tooltip("Swings per second: lower is softer and later.")]
        public float frequency = 2f;
        [Tooltip("0..1: lower swings on for longer.")]
        public float damping = 0.3f;
        [Tooltip("The furthest a tip may trail where it would hang, in metres.")]
        public float maxLag = 0.1f;
        [Tooltip("Optional, one for each joint: its tip is never swung nearer the front than 'behind' behind this one (a " +
                 "ponytail kept behind the head at the top and the back lower down, however it swings). Null: no limit.")]
        public Transform[] keepBehind;
        public float behind = 0.1f;

        Quaternion[] _rest;
        ClothLag[] _lag;

        void Start()
        {
            if (joints == null) return;
            _rest = new Quaternion[joints.Length];
            for (int i = 0; i < joints.Length; i++) _rest[i] = joints[i] != null ? joints[i].localRotation : Quaternion.identity;
            _lag = new ClothLag[joints.Length];
        }

        void LateUpdate()
        {
            if (_rest == null) return;
            float dt = Time.deltaTime;
            for (int i = 0; i < joints.Length; i++)
            {
                var j = joints[i];
                if (j == null) continue;
                j.localRotation = _rest[i];
                Vector3 at = j.position, rest = j.TransformPoint(tips[i]);
                Vector3 off = _lag[i].Step(rest, frequency, damping, maxLag, dt);
                Vector3 tip = rest + off;
                var limit = keepBehind != null && i < keepBehind.Length ? keepBehind[i] : null;
                if (limit != null)
                {
                    // Kept behind: the joint turns to aim at the tip, which then sits at its own length along that aim;
                    // if that point would be in front of the limit, the joint is turned only as far as brings the tip
                    // onto the limit (the nearest such point to where it was swinging).
                    Vector3 a = limit.InverseTransformPoint(at), r = limit.InverseTransformPoint(rest);
                    float len = (r - a).magnitude;
                    Vector3 p = limit.InverseTransformPoint(tip) - a;
                    p = p.sqrMagnitude > 1e-12f ? p.normalized * len : r - a;
                    if (a.z + p.z > -behind)
                    {
                        float h = -behind - a.z;   // (how far behind the joint the limit is, along z)
                        if (len * len > h * h)
                        {
                            var side = new Vector2(p.x, p.y);
                            side = side.sqrMagnitude > 1e-12f ? side.normalized : Vector2.down;
                            float rr = Mathf.Sqrt(len * len - h * h);
                            p = new Vector3(side.x * rr, side.y * rr, h);
                        }
                        else p = new Vector3(0f, 0f, -len);   // (it can't reach back that far: straight back)
                    }
                    tip = limit.TransformPoint(a + p);
                }
                if ((tip - rest).sqrMagnitude < 1e-10f) continue;
                j.rotation = Quaternion.FromToRotation(rest - at, tip - at) * j.rotation;
            }
        }
    }
}
