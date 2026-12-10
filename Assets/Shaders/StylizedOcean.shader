Shader "Runner/StylizedOcean"
{
    Properties
    {
        _ShallowColor ("Shallow Water", Color) = (0.16, 0.72, 0.92, 1)
        _DeepColor ("Deep Water", Color) = (0.05, 0.35, 0.68, 1)
        _FoamColor ("Foam Color", Color) = (0.94, 0.98, 1.0, 1)
        _SpecColor ("Sun Specular", Color) = (1.0, 0.97, 0.86, 1)
        _WaveSpeed ("Wave Speed", Float) = 1.1
        _WaveScale ("Wave Scale", Float) = 0.14
        _PierHalfWidth ("Pier Half Width", Float) = 5.4
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        LOD 200

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            fixed4 _ShallowColor;
            fixed4 _DeepColor;
            fixed4 _FoamColor;
            fixed4 _SpecColor;
            float _WaveSpeed;
            float _WaveScale;
            float _PierHalfWidth;

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldPos : TEXCOORD0;
                UNITY_FOG_COORDS(1)
            };

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float waveNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            v2f vert(appdata v)
            {
                v2f o;
                float4 wp = mul(unity_ObjectToWorld, v.vertex);
                float t = _Time.y * _WaveSpeed;
                float w = sin(wp.x * 0.22 + t * 1.4) * 0.14
                        + cos(wp.z * 0.16 - t * 1.1) * 0.14;
                wp.y += w;
                o.worldPos = wp.xyz;
                o.pos = mul(UNITY_MATRIX_VP, wp);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = i.worldPos.xz * _WaveScale;
                float t = _Time.y * _WaveSpeed;

                float n1 = waveNoise(p + float2(t * 0.28, -t * 0.35));
                float n2 = waveNoise(p * 1.85 + float2(-t * 0.22, t * 0.18));
                float crest = n1 * 0.6 + n2 * 0.4;

                // Shallow turquoise near the pier, deeper ocean blue farther out
                float distFromPier = max(0.0, abs(i.worldPos.x) - _PierHalfWidth);
                float depthT = saturate(distFromPier / 28.0);
                fixed3 waterCol = lerp(_ShallowColor.rgb, _DeepColor.rgb, depthT);

                // Subtle sunlit caustic-like variation
                waterCol += fixed3(0.05, 0.12, 0.14) * smoothstep(0.48, 0.85, crest);

                // Animated shoreline foam hugging the pier sides
                float shoreWave = sin(i.worldPos.z * 0.45 - t * 2.4) * 0.45 + 0.55;
                float shoreMask = 1.0 - smoothstep(0.0, 1.8 + shoreWave * 0.9, distFromPier);
                float foamLine = smoothstep(0.32, 0.72, shoreMask * (0.65 + n2 * 0.7));

                // Occasional crisp white wave crests across the open water
                float openFoam = smoothstep(0.77, 0.88, crest) * 0.55;
                float foam = saturate(foamLine + openFoam);
                waterCol = lerp(waterCol, _FoamColor.rgb, foam * 0.88);

                // Sun sparkle highlights
                float3 viewDir = normalize(_WorldSpaceCameraPos - i.worldPos);
                float3 fakeNormal = normalize(float3((n1 - 0.5) * 0.42, 1.0, (n2 - 0.5) * 0.42));
                float3 sunDir = normalize(float3(0.28, 0.46, 0.84));
                float3 halfVec = normalize(sunDir + viewDir);
                float spec = pow(max(0.0, dot(fakeNormal, halfVec)), 54.0);
                waterCol += _SpecColor.rgb * spec * 0.75;

                fixed4 finalCol = fixed4(waterCol, 1.0);
                UNITY_APPLY_FOG(i.fogCoord, finalCol);
                return finalCol;
            }
            ENDCG
        }
    }
    Fallback "Diffuse"
}
