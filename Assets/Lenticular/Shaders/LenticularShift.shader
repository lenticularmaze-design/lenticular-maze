// Full-screen overlay used while swapping universes.
// _MainTex is the live view of the universe being left. The screen is divided into
// thin vertical lens strips; each strip flips from old to new as a band sweeps across,
// with a ridged glint while it turns, like tilting a lenticular print.
Shader "Lenticular/ShiftOverlay"
{
    Properties
    {
        _MainTex ("Old Universe View", 2D) = "black" {}
        _Progress ("Progress", Range(0, 1)) = 0
        _Stripes ("Lens Strips Across Screen", Float) = 72
        _Sweep ("Sweep Width", Float) = 0.6
        _Direction ("Direction (+1 left-to-right, -1 right-to-left)", Float) = 1
        _Sheen ("Glint Strength", Float) = 0.35
        _Offset ("Strip Offset (screen widths)", Float) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Overlay" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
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

            sampler2D _MainTex;
            float _Progress;
            float _Stripes;
            float _Sweep;
            float _Direction;
            float _Sheen;
            float _Offset;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float x = _Direction < 0 ? 1.0 - i.uv.x : i.uv.x;

                // How far this part of the screen is through its flip (band sweeps across).
                float p = saturate(_Progress * (1.0 + _Sweep) - _Sweep * x);

                // Position inside the current lens strip. _Offset slides the strips with the
                // camera's pan so they stay attached to the world while the player turns.
                float f = frac((i.uv.x + _Offset) * _Stripes);

                // Glint: strongest mid-flip, brightest along each strip's ridge.
                float flipping = sin(p * 3.14159265);
                float ridge = 1.0 - abs(f * 2.0 - 1.0);
                float sheen = flipping * _Sheen * (0.3 + 0.7 * ridge);

                // The part of each strip that hasn't flipped yet still shows the old universe.
                if (f >= p)
                {
                    fixed3 col = tex2D(_MainTex, i.uv).rgb;
                    return fixed4(col + sheen, 1.0);
                }

                // Already flipped: let the new universe through, with a faint glint on top.
                return fixed4(1.0, 1.0, 1.0, sheen * 0.6);
            }
            ENDCG
        }
    }
}
