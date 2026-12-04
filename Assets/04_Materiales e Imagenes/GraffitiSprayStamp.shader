Shader "FLOWSTATE/Graffiti/LayeredSprayStamp"
{
    Properties
    {
        _GlobalOpacity ("Global Opacity", Range(0, 1)) = 1
        [HideInInspector] _ZTest ("Depth Test", Float) = 4
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+10"
            "RenderType" = "Transparent"
        }

        Pass
        {
            Name "Layered Spray Stamp"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest [_ZTest]
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "GraffitiSprayCommon.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                float4 profile : TEXCOORD1;
                float4 spray : TEXCOORD2;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                float4 profile : TEXCOORD1;
                float4 spray : TEXCOORD2;
                float3 positionWS : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)
                float _GlobalOpacity;
            CBUFFER_END

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color;
                output.profile = input.profile;
                output.spray = input.spray;
                return output;
            }

            half4 EvaluateContactInk(Varyings input)
            {
                float2 p = input.uv * 2.0 - 1.0;
                float edge;
                if (input.spray.x > -1.5)
                {
                    // The roller leaves a broad strip with a slightly rounded edge.
                    float2 corner = max(abs(p) - float2(0.94, 0.84), 0.0) / float2(0.06, 0.16);
                    edge = length(corner);
                }
                else
                {
                    // The centre is the path segment, with round caps at its ends.
                    float cap = max(0.001, input.profile.x);
                    edge = length(float2(max(abs(p.x) - (1.0 - cap), 0.0) / cap, p.y));
                }

                float3 pixel = floor(input.positionWS * 221.0);
                float grain = FlowSprayHash21(pixel.xy + pixel.z * float2(0.372, 0.196));
                float aa = clamp(fwidth(edge), 0.025, 0.20);
                float opacity = (1.0 - smoothstep(1.0 - aa, 1.0, edge + (grain - 0.5) * 0.07))
                    * input.color.a * _GlobalOpacity;
                clip(opacity - 0.003);
                return half4(input.color.rgb * lerp(0.965, 1.0, grain), opacity);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                if (input.spray.x < -0.5) return EvaluateContactInk(input);
                return FlowEvaluateSpray(input.uv, input.color, input.profile, input.spray, _GlobalOpacity);
            }
            ENDHLSL
        }
    }
}
