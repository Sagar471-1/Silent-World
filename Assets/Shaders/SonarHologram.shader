Shader "SilentWorld/SonarHologram"
{
    Properties
    {
        [HDR] _BaseColor ("Hologram Color", Color) = (0.0, 0.9, 1.0, 1.0)
        _RimPower ("Rim Power", Range(0.5, 6.0)) = 2.5
        _RimIntensity ("Rim Intensity", Range(0.5, 8.0)) = 2.5
        _ScanlineFrequency ("Scanline Frequency", Float) = 30.0
        _ScanlineSpeed ("Scanline Speed", Float) = 1.5
        _GridFrequency ("Grid Frequency", Float) = 20.0
        _GridIntensity ("Grid Intensity", Range(0.0, 1.0)) = 0.25
        _FadeProgress ("Fade Progress", Range(0.0, 1.0)) = 1.0
        _BaseAlpha ("Base Alpha", Range(0.0, 1.0)) = 0.15
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+100"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "SonarHologramForward"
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
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float _RimPower;
                float _RimIntensity;
                float _ScanlineFrequency;
                float _ScanlineSpeed;
                float _GridFrequency;
                float _GridIntensity;
                float _FadeProgress;
                float _BaseAlpha;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs positionInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normalInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = positionInputs.positionCS;
                output.positionWS = positionInputs.positionWS;
                output.normalWS   = normalInputs.normalWS;
                output.uv         = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 viewDirWS = normalize(GetCameraPositionWS() - input.positionWS);
                float3 normalWS = normalize(input.normalWS);

                // Fresnel / Rim glow for silhouette outlines
                float NdotV = saturate(dot(normalWS, viewDirWS));
                float fresnel = pow(1.0 - NdotV, _RimPower) * _RimIntensity;

                // Subtle scanline pulse along World Y
                float scanline = sin((input.positionWS.y * _ScanlineFrequency) - (_Time.y * _ScanlineSpeed)) * 0.5 + 0.5;

                // Subtle surface grid
                float2 grid = abs(frac(input.uv * _GridFrequency - 0.5) - 0.5) / (fwidth(input.uv * _GridFrequency) + 0.0001);
                float gridLine = 1.0 - saturate(min(grid.x, grid.y));
                float gridFactor = gridLine * _GridIntensity;

                // Combined visibility
                float intensity = (fresnel + _BaseAlpha + (scanline * 0.2) + gridFactor) * _FadeProgress;

                // HDR emission color triggers URP bloom
                half3 emission = _BaseColor.rgb * intensity * 2.0;
                half alpha = saturate(intensity * _BaseColor.a);

                return half4(emission, alpha);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
