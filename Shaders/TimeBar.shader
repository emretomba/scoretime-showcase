Shader "UI/TimeBar"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}

        _BackgroundColor ("Background Color", Color) = (0.06, 0.08, 0.06, 0.9)
        _OutlineColor ("Outline Color", Color) = (0, 0, 0, 1)
        _OutlineWidth ("Outline Width (px)", Float) = 5

        _Fill ("Fill (0-1)", Range(0,1)) = 1
        _Size ("Rect Size (px)", Vector) = (600, 48, 0, 0)

        _StripeWidth ("Stripe Width (px)", Float) = 22
        _StripeSpeed ("Stripe Speed", Float) = 40
        _StripeStrength ("Stripe Strength", Range(0,1)) = 0.22
        _StripeSkew ("Stripe Skew", Range(-2,2)) = 1

        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color  : COLOR;
                float2 uv     : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float4 color  : COLOR;
                float2 uv     : TEXCOORD0;
            };

            fixed4 _BackgroundColor;
            fixed4 _OutlineColor;
            float  _OutlineWidth;
            float  _Fill;
            float4 _Size;
            float  _StripeWidth;
            float  _StripeSpeed;
            float  _StripeStrength;
            float  _StripeSkew;

            v2f vert (appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            // Rounded-box signed distance function (SDF)
            float RoundedBox(float2 p, float2 halfSize, float radius)
            {
                float2 q = abs(p) - (halfSize - radius);
                return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - radius;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // Move to pixel space
                float2 halfSize = _Size.xy * 0.5;
                float2 p = (i.uv - 0.5) * _Size.xy;

                // Capsule: radius = half the height
                float radius = min(halfSize.x, halfSize.y);
                float d = RoundedBox(p, halfSize, radius);

                // Outer shape and inner area (for the outline)
                float shape = 1.0 - smoothstep(-1.0, 1.0, d);
                float inner = 1.0 - smoothstep(-1.0, 1.0, d + _OutlineWidth);
                float outline = saturate(shape - inner);

                // Fill mask with a pixel-accurate soft edge
                float fillEdge = (i.uv.x - _Fill) * _Size.x;
                float fillMask = 1.0 - smoothstep(-1.0, 1.0, fillEdge);

                // Diagonal scrolling stripes
                float sCoord = (p.x * _StripeSkew + p.y) / _StripeWidth
                             - _Time.y * _StripeSpeed / _StripeWidth;
                float sf = frac(sCoord);
                float stripe = smoothstep(0.45, 0.5, sf) - smoothstep(0.95, 1.0, sf);

                // Fill color comes from the Image vertex color (driven from code)
                half3 fillCol = i.color.rgb + stripe * _StripeStrength;
                half  fillA   = fillMask * i.color.a;

                // Composite: background -> fill -> outline
                half4 col = _BackgroundColor;
                col.rgb = lerp(col.rgb, fillCol, fillA);
                col.a   = lerp(col.a, 1.0, fillA);
                col     = lerp(col, _OutlineColor, outline * _OutlineColor.a);

                col.a *= inner + outline;
                col.a *= shape;

                clip(col.a - 0.001);
                return col;
            }
            ENDCG
        }
    }
}