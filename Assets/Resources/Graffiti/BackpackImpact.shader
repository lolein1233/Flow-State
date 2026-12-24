Shader "FLOWSTATE/Graffiti/BackpackImpact"
{
    Properties
    {
        _BaseMap ("Pigment", 2D) = "white" {}
        _Dye ("Dye", Color) = (1,1,1,1)
        _Beat ("Seconds after contact", Float) = 0
        _Reduced ("Reduced motion", Float) = 0
        _Clear ("Seconds until the real finish returns", Float) = 1.03
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Transparent+60" }
        HLSLINCLUDE
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4x4 _InkSpace;
                float4 _Dye;
                float4 _Centre;
                float _Beat, _Reduced, _Clear;
            CBUFFER_END
        ENDHLSL

        // Corte de sticker alrededor del objeto entero.
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZWrite On ZTest LEqual Cull Front
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Vert(float3 positionOS : POSITION) : SV_POSITION
            {
                float3 world = TransformObjectToWorld(positionOS);
                float3 away = world - _Centre.xyz;
                world += away / max(length(away),.001) * _Centre.w * smoothstep(0,.12,_Beat);
                return TransformWorldToHClip(world);
            }

            half4 Frag() : SV_Target { return half4(.008,.004,.014,1); }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            ZWrite On ZTest LEqual Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            Varyings Vert(float3 positionOS : POSITION, float3 normalOS : NORMAL, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.world = TransformObjectToWorld(positionOS);
                o.positionCS = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(normalOS);
                o.uv = uv;
                return o;
            }

            float hash(float2 p)
            {
                float3 h = frac(p.xyx * float3(.1031,.1030,.0973));
                h += dot(h,h.yzx + 33.33);
                return frac((h.x+h.y)*h.z);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                const float3 black = float3(.006,.003,.016);
                const float3 mint = float3(.045,1,.68);
                const float3 pink = float3(1,.026,.195);
                const float3 paper = float3(1,.89,.65);
                float3 base = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb * _Dye.rgb;
                float3 normal = normalize(i.normal);
                float3 view = GetWorldSpaceNormalizeViewDir(i.world);
                float facing = saturate(dot(normal,view));
                float light = dot(normal,normalize(float3(.52,.84,-.23)));
                float value = dot(base,float3(.3,.6,.1));
                float3 local = mul(_InkSpace,float4(i.world,1)).xyz;
                float2 p = local.xy + local.z * float2(.29,.14);
                float t = _Beat;
                float hit = (1-smoothstep(.105,.15,t))*(1-_Reduced);
                float wave = smoothstep(.09,.65,t);
                float2 grid = float2(p.x+p.y,p.y-p.x)*16;
                float dotSize = .36 - .17*light;
                float aa = clamp(fwidth(grid.x)*.5,.035,.32);
                float dots = 1-smoothstep(dotSize-aa,dotSize+aa,length(frac(grid)-.5));

                // A stencilled colour split with a ragged spray edge and running paint.
                float2 q = float2(p.x+.35*p.y,p.y-.35*p.x);
                float grain = hash(floor(q * 154));
                float column = hash(float2(floor(p.x*27),19));
                float drip = smoothstep(.25,1.15,t)*step(.76,column)*.26*column;
                float streak = hash(floor(q * float2(4,97)));
                float band = q.y + .09*streak + drip + .04*grain - wave*1.78 + .28;
                float3 dye = lerp(pink,mint,step(band,0));
                float slash = frac(q.y * 2.6 + .16*streak - .42*wave);
                dye = lerp(dye,black,step(slash,.25));
                dye = lerp(dye,pink,step(slash,.095)*wave);
                dye = lerp(dye,paper,step(abs(band),.06));
                float3 shade = lerp(black,dye,step(.36,light+.28*facing+.32*value));
                shade = lerp(shade,black,.94*dots);
                shade = lerp(shade,paper,step(.46,value));
                shade = lerp(shade,mint,step(facing,.37));
                shade = lerp(shade,paper,step(facing,.18));
                // Give dyed tools their own stencil so the can and the notebook
                // remain legible when they pass in front of the printed fabric.
                float3 tool = lerp(black,pink,step(.055,value));
                tool = lerp(tool,mint,step(_Dye.r,_Dye.g*.7));
                tool = lerp(tool,paper,step(.43,value));
                tool = lerp(tool,black,step(facing,.54));
                tool = lerp(tool,paper,step(facing,.24));
                tool = lerp(tool,paper,step(.8,facing)*step(.22,light)*dots*.46);
                shade = lerp(shade,tool,step(min(_Dye.r,min(_Dye.g,_Dye.b)),.96));

                // One held negative exposure. Reduced motion goes straight to the print.
                float3 negative = lerp(paper,black,step(.31,light+.65*value));
                negative = lerp(negative,pink,step(facing,.29));

                // Tres dibujos distintos antes de quedar en serigrafía. A 12 cuadros por segundo sólo
                // algunos retazos se adelantan al siguiente: parece redibujado, sin parpadear entero.
                float3 sketch = lerp(black,paper,step(frac((p.x+p.y)*11+.3*streak),.16+.3*step(light,.1)));
                sketch = lerp(sketch,mint,step(facing,.3));
                float3 stencil = lerp(black,paper,step(.2,light+.3*grain));
                float3 throwup = lerp(pink,mint,step(.5,frac(p.x*1.7-p.y*2.3)));
                throwup = lerp(throwup,black,step(light,-.1)*step(.4,dots+grain*.3));
                // La mochila se queda impresa a dos tintas: su tela oscura no se leería sobre la portada.
                if (_Clear > 50)
                {
                    float tone = light+.42*facing;
                    float3 print = tone > .4 ? paper : tone > .2 ? lerp(paper,black,dots) : black;
                    print = lerp(print,mint,step(facing,.24));
                    shade = lerp(print,tool,step(min(_Dye.r,min(_Dye.g,_Dye.b)),.96));
                }
                float ahead = step(.76,hash(floor(p*5)+floor(t*12)*7))*(1-smoothstep(1.2,1.45,t));
                float style = _Reduced > .5 ? 3 : min(3,floor(t/.36)+ahead);
                shade = style < .5 ? sketch : style < 1.5 ? stencil : style < 2.5 ? throwup : shade;
                float3 ink = lerp(shade,negative,hit);
                float clear = smoothstep(_Clear,_Clear+.64,t);
                float reveal = smoothstep(.0,.14,clear*2.5 - p.y -.19*streak - .14);
                float3 fabric = base * (.36 + .53*saturate(light)) + .015;
                return half4(lerp(ink,fabric,reveal),1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
