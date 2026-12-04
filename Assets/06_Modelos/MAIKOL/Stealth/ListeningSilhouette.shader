Shader "FLOWSTATE/Stealth/Listening Silhouette"
{
    Properties
    {
        _Signal("Señal", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+40" "RenderType" = "Transparent" }

        Pass
        {
            Name "Occluded silhouette"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Back
            ZWrite Off
            ZTest Greater
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Signal;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half rim = pow(1.0h - saturate(dot(normalize(input.normalWS), view)), 2.0h);
                float hatchPhase = frac((input.positionWS.y + input.positionWS.x * 0.34) * 7.0);
                half ink = smoothstep(0.36, 0.48, min(hatchPhase, 1.0 - hatchPhase));
                half3 color = lerp(half3(0.05, 0.42, 0.46), half3(0.64, 1.0, 0.92), rim);
                half opacity = lerp(0.25h + 0.12h * ink, 0.85h, rim) * _Signal;
                return half4(color, opacity);
            }
            ENDHLSL
        }
    }
}
