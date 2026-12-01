// A soft, flickering flame for torches and braziers. Drawn on a teardrop mesh whose UV.y runs from
// the base (0) to the tip (1). Additive light, brightest where the flame faces the camera and
// fading at its edges; colour runs from a hot core at the base to the tip. Every flame sways and
// stretches on its own (the timing comes from where it stands), all on the GPU, so the flames can
// stay inside the combined decoration meshes.
Shader "Lenticular/Flame"
{
    Properties
    {
        _BaseColor ("Base Colour", Color) = (1, 0.85, 0.45, 1)
        _TipColor ("Tip Colour", Color) = (1, 0.25, 0.02, 1)
        _Intensity ("Intensity", Float) = 1.5
        _Falloff ("Edge Falloff", Float) = 1.4
        _Sway ("Sway (metres at the tip)", Float) = 0.05
        _Speed ("Flicker Speed", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Flame"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _TipColor;
                float _Intensity;
                float _Falloff;
                float _Sway;
                float _Speed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewWS : TEXCOORD1;
                float height : TEXCOORD2;
                float flicker : TEXCOORD3;
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                float h = v.uv.y;
                // Each flame's own timing, from where it stands. (It changes smoothly with position,
                // so across one flame it shifts only a little: that just adds a twist to the lick.)
                float seed = p.x * 0.9 + p.z * 1.7;
                float t = _Time.y * _Speed;
                // Sway: the tip licks about; a quicker ripple runs up the flame.
                float tip = h * h;
                p.x += (sin(t * 7.3 + seed) * 0.6 + sin(t * 13.1 + seed * 1.7 + h * 6.0) * 0.4) * _Sway * tip;
                p.z += (cos(t * 6.1 + seed * 1.3) * 0.6 + sin(t * 11.7 + seed * 0.6 + h * 5.0) * 0.4) * _Sway * tip;
                // Flicker: the flame stretches and shrinks.
                float flick = sin(t * 17.0 + seed * 2.1) * 0.5 + sin(t * 23.0 + seed * 3.3) * 0.3 + sin(t * 5.0 + seed) * 0.2;
                p.y += flick * _Sway * 1.4 * tip;
                o.positionCS = TransformWorldToHClip(p);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.viewWS = GetWorldSpaceViewDir(p);
                o.height = h;
                o.flicker = 0.85 + 0.15 * flick;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float facing = abs(dot(normalize(i.normalWS), normalize(i.viewWS)));
                float edge = pow(saturate(facing), _Falloff);
                float h = saturate(i.height);
                half3 colour = lerp(_BaseColor.rgb, _TipColor.rgb, smoothstep(0.05, 0.9, h));
                float fade = (1.0 - smoothstep(0.55, 1.0, h)) * smoothstep(0.0, 0.08, h); // dims toward the tip, soft at the base
                return half4(colour * edge * fade * _Intensity * i.flicker, 1.0);
            }
            ENDHLSL
        }
    }
}
