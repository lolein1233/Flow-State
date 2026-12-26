Shader "FLOWSTATE/Graffiti/Material de mochila"
{
    Properties
    {
        [MainTexture] _BaseMap("Textura", 2D) = "white" {}
        _Color("Color", Color) = (0.2, 0.27, 0.29, 1)
        _Wear("Desgaste", Range(0, 1)) = 0.5
        _Outline("Expansión de contorno", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Caras", Float) = 2
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Wear;
                float _Outline;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionOS = input.positionOS.xyz;
                output.uv = input.uv;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = TransformWorldToHClip(TransformObjectToWorld(input.positionOS.xyz) + output.normalWS * _Outline);
                return output;
            }

            float Grain(float3 cell)
            {
                cell = frac(cell * 0.1031);
                cell += dot(cell, cell.yzx + 33.33);
                return frac((cell.x + cell.y) * cell.z);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                if (_Outline > 0.00001) return _Color;
                float3 local = input.positionOS;
                half3 normal = normalize(input.normalWS);
                half light = dot(normal, normalize(half3(-0.44h, 0.68h, -0.62h)));
                half value = 0.48h + 0.38h * smoothstep(-0.28h, 0.16h, light)
                    + 0.18h * smoothstep(0.58h, 0.74h, light);
                half weave = 0.5h + 0.5h * sin((local.x + local.z * 0.27f) * 531.0f)
                    * sin((local.y + local.z * 0.13f) * 647.0f);
                half paper = Grain(floor(local * 216.0f));
                half scuff = step(0.71h, Grain(floor(local * 11.0f))) * step(0.7h, paper);
                half3 dyed = _Color.rgb * SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * value * (1.0h + _Wear * (weave * 0.12h + paper * 0.26h - 0.21h));
                dyed = lerp(dyed, dyed * 1.22h + half3(0.11h, 0.068h, 0.036h), _Wear * scuff * 0.50h);
                return half4(dyed, 1);
            }
            ENDHLSL
        }
    }
}
