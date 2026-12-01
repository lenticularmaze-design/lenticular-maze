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

        void Start()
        {
            _mover = GetComponentInParent<CardinalMover>();
            _remote = GetComponentInParent<RemoteRunner>(); // an online opponent's figure
        }

        void Update()
        {
            bool moving = (_mover != null && _mover.IsMoving) || (_remote != null && _remote.IsMoving);
            float dt = Time.deltaTime;
            _move = Mathf.MoveTowards(_move, moving ? 1f : 0f, dt * 3f);
            _flapPhase += dt * Mathf.Lerp(flapRate, flapRateMoving, _move) * Mathf.PI * 2f;
            Pose(Time.time);
        }

        /// <summary>Place every part for time t (also called once at build time, with t = 0, for the pose the model is bound in).</summary>
        public void Pose(float t)
        {
            float ease = _move * _move * (3f - 2f * _move);

            // Hover and bob; lean into the flight.
            body.localPosition = new Vector3(0f, hoverBase + bobHeight * Mathf.Sin(t * 2.2f) + 0.04f * ease, 0f);
            body.localRotation = Quaternion.Euler(14f * ease + 2f * Mathf.Sin(t * 1.7f), 0f, 2.5f * Mathf.Sin(t * 1.1f));
            if (head != null) head.localRotation = Quaternion.Euler(-6f * ease + 3f * Mathf.Sin(t * 1.3f), 6f * Mathf.Sin(t * 0.7f), 0f);

            // Wings: they sweep back and forth on upright hinges (a butterfly's flutter seen from behind). Upper wings
            // lead; the lower pair follows a moment later.
            float up = 0.5f + 0.5f * Mathf.Sin(_flapPhase);
            float low = 0.5f + 0.5f * Mathf.Sin(_flapPhase - 0.7f);
            float sweepUp = Mathf.Lerp(-22f, 26f, up), sweepLow = Mathf.Lerp(-18f, 22f, low);
            if (upperR != null) upperR.localRotation = Quaternion.Euler(0f, sweepUp, 0f);
            if (upperL != null) upperL.localRotation = Quaternion.Euler(0f, -sweepUp, 0f);
            if (lowerR != null) lowerR.localRotation = Quaternion.Euler(0f, sweepLow, 0f);
            if (lowerL != null) lowerL.localRotation = Quaternion.Euler(0f, -sweepLow, 0f);

            // Legs dangle, swaying a little; flying, they trail back with the knees bent.
            float sway = 6f * Mathf.Sin(t * 2.2f);
            if (legL != null) legL.localRotation = Quaternion.Euler(20f * ease + sway, 0f, 0f);
            if (legR != null) legR.localRotation = Quaternion.Euler(20f * ease - sway * 0.6f, 0f, 0f);
            if (kneeL != null) kneeL.localRotation = Quaternion.Euler(32f * ease + 5f * Mathf.Sin(t * 2.2f + 1.2f) * (1f - 0.5f * ease), 0f, 0f);
            if (kneeR != null) kneeR.localRotation = Quaternion.Euler(14f + 30f * ease + 4f * Mathf.Sin(t * 2.2f + 2.4f), 0f, 0f); // (one knee a touch more bent)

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
