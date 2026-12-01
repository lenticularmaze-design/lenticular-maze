// The stadium crowds (Colosseum, The Pitch, Raceway). Thousands of fans are drawn as a few big meshes,
// and this shader moves every fan on their own: each hops to their own beat (higher as the crowd
// roars), sways, and uses their arms in their own way (clapping, pumping a fist, both arms up and
// waving, waving a flag whose cloth ripples, holding a scarf high); when the wave comes round, each
// stands and throws their arms up as it passes.
//
// Each vertex carries what it needs (see MazeGeometry's fan builder):
//   TEXCOORD0  the swatch to colour it from (u above 1.5 = "the team's colour", _TeamColor)
//   TEXCOORD1  xyz: a pivot in the mesh's own space (the shoulder for an arm, the feet for the body); w: which way the fan faces (radians)
//   TEXCOORD2  x: the fan's own phase 0..1; y: their variety 0..1; z: part (0 body, 1 left arm, 2 right arm, 3.. flag (the fraction is the
//              distance along the cloth), 4 scarf); w: style (0 calm, 1 clapping, 2 fist, 3 both arms waving, 4 flag, 5 scarf)
// Lighting: soft (like URP Lit, for the Colosseum and Raceway) or two flat toon bands (_Toon = 1, The Pitch).
// The crowd casts no shadows. Lives in Resources so it is always included in builds.
Shader "Lenticular/Crowd"
{
    Properties
    {
        _BaseMap ("Swatches", 2D) = "white" {}
        _BaseColor ("Colour", Color) = (1, 1, 1, 1)
        _TeamColor ("Team Colour", Color) = (1, 0.3, 0.2, 1)
        _Toon ("Toon Bands (0 soft, 1 flat)", Range(0, 1)) = 0
        _ShadeColor ("Shade Tint (toon)", Color) = (0.62, 0.64, 0.8, 1)
        _ShadeStep ("Shade Step (toon)", Range(-1, 1)) = 0.05
        _ShadeSoft ("Shade Edge Softness (toon)", Range(0.001, 0.5)) = 0.04
        _RimStrength ("Rim Light (toon)", Range(0, 1)) = 0.15
        _Roar ("Excitement", Range(0, 1)) = 0.5
        _Wave ("Wave (x: where, radians round the stadium; y: how strong)", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _TeamColor;
            float _Toon;
            half4 _ShadeColor;
            float _ShadeStep;
            float _ShadeSoft;
            float _RimStrength;
            float _Roar;
            float4 _Wave;
        CBUFFER_END

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        // Turn v about the axis k (a unit vector) by angle a.
        float3 Turn(float3 v, float3 k, float a)
        {
            float s, c;
            sincos(a, s, c);
            return v * c + cross(k, v) * s + k * dot(k, v) * (1.0 - c);
        }

        // Move one vertex of one fan (position and normal, in the mesh's own space).
        void Cheer(inout float3 pos, inout float3 nrm, float4 pivotYaw, float4 fan)
        {
            float t = _Time.y;
            float3 pivot = pivotYaw.xyz;
            float sy, cy;
            sincos(pivotYaw.w, sy, cy);
            float3 right = float3(cy, 0.0, -sy), fwd = float3(sy, 0.0, cy), up = float3(0.0, 1.0, 0.0);
            float ph = fan.x * 6.2831853;
            float variety = fan.y;
            float part = fan.z;
            float style = floor(fan.w + 0.5);

            // The wave: how close this fan is to where it's passing (by their place round the stadium).
            float3 at = TransformObjectToWorld(pivot);
            float d = atan2(at.z, at.x) - _Wave.x;
            d -= 6.2831853 * round(d / 6.2831853);
            float wave = exp(-d * d * 10.0) * _Wave.y;

            // Their own hop: their own beat, higher when the crowd roars and when their own mood swells.
            float tempo = lerp(1.5, 2.4, frac(variety * 7.31));
            float hopS = sin(t * tempo * 6.2831853 + ph);
            float hop = max(0.0, hopS);
            hop *= hop;
            float mood = saturate(_Roar * (0.55 + 0.9 * (0.5 + 0.5 * sin(t * 0.5 + ph * 3.0))));
            float lift = hop * (0.03 + 0.2 * mood * (0.55 + 0.45 * variety)) + wave * 0.45;

            // Arms (and what they hold) turn about the shoulder.
            if (part > 0.5)
            {
                float side = part < 1.5 ? -1.0 : 1.0;      // left arm, or right (flags are in the right hand)
                float raise = 0.15, sway = 0.0, inward = 0.0;
                float thrown = smoothstep(0.72, 0.95, mood); // arms thrown up at the loudest moments
                if (style < 0.5) raise = 0.15 + 2.6 * thrown * hop;                                          // calm: only when it gets loud
                else if (style < 1.5) { raise = 1.6 + 0.12 * hopS; inward = 0.12 + 0.24 * max(0.0, sin(t * tempo * 12.566 + ph)); }  // clapping at chest height: hands apart, then together
                else if (style < 2.5) raise = side > 0.0 ? 1.9 + 0.85 * hopS : 0.2;                            // pumping the right fist
                else if (style < 3.5) { raise = 2.85; sway = 0.32 * sin(t * 2.4 + ph); }                       // both arms up, waving
                else if (style < 4.5) { raise = side > 0.0 ? 2.8 : 0.2; sway = side > 0.0 ? 0.5 * sin(t * 1.7 + ph) : 0.0; }   // waving a flag
                else { raise = 2.95; sway = 0.24 * sin(t * 1.5 + ph); }                                        // a scarf held high
                raise = lerp(raise, 2.9, saturate(wave * 1.4));                                              // the wave: arms up

                float3 rel = pos - pivot;
                if (part > 3.995)
                {
                    // A scarf is already overhead: it only sways with the hands. (A flag's cloth is 3.0 to 3.99: it goes up with the arm.)
                    rel = Turn(rel, fwd, sway);
                    nrm = Turn(nrm, fwd, sway);
                }
                else
                {
                    rel = Turn(rel, -right, raise);
                    nrm = Turn(nrm, -right, raise);
                    rel = Turn(rel, fwd, sway);
                    nrm = Turn(nrm, fwd, sway);
                    rel = Turn(rel, up, -side * inward);
                    nrm = Turn(nrm, up, -side * inward);
                }
                pos = pivot + rel;
                if (part > 2.5 && part < 3.995)
                {
                    // The flag's cloth ripples, more toward its free end.
                    float along = frac(part);
                    pos += fwd * (sin(t * 7.0 + ph - along * 5.0) * 0.1 * along);
                }
            }

            // The whole fan: up with the hop, leaning from side to side a little (more toward the head).
            float tall = part > 0.5 ? 1.35 : max(0.0, pos.y - pivot.y);
            pos += up * lift + right * (sin(t * 1.1 + ph) * 0.022 * tall);
        }
        ENDHLSL

        Pass
        {
            Name "CrowdForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float4 pivotYaw : TEXCOORD1;
                float4 fan : TEXCOORD2;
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
                float3 pos = v.positionOS.xyz, nrm = v.normalOS;
                Cheer(pos, nrm, v.pivotYaw, v.fan);
                VertexPositionInputs p = GetVertexPositionInputs(pos);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(nrm);
                o.uv = v.uv;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                // A swatch from the little texture, or the team's colour.
                half3 swatch = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, saturate(i.uv)).rgb;
                half3 albedo = lerp(swatch, _TeamColor.rgb, step(1.5, i.uv.x)) * _BaseColor.rgb;
                float3 n = normalize(i.normalWS);
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(i.positionWS + n * 0.04));
                float ndl = dot(n, mainLight.direction);
                half3 ambient = SampleSH(n);

                // Soft: sunlight, shadow and sky light, like any matt surface.
                half3 soft = albedo * (mainLight.color * (saturate(ndl) * mainLight.shadowAttenuation) + ambient);

                // Toon: two flat bands, the shade tinted; a rim of light round the edge.
                half3 sunTint = mainLight.color / max(max(max(mainLight.color.r, mainLight.color.g), mainLight.color.b), 1.0);
                float lit = smoothstep(_ShadeStep - _ShadeSoft, _ShadeStep + _ShadeSoft, ndl);
                lit *= smoothstep(0.05, 0.95, mainLight.shadowAttenuation);
                half3 shade = albedo * _ShadeColor.rgb * (0.75 + 0.25 * saturate(ambient));
                half3 bright = albedo * (0.92 + 0.08 * sunTint) * sunTint;
                half3 toon = lerp(shade, bright, lit);
                float3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));
                float rim = smoothstep(0.62, 0.72, 1.0 - saturate(dot(n, viewDir)));
                toon += rim * _RimStrength * (0.35 + 0.65 * lit) * albedo;

                half3 col = lerp(soft, toon, _Toon);
                col = MixFog(col, i.fog);
                return half4(col, 1.0);
            }
            ENDHLSL
        }

        // Depth (for the camera's depth texture): the fans where they really are, mid-hop.
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 pivotYaw : TEXCOORD1;
                float4 fan : TEXCOORD2;
            };

            float4 vert (Attributes v) : SV_POSITION
            {
                float3 pos = v.positionOS.xyz, nrm = v.normalOS;
                Cheer(pos, nrm, v.pivotYaw, v.fan);
                return TransformObjectToHClip(pos);
            }

            half4 frag () : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 pivotYaw : TEXCOORD1;
                float4 fan : TEXCOORD2;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                float3 pos = v.positionOS.xyz, nrm = v.normalOS;
                Cheer(pos, nrm, v.pivotYaw, v.fan);
                o.positionCS = TransformObjectToHClip(pos);
                o.normalWS = TransformObjectToWorldNormal(nrm);
                return o;
            }

            half4 frag (Varyings i) : SV_Target { return half4(normalize(i.normalWS), 0.0); }
            ENDHLSL
        }
    }
}
