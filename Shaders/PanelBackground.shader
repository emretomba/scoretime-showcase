Shader "UI/PanelBackground"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}

        _TopColor ("Top Color", Color) = (0.16, 0.11, 0.07, 0.96)
        _BottomColor ("Bottom Color", Color) = (0.09, 0.06, 0.04, 0.96)

        _OutlineColor ("Outline Color", Color) = (0.95, 0.72, 0.02, 1)
        _OutlineWidth ("Outline Width (px)", Float) = 6
        _CornerRadius ("Corner Radius (px)", Float) = 40

        _SheenColor ("Sheen Color", Color) = (1, 1, 1, 0.12)
        _SheenHeight ("Sheen Height", Range(0,1)) = 0.35

        _NoiseScale ("Noise Scale", Float) = 26
        _NoiseStrength ("Noise Strength", Range(0,0.15)) = 0.035
        _NoiseSpeed ("Noise Speed", Float) = 0.15

        _Size ("Rect Size (px)", Vector) = (800, 1000, 0, 0)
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

            fixed4 _TopColor, _BottomColor, _OutlineColor, _SheenColor;
            float  _OutlineWidth, _CornerRadius, _SheenHeight;
            float  _NoiseScale, _NoiseStrength, _NoiseSpeed;
            float4 _Size;

            v2f vert (appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            float RoundedBox(float2 p, float2 halfSize, float radius)
            {
                float2 q = abs(p) - (halfSize - radius);
                return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - radius;
            }

            // Cheap procedural noise, no expensive noise functions needed
            float Noise(float2 p)
            {
                return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453);
            }

            float SmoothNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                float a = Noise(i);
                float b = Noise(i + float2(1, 0));
                float c = Noise(i + float2(0, 1));
                float d = Noise(i + float2(1, 1));

                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 halfSize = _Size.xy * 0.5;
                float2 p = (i.uv - 0.5) * _Size.xy;

                float radius = min(_CornerRadius, min(halfSize.x, halfSize.y));
                float d = RoundedBox(p, halfSize, radius);

                float shape   = 1.0 - smoothstep(-1.0, 1.0, d);
                float inner   = 1.0 - smoothstep(-1.0, 1.0, d + _OutlineWidth);
                float outline = saturate(shape - inner);

                // Vertical gradient (top -> bottom)
                float t = 1.0 - i.uv.y;
                half4 body = lerp(_TopColor, _BottomColor, t);

                // Very slowly drifting subtle texture, kept below the distraction level
                float2 nUV = i.uv * _NoiseScale + float2(_Time.y * _NoiseSpeed, _Time.y * _NoiseSpeed * 0.6);
                float n = SmoothNoise(nUV) - 0.5;
                body.rgb += n * _NoiseStrength;

                // Glass-like sheen along the top edge
                float sheen = smoothstep(_SheenHeight, 0.0, 1.0 - i.uv.y);
                body.rgb = lerp(body.rgb, body.rgb + _SheenColor.rgb, sheen * _SheenColor.a);

                // Composite
                half4 col = body;
                col = lerp(col, _OutlineColor, outline * _OutlineColor.a);
                col.a *= shape;

                // Image color and CanvasGroup alpha
                col *= i.color;

                clip(col.a - 0.001);
                return col;
            }
            ENDCG
        }
    }
}