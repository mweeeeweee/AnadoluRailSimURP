Shader "AnadoluRailSim/URP/WetPBRSurface"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.48, 0.48, 0.46, 1)
        _BaseMap ("Albedo Map", 2D) = "white" {}
        _RoughnessMap ("Roughness / Puddle Mask", 2D) = "gray" {}
        _NormalMap ("Base Normal Map", 2D) = "bump" {}
        _ReflectionTex ("Planar Reflection Tex", 2D) = "black" {}
        _RainIntensity ("Rain Intensity", Range(0,1)) = 0.35
        _DrySmoothness ("Dry Smoothness", Range(0,1)) = 0.22
        _WetSmoothness ("Wet Smoothness", Range(0,1)) = 0.94
        _RippleStrength ("Rain Ripple Strength", Range(0,1)) = 0.45
        _ReflectionStrength ("Reflection Blend", Range(0,1)) = 0.55
        _Metallic ("Metallic", Range(0,1)) = 0.1
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        LOD 250

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
                float fogCoord : TEXCOORD4;
            };

            TEXTURE2D(_BaseMap);       SAMPLER(sampler_BaseMap);
            TEXTURE2D(_RoughnessMap);  SAMPLER(sampler_RoughnessMap);
            TEXTURE2D(_ReflectionTex); SAMPLER(sampler_ReflectionTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _BaseMap_ST;
                float _RainIntensity;
                float _DrySmoothness;
                float _WetSmoothness;
                float _RippleStrength;
                float _ReflectionStrength;
                float _Metallic;
            CBUFFER_END

            float _GlobalRainIntensity;

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);
                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.screenPos = ComputeScreenPos(posInputs.positionCS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogCoord = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            // Procedural animated dual-layer rain ripple normal perturbation
            float3 ComputeRainRippleNormal(float2 worldXZ, float rainAmt)
            {
                float t = _Time.y * 5.2;
                float2 p1 = worldXZ * 2.4;
                float2 p2 = worldXZ * 3.9 + float2(1.7, -2.3);
                float r1 = sin(length(frac(p1) - 0.5) * 28.0 - t) * exp(-length(frac(p1) - 0.5) * 4.5);
                float r2 = sin(length(frac(p2) - 0.5) * 24.0 - t * 1.25 + 2.1) * exp(-length(frac(p2) - 0.5) * 4.2);
                float nx = (r1 + r2) * _RippleStrength * rainAmt * 0.14;
                float nz = (r1 - r2) * _RippleStrength * rainAmt * 0.14;
                return normalize(float3(nx, 1.0, nz));
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float rain = saturate(max(_RainIntensity, _GlobalRainIntensity));
                half4 baseTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * _BaseColor;
                float roughSample = SAMPLE_TEXTURE2D(_RoughnessMap, sampler_RoughnessMap, IN.uv).r;

                // Puddle mask grows darker & glossier as rain increases
                float puddle = smoothstep(0.68 - rain * 0.45, 0.25 - rain * 0.15, roughSample) * rain;
                half3 albedo = baseTex.rgb * lerp(1.0, 0.62, puddle);
                float smoothness = lerp(_DrySmoothness, _WetSmoothness, saturate(rain * 0.65 + puddle * 0.55));

                float3 rippleN = ComputeRainRippleNormal(IN.positionWS.xz, puddle);
                float3 normalWS = normalize(lerp(IN.normalWS, rippleN, puddle * 0.85));

                InputData inputData = (InputData)0;
                inputData.positionWS = IN.positionWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                inputData.fogCoord = IN.fogCoord;
                inputData.bakedGI = SampleSH(normalWS);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.metallic = lerp(_Metallic, 0.28, puddle);
                surfaceData.smoothness = smoothness;
                surfaceData.alpha = 1.0;

                half4 lit = UniversalFragmentPBR(inputData, surfaceData);

                // Planar reflection blending on wet rails/platform puddles
                float2 screenUV = IN.screenPos.xy / max(0.0001, IN.screenPos.w);
                screenUV += normalWS.xz * 0.015 * puddle;
                half3 refl = SAMPLE_TEXTURE2D(_ReflectionTex, sampler_ReflectionTex, screenUV).rgb;
                float fresnel = pow(1.0 - saturate(dot(normalWS, inputData.viewDirectionWS)), 3.0);
                float reflFactor = saturate((0.25 + fresnel * 0.75) * puddle * _ReflectionStrength);

                lit.rgb = lerp(lit.rgb, refl, reflFactor);
                lit.rgb = MixFog(lit.rgb, IN.fogCoord);
                return lit;
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
