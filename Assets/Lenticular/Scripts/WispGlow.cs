using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Makes the Wisp pulse and glow in the selected palette. In game it takes the colour of the
    /// universe you're in (blending smoothly when you shift); in the Skins preview it cycles
    /// through the palette's colours. Each pulse brightens the core, swells the aura and raises
    /// the light it casts on its surroundings.
    /// </summary>
    public class WispGlow : MonoBehaviour
    {
        public Renderer core;
        public Renderer innerAura;
        public Renderer outerAura;
        public Light glowLight;

        [Tooltip("Seconds for one bright-dim-bright pulse.")]
        public float pulsePeriod = 2.6f;
        [Tooltip("Seconds each palette colour is shown in the preview.")]
        public float previewColourTime = 1.6f;

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        static readonly int BaseId = Shader.PropertyToID("_BaseColor");
        static readonly int AuraColourId = Shader.PropertyToID("_Color");
        static readonly int IntensityId = Shader.PropertyToID("_Intensity");

        UniverseManager _universes;
        MazeWorld _world;
        bool _inGame;
        float _coreAlpha = 1f, _auraScale = 1f;
        Color _colour = Color.white;
        Vector3 _innerScale, _outerScale;
        Material _coreMat, _innerMat, _outerMat; // this wisp's own copies

        void Start()
        {
            // (Each figure is built with materials of its own: no second copies, which left the first ones behind.)
            if (core != null) _coreMat = core.sharedMaterial;
            if (innerAura != null) _innerMat = innerAura.sharedMaterial;
            if (outerAura != null) _outerMat = outerAura.sharedMaterial;
            // An online opponent's wisp counts as in game too (it's only seen in your dimension, so same colour).
            var remote = GetComponentInParent<RemoteRunner>();
            _inGame = GetComponentInParent<CardinalMover>() != null || remote != null;
            _coreAlpha = _coreMat != null ? _coreMat.GetColor(BaseId).a : 1f; // see-through for opponents
            _auraScale = remote != null ? 0.6f : 1f;
            _universes = FindFirstObjectByType<UniverseManager>();
            _world = FindFirstObjectByType<MazeWorld>();
            if (innerAura != null) _innerScale = innerAura.transform.localScale;
            if (outerAura != null) _outerScale = outerAura.transform.localScale;
            _colour = TargetColour();
        }

        Color TargetColour()
        {
            if (_inGame && _universes != null && _universes.universes.Length > 0)
                return _universes.CurrentUniverse.color;

            // Preview: step through the selected palette's colours, blending between them.
            var pal = Palettes.Get(_world != null ? _world.PaletteIndex : 0);
            float t = Time.time / previewColourTime;
            int a = (int)t % pal.colors.Length, b = (a + 1) % pal.colors.Length;
            return Color.Lerp(pal.colors[a], pal.colors[b], Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t % 1f - 0.6f) / 0.4f)));
        }

        void Update()
        {
            _colour = Color.Lerp(_colour, TargetColour(), 1f - Mathf.Exp(-Time.deltaTime * 6f));

            // 0..1 pulse with a soft, breathing shape.
            float p = 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.PI * 2f / pulsePeriod);
            p = p * p * (3f - 2f * p);

            // Brighten the hue for glowing (keep it saturated, not washed to white).
            var glow = _colour;
            glow.a = 1f;

            // Core: kept below full brightness so it stays the palette colour instead of
            // clipping to white at the peak of the pulse.
            if (_coreMat != null)
            {
                var baseCol = glow * 0.45f;
                baseCol.a = _coreAlpha;
                _coreMat.SetColor(BaseId, baseCol);
                _coreMat.SetColor(EmissionId, glow * Mathf.Lerp(0.55f, 1.15f, p) * _auraScale);
            }
            if (_innerMat != null)
            {
                _innerMat.SetColor(AuraColourId, glow);
                _innerMat.SetFloat(IntensityId, Mathf.Lerp(0.6f, 1.4f, p) * _auraScale);
                innerAura.transform.localScale = _innerScale * Mathf.Lerp(0.95f, 1.15f, p);
            }
            if (_outerMat != null)
            {
                _outerMat.SetColor(AuraColourId, glow);
                _outerMat.SetFloat(IntensityId, Mathf.Lerp(0.2f, 0.6f, p) * _auraScale);
                outerAura.transform.localScale = _outerScale * Mathf.Lerp(0.9f, 1.25f, p);
            }
            if (glowLight != null)
            {
                glowLight.color = glow;
                glowLight.intensity = Mathf.Lerp(1.2f, 4f, p) * _auraScale;
                glowLight.range = Mathf.Lerp(4f, 6f, p);
            }
        }

        void OnDestroy()
        {
            foreach (var m in new[] { _coreMat, _innerMat, _outerMat })
                if (m != null) Destroy(m);
        }
    }
}
