using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Animates the Fairy runner: she hovers and gently bobs above the ground, her four wings flutter (medium-fast, the
    /// lower pair a beat behind the upper), her arms float a little from her sides with the elbows easy, and her legs
    /// dangle, one knee a touch more bent. Flying along, she leans into it, her legs trail back with her knees bent and
    /// her wings beat a little faster. Every rotation here is a change from the pose her model was made in (the build
    /// binds the model at Pose(0)), so at rest most are nearly nothing.
    /// </summary>
    public class FairyAnimator : MonoBehaviour
    {
        public Transform body, head, armL, armR, legL, legR;
        public Transform elbowL, elbowR, kneeL, kneeR;
        public Transform upperL, upperR, lowerL, lowerR;
        [Tooltip("(Optional) something that twinkles, scaling up and down.")]
        public Transform star;

        [Tooltip("Height of her body joint above the ground while hovering.")]
        public float hoverBase = 0.62f;
        public float bobHeight = 0.05f;
        [Tooltip("Wing beats per second when hovering / flying along.")]
        public float flapRate = 7f, flapRateMoving = 9f;

        CardinalMover _mover;
        RemoteRunner _remote;
        float _move;      // 0 hovering .. 1 flying along (eased)
        float _flapPhase;

        // Landing (the owner's design, 2026-12-02): still for more than a second, she sets down on the ground, then folds
        // her wings and stops fluttering; moving again, her wings start first and she lifts off.
        const float LandAfter = 1f, LandTime = 0.7f, FoldTime = 0.35f, SpreadTime = 0.15f, LiftTime = 0.35f;
        float _still;      // seconds she's been still
        float _land;       // 0 hovering .. 1 standing on the ground
        float _wings = 1f; // 0 folded and still .. 1 fluttering
        float _groundY = -1f; // the body joint's height with her toes on the ground (measured from the model at start)

        /// <summary>How much her wings are fluttering (0 folded .. 1 full), and how fast (beats a second): for her sound.</summary>
        public float WingAmount => _wings;
        public float FlapRate => Mathf.Lerp(flapRate, flapRateMoving, _move) * Mathf.Lerp(0.55f, 1f, _wings);

        void Start()
        {
            _mover = GetComponentInParent<CardinalMover>();
            _remote = GetComponentInParent<RemoteRunner>(); // an online opponent's figure
            _groundY = GroundHeight();
        }

        /// <summary>
        /// Where the body joint must be for her lowest point (her toes) to touch the ground: the model is bound with the
        /// body at <see cref="hoverBase"/>, so the lowest vertex of the bound mesh says how far below the body her toes are.
        /// </summary>
        float GroundHeight()
        {
            float lowest = float.MaxValue;
            foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = smr.sharedMesh;
                if (mesh == null || !mesh.isReadable) continue;
                var verts = mesh.vertices;
                var m = transform.worldToLocalMatrix * smr.transform.localToWorldMatrix;
                foreach (var v in verts) lowest = Mathf.Min(lowest, m.MultiplyPoint3x4(v).y);
            }
            if (lowest == float.MaxValue) return hoverBase * 0.7f;
            return Mathf.Max(0.05f, hoverBase - lowest + 0.005f);
        }

        void Update()
        {
            bool moving = (_mover != null && _mover.IsMoving) || (_remote != null && _remote.IsMoving);
            float dt = Time.deltaTime;
            _move = Mathf.MoveTowards(_move, moving ? 1f : 0f, dt * 3f);

            // Landing and lifting off (only in play: the Skins preview keeps her hovering).
            _still = moving ? 0f : _still + dt;
            bool settle = (_mover != null || _remote != null) && _still > LandAfter;
            if (settle)
            {
                _land = Mathf.MoveTowards(_land, 1f, dt / LandTime);
                if (_land >= 1f) _wings = Mathf.MoveTowards(_wings, 0f, dt / FoldTime);   // (down first; then the wings fold)
            }
            else
            {
                _wings = Mathf.MoveTowards(_wings, 1f, dt / SpreadTime);                   // (wings first; then up)
                if (_wings > 0.5f) _land = Mathf.MoveTowards(_land, 0f, dt / LiftTime);
            }

            _flapPhase += dt * FlapRate * Mathf.PI * 2f;
            Pose(Time.time);
        }

        /// <summary>Place every part for time t (also called once at build time, with t = 0, for the pose the model is bound in).</summary>
        public void Pose(float t)
        {
            float ease = _move * _move * (3f - 2f * _move);
            float land = _land * _land * (3f - 2f * _land), air = 1f - land;

            // Hover and bob; lean into the flight. Landed: standing on her toes, the bob and sway gone.
            float hoverY = hoverBase + bobHeight * Mathf.Sin(t * 2.2f) + 0.04f * ease;
            float groundY = _groundY > 0f ? _groundY : hoverBase;
            body.localPosition = new Vector3(0f, Mathf.Lerp(hoverY, groundY, land), 0f);
            body.localRotation = Quaternion.Euler(14f * ease + 2f * Mathf.Sin(t * 1.7f) * air, 0f, 2.5f * Mathf.Sin(t * 1.1f) * air);
            if (head != null) head.localRotation = Quaternion.Euler(-6f * ease + 3f * Mathf.Sin(t * 1.3f), 6f * Mathf.Sin(t * 0.7f), 0f);

            // Wings: they sweep back and forth on upright hinges (a butterfly's flutter seen from behind). Upper wings
            // lead; the lower pair follows a moment later. Folding, they ease to where the model holds them at rest.
            float up = 0.5f + 0.5f * Mathf.Sin(_flapPhase);
            float low = 0.5f + 0.5f * Mathf.Sin(_flapPhase - 0.7f);
            float sweepUp = Mathf.Lerp(-22f, 26f, up), sweepLow = Mathf.Lerp(-18f, 22f, low);
            float w = _wings * _wings * (3f - 2f * _wings);
            sweepUp = Mathf.Lerp(2f, sweepUp, w); sweepLow = Mathf.Lerp(-11f, sweepLow, w);
            if (upperR != null) upperR.localRotation = Quaternion.Euler(0f, sweepUp, 0f);
            if (upperL != null) upperL.localRotation = Quaternion.Euler(0f, -sweepUp, 0f);
            if (lowerR != null) lowerR.localRotation = Quaternion.Euler(0f, sweepLow, 0f);
            if (lowerL != null) lowerL.localRotation = Quaternion.Euler(0f, -sweepLow, 0f);

            // Legs dangle, swaying a little; flying, they trail back with the knees bent. Landed, they stand as the
            // model was made (the pose her toes were measured in).
            float sway = 6f * Mathf.Sin(t * 2.2f) * air;
            if (legL != null) legL.localRotation = Quaternion.Euler(20f * ease + sway, 0f, 0f);
            if (legR != null) legR.localRotation = Quaternion.Euler(20f * ease - sway * 0.6f, 0f, 0f);
            if (kneeL != null) kneeL.localRotation = Quaternion.Euler(32f * ease + Mathf.Lerp(5f * Mathf.Sin(t * 2.2f + 1.2f), 4.66f, land) * (1f - 0.5f * ease), 0f, 0f);
            if (kneeR != null) kneeR.localRotation = Quaternion.Euler(14f + 30f * ease + Mathf.Lerp(4f * Mathf.Sin(t * 2.2f + 2.4f), 2.70f, land), 0f, 0f); // (one knee a touch more bent)

            // Arms float a little out from her sides, the elbows easy; flying, they sweep back a touch.
            float flo = Mathf.Sin(t * 1.4f);
            if (armL != null) armL.localRotation = Quaternion.Euler(8f * ease + 5f * Mathf.Sin(t * 1.9f), 0f, -(6f * ease + 4f * flo));
            if (armR != null) armR.localRotation = Quaternion.Euler(8f * ease + 5f * Mathf.Sin(t * 1.9f + 1f), 0f, 6f * ease + 4f * Mathf.Sin(t * 1.4f + 0.7f));
            if (elbowL != null) elbowL.localRotation = Quaternion.Euler(-(4f + 8f * ease + 4f * Mathf.Sin(t * 1.6f)), 0f, 0f);
            if (elbowR != null) elbowR.localRotation = Quaternion.Euler(-(4f + 8f * ease + 4f * Mathf.Sin(t * 1.6f + 0.9f)), 0f, 0f);

            if (star != null) star.localScale = Vector3.one * (1f + 0.18f * Mathf.Sin(t * 6.5f) * Mathf.Sin(t * 2.3f));
        }
    }
}
