Shader "BeforeTheTide/ToonSand"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        _UseBaseMap("Use Base Map", Float) = 0.0
        _UseVertexColor("Use Vertex Color", Float) = 1.0
        _ShadowTint("Shadow Tint", Color) = (0.72, 0.57, 0.38, 1)
        _StripeStrength("Stripe Strength", Range(0, 0.2)) = 0.03
        _TopBoost("Top Surface Boost", Range(0, 0.25)) = 0.07
        _RimColor("Rim Color", Color) = (1.0, 0.96, 0.85, 1)
        _RimStrength("Rim Strength", Range(0, 0.5)) = 0.14
        _ShadowThreshold("Shadow Threshold", Range(-0.5, 0.5)) = 0.10
        _ShadowSmoothness("Shadow Smoothness", Range(0.01, 0.3)) = 0.09
        [HDR] _EmissionColor("Emission Color", Color) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _UseBaseMap;
                half _UseVertexColor;
                half4 _ShadowTint;
                half _StripeStrength;
                half _TopBoost;
                half4 _RimColor;
                half _RimStrength;
                half _ShadowThreshold;
                half _ShadowSmoothness;
                half4 _EmissionColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half4 color : COLOR;
                half fogFactor : TEXCOORD3;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = normInputs.normalWS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.color = input.color;
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half3 normalWS = normalize(input.normalWS);
                half3 viewDirWS = normalize(GetWorldSpaceViewDir(input.positionWS));

                half3 albedo = _BaseColor.rgb;
                if (_UseVertexColor > 0.5h)
                {
                    #ifdef UNITY_COLORSPACE_GAMMA
                        albedo *= input.color.rgb;
                    #else
                        albedo *= pow(max(input.color.rgb, 0.0001h), 2.2h);
                    #endif
                }
                if (_UseBaseMap > 0.5h)
                {
                    half4 texCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                    albedo *= texCol.rgb;
                }

                // Subtle bucket-mold horizontal stripes on sculpted sand vertical faces
                half sideMask = 1.0h - smoothstep(0.55h, 0.80h, abs(normalWS.y));
                half stripe = sin(input.positionWS.y * 38.0h) * (_StripeStrength * 0.55h) * sideMask;
                albedo = saturate(albedo + stripe);

                // Warm top boost for readability
                half topMask = smoothstep(0.55h, 0.90h, normalWS.y);
                albedo = saturate(albedo * (1.0h + topMask * (_TopBoost * 0.75h)));

                // Main directional light with soft 2-step coastal toon shading
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half ndl = dot(normalWS, mainLight.direction);
                half lightTerm = ndl * mainLight.shadowAttenuation;
                half toonBand = smoothstep(_ShadowThreshold - _ShadowSmoothness, _ShadowThreshold + _ShadowSmoothness, lightTerm);

                half3 lightTint = lerp(half3(1.0h, 1.0h, 1.0h), normalize(max(mainLight.color, 0.001h)) * 1.68h, 0.38h);
                half3 litColor = albedo * lightTint * 1.02h;
                half3 shadowColor = lerp(albedo * 0.56h, albedo * _ShadowTint.rgb * 0.96h, 0.45h);

                // Subtle warm coastal rim light
                half rim = pow(1.0h - saturate(dot(normalWS, viewDirWS)), 3.2h) * _RimStrength * (0.35h + 0.65h * toonBand);
                half3 color = lerp(shadowColor, litColor, toonBand) + _RimColor.rgb * rim + _EmissionColor.rgb;
                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings ShadowPassVertex(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                output.positionCS = positionCS;
                return output;
            }

            half4 ShadowPassFragment(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
