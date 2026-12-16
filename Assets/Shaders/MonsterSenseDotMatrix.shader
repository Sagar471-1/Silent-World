// Crimson Stippled Dot-Matrix Threat Silhouette Shader for Daredevil Monster Sense (Reference Image 3).
Shader "SilentWorld/MonsterSenseDotMatrix"
{
    Properties
    {
        [HDR] _BaseColor ("Threat Color", Color) = (1.0, 0.06, 0.14, 1.0)
        _RimPower ("Rim Power", Range(0.4, 5.0)) = 1.85
        _DotDensity ("Dot Cell Size (Pixels)", Range(3.0, 14.0)) = 6.0
        _FadeProgress ("Fade Progress", Range(0.0, 1.0)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+110"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "MonsterDotMatrixForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha One
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float _RimPower;
                float _DotDensity;
                float _FadeProgress;
            CBUFFER_END

            float2 Hash22(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS   = normInputs.normalWS;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                if (_FadeProgress <= 0.001)
                    return half4(0, 0, 0, 0);

                float3 viewDir = normalize(GetCameraPositionWS() - input.positionWS);
                float3 normalWS = normalize(input.normalWS);

                float ndotv = saturate(dot(normalWS, viewDir));
                float fresnel = pow(1.0 - ndotv, _RimPower);
                float silhouetteWeight = saturate(fresnel * 1.35 + 0.30);

                // Screen-space jittered circular dot-matrix halftone pattern
                float cellPx = max(3.5, _DotDensity);
                float2 cellCoord = input.positionCS.xy / cellPx;
                float2 cellId = floor(cellCoord);
                float2 localUv = frac(cellCoord) - 0.5;

                float2 rnd = Hash22(cellId);
                float2 jitter = (rnd - 0.5) * 0.28;
                float distToDotCenter = length(localUv - jitter);

                // Pulse dots slightly over time & weight dot radius by Fresnel rim so outline feels alive
                float shimmer = 0.85 + 0.15 * sin(_Time.y * 5.0 + rnd.x * 18.0);
                float dotRadius = lerp(0.16, 0.44, silhouetteWeight) * shimmer;
                float dotMask = 1.0 - smoothstep(dotRadius * 0.65, dotRadius, distToDotCenter);

                // Drop faint sparse inner dots randomly for organic particle breakdown
                float keepThreshold = lerp(0.45, 0.02, fresnel);
                float keepDot = step(keepThreshold, rnd.y);

                float rimHalo = fresnel * 0.35;
                float intensity = (dotMask * keepDot * (1.45 + fresnel) + rimHalo) * _FadeProgress;

                half3 color = _BaseColor.rgb * intensity * 1.9;
                half alpha = saturate(intensity * _BaseColor.a);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
