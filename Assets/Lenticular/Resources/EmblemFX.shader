// Animated rank emblems, drawn by the UI (IMGUI) with Graphics.DrawTexture.
// _Mode 1 = Diamond: a bright glint sweeps across the gem every few seconds.
// _Mode 2 = Prism: a lenticular flip between two images (_MainTex and _AltTex) - fine vertical
//           ridges, each showing one image or the other depending on the "tilt", with the flip
//           travelling across the emblem like tilting a lenticular card, plus a moving ridge sheen.
// Lives in Resources so it is always included in builds (loaded with Resources.Load).
Shader "Hidden/Lenticular/EmblemFX"
{
    Properties
    {
        _MainTex ("Emblem", 2D) = "white" {}
        _AltTex ("Second image (Prism)", 2D) = "white" {}
        _Mode ("Mode", Float) = 1
        _FixedTime ("Fixed time (-1 = live)", Float) = -1
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex, _AltTex;
            float _Mode, _FixedTime;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 col : COLOR;
            };

            v2f vert(appdata_full v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.col = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float t = _FixedTime >= 0 ? _FixedTime : _Time.y;
                fixed4 c = tex2D(_MainTex, i.uv);

                if (_Mode < 1.5)
                {
                    // Diamond: every 4 s, a glint sweeps diagonally across in 0.9 s.
                    const float period = 4.0, sweep = 0.9;
                    float ph = fmod(t, period);
                    if (ph < sweep)
                    {
                        float pos = lerp(-0.45, 1.45, ph / sweep);
                        float d = (i.uv.x * 0.8 + i.uv.y * 0.6) / 1.4 - pos;
                        float glow = exp(-d * d / 0.004);   // soft band
                        float core = exp(-d * d / 0.0004);  // bright core
                        float fade = sin(3.14159 * ph / sweep);
                        c.rgb += (glow * 0.45 + core * 0.7) * fade * step(0.5, c.a);
                    }
                }
                else
                {
                    // Prism: lenticular flip. The tilt goes back and forth; the flip travels across.
                    fixed4 b = tex2D(_AltTex, i.uv);
                    float wave = sin(t * 1.4 - i.uv.x * 2.2);
                    float edge = saturate(0.5 + 0.85 * wave);      // share of each ridge showing image A
                    float ridge = frac(i.uv.x * 26.0);
                    fixed4 shown = ridge < edge ? c : b;
                    // Soften the ridge edges a touch, and keep the outer glow from both images.
                    float soft = saturate(abs(ridge - edge) * 40.0);
                    shown = lerp((c + b) * 0.5, shown, soft);
                    // A sheen that runs along the ridges as the card tilts.
                    float sheen = pow(saturate(1.0 - abs(ridge - 0.5 - 0.35 * cos(t * 1.4)) * 3.0), 3.0);
                    // (Only on the coloured crystal, not the dark ink outline.)
                    float bright = saturate(dot(shown.rgb, float3(0.333, 0.333, 0.333)) * 4.0 - 0.6);
                    shown.rgb += sheen * 0.22 * step(0.5, shown.a) * bright;
                    // A sparkle that travels around (every 2.6 s).
                    float2 sp = float2(0.5 + 0.28 * cos(t * 2.4), 0.45 + 0.22 * sin(t * 2.4));
                    float sd = length(i.uv - sp);
                    shown.rgb += exp(-sd * sd / 0.0006) * 0.8 * step(0.5, shown.a) * (0.5 + 0.5 * sin(t * 5.0));
                    c = shown;
                }
                // Graphics.DrawTexture passes colour at half strength (0.5 = normal), like Unity's own GUI shaders.
                return c * i.col * 2.0;
            }
            ENDCG
        }
    }
}
