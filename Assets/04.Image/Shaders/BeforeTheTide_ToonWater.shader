Shader "BeforeTheTide/ToonWater"
{
    Properties
    {
        [MainColor] _BaseColor("Shallow Color", Color) = (0.498, 0.839, 0.816, 0.86)
        _DeepColor("Deep Color", Color) = (0.145, 0.502, 0.635, 0.96)
        _FoamColor("Foam Color", Color) = (1, 1, 1, 0.92)
        _WaveAmp("Wave Amplitude", Range(0, 0.3)) = 0.06
        _WaveSpeed("Wave Speed", Range(0, 5)) = 1.65
        _WaveFreq("Wave Frequency", Range(0.1, 4)) = 0.72
        _ShimmerStrength("Shimmer Strength", Range(0, 0.4)) = 0.16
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
                float w1 = sin(worldPos.x * _WaveFreq + t) * cos(worldPos.z * (_WaveFreq * 0.85) + t * 0.72);
                float w2 = sin((worldPos.x * 0.55 - worldPos.z * 1.15) * _WaveFreq * 1.35 - t * 1.18);
                float disp = (w1 * 0.62 + w2 * 0.38) * _WaveAmp;

                worldPos.y += disp;
                output.positionCS = TransformWorldToHClip(worldPos);
                output.positionWS = worldPos;
                output.color = input.color;
                output.waveMask = saturate(w1 * 0.52 + w2 * 0.48);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float t = _Time.y * _WaveSpeed;
                float rippleA = sin(input.positionWS.x * 2.2 + input.positionWS.z * 1.6 + t * 1.5);
                float rippleB = sin(input.positionWS.x * -1.4 + input.positionWS.z * 2.7 - t * 1.15);
                half sparkle = smoothstep(0.72h, 0.96h, (rippleA + rippleB) * 0.5h) * _ShimmerStrength;

                half4 col;
                if (_UseVertexColor > 0.5h)
                {
                    col = input.color;
                    #ifndef UNITY_COLORSPACE_GAMMA
                        col.rgb = pow(max(col.rgb, 0.0001h), 2.2h);
                    #endif
                }
                else
                {
                    half depthGrad = saturate((-input.positionWS.z + 1.5h) * 0.085h);
                    col = lerp(_BaseColor, _DeepColor, depthGrad);

                    // Rolling cartoon wave foam bands
                    float band1 = sin((input.positionWS.z + sin(input.positionWS.x * 0.45 + t * 0.4) * 0.65) * 1.5 + t * 1.1);
                    half rollingFoam = smoothstep(0.84h, 0.98h, band1) * (1.0h - depthGrad * 0.55h);
                    half crest = smoothstep(0.62h, 0.92h, input.waveMask);

                    col.rgb = lerp(col.rgb, _FoamColor.rgb, saturate(crest * 0.22h + rollingFoam * 0.42h));

                    // Crisp shoreline foam lap
                    half shoreDist = abs(input.positionWS.z - 0.35h + sin(input.positionWS.x * 0.7h + t * 1.15h) * 0.22h);
                    half shoreLine = 1.0h - smoothstep(0.08h, 0.62h, shoreDist);
                    col.rgb = lerp(col.rgb, _FoamColor.rgb, shoreLine * 0.72h);
                    col.a = max(col.a, shoreLine * 0.90h);
                }

                col.rgb = saturate(col.rgb + sparkle);
                col.rgb = MixFog(col.rgb, input.fogFactor);
                return col;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
