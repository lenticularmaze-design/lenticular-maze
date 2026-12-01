// Watercolour-and-ink look (in the spirit of loose, saturated fantasy illustration):
// blotchy pigment washes with dried "bloom" rings, granulation and paper grain, soft painted
// light bands with coloured (not grey) shadows, wobbly ink outlines on every edge, and optional
// hand-drawn stone patterns (bricks for walls, flagstones for floors). Everything is procedural
// in world space, so no textures are needed. Receives the main light's shadows; shadow casting
// and depth come from the URP Lit fallback.
Shader "Lenticular/Watercolor"
{
    Properties
    {
        _PaperColor ("Paper", Color) = (0.97, 0.93, 0.85, 1)
        _ColorA ("Light Wash", Color) = (0.90, 0.42, 0.36, 1)
        _ColorB ("Deep Wash", Color) = (0.60, 0.13, 0.20, 1)
        _AccentColor ("Accent Wash", Color) = (0.96, 0.62, 0.28, 1)
        _ShadowColor ("Shadow Glaze", Color) = (0.33, 0.17, 0.46, 1)
        _InkColor ("Ink", Color) = (0.17, 0.07, 0.13, 1)
        _WashScale ("Wash Scale", Float) = 0.35
        _Pattern ("Pattern (0 none, 1 bricks, 2 flagstones)", Float) = 0
        _BlockSize ("Block Size (x, y metres)", Vector) = (0.9, 0.45, 0, 0)
        _InkWidth ("Edge Ink Width (pixels)", Float) = 2.2
        _MortarWidth ("Mortar Ink Width (metres)", Float) = 0.035
        _Granulation ("Granulation", Range(0, 1)) = 0.35
        _PaperBleed ("Paper Showing In Highlights", Range(0, 1)) = 0.3
        _ObjectSpace ("Paint Follows Object (1: moving things, 2: skinned figures, from their rest pose)", Float) = 0
        _RimInk ("Ink Round Curved Forms (figures)", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "WatercolorForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _PaperColor;
                half4 _ColorA;
                half4 _ColorB;
                half4 _AccentColor;
                half4 _ShadowColor;
                half4 _InkColor;
                float _WashScale;
                float _Pattern;
                float4 _BlockSize;
                float _InkWidth;
                float _MortarWidth;
                float _Granulation;
                float _PaperBleed;
                float _ObjectSpace;
                float _RimInk;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float3 restOS : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float3 positionOS : TEXCOORD3;
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                // (A skinned figure is painted where each point sat in its rest pose, so the wash stays put on a bending limb.)
                o.positionOS = _ObjectSpace > 1.5 ? v.restOS : v.positionOS.xyz;
                return o;
            }

            // ---- noise ----
            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            float Hash21(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float Noise3(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                float3 u = f * f * (3.0 - 2.0 * f);
                float n000 = Hash31(i);
                float n100 = Hash31(i + float3(1, 0, 0));
                float n010 = Hash31(i + float3(0, 1, 0));
                float n110 = Hash31(i + float3(1, 1, 0));
                float n001 = Hash31(i + float3(0, 0, 1));
                float n101 = Hash31(i + float3(1, 0, 1));
                float n011 = Hash31(i + float3(0, 1, 1));
                float n111 = Hash31(i + float3(1, 1, 1));
                return lerp(lerp(lerp(n000, n100, u.x), lerp(n010, n110, u.x), u.y),
                            lerp(lerp(n001, n101, u.x), lerp(n011, n111, u.x), u.y), u.z);
            }

            float Fbm(float3 p)
            {
                float sum = 0.0;
                float amp = 0.5;
                for (int k = 0; k < 4; k++)
                {
                    sum += amp * Noise3(p);
                    p = p * 2.03 + 17.1;
                    amp *= 0.5;
                }
                return sum / 0.9375;
            }

            half4 frag (Varyings i) : SV_Target
            {
                // Pattern position: world space for static scenery, object space for moving
                // figures so the paint stays put on them instead of sliding as they move.
                float3 pos = _ObjectSpace > 0.5 ? i.positionOS : i.positionWS;
                float3 n = normalize(i.normalWS);
                float3 an = abs(n);

                // ---- pigment washes ----
                float w = Fbm(pos * _WashScale);
                float w2 = Fbm(pos * _WashScale * 2.7 + 11.0);
                half3 wash = lerp(_ColorA.rgb, _ColorB.rgb, smoothstep(0.3, 0.75, w));
                wash = lerp(wash, _AccentColor.rgb, smoothstep(0.6, 0.8, w2) * 0.55);

                // Dried "bloom" rings where one wash met another.
                float iso = frac(w * 3.0);
                float ring = 1.0 - smoothstep(0.0, 0.05, min(iso, 1.0 - iso));
                wash *= 1.0 - 0.16 * ring;

                // ---- hand-drawn stone pattern ----
                float mortar = 0.0;
                if (_Pattern > 0.5)
                {
                    // Pick the plane facing the surface: floor/tops use XZ, walls use XY or ZY.
                    float2 plane = an.y > 0.5 ? pos.xz : (an.x * 1.001 > an.z ? pos.zy : pos.xy); // (the hair over: a wall exactly at 45 degrees never flips between two)
                    // Wobble so the lines look drawn by hand.
                    plane += (float2(Noise3(pos * 1.3), Noise3(pos * 1.3 + 7.7)) - 0.5) * 0.12;

                    float2 b = plane / _BlockSize.xy;
                    float row = floor(b.y);
                    b.x += _Pattern > 1.5 ? Hash21(float2(row, 3.0)) : fmod(abs(row), 2.0) * 0.5;
                    float2 cell = floor(b);
                    float2 f = frac(b);

                    // Each stone gets its own tint, like separate dabs of paint.
                    // (Keyed to the plane picked above, not the exact normal: round a tower that changes at every pixel, and it sparkled.)
                    float stone = Hash21(cell + (an.y > 0.5 ? 0.0 : (an.x * 1.001 > an.z ? 13.0 : 29.0)));
                    wash *= 0.84 + 0.3 * stone;
                    wash = lerp(wash, _AccentColor.rgb, step(0.88, stone) * 0.3);

                    float2 edge = min(f, 1.0 - f) * _BlockSize.xy;
                    float d = min(edge.x, edge.y);
                    float width = _MortarWidth * (0.45 + Noise3(pos * 3.1));
                    mortar = 1.0 - smoothstep(width * 0.5, width, d);
                    // Broken, sketchy lines: let some stretches fade out.
                    mortar *= smoothstep(0.22, 0.4, Noise3(pos * 1.7 + 5.0));
                }

                // ---- painted light ----
                // (Looked up a little off the surface, so a wall the sun only grazes never shadows itself in crawling speckles.)
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS + n * 0.04);
                Light mainLight = GetMainLight(shadowCoord);
                float lit = saturate(dot(n, mainLight.direction) * 0.5 + 0.5);
                lit *= lerp(0.3, 1.0, mainLight.shadowAttenuation);
                float band = smoothstep(0.42, 0.58, lit + (Noise3(pos * 2.0) - 0.5) * 0.18);

                half3 shadowWash = lerp(wash, _ShadowColor.rgb, 0.55) * 0.85;
                half3 col = lerp(shadowWash, wash, band);
                // Brightest spots let the paper show through.
                col = lerp(col, _PaperColor.rgb, smoothstep(0.82, 1.0, lit) * _PaperBleed);

                // Granulation and paper grain.
                float grain = Noise3(pos * 38.0) - 0.5;
                col *= 1.0 - _Granulation * 0.35 * grain;
                col = lerp(col, _PaperColor.rgb, saturate(Noise3(pos * 9.0) - 0.75) * 0.25);

                // ---- ink outlines on object edges (constant screen width, wobbly) ----
                float2 uvEdge = min(i.uv, 1.0 - i.uv);
                float2 fw = max(fwidth(i.uv), 1e-5);
                float2 px = uvEdge / fw;
                float dpx = min(px.x, px.y);
                float inkW = _InkWidth * (0.55 + 0.9 * Noise3(pos * 2.5));
                float edgeInk = 1.0 - smoothstep(inkW - 0.75, inkW + 0.75, dpx);
                // Pigment pools darker just inside each edge.
                col *= 1.0 - 0.14 * (1.0 - smoothstep(0.0, 14.0, dpx));

                // Ink where a rounded form turns away from the eye (a drawn outline round limbs and helmets).
                float ndv = saturate(dot(n, GetWorldSpaceNormalizeViewDir(i.positionWS)));
                float rimW = _RimInk * (0.2 + 0.22 * Noise3(pos * 6.0));
                float rimInk = step(0.001, _RimInk) * (1.0 - smoothstep(rimW, rimW + 0.07, ndv));

                col = lerp(col, _InkColor.rgb, saturate(mortar * 0.85));
                col = lerp(col, _InkColor.rgb, rimInk);
                col = lerp(col, _InkColor.rgb, edgeInk);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }

    // ShadowCaster / DepthOnly / DepthNormals passes come from URP Lit.
    FallBack "Universal Render Pipeline/Lit"
}
