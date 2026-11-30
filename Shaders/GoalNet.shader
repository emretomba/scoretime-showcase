Shader "Custom/GoalNet"
{
    Properties
    {
        [HDR] _LineColor ("Line Color", Color) = (1, 1, 1, 0.95)
        _FillColor ("Fill Color", Color) = (1, 1, 1, 0.05)

        _CellSize ("Cell Size (units)", Range(0.03, 0.6)) = 0.15
        _LineWidthPx ("Line Width (px)", Range(0.5, 6)) = 2

        [HDR] _RippleColor ("Goal Ripple Color", Color) = (1, 1, 1, 1)
        _RippleSpeed ("Ripple Speed", Range(0.5, 10)) = 4
        _RippleWidth ("Ripple Width", Range(0.05, 1)) = 0.3
        _RippleDuration ("Ripple Duration", Range(0.2, 2)) = 0.8

        [HideInInspector] _RippleCenter ("Ripple Center", Vector) = (0, 0, 0, 0)
        [HideInInspector] _RippleStart ("Ripple Start", Float) = -100
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }

        Pass
        {
            Name "Net"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 scaledOS    : TEXCOORD0;   // Scale-aware object space
                float3 normalOS    : TEXCOORD1;
                float3 positionWS  : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _LineColor, _FillColor, _RippleColor;
                float  _CellSize, _LineWidthPx;
                float  _RippleSpeed, _RippleWidth, _RippleDuration;
                float4 _RippleCenter;
                float  _RippleStart;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.positionWS  = TransformObjectToWorld(IN.positionOS.xyz);

                // Extract object scale so the mesh pattern never slides as the goal moves
                // and cells stay square at any scale
                float3 scale = float3(
                    length(unity_ObjectToWorld._m00_m10_m20),
                    length(unity_ObjectToWorld._m01_m11_m21),
                    length(unity_ObjectToWorld._m02_m12_m22));

                OUT.scaledOS = IN.positionOS.xyz * scale;
                OUT.normalOS = IN.normalOS;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // Pick 2D grid coordinates based on the face orientation
                float3 n = abs(IN.normalOS);
                float2 uv = (n.x > n.y && n.x > n.z) ? IN.scaledOS.zy
                          : (n.y > n.z)              ? IN.scaledOS.xz
                                                     : IN.scaledOS.xy;
                uv /= _CellSize;

                // Distance to the line in pixels: constant thickness at any distance
                float2 grid = abs(frac(uv - 0.5) - 0.5) / fwidth(uv);
                float d = min(grid.x, grid.y);

                // Scale thickness with screen resolution (1920 reference)
                float px = _LineWidthPx * (_ScreenParams.y / 1920.0);
                float lineMask = 1.0 - smoothstep(px * 0.5 - 0.5, px * 0.5 + 0.5, d);

                half4 col = lerp(_FillColor, _LineColor, lineMask);

                // Goal dalgasi — top carptigi noktadan yayilan isik halkasi
                float t = _Time.y - _RippleStart;
                if (t >= 0.0 && t < _RippleDuration)
                {
                    float dist = distance(IN.positionWS, _RippleCenter.xyz);
                    float ring = 1.0 - saturate(abs(dist - t * _RippleSpeed) / _RippleWidth);
                    float fade = 1.0 - t / _RippleDuration;
                    float glow = ring * fade * lineMask;
                    col.rgb += _RippleColor.rgb * glow;
                    col.a = max(col.a, glow);
                }

                return col;
            }
            ENDHLSL
        }
    }
}