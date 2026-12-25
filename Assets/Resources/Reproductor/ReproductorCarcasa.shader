// La carcasa del reproductor: su pintura con dos tonos de luz fijos a la cámara, para que se lea igual de noche o de día.
Shader "FLOWSTATE/Reproductor/Carcasa"
{
    Properties
    {
        _MainTex ("Pintura", 2D) = "white" {}
        _Shade ("Tono de sombra", Color) = (.6,.5,.74,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+400" "RenderType"="Opaque" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
        CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST, _Shade;
        CBUFFER_END
        struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 normal : TEXCOORD1; };
        Varyings Vert(float3 at : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0)
        {
            Varyings o;
            o.pos = TransformObjectToHClip(at);
            // Pegado a la cámara: se lleva en la mano, así que ni muros ni personaje lo cortan.
            #if UNITY_REVERSED_Z
            o.pos.z = lerp(o.pos.w,o.pos.z,.04);
            #else
            o.pos.z = lerp(-o.pos.w,o.pos.z,.04);
            #endif
            o.uv = uv;
            o.normal = TransformObjectToWorldNormal(normal);
            return o;
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(TransformWorldToViewDir(i.normal));
                float light = dot(n,normalize(float3(-.35,.55,.75)));
                half3 c = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).rgb;
                // El contorno sale de los colores planos de la lámina: tinta y papel, sin sombra.
                bool flat = i.uv.x > .34 && i.uv.x < .62 && i.uv.y > .16 && i.uv.y < .22;
                c *= flat ? 1 : lerp(_Shade.rgb,1,smoothstep(.3,.36,light));
                return half4(c,1);
            }
            ENDHLSL
        }

        // Tapa también las líneas que el juego dibuja en los bordes del mundo.
        Pass
        {
            Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target { return half4(normalize(i.normal),0); }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target { return i.pos.z; }
            ENDHLSL
        }
    }
}
