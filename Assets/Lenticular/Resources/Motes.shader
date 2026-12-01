// Glowing motes that drift on the air: the Wisp Woods' will-o'-the-wisps and the spores of the
// Other Worldly skin. The mesh holds a little square for every mote (see MazeGeometry's
// MoteField); this shader makes each wander slowly round its own spot, turn to face the eye,
// and swell and fade, so a whole field of them costs nothing to run.
//
// Each corner of a mote's square carries:
//   POSITION   the middle of the mote's wandering (the same for all four corners)
//   TEXCOORD0  which corner it is: -1..1 across and up
//   TEXCOORD1  x: its own phase 0..1; y: how fast it wanders; z: how far (metres); w: its size (metres)
// It's added to the picture, so it glows on its own. Lives in Resources so it is always in builds.
Shader "Lenticular/Motes"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (1, 0.9, 0.6, 1)
        _Brightness ("Brightness", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Motes"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Brightness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 corner : TEXCOORD0;
                float4 mote : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 corner : TEXCOORD0;
                half3 colour : TEXCOORD1;
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                float ph = v.mote.x * 6.2831853;
                float t = _Time.y * v.mote.y;
                // A slow wander: three unrelated swings, so no two motes move alike and none repeats soon.
                float3 drift = float3(sin(t + ph) + 0.5 * sin(t * 0.43 + ph * 3.1),
                                      0.6 * sin(t * 0.71 + ph * 1.7) + 0.3 * sin(t * 1.9 + ph * 5.0),
                                      cos(t * 0.83 + ph * 2.3) + 0.5 * sin(t * 0.37 + ph * 4.1)) * v.mote.z;
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz + drift);
                // Swelling and fading; now and then nearly gone.
                float glow = 0.55 + 0.45 * sin(_Time.y * (0.7 + v.mote.x * 1.3) + ph * 7.0);
                glow *= smoothstep(-0.95, -0.4, sin(_Time.y * 0.23 + ph * 11.0));
                // Facing the eye.
                float3 posVS = TransformWorldToView(posWS);
                posVS.xy += v.corner * v.mote.w * (0.75 + 0.25 * glow);
                o.positionCS = TransformWViewToHClip(posVS);
                o.corner = v.corner;
                o.colour = _Color.rgb * (_Brightness * glow);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                // A bright heart in a soft halo.
                float d = saturate(1.0 - dot(i.corner, i.corner));
                float a = d * d * 0.55 + smoothstep(0.72, 1.0, d) * 0.9;
                return half4(i.colour * a, 1.0);
            }
            ENDHLSL
        }
    }
}
