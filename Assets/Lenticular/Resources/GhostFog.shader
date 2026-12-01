// The faint, teal-green, phantasmal fog round the Ghost runner's base (see GhostFog.cs). Not clay and not stop-motion:
// it moves smoothly, every frame. The mesh holds a little square for every puff; this shader brings each to life:
//   rising puffs (kind 0) are born round the hem and stay where they were born, in the world, while the ghost moves
//   on: they rise, swirl round, swell and fade there, facing the eye, their lower edges soft so they never cut sharply
//   into the ground (GhostFog.cs keeps each one's birthplace and age: _PuffBorn, _PuffStart);
//   pools (kind 1) lie flat on the ground under the hem, slowly turning and breathing, following the ghost (_Pool).
//
// Each corner of a puff's square carries:
//   POSITION   for a pool, its spot under the hem (metres from the ghost's base; the same for all four corners)
//   TEXCOORD0  which corner it is: -1..1 across and up
//   TEXCOORD1  y: (pools) how fast it breathes; z: how high it rises (metres); w: its size (metres); x: (pools) a phase
//   TEXCOORD2  x: kind (0 rising, 1 pool); y: how far it swirls round (radians); z: how far it drifts out (metres); w: a seed
//   TEXCOORD3  x: (rising) which puff it is, for GhostFog's arrays
// Lives in Resources so it is always in builds.
Shader "Lenticular/GhostFog"
{
    Properties
    {
        _Color ("Colour", Color) = (0.36, 0.84, 0.72, 1)
        _Strength ("Strength", Float) = 1
        _Glow ("Glow", Float) = 0.35
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "GhostFog"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Strength;
                float _Glow;
            CBUFFER_END

            // Set for each ghost by GhostFog (a property block), every frame.
            float4 _PuffBorn[28];    // xyz: the ghost's base when the puff was born (world); w: how far through its life, 0..1
            float4 _PuffStart[28];   // xyz: where it starts, from there (world)
            float4 _Pool;            // xyz: where the pools lie (world: following the ghost); w: the ghost's scale

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 corner : TEXCOORD0;
                float4 puff : TEXCOORD1;
                float4 more : TEXCOORD2;
                float2 index : TEXCOORD3;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 corner : TEXCOORD0;
                float3 shape : TEXCOORD1;   // x: how strong; y: kind; z: seed
            };

            float2 Turn(float2 v, float a)
            {
                float s = sin(a), c = cos(a);
                return float2(c * v.x - s * v.y, s * v.x + c * v.y);
            }

            Varyings vert (Attributes v)
            {
                Varyings o;
                float kind = v.more.x;
                float scale = _Pool.w;
                if (kind < 0.5)
                {
                    // Rising: up, out a little, round its birthplace, swelling; the corners face the eye.
                    int k = (int)(v.index.x + 0.5);
                    float4 born = _PuffBorn[k];
                    float3 start = _PuffStart[k].xyz;
                    float t = born.w;
                    float2 ring = Turn(start.xz, v.more.y * t);
                    float len = length(ring);
                    if (len > 1e-4) ring += ring / len * (v.more.z * scale * t);
                    float3 posWS = born.xyz + float3(ring.x, start.y + v.puff.z * scale * pow(t, 0.8), ring.y);
                    float size = v.puff.w * scale * (0.55 + 0.9 * t);
                    float3 posVS = TransformWorldToView(posWS);
                    posVS.xy += Turn(v.corner, v.more.w * 6.2831853 + t * 0.8) * size;
                    o.positionCS = TransformWViewToHClip(posVS);
                    o.shape = float3(smoothstep(0.0, 0.14, t) * pow(1.0 - t, 1.6), 0.0, v.more.w);
                }
                else
                {
                    // A pool on the ground: flat, slowly turning, breathing, under the ghost.
                    float a = v.more.w * 6.2831853 + _Time.y * v.more.y;
                    float3 p = v.positionOS.xyz;
                    p.xz += Turn(v.corner, a) * v.puff.w;
                    float3 posWS = _Pool.xyz + p * scale;
                    o.positionCS = TransformWorldToHClip(posWS);
                    o.shape = float3(0.75 + 0.25 * sin(_Time.y * v.puff.y * 6.2831853 + v.puff.x * 6.2831853), 1.0, v.more.w);
                }
                o.corner = v.corner;
                return o;
            }

            // A little value noise, for the wisps inside each puff.
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            half4 frag (Varyings i) : SV_Target
            {
                float d = length(i.corner);
                float a = smoothstep(1.0, 0.15, d);
                float2 q = i.corner * 1.8 + i.shape.z * 37.0 + float2(0.0, -_Time.y * 0.12);
                float wisp = 0.45 * Noise(q * 1.6) + 0.35 * Noise(q * 3.3 + 5.1) + 0.2 * Noise(q * 7.0 + 9.7);
                a *= saturate(wisp * 1.6 - 0.25);
                if (i.shape.y < 0.5)
                    a *= smoothstep(-1.0, -0.15, i.corner.y);   // (a soft lower edge: never a hard line in the ground)
                else
                    a *= 0.55;
                a *= i.shape.x * _Color.a * _Strength;
                return half4(_Color.rgb * a * (1.0 + _Glow), a * 0.85);
            }
            ENDHLSL
        }
    }
}
