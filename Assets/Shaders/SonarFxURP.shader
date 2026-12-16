// Daredevil-inspired Echolocation & Persistent Edge Reconstruction Shader for Unity 6 URP 17.
Shader "Hidden/SilentWorld/SonarFxURP"
{
    Properties
    {
        _SonarWaveColor ("Wave Color", Color) = (0.12, 0.78, 1.0, 1.0)
        _SonarPassiveColor ("Passive Edge Color", Color) = (0.08, 0.42, 0.78, 1.0)
        _SonarBaseColor ("Base Fill Color", Color) = (0.0, 0.0, 0.0, 1.0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "SonarFxWorldWave"
            ZTest Always
            ZWrite Off
            Cull Off
            Blend SrcAlpha One

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

            float4 _SonarBaseColor;
            float4 _SonarWaveColor;
            float4 _SonarPassiveColor;
            float4 _SonarWaveParams;  // x = Amplitude, y = Exponent, z = Interval, w = Speed
            float4 _SonarWaveVector;  // xyz = Pulse Origin in world space
            float4 _SonarPulseState;  // x = CurrentRadius, y = MaxRadius, z = PulseFadeAlpha, w = ElapsedTime
            float4 _SonarEchoState;   // x = EchoHoldAlpha, y = RechargeRatio, z = PassiveRadius, w = PassiveStrength
            float4 _SonarPlayerPos;   // xyz = Player World Pos, w = Unscaled/Scene Time

            float Hash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float SampleLinearEye(float2 uv)
            {
                // LinearEyeDepth expects raw depth in [0, 1] on both D3D (reversed-Z) and WebGL2/OpenGL
                float raw = SampleSceneDepth(uv);
                return LinearEyeDepth(raw, _ZBufferParams);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float pulseFade = _SonarPulseState.z;
                float echoHold = _SonarEchoState.x;
                float passiveStrength = _SonarEchoState.w;

                if (pulseFade <= 0.001 && passiveStrength <= 0.001)
                    return half4(0, 0, 0, 0);

                // Use SampleSceneDepth(uv) instead of LoadSceneDepth for full WebGL2 / OpenGL ES 3.0 compatibility
                float rawDepth = SampleSceneDepth(input.texcoord.xy);

                // Ignore skybox / background clear plane
                #if UNITY_REVERSED_Z
                    if (rawDepth <= 0.0001) return half4(0, 0, 0, 0);
                    float clipDepth = rawDepth;
                #else
                    if (rawDepth >= 0.9999) return half4(0, 0, 0, 0);
                    float clipDepth = rawDepth * 2.0 - 1.0;
                #endif

                float3 worldPos = ComputeWorldSpacePosition(input.texcoord.xy, clipDepth, unity_MatrixInvVP);

                // Multi-sample Depth + Normal Edge Contour Detection (Daredevil wireframe-edge clarity)
                float2 texel = _ScreenSize.zw * 1.35;
                float3 nC = SampleSceneNormals(input.texcoord.xy);
                float3 nR = SampleSceneNormals(input.texcoord.xy + float2(texel.x, 0));
                float3 nL = SampleSceneNormals(input.texcoord.xy - float2(texel.x, 0));
                float3 nU = SampleSceneNormals(input.texcoord.xy + float2(0, texel.y));
                float3 nD = SampleSceneNormals(input.texcoord.xy - float2(0, texel.y));
                float normalEdge = saturate((length(nC - nR) + length(nC - nL) + length(nC - nU) + length(nC - nD)) * 0.72);

                float dC = LinearEyeDepth(rawDepth, _ZBufferParams);
                float dR = SampleLinearEye(input.texcoord.xy + float2(texel.x, 0));
                float dL = SampleLinearEye(input.texcoord.xy - float2(texel.x, 0));
                float dU = SampleLinearEye(input.texcoord.xy + float2(0, texel.y));
                float dD = SampleLinearEye(input.texcoord.xy - float2(0, texel.y));
                float depthDiff = abs(dC - dR) + abs(dC - dL) + abs(dC - dU) + abs(dC - dD);
                float depthEdge = saturate(depthDiff / max(0.32, dC * 0.22));

                float edgeContour = saturate(max(normalEdge, depthEdge) * 1.45);

                // Fine horizontal scanline & subtle acoustic stipple grain (Reference Images 1 & 2)
                float scanline = 0.78 + 0.22 * sin(input.positionCS.y * 1.8 - _SonarPlayerPos.w * 3.0);
                float noise = Hash12(floor(input.positionCS.xy * 0.5));
                float stipple = step(0.68, noise) * 0.55 + 0.45;

                // -----------------------------------------------------------------
                // 1. Passive Close-Range Object Edge Sense (always visible while recharging)
                // -----------------------------------------------------------------
                float passiveRadius = max(1.5, _SonarEchoState.z);
                float playerDist = length(worldPos - _SonarPlayerPos.xyz);
                float passiveMask = (1.0 - smoothstep(1.1, passiveRadius, playerDist)) * passiveStrength;
                float passiveVis = (edgeContour * 0.85 + 0.025 * stipple) * scanline * passiveMask;

                // -----------------------------------------------------------------
                // 2. Active [E] Sonar Pulse + Long-Lasting Edge Echo Persistence
                // -----------------------------------------------------------------
                float activeVis = 0.0;
                if (pulseFade > 0.001)
                {
                    float dist = length(worldPos - _SonarWaveVector.xyz);
                    float currentRadius = _SonarPulseState.x;
                    float maxRadius = max(0.01, _SonarPulseState.y);

                    if (dist <= maxRadius && dist <= currentRadius)
                    {
                        float rangeMask = 1.0 - smoothstep(maxRadius * 0.76, maxRadius, dist);

                        float speed = max(1.0, _SonarWaveParams.w);
                        float interval = max(0.5, _SonarWaveParams.z);
                        float p = max(1.0, _SonarWaveParams.y);
                        float amp = _SonarWaveParams.x;
                        float elapsed = _SonarPulseState.w;

                        // Sweeping concentric pulse ring
                        float w = (dist - (elapsed * speed)) / interval;
                        w = w - floor(w);
                        float waveRing = (pow(w, p) + pow(1.0 - w, p * 4.0)) * 0.45 * amp * pulseFade;

                        // Bright leading wavefront highlight at currentRadius
                        float waveFront = exp(-abs(currentRadius - dist) * 1.15) * 1.15 * pulseFade;

                        // Lingering acoustic edge wireframe & subtle surface stipple held until recharge completes
                        float lingerSurface = (edgeContour * 1.25 + 0.045 * stipple) * scanline * echoHold;

                        activeVis = ((waveRing + waveFront) * (0.45 + edgeContour * 1.35) + lingerSurface) * rangeMask;
                    }
                }

                half3 color = (_SonarWaveColor.rgb * activeVis) + (_SonarPassiveColor.rgb * passiveVis);
                float alpha = saturate(activeVis + passiveVis);

                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
