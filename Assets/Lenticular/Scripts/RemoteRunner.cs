using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Lenticular
{
    /// <summary>
    /// Marks a runner figure that isn't the local player (an online opponent). The runner animators
    /// read walking from here instead of from a <see cref="CardinalMover"/>.
    /// </summary>
    public class RemoteRunner : MonoBehaviour
    {
        public bool IsMoving;
        public float moveSpeed = 5f;
        public float alpha = 0.45f;

        // ---------------- Making a runner see-through ----------------

        /// <summary>
        /// Turn a freshly built runner see-through: every part becomes a transparent version of its
        /// colours (the Knight's watercolour paint, which can't fade, becomes plain colour).
        /// Shadows off; its lights dimmed.
        /// </summary>
        public static void MakeSeeThrough(GameObject avatar, Shader lit, float alpha)
        {
            var converted = new Dictionary<Material, Material>();
            foreach (var r in avatar.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                // (Every material slot: the Vampire's cape has an outside and a lining.)
                var mats = r.sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                {
                    var src = mats[m];
                    if (src == null || src.renderQueue >= (int)RenderQueue.Transparent) continue; // already a glow (the wisp's aura)
                    if (!converted.TryGetValue(src, out var glass))
                    {
                        glass = Transparent(src, lit, alpha);
                        converted[src] = glass;
                    }
                    mats[m] = glass;
                }
                r.sharedMaterials = mats;
            }
            // The originals are no longer used by anything.
            foreach (var kv in converted) if (kv.Key != kv.Value) Object.Destroy(kv.Key);

            foreach (var l in avatar.GetComponentsInChildren<Light>(true)) l.intensity *= 0.6f;
        }

        static Material Transparent(Material src, Shader lit, float alpha)
        {
            Material m;
            if (src.HasProperty("_Surface")) m = src; // URP Lit (incl. clay): switch it to transparent
            else
            {
                // Custom opaque shaders (watercolour): a plain lit copy in the main paint colour.
                m = new Material(lit);
                var c = src.HasProperty("_ColorA") ? src.GetColor("_ColorA") : src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") : Color.white;
                m.SetColor("_BaseColor", c);
                m.SetFloat("_Smoothness", 0.3f);
            }
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_AlphaClip", 0f);
            m.DisableKeyword("_ALPHATEST_ON");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            var col = m.GetColor("_BaseColor");
            col.a = alpha;
            m.SetColor("_BaseColor", col);
            return m;
        }

        /// <summary>Destroy a see-through avatar and its own materials.</summary>
        public static void DestroyAvatar(Transform avatar)
        {
            if (avatar == null) return;
            avatar.name = "Avatar (old)"; // so a rebuild this frame doesn't find it again
            RunnerLibrary.ReleaseOwned(avatar);
            Object.Destroy(avatar.gameObject);
        }
    }
}
