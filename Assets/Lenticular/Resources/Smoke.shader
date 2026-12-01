// Billowing smoke: the Battlefield's burning tanks, the columns on the horizon and the smouldering
// shell craters. The mesh holds a little square for every puff (see MazeGeometry's SmokeField);
// this shader sends each one up its column over and over: born small and dark at the foot, it
// rises, swells, turns, leans downwind and pales as it climbs, then thins away at the top while
// the next puffs come up behind it. All on the GPU, so a whole battlefield of smoke costs nothing
// to run. Lives in Resources so it is always in builds.
//
// Each corner of a puff's square carries:
//   POSITION   the foot of its column (the same for all four corners)
//   TEXCOORD0  which corner it is: -1..1 across and up
//   TEXCOORD1  x: its place in the column's cycle 0..1; y: cycles a second; z: the column's height (m); w: the puff's size at the foot (m)
//   TEXCOORD2  x: how far the top leans downwind (m); y: how far it wobbles (m); z: how pale it starts 0..1; w: its own seed 0..1
//   TEXCOORD3  x: how thick it is at most 0..1
Shader "Lenticular/Smoke"
{
    Properties
    {
        _Dark ("Dark (fresh smoke)", Color) = (0.1, 0.095, 0.09, 1)
        _Pale ("Pale (old smoke)", Color) = (0.56, 0.55, 0.53, 1)
        _Wind ("Wind (direction)", Vector) = (0.64, 0, 0.77, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Smoke"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Dark;
                half4 _Pale;
                float4 _Wind;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 corner : TEXCOORD0;
                float4 puff : TEXCOORD1;
                float4 look : TEXCOORD2;
                float2 thick : TEXCOORD3;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;       // the corner in the puff's own frame (its ragged edge turns with it)
                float2 up : TEXCOORD1;       // the corner as on screen (for its light top and shaded underside)
                half4 colour : TEXCOORD2;    // rgb, and how thick it is now
                float seed : TEXCOORD3;
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                float age = frac(_Time.y * v.puff.y + v.puff.x);    // 0 at the foot .. 1 at the top
                float seed = v.look.w;
                float t = _Time.y;
                // Up the column (gathering low down, so it pours thick from its source, then climbing away);
                // leaning downwind more and more; wobbling.
                float rise = pow(age, 1.25) * v.puff.z;
                float3 wind = normalize(_Wind.xyz + 1e-4);
                float3 side = float3(-wind.z, 0, wind.x);
                float lean = v.look.x * age * age;
                float wob = v.look.y * (0.3 + age);
                float3 offset = float3(0, rise, 0) + wind * lean
                    + side * (sin(t * 0.37 + seed * 40.0 + age * 3.0) * wob)
                    + wind * (cos(t * 0.29 + seed * 23.0 + age * 2.0) * wob * 0.6);
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz + offset);
                // Swelling as it climbs, and turning slowly.
                float size = v.puff.w * (0.55 + 2.2 * age);
                float turn = seed * 6.2831853 + age * (1.2 + seed) * (seed > 0.5 ? 1.0 : -1.0);
                float2 c = v.corner;
                float2 cr = float2(c.x * cos(turn) - c.y * sin(turn), c.x * sin(turn) + c.y * cos(turn));
                float3 posVS = TransformWorldToView(posWS);
                posVS.xy += cr * size;
                o.positionCS = TransformWViewToHClip(posVS);
                o.uv = c;
                o.up = cr;
                // Thickest low down, fading in at the foot and thinning away at the top.
                float alpha = v.thick.x * smoothstep(0.0, 0.05, age) * (1.0 - smoothstep(0.55, 1.0, age));
                float pale = saturate(v.look.z + age * 0.85);
                o.colour = half4(lerp(_Dark.rgb, _Pale.rgb, pale), alpha);
                o.seed = seed;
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
                // A soft, lumpy billow: round, its edge broken up by noise that turns with the puff.
                float2 p = i.uv * 2.2 + i.seed * 17.0;
                float n = Noise(p) * 0.6 + Noise(p * 2.3) * 0.3 + Noise(p * 5.1) * 0.1;
                float r = length(i.uv);
                float body = saturate(1.0 - r * (0.62 + 0.45 * n));
                body = body * body * (3.0 - 2.0 * body);
                // Lit from above: a paler crown, a darker belly; the lumps catch the light.
                float lit = saturate(0.55 + 0.45 * i.up.y - 0.2 * r + (n - 0.5) * 0.35);
                half3 colour = i.colour.rgb * (0.65 + 0.55 * lit);
                return half4(colour, body * i.colour.a);
            }
            ENDHLSL
        }
    }
}
