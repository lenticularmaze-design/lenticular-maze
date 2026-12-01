using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Keeps a field of drifting motes (the Lenticular/Motes shader) in the colour of its
    /// dimension: it copies the glow of one of the dimension's own glowing materials, so the motes
    /// follow the palette and pulse along with everything else that glows there.
    /// </summary>
    public class GlowFollow : MonoBehaviour
    {
        public Material motes, source;
        public float strength = 1f;

        static readonly int ColorId = Shader.PropertyToID("_Color"), EmissionId = Shader.PropertyToID("_EmissionColor");

        void LateUpdate()
        {
            if (motes == null || source == null) return;
            motes.SetColor(ColorId, source.GetColor(EmissionId) * strength);
        }

        void OnDestroy()
        {
            if (motes != null) Destroy(motes); // (its own copy, made for this dimension)
        }
    }
}
