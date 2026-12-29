// Modo sigilo: el mundo se apaga bajo una mano de tinta y desde las esquinas crece una trama de puntos de cómic.
// Al escuchar, una onda recorre la trama hacia adentro. Va antes que las pisadas y salta a los personajes: ellos no se apagan.
Shader "FLOWSTATE/UI/Stealth Halftone"
{
    Properties
    {
        _Crouch ("Cuánto se agachó", Range(0, 1)) = 0
        _Intensity ("Cuánto está escuchando", Range(0, 1)) = 0
        _Motion ("Cuánto se mueve la onda", Range(0, 1)) = 1
        _Ink ("Tinta", Color) = (.022,.012,.05,1)
        _Echo ("Onda", Color) = (.05,.62,.5,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+39" "RenderType"="Transparent" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask RGB
        Stencil { Ref 1 ReadMask 1 WriteMask 0 Comp NotEqual }

        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Ink, _Echo;
                float _Crouch, _Intensity, _Motion;
            CBUFFER_END

            float4 Vert(uint id : SV_VertexID) : SV_POSITION { return GetFullScreenTriangleVertexPosition(id); }

            // De 0 en el centro a 1 en los costados y 1.26 en las esquinas.
            float Rim(float2 p, float2 extent)
            {
                float2 r = abs(p)/extent;
                return pow(max(r.x*r.x*r.x+r.y*r.y*r.y,1e-6),1/3.0);
            }

            half4 Frag(float4 at : SV_POSITION) : SV_Target
            {
                float2 extent = float2(_ScreenParams.x/_ScreenParams.y,1), p = (at.xy/_ScreenParams.xy*2-1)*extent;
                float pixel = 2/_ScreenParams.y;
                // Trama a 45 grados, y cada punto con el tono de su propio centro.
                const float cell = .036;
                float2 grid = float2(p.x+p.y,p.x-p.y)*.7071/cell, c = (floor(grid)+.5)*cell;
                float rim = Rim(float2(c.x+c.y,c.x-c.y)*.7071,extent);
                float open = 1-(1-_Intensity)*(1-_Intensity);
                float tone = saturate((rim-lerp(1.3,.86,open))/.5);
                // La onda entra por el borde y se gasta antes de llegar al medio.
                float phase = frac(_Time.y*.62), front = lerp(1.2,.5,phase);
                float echo = saturate(1-abs(rim-front)/.13)*smoothstep(.5,.85,front)*(1-smoothstep(.25,.6,tone))*_Intensity*_Motion;
                float radius = .72*sqrt(saturate(tone+.2*echo));
                float dot_ = smoothstep(pixel/cell,-pixel/cell,length(frac(grid)-.5)-radius)*step(.02,tone+.2*echo);

                float veil = saturate(.16*_Crouch+.48*_Intensity+.16*_Intensity*smoothstep(.45,1.2,Rim(p,extent)));
                half3 color = lerp(_Ink.rgb,_Echo.rgb,dot_*echo*.85);
                return half4(color,lerp(veil,.94,dot_));
            }
            ENDHLSL
        }
    }
}
