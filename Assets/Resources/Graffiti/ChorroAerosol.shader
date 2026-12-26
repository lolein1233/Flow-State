// El chorro que sale de la boquilla: un cono de niebla con hilos de pintura que corren hacia la pared.
Shader "FLOWSTATE/Graffiti/Chorro de aerosol"
{
    Properties
    {
        _Tone ("Pintura", Color) = (1,1,1,1)
        _Force ("Fuerza", Range(0,1)) = 1
        _Reach ("Metros hasta la pared", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+24" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Tinta.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tone;
                float _Force, _Reach;
            CBUFFER_END
            struct Corner { float3 at:POSITION; float2 uv:TEXCOORD0; };
            struct Varyings { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            Varyings Vert(Corner v) { Varyings o; o.pos = TransformObjectToHClip(v.at); o.uv = v.uv; return o; }
            float noise(float2 p)
            {
                float2 c = floor(p), f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(hash(c),hash(c+float2(1,0)),f.x),lerp(hash(c+float2(0,1)),hash(c+1),f.x),f.y);
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float along = i.uv.x, side = i.uv.y*2-1, run = along*_Reach*2.2-_Time.y*9;
                float puff = noise(float2(run,side*2.2+3))*.6+noise(float2(run*2.6,side*4.6))*.4;
                float body = 1-smoothstep(.35+.3*puff,1,abs(side));
                // Denso al salir, más ralo cuando se abre, y otra vez denso donde pega.
                float thick = lerp(1.1,.58,smoothstep(0,.5,along))+.15*smoothstep(.6,.85,along);
                float threads = smoothstep(.62,.9,noise(float2(side*9,run*.35)))*(1-smoothstep(.2,.95,abs(side)));
                float a = body*(thick*(.55+.6*puff)+.35*threads)*_Force*smoothstep(0,.015,along)*(1-smoothstep(.86,1,along));
                // Corazón claro y orilla más oscura: se lee incluso sobre una pared del mismo color.
                float3 c = lerp(_Tone.rgb*.62,lerp(_Tone.rgb,1,.24*(1-.5*along)),1-smoothstep(.08,.62,abs(side)+.25*(puff-.5)));
                c = lerp(c,1,.16*threads);
                return half4(c,saturate(a)*.92);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
