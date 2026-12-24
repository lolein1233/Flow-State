// El papel de las fichas: hueso, con tinta negra reventada contra los bordes. Entra de una pasada y se va igual.
// Va pegado a la cámara y fuera de la paleta.
Shader "FLOWSTATE/Graffiti/PickupMural"
{
    Properties
    {
        _Beat ("Seconds after contact", Float) = 0
        _End ("Seconds until it closes", Float) = 2
        _Reduced ("Reduced motion", Float) = 0
        _A ("Cover", Color) = (1,.2,.45,1)
        _Tool ("Which set of stains", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+50" "RenderType"="TransparentCutout" "DisableBatching"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            ZTest Always ZWrite On Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _A;
                float _Beat, _End, _Reduced, _Tool;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 p : TEXCOORD0;
                float wide : TEXCOORD1;
            };

            // Un plano a 2,3 m que llena la vista de cualquier cámara. El nombre y el objeto pasan por delante.
            Varyings Vert(float3 corner : POSITION)
            {
                Varyings o;
                const float depth = 2.3;
                float2 lens = abs(float2(UNITY_MATRIX_P._m00, UNITY_MATRIX_P._m11));
                o.positionCS = mul(UNITY_MATRIX_P, float4(corner.xy * depth / lens, -depth, 1));
                o.wide = lens.y / lens.x;
                o.p = corner.xy * float2(o.wide, 1);
                return o;
            }

            #include "Tinta.hlsl"

            half4 Frag(Varyings i) : SV_Target
            {
                const float3 black = float3(.008,.004,.014);
                float t = _Beat, wide = i.wide+.35;
                // Entra desde la izquierda y se va por la derecha, como una pasada de aerosol.
                float enter = lerp(-wide,wide,smoothstep(0,1,(t+.04)/.24)), leave = lerp(-wide,wide,smoothstep(0,1,(t-_End+.32)/.3));
                float across = i.p.x + .16*i.p.y;
                float inside = min(enter-across,across-leave) - .13*hash(floor(i.p*150))*hash(floor(i.p*150)+7);
                if (_Reduced > .5) inside = min(t,_End-t) > 0 ? 1 : -1;
                clip(inside);

                // Sobre el nombre el marco va angosto, para no comerse las letras.
                float calm = i.p.y > 0 ? smoothstep(1.35,.95,abs(i.p.x)) : 0;
                float dark = inkFrame(i.p,float2(i.wide,1),lerp(saturate((t-.1)/.3),1,_Reduced),calm,lerp(smoothstep(.3,1.6,t),1,_Reduced),_Tool);
                return half4(lerp(_A.rgb,black,dark),1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
