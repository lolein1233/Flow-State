Shader "FLOWSTATE/Graffiti/BackpackStrokes"
{
    Properties
    {
        _Beat ("Seconds after contact", Float) = 0
        _Reduced ("Reduced motion", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+55" "RenderType"="TransparentCutout" "DisableBatching"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            ZTest LEqual ZWrite On Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Beat, _Reduced;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 stroke : TEXCOORD0;
            };

            Varyings Vert(float3 dir : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                float seed = frac(37.73*dir.x + 65.29*dir.y);
                float accent = step(.65,seed);
                float t = saturate((_Beat - .21*accent)/(.59+.17*seed));
                float attack = 1-pow(1-saturate(t*2.9),3);
                float tail = smoothstep(.26,1,t);
                float size = lerp(1,.81,_Reduced);
                float length = (.63 + .68*frac(seed*11.3))*size;
                float start = .36 + .17*seed;
                float tip = start + length * lerp(.62*(1-accent),1,attack);
                float radius = lerp(lerp(start,tip,tail),tip,uv.x);
                float width = (.064+.077*seed)*(1-.5*accent)*(1-tail)*lerp(1,attack,accent);
                float3 tangent = float3(-dir.y,dir.x,0);
                float3 v = dir * radius + tangent * width * (uv.y + uv.x*(seed-.5));
                o.positionCS = TransformObjectToHClip(v);
                o.stroke = float3(uv,seed);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float x = i.stroke.x;
                float seed = i.stroke.z;
                // Angled chisel nib, torn tip and a streak of exposed underpaint.
                float grain = frac(sin(floor(i.stroke.y*9) + seed*37)*452.3);
                float y = i.stroke.y - .18*abs(2*x-1);
                float edge = .89 - .73*x + .13*grain - abs(y);
                float endCut = 1-x - .12*grain - .17*abs(y);
                clip(min(edge,endCut));
                float3 pigment = lerp(float3(1,.014,.13),float3(.026,1,.63),step(.48,seed));
                float3 ink = lerp(float3(.003,.001,.009),pigment,step(.19,edge)*step(.045,endCut));
                float streak = step(abs(y+.1),.25*(1-x)) * step(.08,x);
                ink = lerp(ink,float3(1,.89,.65),streak);
                return half4(ink,1);
            }
            ENDHLSL
        }
    }
}
