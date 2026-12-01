using UnityEngine;

namespace Lenticular
{
    /// <summary>Makes the Wisp runner bob gently and spins its little spark around it.</summary>
    public class WispMotion : MonoBehaviour
    {
        public Transform orbit;
        public float bobHeight = 0.12f;
        public float bobSpeed = 2.2f;
        public float orbitSpeed = 140f;

        Vector3 _base;

        void Awake() => _base = transform.localPosition;

        void Update()
        {
            transform.localPosition = _base + Vector3.up * (Mathf.Sin(Time.time * bobSpeed) * bobHeight);
            if (orbit != null) orbit.Rotate(0f, orbitSpeed * Time.deltaTime, 0f, Space.Self);
        }
    }
}
