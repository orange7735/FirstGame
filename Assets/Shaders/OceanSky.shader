Shader "Runner/OceanSky"
{
    Properties
    {
        _TopColor ("Zenith Color", Color) = (0.14, 0.50, 0.88, 1)
        _MidColor ("Mid Sky Color", Color) = (0.45, 0.78, 0.98, 1)
        _HorizonColor ("Horizon Color", Color) = (0.84, 0.95, 1.0, 1)
        _BottomColor ("Deep Sea Below", Color) = (0.12, 0.44, 0.72, 1)
        _SunColor ("Sun Color", Color) = (1.0, 0.96, 0.82, 1)
        _SunDir ("Sun Direction", Vector) = (0.28, 0.42, 0.86, 0)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _TopColor;
            fixed4 _MidColor;
            fixed4 _HorizonColor;
            fixed4 _BottomColor;
            fixed4 _SunColor;
            float4 _SunDir;

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float h = d.y;

                fixed3 col;
                if (h >= 0.0)
                {
                    float t1 = smoothstep(0.0, 0.28, h);
                    float t2 = smoothstep(0.22, 0.85, h);
                    col = lerp(_HorizonColor.rgb, _MidColor.rgb, t1);
                    col = lerp(col, _TopColor.rgb, t2);
                }
                else
                {
                    float tb = smoothstep(0.0, -0.35, h);
                    col = lerp(_HorizonColor.rgb, _BottomColor.rgb, tb);
                }

                // Soft glowing sun disc and atmospheric halo
                float3 sunDir = normalize(_SunDir.xyz);
                float sunDot = max(0.0, dot(d, sunDir));
                float halo = pow(sunDot, 10.0) * 0.35;
                float core = pow(sunDot, 220.0) * 1.15;
                col += _SunColor.rgb * (halo + core);

                // Subtle horizon shimmer band
                float horizonGlow = exp(-abs(h) * 14.0) * 0.16;
                col += fixed3(0.9, 0.97, 1.0) * horizonGlow;

                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
