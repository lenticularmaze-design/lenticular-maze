// Cel-shaded ("toon") look for The Pitch and the Footballer: flat colour in two clean bands (lit and
// shade, with a soft-edged step between them), a cool tinted shade rather than grey, a small crisp
// highlight, a bright rim of light round the silhouette, and an ink outline drawn by a second pass
// (the back faces pushed out a few pixels, the classic "inverted hull"). Outlines thin out with
// distance, so far-off things don't turn into blobs of ink.
// Supports a texture (_BaseMap), alpha cut-outs (nets), emission (LED boards; it follows the texture) and fog.
// Turn the outline off on a material with SetShaderPassEnabled("SRPDefaultUnlit", false).
// Shadow casting and depth come from URP Lit (same property names, so cut-outs cast cut-out shadows).
// Lives in Resources so it is always included in builds.
Shader "Lenticular/Toon"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Colour", Color) = (1, 1, 1, 1)
        _ShadeColor ("Shade Tint", Color) = (0.62, 0.64, 0.8, 1)
        _ShadeStep ("Shade Step (N.L)", Range(-1, 1)) = 0.05
        _ShadeSoft ("Shade Edge Softness", Range(0.001, 0.5)) = 0.04
        _SpecSize ("Highlight Size", Range(0, 0.3)) = 0.04
        _SpecStrength ("Highlight Strength", Range(0, 1)) = 0.35
        _RimStrength ("Rim Light", Range(0, 1)) = 0.3
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 1)
        _OutlineColor ("Outline", Color) = (0.07, 0.06, 0.1, 1)
        _OutlineWidth ("Outline Width (pixels)", Float) = 1.6
        _OutlineFade ("Outline Full Width Within (metres)", Float) = 18
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.5
        [Toggle(_ALPHATEST_ON)] _AlphaClip ("Alpha Clip", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _ShadeColor;
            float _ShadeStep;
            float _ShadeSoft;
            float _SpecSize;
            float _SpecStrength;
            float _RimStrength;
            half4 _EmissionColor;
            half4 _OutlineColor;
            float _OutlineWidth;
            float _OutlineFade;
            float _Cutoff;
            float _AlphaClip;
            float _Cull;
        CBUFFER_END

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        ENDHLSL

        Pass
        {
            Name "ToonForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float fog : TEXCOORD3;
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag (Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                half4 raw = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half4 tex = raw * _BaseColor;
                #ifdef _ALPHATEST_ON
                    clip(tex.a - _Cutoff);
                #endif
                float3 n = normalize(i.normalWS) * (front ? 1.0 : -1.0);
                float3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));

                // Shadows are looked up a little off the surface (along its normal), so a surface never
                // shadows itself in speckles that crawl as things move.
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(i.positionWS + n * 0.04));
                // The sun's colour without its brightness (so a strong sun doesn't wash the flat colours out).
                half3 sunTint = mainLight.color / max(max(max(mainLight.color.r, mainLight.color.g), mainLight.color.b), 1.0);

                // Two bands: lit and shade, a soft step between; shadows fall into the shade band.
                float ndl = dot(n, mainLight.direction);
                float lit = smoothstep(_ShadeStep - _ShadeSoft, _ShadeStep + _ShadeSoft, ndl);
                // (A gentle step into shadow: a hard one turns the shadow map's soft, pixel-sized edge into
                // a flickering line whenever the camera or a caster moves.)
                lit *= smoothstep(0.05, 0.95, mainLight.shadowAttenuation);

                half3 ambient = SampleSH(n);
                half3 shade = tex.rgb * _ShadeColor.rgb * (0.75 + 0.25 * saturate(ambient));
                half3 bright = tex.rgb * (0.92 + 0.08 * sunTint) * sunTint;
                half3 col = lerp(shade, bright, lit);

                // A small, crisp highlight and a rim of light round the edge (stronger on the lit side).
                float3 h = normalize(mainLight.direction + viewDir);
                float spec = step(1.0 - _SpecSize, dot(n, h)) * lit;
                col += spec * _SpecStrength * sunTint;
                float rim = smoothstep(0.62, 0.72, 1.0 - saturate(dot(n, viewDir)));
                col += rim * _RimStrength * (0.35 + 0.65 * lit) * tex.rgb;

                // Emission follows the texture (an LED board glows in its pattern; untextured = flat glow).
                col += _EmissionColor.rgb * raw.rgb;
                col = MixFog(col, i.fog);
                return half4(col, 1.0);
            }
            ENDHLSL
        }

        // Ink outline: back faces pushed out along their normals by a few pixels (thinner far away).
        Pass
        {
            Name "ToonOutline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On
            Offset 1, 2 // (a hair behind: where an object stands on the ground, the outline never fights the ground's surface)

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_fog

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float fog : TEXCOORD1;
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                float4 pos = TransformObjectToHClip(v.positionOS.xyz);
                float3 nWS = TransformObjectToWorldNormal(v.normalOS);
                float2 nCS = mul((float3x3)UNITY_MATRIX_VP, nWS).xy;
                float len = length(nCS);
                if (len > 1e-5)
                {
                    // Width in pixels, fading out beyond _OutlineFade metres.
                    float fade = saturate(_OutlineFade / max(pos.w, 0.01));
                    float2 offset = nCS / len * (_OutlineWidth * fade * 2.0 / _ScreenParams.xy);
                    pos.xy += offset * pos.w;
                }
                o.positionCS = pos;
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fog = ComputeFogFactor(pos.z);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                #ifdef _ALPHATEST_ON
                    half a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * _BaseColor.a;
                    clip(a - _Cutoff);
                #endif
                return half4(MixFog(_OutlineColor.rgb, i.fog), 1.0);
            }
            ENDHLSL
        }
    }

    // ShadowCaster / DepthOnly / DepthNormals passes come from URP Lit.
    FallBack "Universal Render Pipeline/Lit"
}
