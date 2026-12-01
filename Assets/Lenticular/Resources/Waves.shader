// Waves on the sea round the prison island: swells rolling across the bay with the wind, each a moonlit face
// with a white cap that builds, breaks and trails away; and the surf, sets of waves rolling in on the island
// from every side and breaking white against the rocks of its shore. The mesh holds a flat quad for every
// wave, lying on the water (see MazeGeometry's PrisonWaves); this shader sends each one along its way over
// and over. All on the GPU, so the whole bay costs nothing to run. Lives in Resources so it is always in builds.
//
// Each corner of a wave's quad carries:
//   POSITION   where the wave starts (the same for all four corners)
//   TEXCOORD0  which corner: x along the crest -1..1, y from its back (-1) to its front (1)
//   TEXCOORD1  x: its place in its cycle 0..1; y: cycles a second; z: how far it travels (m); w: its seed 0..1
//   TEXCOORD2  x, y: the way it travels (on the ground: x and z); z: half its crest's length (m); w: half its depth front to back (m)
//   TEXCOORD3  x: how strong it is 0..1; y: 0 a wave out in the bay, 1 surf breaking on the shore
Shader "Lenticular/Waves"
{
    Properties
    {
        _Foam ("Foam", Color) = (0.5, 0.56, 0.63, 1)
        _Face ("Wave face (catching the moon)", Color) = (0.17, 0.26, 0.37, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Waves"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Foam;
                half4 _Face;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 corner : TEXCOORD0;
                float4 cycle : TEXCOORD1;
                float4 shape : TEXCOORD2;
                float2 kind : TEXCOORD3;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;       // the corner (-1..1 along the crest, back to front)
                float2 metres : TEXCOORD1;   // the same in metres (so the foam's grain is the same size on every wave)
                float4 state : TEXCOORD2;    // x: its age 0..1; y: strength; z: surf 0/1; w: seed
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                float age = frac(_Time.y * v.cycle.y + v.cycle.x);
                float2 dir = normalize(v.shape.xy + 1e-4);
                float2 side = float2(-dir.y, dir.x);
                float surf = v.kind.y;
                // Along its way, slowing as surf runs up the shore; the crest stretching a little as the wave builds,
                // and surf spreading wide as it washes in.
                float run = surf > 0.5 ? (1.0 - (1.0 - age) * (1.0 - age)) : age;
                float grow = 0.7 + 0.3 * smoothstep(0.0, 0.5, age) + surf * 0.25 * smoothstep(0.5, 1.0, age);
                float depth = v.shape.w * (1.0 + surf * 0.8 * smoothstep(0.45, 0.9, age));
                float2 at = dir * (run * v.cycle.z) + side * (v.corner.x * v.shape.z * grow) + dir * (v.corner.y * depth);
                float3 posOS = v.positionOS.xyz + float3(at.x, 0, at.y);
                o.positionCS = TransformObjectToHClip(posOS);
                o.uv = v.corner;
                o.metres = float2(v.corner.x * v.shape.z * grow, v.corner.y * depth);
                o.state = float4(age, v.kind.x, surf, v.cycle.w);
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            half4 frag (Varyings i) : SV_Target
            {
                float age = i.state.x, surf = i.state.z, seed = i.state.w;
                float2 uv = i.uv;
                // (A crest is curved: its ends lag behind its middle.)
                uv.y += 0.5 * uv.x * uv.x - 0.2;
                // Its ends fade off (a crest, not a bar), raggedly.
                float2 p = i.metres * 1.6 + seed * 37.0;
                float n = Noise(p) * 0.55 + Noise(p * 2.7) * 0.3 + Noise(p * 6.3) * 0.15;
                float ends = 1.0 - smoothstep(0.55 - 0.25 * n, 1.0, abs(uv.x));
                // Born, rolls, fades.
                float life = smoothstep(0.0, 0.15, age) * (1.0 - smoothstep(0.72, 1.0, age));

                // The wave's face: a soft lighter band, brightest a little behind the crest (where it catches the moon).
                float face = exp(-pow((uv.y - 0.15) * 1.6, 2.0)) * 0.55;

                // The white cap along the front: building, breaking (thick and broken up), then a thinning trail behind it.
                float breaking = smoothstep(0.08, 0.35, age) * (1.0 - smoothstep(0.8, 1.0, age));
                float capLine = exp(-pow((uv.y - 0.5) * 4.2, 2.0));
                float trail = smoothstep(0.55, -0.8, uv.y) * smoothstep(-1.0, 0.1, uv.y) * smoothstep(0.35, 0.85, age) * 0.45;
                // Surf: the whole wave turns to white wash as it runs up the shore.
                float wash = surf * smoothstep(0.4, 0.75, age) * (0.35 + 0.3 * smoothstep(-1.0, 0.5, uv.y));
                // (Only some waves break: the weaker ones are just a swell catching the moon. Surf always breaks.)
                float breaks = max(surf, smoothstep(0.62, 0.8, i.state.y));
                float foam = saturate((capLine + trail) * breaking * breaks + wash);
                float lace = Noise(p * 2.2 + float2(0, age * 3.0)) * 0.6 + n * 0.4;
                foam *= smoothstep(0.38, 0.68, lace + foam * 0.2);   // (broken up into flecks and lace)

                float alpha = saturate(face * 0.6 + foam * 0.85) * ends * life * saturate(0.4 + i.state.y * 0.7);
                half3 colour = lerp(_Face.rgb, _Foam.rgb, saturate(foam * 1.6));
                return half4(colour, alpha);
            }
            ENDHLSL
        }
    }
}
