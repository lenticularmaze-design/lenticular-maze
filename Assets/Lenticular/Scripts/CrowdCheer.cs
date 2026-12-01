using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Makes a stadium crowd cheer (Colosseum, The Pitch, Raceway). The fans themselves are moved
    /// by the crowd shader (Resources/Crowd.shader), each on their own: hopping to their own beat,
    /// clapping, pumping a fist, waving both arms, a flag or a scarf. This sets the mood they all
    /// share: how loud the crowd is (it swells and dies down in waves of excitement), and the
    /// Mexican wave that runs round the stands every so often, each fan standing and throwing
    /// their arms up as it passes. It also keeps the fans' team colours (shirts, scarves, flags)
    /// the same as the dimension's colour, whenever that changes.
    /// </summary>
    public class CrowdCheer : MonoBehaviour
    {
        static readonly int RoarId = Shader.PropertyToID("_Roar"), WaveId = Shader.PropertyToID("_Wave"),
            TeamId = Shader.PropertyToID("_TeamColor"), BaseColorId = Shader.PropertyToID("_BaseColor");

        Material _crowd;      // this dimension's own copy of the crowd material (destroyed with the crowd)
        Material _teamColour; // the dimension's colour is read from here

        public void Setup(Material crowd, Material teamColour)
        {
            _crowd = crowd;
            _teamColour = teamColour;
            Update();
        }

        void Update()
        {
            if (_crowd == null) return;
            float t = Time.time;
            // Excitement swells and fades; a wave runs round for 14 s out of every 32.
            float roar = 0.35f + 0.65f * Mathf.PerlinNoise(t * 0.12f, 0.37f);
            float cycle = Mathf.Repeat(t, 32f);
            float waveOn = Mathf.Clamp01(Mathf.Min(cycle - 4f, 18f - cycle) / 2f);
            float waveAt = Mathf.Repeat(t * 1.1f + Mathf.PI, Mathf.PI * 2f) - Mathf.PI; // radians round the stands
            _crowd.SetFloat(RoarId, roar);
            _crowd.SetVector(WaveId, new Vector4(waveAt, waveOn, 0f, 0f));
            if (_teamColour != null && _teamColour.HasProperty(BaseColorId)) _crowd.SetColor(TeamId, _teamColour.GetColor(BaseColorId));
        }

        void OnDestroy()
        {
            if (_crowd != null) Destroy(_crowd);
        }
    }
}
