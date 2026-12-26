// Una flecha de graffiti: cuerpo curvo que se pinta de un tirón, punta gorda, contorno de tinta, canto de papel, brillo y chorreo.
Shader "FLOWSTATE/Graffiti/Flecha de aerosol"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI Texture", 2D) = "white" {}
        _Main ("Pintura", Color) = (1,.2,.25,1)
        _Beat ("Segundos desde que parte", Float) = 9
        _Seed ("Semilla", Float) = 0
        _Reduced ("Movimiento reducido", Float) = 0
        _Tip ("Sólo la punta, como una v; si no, la flecha con cuerpo", Float) = 0
        // 4 en una pared; 8 en la pantalla.
        [HideInInspector] _ZTest ("ZTest", Float) = 4
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest [_ZTest]
        Offset -1, -1
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Tinta.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Main;
                float _Beat, _Seed, _Reduced, _Tip;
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
            void Over(inout float4 o, float3 c, float a) { float w = a+o.a*(1-a); o.rgb = w > .0001 ? (c*a+o.rgb*o.a*(1-a))/w : c; o.a = w; }
            // Triángulo hacia abajo, con las puntas redondas.
            float Head(float2 p, float half_, float tall)
            {
                p.x = abs(p.x);
                float2 a = float2(0,0), b = float2(half_,tall), e = b-a, w = p-a;
                float2 side = w-e*saturate(dot(w,e)/dot(e,e));
                float2 top = float2(max(p.x-half_,0),p.y-tall);
                bool inside = p.y < tall && e.x*w.y-e.y*w.x > 0;
                float d = min(length(side),length(top));
                return inside ? -d : d;
            }

            // Punta de letra gorda: el filo de abajo cae recto a la punta, el de arriba hace la muesca, y las alas terminan cortadas en sesgo.
            // El ala derecha sale más larga: así la hace una mano.
            float Barbs(float2 q)
            {
                float x = abs(q.x), wing = q.x > 0 ? .7 : .6, along = x/wing;
                float low = -.74+.86*x+.16*x*x, high = -.1+.74*x-.05*sin(along*3.14);
                float cut = (x-wing+.42*(q.y-.1))*.92;
                return max(max((low-q.y)*.74,(q.y-high)*.8),cut)+.012*sin(q.y*17+_Seed*5)*along;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // La punta queda en (0,-.93); arriba termina el cuerpo.
                float2 p = float2((i.uv.x*2-1)*.8,i.uv.y*2-1);
                // Con aire para el bloque y el canto de papel.
                if (_Tip > .5) p *= 1.16;
                float pixel = max(length(float2(ddx(p.y),ddy(p.y))),1e-4), live = 1-_Reduced;
                float2 q = p+.016*(float2(noise(p*7+_Seed*9),noise(p*7+4+_Seed*9))-.5)*2;
                float go = _Reduced > .5 ? 1 : saturate(_Beat/.26);
                go = 1-(1-go)*(1-go);
                float d = 9, along = 0, block = 9;
                float2 last = float2(-.46,.8);
                // El cuerpo: una curva que baja, da un quiebre y cae derecho a la punta.
                [unroll] for (int k=1; k<=14 && _Tip < .5; k++)
                {
                    float s = k/14.0;
                    float2 at = float2(-.46*(1-s)*(1-s)*(1-s)+.62*3*s*(1-s)*(1-s)*.62-.34*3*s*s*(1-s)*.62,lerp(.8,-.34,s)+.13*sin(s*3.14));
                    float2 e = at-last, w = q-last;
                    float t = saturate(dot(w,e)/dot(e,e));
                    float here = (k-1+t)/14.0;
                    if (here <= go+.001)
                    {
                        float thick = lerp(.075,.17,here)*(1+.12*sin(here*9+_Seed));
                        float r = length(w-e*t)-thick;
                        if (r < d) { d = r; along = here; }
                    }
                    last = at;
                }
                // La punta revienta cuando el cuerpo llega.
                float pop = _Reduced > .5 ? 1 : saturate((_Beat-.22)/.12);
                pop = pop*(1+.9*(1-pop));
                if (_Tip > .5)
                {
                    d = Barbs(q);
                    // Un chorreo largo y otro corto, con su gota.
                    [unroll] for (int n=0; n<2; n++)
                    {
                        float2 g = p-float2((n == 0 ? -.36 : .3)*(_Seed%2 < 1 ? 1 : -1),-.2);
                        float len = n == 0 ? .5 : .34;
                        g.y += clamp(-g.y,0,len);
                        d = min(d,length(g)-lerp(.028,.05,smoothstep(.6,1,saturate((-.2-p.y)/len))));
                    }
                    block = Barbs(q-float2(.075,-.085));
                }
                else if (pop > .01)
                {
                    float2 h = (q-float2(0,-.9))/pop;
                    float tip = (Head(h,.52,.56)-.045)*pop;
                    d = min(d,tip);
                }
                // Chorreos desde las alas y el quiebre.
                [unroll] for (int n=0; n<3 && _Tip < .5; n++)
                {
                    float x = n == 0 ? -.4 : n == 1 ? .37 : .1, top = n == 2 ? .1 : -.4;
                    float late = _Reduced > .5 ? 1 : 1-exp(-2.2*max(0,_Beat-.45-.12*n));
                    float len = (.16+.2*hash(float2(n,_Seed+3)))*late;
                    float2 g = p-float2(x,top);
                    g.y += clamp(-g.y,0,len);
                    if (late > .02) d = min(d,length(g)-lerp(.02,.034,saturate((top-p.y)/max(len,.01))));
                }
                float4 o = 0;
                // Polvo de lata alrededor.
                float mist = exp(-max(d,0)*9)*.5*smoothstep(.1,.3,_Beat+_Reduced*9);
                float2 cell = floor(p*70); float2 off = frac(p*70)-.5;
                float speck = step(length(off),.2+.28*hash(cell+_Seed))*step(hash(cell+7),mist*1.2);
                Over(o,_Main.rgb,saturate(speck*.95+mist*.28));
                float3 ink = float3(.012,.006,.02), paper = float3(.93,.84,.65);
                Over(o,paper,saturate((.088-min(d,block))/pixel+.5));
                Over(o,ink,saturate((.058-min(d,block))/pixel+.5));
                // El canto del bloque, en el mismo rojo más hondo.
                Over(o,_Main.rgb*float3(.42,.1,.3),saturate(-(block+.012)/pixel+.5)*step(.03,d));
                // Pintura: más oscura abajo a la derecha, con brillo arriba a la izquierda.
                float side = noise(p*5+_Seed)*.05;
                float2 grad = float2(ddx(d),ddy(d));
                float lit = dot(normalize(grad+1e-6),normalize(float2(-.6,_ProjectionParams.x < 0 ? -.8 : .8)));
                float3 body = lerp(_Main.rgb,_Main.rgb*float3(.5,.16,.3),smoothstep(.1,.5,-lit)*smoothstep(-.085-side,-.05-side,d));
                body = lerp(body,float3(1,.72,.7),smoothstep(.35,.6,lit)*smoothstep(-.085,-.07,d)*(1-smoothstep(-.05,-.035,d))*step(.4,noise(p*9+3)));
                Over(o,body,saturate(-d/pixel+.5));
                clip(o.a-.004);
                return half4(o.rgb,o.a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
