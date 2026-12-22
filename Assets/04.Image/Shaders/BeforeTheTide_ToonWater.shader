Shader "BeforeTheTide/ToonWater"
{
    // _UseVertexColor = 0 : ocean plane. Depth comes from the analytic beach slope (_ShoreSlope),
    //                       or from an elliptical island (_Island) in the title scene.
    // _UseVertexColor = 1 : flood water and wave crest. uv.x = edge/foam 0..1, uv.y = depth 0..1,
    //                       vertex color = tint, alpha = opacity.
    // No depth or opaque texture is sampled (WebGL2 rule).
    Properties
    {
        [MainColor] _BaseColor("Shallow Color", Color) = (0.45, 0.84, 0.80, 0.62)
        _DeepColor("Deep Color", Color) = (0.10, 0.44, 0.60, 0.98)
        _FoamColor("Foam Color", Color) = (1, 1, 1, 1)
        _WaveAmp("Wave Amplitude", Range(0, 0.3)) = 0.04
        _WaveSpeed("Wave Speed", Range(0, 5)) = 1.2
        _WaveFreq("Wave Frequency", Range(0.1, 4)) = 0.72
        _ShimmerStrength("Shimmer Strength", Range(0, 1)) = 0.5
        _UseVertexColor("Use Vertex Data", Float) = 1.0
        _ShoreSlope("Shore Slope (world Y per Z)", Float) = 0
        _Island("Island (radius X, radius Z, center X, center Z)", Vector) = (0, 0, 0, 0)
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
                float _ShoreSlope;
                float4 _Island;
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
                float2 uv : TEXCOORD1;
                half fogFactor : TEXCOORD2;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 345.45));
                p += dot(p, p + 34.345);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1, 0));
                float c = Hash21(i + float2(0, 1));
                float d = Hash21(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 worldPos = TransformObjectToWorld(input.positionOS.xyz);
                float t = _Time.y * _WaveSpeed;
                float w1 = sin(worldPos.x * _WaveFreq + t) * cos(worldPos.z * (_WaveFreq * 0.85) + t * 0.72);
                float w2 = sin((worldPos.x * 0.55 - worldPos.z * 1.15) * _WaveFreq * 1.35 - t * 1.18);
                worldPos.y += (w1 * 0.62 + w2 * 0.38) * _WaveAmp;

                output.positionCS = TransformWorldToHClip(worldPos);
                output.positionWS = worldPos;
                output.color = input.color;
                output.uv = input.uv;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 ShadeOcean(float3 pos, float t)
            {
                float depth;
                if (_Island.x > 0.01)
                    depth = (length((pos.xz - _Island.zw) / _Island.xy) - 1.0) * 0.55;
                else if (_ShoreSlope > 0.0001)
                    depth = pos.y - _ShoreSlope * (pos.z - 0.5);
                else
                    depth = 0.6;

                float wobble = (ValueNoise(pos.xz * 1.1 + float2(t * 0.25, 0)) - 0.5) * 0.050;
                float d = depth + wobble;

                half deep01 = saturate(d / 0.95);
                deep01 = 1.0h - (1.0h - deep01) * (1.0h - deep01);
                half4 col = lerp(_BaseColor, _DeepColor, deep01);
                col.a = lerp(0.40h, _DeepColor.a, saturate(d / 0.30));

                // Long swells: broad, soft and only a little lighter than the body
                float swell = sin(pos.z * 1.15 + ValueNoise(pos.xz * 0.22) * 6.0 + t * 0.55);
                col.rgb += smoothstep(0.55h, 1.0h, (half)swell) * 0.045h;

                // Thin sun glints instead of round dots
                float g1 = ValueNoise(float2(pos.x * 0.95 + t * 0.22, pos.z * 4.2));
                float g2 = ValueNoise(float2(pos.x * 1.35 - t * 0.18, pos.z * 3.6 + 9.0));
                half glint = smoothstep(0.60h, 0.66h, (half)(g1 * g2)) * _ShimmerStrength * saturate(d * 3.0);

                // Two foam lines roll in and die on the sand, plus the lapping edge
                float phaseA = frac(t * 0.085);
                float phaseB = frac(t * 0.085 + 0.5);
                half lineA = 1.0h - smoothstep(0.010h, 0.020h, (half)abs(d - lerp(0.34, 0.02, phaseA)));
                half lineB = 1.0h - smoothstep(0.010h, 0.020h, (half)abs(d - lerp(0.34, 0.02, phaseB)));
                half breakup = smoothstep(0.34h, 0.52h, (half)ValueNoise(pos.xz * float2(0.9, 1.4) + 4.0));
                half rolling = (lineA * sin(phaseA * 3.14159h) + lineB * sin(phaseB * 3.14159h)) * breakup;
                half edge = 1.0h - smoothstep(0.022h, 0.040h, (half)d);
                half foam = saturate(edge + rolling * 0.75h + glint);

                col.rgb = lerp(col.rgb, _FoamColor.rgb, foam);
                col.a = max(col.a, foam * 0.95h);
                col.a *= smoothstep(-0.030h, -0.012h, (half)d);
                return col;
            }

            half4 ShadeFlood(float3 pos, half4 tint, float2 uv, float t)
            {
                float n = ValueNoise(pos.xz * 2.6 + float2(t * 0.35, -t * 0.28));
                float fine = ValueNoise(pos.xz * 6.5 - float2(t * 0.4, t * 0.22));
                half e = (half)(uv.x + (n - 0.5) * 0.42 + (fine - 0.5) * 0.14);

                half4 col = lerp(_BaseColor, _DeepColor, saturate((half)uv.y));
                col.rgb *= tint.rgb;
                col.a = tint.a;

                // Moving light patches keep still water alive
                half caustic = smoothstep(0.62h, 0.72h, (half)n) * 0.07h;
                col.rgb += caustic;

                half foam = smoothstep(0.60h, 0.68h, e);
                half trail = (1.0h - smoothstep(0.02h, 0.045h, abs(e - 0.46h))) * 0.5h;
                foam = saturate(foam + trail);
                col.rgb = lerp(col.rgb, _FoamColor.rgb, foam);
                col.a = max(col.a, foam * 0.96h * saturate(tint.a * 1.6h));

                // Irregular outline: the last strip of the cell is eaten away by noise
                col.a *= 1.0h - smoothstep(0.96h, 1.02h, e);
                return col;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float t = _Time.y * _WaveSpeed;
                half4 col = _UseVertexColor > 0.5h
                    ? ShadeFlood(input.positionWS, input.color, input.uv, t)
                    : ShadeOcean(input.positionWS, t);
                col.rgb = MixFog(saturate(col.rgb), input.fogFactor);
                return col;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
