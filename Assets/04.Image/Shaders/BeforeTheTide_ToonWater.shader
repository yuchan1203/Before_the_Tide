Shader "BeforeTheTide/ToonWater"
{
    Properties
    {
        [MainColor] _BaseColor("Shallow Color", Color) = (0.498, 0.839, 0.816, 0.82)
        _DeepColor("Deep Color", Color) = (0.184, 0.561, 0.659, 0.94)
        _FoamColor("Foam Color", Color) = (1, 1, 1, 0.88)
        _WaveAmp("Wave Amplitude", Range(0, 0.3)) = 0.05
        _WaveSpeed("Wave Speed", Range(0, 5)) = 1.6
        _WaveFreq("Wave Frequency", Range(0.1, 4)) = 0.7
        _ShimmerStrength("Shimmer Strength", Range(0, 0.4)) = 0.12
        _UseVertexColor("Use Vertex Color", Float) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }
        LOD 100

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _DeepColor;
                half4 _FoamColor;
                half _WaveAmp;
                half _WaveSpeed;
                half _WaveFreq;
                half _ShimmerStrength;
                half _UseVertexColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half4 color : COLOR;
                half waveMask : TEXCOORD1;
                half fogFactor : TEXCOORD2;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 worldPos = TransformObjectToWorld(input.positionOS.xyz);
                float t = _Time.y * _WaveSpeed;
                float w1 = sin(worldPos.x * _WaveFreq + t) * cos(worldPos.z * (_WaveFreq * 0.85) + t * 0.7);
                float w2 = sin((worldPos.x * 0.6 - worldPos.z * 1.1) * _WaveFreq * 1.4 - t * 1.15);
                float disp = (w1 * 0.6 + w2 * 0.4) * _WaveAmp;

                worldPos.y += disp;
                output.positionCS = TransformWorldToHClip(worldPos);
                output.positionWS = worldPos;
                output.color = input.color;
                output.waveMask = saturate(w1 * 0.5 + w2 * 0.5);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float t = _Time.y * _WaveSpeed;
                float rippleA = sin(input.positionWS.x * 2.1 + input.positionWS.z * 1.7 + t * 1.4);
                float rippleB = sin(input.positionWS.x * -1.3 + input.positionWS.z * 2.6 - t * 1.1);
                half shimmer = smoothstep(0.55h, 0.95h, (rippleA + rippleB) * 0.5h) * _ShimmerStrength;

                half4 col;
                if (_UseVertexColor > 0.5h)
                {
                    col = input.color;
                }
                else
                {
                    half depthGrad = saturate((-input.positionWS.z + 2.0h) * 0.08h);
                    col = lerp(_BaseColor, _DeepColor, depthGrad);
                    half crest = smoothstep(0.55h, 0.9h, input.waveMask);
                    col.rgb = lerp(col.rgb, _FoamColor.rgb, crest * 0.28h);
                }

                #ifndef UNITY_COLORSPACE_GAMMA
                    if (_UseVertexColor > 0.5h) col.rgb = pow(max(col.rgb, 0.0001h), 2.2h);
                #endif

                // Soft moving shoreline foam lines on ocean
                if (_UseVertexColor <= 0.5h)
                {
                    half shoreDist = abs(input.positionWS.z - 0.5h + sin(input.positionWS.x * 0.6h + t) * 0.25h);
                    half shoreLine = 1.0h - smoothstep(0.15h, 0.72h, shoreDist);
                    col.rgb = lerp(col.rgb, _FoamColor.rgb, shoreLine * 0.58h);
                    col.a = max(col.a, shoreLine * 0.85h);
                }

                col.rgb = saturate(col.rgb + shimmer);
                col.rgb = MixFog(col.rgb, input.fogFactor);
                return col;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
