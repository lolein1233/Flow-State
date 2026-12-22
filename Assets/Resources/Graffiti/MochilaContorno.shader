Shader "FLOWSTATE/Graffiti/Mochila Contorno"
{
    Properties
    {
        [PerRendererData] _MainTex ("Recorte", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _BackpackOutlineSeconds;

            struct Attributes
            {
                float4 position : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float3 stroke : TEXCOORD1;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float3 stroke : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.position);
                output.color = input.color;
                output.uv = input.uv;
                output.stroke = input.stroke;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 artwork = tex2D(_MainTex, input.uv);
                half4 color = artwork * input.color;
                if (input.stroke.x > 0.5)
                {
                    float2 fromCenter = input.uv - 0.5;
                    float around = atan2(fromCenter.y, fromCenter.x) * 0.15915494;
                    float trail = frac(_BackpackOutlineSeconds * 0.8 + input.stroke.z - around);
                    float focus = saturate(input.stroke.y);
                    float sweep = smoothstep(0.0, 0.035, trail) *
                        (1.0 - smoothstep(0.035, lerp(0.13, 0.32, focus), trail));
                    half shine = sweep * lerp(0.28, 0.95, focus);
                    color.rgb = lerp(input.color.rgb, half3(1.0, 0.96, 0.78), shine);
                    color.a = artwork.a * input.color.a;
                }
                else
                {
                    half paper = dot(artwork.rgb, half3(0.21, 0.72, 0.07));
                    color.rgb = saturate(lerp(paper.xxx, artwork.rgb, 1.23) * 1.22);
                }
                color.rgb *= color.a;
                return color;
            }
            ENDHLSL
        }
    }
}
