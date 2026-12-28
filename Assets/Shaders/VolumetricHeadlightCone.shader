Shader "AnadoluRailSim/URP/VolumetricHeadlightCone"
{
    Properties
    {
        _Color ("Beam Color", Color) = (1.0, 0.91, 0.72, 1.0)
        _Intensity ("Beam Intensity", Range(0, 2)) = 0.45
        _EdgePower ("Fresnel Edge Softness", Range(0.5, 4)) = 1.8
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewDirWS : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Intensity;
                float _EdgePower;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = pos.positionCS;
                OUT.uv = IN.uv;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(pos.positionWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float fresnel = pow(abs(dot(normalize(IN.normalWS), normalize(IN.viewDirWS))), _EdgePower);
                float axial = smoothstep(0.0, 0.65, IN.uv.y) * smoothstep(1.0, 0.92, IN.uv.y);
                float alpha = fresnel * axial * _Intensity;
                return half4(_Color.rgb * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
