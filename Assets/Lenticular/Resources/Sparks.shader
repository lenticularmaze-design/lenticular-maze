// The fireworks waterfall under the spirit realm's bridges (Día de los Muertos): thousands of
// sparks falling in a curtain, each a bright head with a short tail, flickering and dying away
// well before the ground. The mesh holds a little square for every spark (see MazeGeometry's
// SparkCurtain); this shader does all the moving, so the curtain costs nothing to run.
//
// Each corner of a spark's square carries:
//   POSITION   where the spark starts (under the bridge), the same for all four corners
//   TEXCOORD0  which corner it is: x -1..1 across the spark, y -1 (the tail's end) .. 1 (the head)
//   TEXCOORD1  x: its place in the cycle 0..1; y: how long it burns (seconds); z: how fast it falls (1 = normal); w: its size (metres)
//   TEXCOORD2  xy: a sideways push (metres a second, along x and z); z: how fast it flickers; w: its speed downward as it starts
// A spark falls against the air: it speeds up to a limit (_FallLimit) instead of ever faster, so
// the curtain hangs like falling embers, not like dropped stones. It burns white-gold, then
// orange, then a dull red as it goes out; it's added to the picture, so it glows on its own.
// Lives in Resources so it is always included in builds.
Shader "Lenticular/Sparks"
{
    Properties
    {
        [HDR] _HotColor ("Just Lit", Color) = (1, 0.93, 0.7, 1)
        [HDR] _MidColor ("Burning", Color) = (1, 0.6, 0.14, 1)
        [HDR] _EndColor ("Going Out", Color) = (0.85, 0.16, 0.03, 1)
        _Brightness ("Brightness", Float) = 3.2
        _FallLimit ("Fastest Fall (metres a second)", Float) = 6.5
        _Drag ("How Quickly It Gets There", Float) = 2.2
        _Tail ("Tail (seconds of travel)", Float) = 0.075
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Sparks"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _HotColor;
                half4 _MidColor;
                half4 _EndColor;
                float _Brightness;
                float _FallLimit;
                float _Drag;
                float _Tail;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 corner : TEXCOORD0;
                float4 life : TEXCOORD1;
                float4 motion : TEXCOORD2;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 corner : TEXCOORD0;
                half3 colour : TEXCOORD1;
            };

            float Hash(float n) { return frac(sin(n) * 43758.5453); }

            Varyings vert (Attributes v)
            {
                Varyings o;
                float burn = max(v.life.y, 0.05);
                float t = frac(_Time.y / burn + v.life.x);     // 0 = just lit, 1 = burnt out (then it starts again)
                float age = t * burn;

                // Falling against the air: the speed climbs toward the limit.
                float limit = _FallLimit * v.life.z;
                float k = max(_Drag, 0.01);
                float e = exp(-k * age);
                float reach = (1.0 - e) / k;
                float fall = limit * (age - reach) + v.motion.w * reach;
                float speed = limit * (1.0 - e) + v.motion.w * e;
                // Sideways: the push it left with dies away; then it wavers a little.
                float3 push = float3(v.motion.x, 0.0, v.motion.y);
                float waver = sin(age * 6.0 + v.life.x * 40.0) * 0.06 * age;
                float3 posOS = v.positionOS.xyz + push * reach + float3(waver, -fall, waver * 0.6);
                float3 velOS = float3(push.x * e, -max(speed, 0.05), push.z * e);

                float3 posWS = TransformObjectToWorld(posOS);
                float3 velWS = TransformObjectToWorldDir(velOS, false);
                float3 along = normalize(velWS);
                float3 toEye = normalize(GetCameraPositionWS() - posWS);
                float3 across = cross(along, toEye);
                across = normalize(across + float3(1e-5, 0.0, 0.0));

                // The spark: a head the size it's given (shrinking as it burns), a tail behind it as long as it has just travelled.
                float size = v.life.w * (1.0 - 0.55 * t);
                // (Most are glitter with hardly a tail; a few are long streamers.)
                float streamer = Hash(v.life.x * 91.7);
                float tail = length(velWS) * _Tail * lerp(0.25, 2.2, streamer * streamer * streamer);
                posWS += across * (v.corner.x * size) + along * (v.corner.y * size + min(v.corner.y, 0.0) * tail);
                o.positionCS = TransformWorldToHClip(posWS);
                o.corner = v.corner;

                // Its light: white-gold as it's lit, orange as it burns, dull red as it dies; flickering all the way, with
                // the odd blink out, and gone by the end.
                half3 c = lerp(_HotColor.rgb, _MidColor.rgb, saturate(t * 2.6));
                c = lerp(c, _EndColor.rgb, smoothstep(0.5, 1.0, t));
                float flicker = 0.7 + 0.3 * sin(_Time.y * v.motion.z + v.life.x * 97.0);
                float blink = step(0.12, Hash(floor(_Time.y * 16.0 + v.life.x * 53.0) + v.life.x * 811.0));
                float fade = smoothstep(0.0, 0.05, t) * (1.0 - smoothstep(0.55, 1.0, t));
                // (Now and then one flares for an instant, like a crackle.)
                float crackle = 1.0 + 1.6 * step(0.94, Hash(floor(_Time.y * 11.0 + v.life.x * 29.0) + v.life.x * 377.0));
                o.colour = c * (_Brightness * fade * flicker * crackle * lerp(0.35, 1.0, blink));
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                // Soft across the spark; bright at the head, thinning to nothing along the tail.
                float x = 1.0 - i.corner.x * i.corner.x;
                float y = smoothstep(-1.0, 0.55, i.corner.y) * (1.0 - smoothstep(0.7, 1.0, i.corner.y));
                return half4(i.colour * (x * x * y), 1.0);
            }
            ENDHLSL
        }
    }
}
