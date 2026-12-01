// Soft additive glow shell for the Wisp's aura: brightest where the sphere faces the camera,
// fading smoothly to nothing at its silhouette, so it reads as a halo of light rather than a ball.
Shader "Lenticular/WispAura"
{
    Properties
    {
        _Color ("Glow Colour", Color) = (1, 1, 1, 1)
        _Intensity ("Intensity", Float) = 1
        _Falloff ("Edge Falloff (higher = tighter)", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Aura"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One   // additive: light adds onto whatever is behind
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Intensity;
                float _Falloff;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewWS : TEXCOORD1;
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.viewWS = GetWorldSpaceViewDir(positionWS);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float facing = saturate(dot(normalize(i.normalWS), normalize(i.viewWS)));
                float glow = pow(facing, _Falloff) * _Intensity;
                return half4(_Color.rgb * glow, 1.0);
            }
            ENDHLSL
        }
    }
}
