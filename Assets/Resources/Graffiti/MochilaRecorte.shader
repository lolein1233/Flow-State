// La mochila 3D recortada como una pegatina: canto de papel y contorno de tinta, sacados de su propia silueta.
Shader "FLOWSTATE/Graffiti/Mochila · Recorte"
{
    Properties
    {
        [PerRendererData] _MainTex ("Vista", 2D) = "white" {}
        _Paper ("Canto", Color) = (.965,.925,.824,1)
        _Ink ("Contorno", Color) = (.086,.047,.125,1)
        _Wide ("Canto y contorno, en píxeles de la vista", Vector) = (6,11,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_TexelSize, _Paper, _Ink, _Wide;
            CBUFFER_END
            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half alpha : COLOR; };
            Varyings Vert(float3 at : POSITION, float2 uv : TEXCOORD0, half4 color : COLOR)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(at);
                o.uv = uv;
                o.alpha = color.a;
                return o;
            }
            float ring(float2 uv, float radius)
            {
                float a = 0;
                [unroll] for (int k=0; k<16; k++)
                {
                    float2 way; sincos(k*.3926991+.2,way.y,way.x);
                    a = max(a,SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_LinearClamp,uv+way*radius*float2(1/1920.0,1/1080.0),0).a);
                }
                return smoothstep(.35,.65,a);
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half4 bag = SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_LinearClamp,i.uv,0);
                float paper = max(ring(i.uv,_Wide.x),ring(i.uv,_Wide.x*.5)), ink = max(paper,ring(i.uv,_Wide.y));
                float3 back = lerp(_Ink.rgb,_Paper.rgb,paper);
                float a = bag.a+ink*(1-bag.a);
                return half4(lerp(back,bag.rgb/max(bag.a,.001),saturate(bag.a)),a*i.alpha);
            }
            ENDHLSL
        }
    }
}
