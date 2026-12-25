// La pantalla del reproductor: la canción que suena pintada como una onda de graffiti que pasa bajo la aguja, sobre una mancha que late con ella.
Shader "FLOWSTATE/Reproductor/Pantalla"
{
    Properties
    {
        [PerRendererData] _MainTex ("Papel", 2D) = "white" {}
        _Paint ("Pintura de la canción", Color) = (.957,.18,.439,1)
        _Dark ("Su borde", Color) = (.478,.059,.235,1)
        _Light ("Su brillo", Color) = (1,.667,.776,1)
        _Song ("Avance (x), fracción de barra (y), primera barra (z), golpe (w)", Vector) = (0,0,0,0)
        _State ("Reloj (x), cuánto suena (y), volumen (z), segundos desde el cambio (w)", Vector) = (0,1,.5,9)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../Graffiti/Tinta.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Paint, _Dark, _Light, _Song, _State;
            CBUFFER_END
            float _Barras[44];
            static const float3 Ink = float3(.0080,.0037,.0144), Bone = float3(.9216,.8388,.6445), Mint = float3(.0762,.8228,.5520);
            static const float2 Size = float2(572,612);
            static const float Pitch = 15;

            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(float3 at : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(at);
                o.uv = uv;
                return o;
            }
            float noise(float2 p)
            {
                float2 c = floor(p), f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(hash(c),hash(c+float2(1,0)),f.x),lerp(hash(c+float2(0,1)),hash(c+1),f.x),f.y);
            }
            float cloud(float2 p) { return noise(p)*.6+noise(p*2.7+9)*.28+noise(p*7+5)*.12; }
            float capsule(float2 p, float2 a, float2 b, float r) { float2 v = b-a; return length(p-a-v*saturate(dot(p-a,v)/max(dot(v,v),1e-3)))-r; }
            float melt(float a, float b, float k) { float h = saturate(.5+.5*(b-a)/k); return lerp(b,a,h)-k*h*(1-h); }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = (i.uv-.5)*Size;
                float soft = max(fwidth(p.y),fwidth(p.x))*.75;
                float beat = _Song.w, live = _State.y, boil = floor(_State.x*7);
                float3 paint = lerp(dot(_Paint.rgb,float3(.3,.5,.2))*float3(.9,.8,1.15),_Paint.rgb,.25+.75*live), light = lerp(Bone*.6,_Light.rgb,.25+.75*live);

                // Muro: tinta con una trama de puntos que crece hacia abajo.
                float3 c = lerp(Ink,float3(.028,.010,.052),saturate(.5+p.y/700));
                float2 grid = mul(float2x2(.8,.6,-.6,.8),p)/13, cell = frac(grid)-.5;
                c = lerp(c,_Dark.rgb*.55,smoothstep(soft/13,-soft/13,length(cell)-.42*saturate(-.12-p.y/420+.15*beat)));

                // La mancha de la canción, que late con el golpe.
                float2 q = p-float2(0,12);
                float reach = 205+52*beat+130*(cloud(p*.011+3)-.5)+26*(noise(p*.05)-.5)-length(q*float2(.72,1.18));
                float dust = hash(floor(p*1.25)+3);
                float stain = max(smoothstep(-soft,soft,reach),step(dust,.55*exp(min(reach,0)/22)));
                float3 blot = lerp(_Dark.rgb,paint*.55,step(hash(floor(p*1.25)+40),.75*smoothstep(-20,190,reach)*(.5+.5*noise(p*.02))));
                c = lerp(c,blot*lerp(.55,1,live),stain);

                // La onda: barras gordas que se funden; lo que ya sonó queda pintado y chorrea.
                float2 w = q+1.3*float2(noise(p*.06+boil)-.5,noise(p*.06+boil+50)-.5)*2;
                float at = w.x/Pitch+21+_Song.y-.5;
                float wave = 1e3, shine = 1e3;
                for (int n=-2; n<=2; n++)
                {
                    int k = clamp((int)round(at)+n,0,43);
                    float x = (k-21-_Song.y+.5)*Pitch, near = exp(-x*x/1400);
                    float tall = 5+112*_Barras[k]*(1+.16*near*beat);
                    wave = melt(wave,capsule(w,float2(x,-tall),float2(x,tall),4.7+1.2*near),3);
                    shine = min(shine,capsule(w,float2(x-1.6,tall*.35),float2(x-1.6,tall*.86),1.1));
                    float luck = hash(float2(_Song.z+k,7));
                    if (x < 0 && luck > .55 && tall > 26)
                    {
                        // Se detiene antes de la línea del avance.
                        float run = min(min(-x*.42,30+95*hash(float2(_Song.z+k,9))),145-tall)*live;
                        wave = melt(wave,min(capsule(w,float2(x,-tall),float2(x,-tall-run),2.1),length(w-float2(x,-tall-run))-3.6),4);
                    }
                }
                float done = smoothstep(1,-1,w.x);
                c = lerp(c,Bone,smoothstep(soft,-soft,wave-9.5));
                c = lerp(c,Ink,smoothstep(soft,-soft,wave-6));
                float fade = saturate(.5+w.y/190);
                float grit = step(hash(floor(p*1.25)+90),.55*smoothstep(.45,.95,fade));
                float3 sung = lerp(lerp(paint,_Dark.rgb*1.6,.45*smoothstep(.45,.1,fade)),light,grit);
                float3 next = lerp(Bone,Bone*float3(.62,.52,.66),smoothstep(.52,.44,fade));
                c = lerp(c,lerp(next,sung,done),smoothstep(soft,-soft,wave));
                c = lerp(c,lerp(1,float3(1,.95,.93),done),smoothstep(soft,-soft,shine)*lerp(.35,.9,done)*step(wave,-1));

                // La aguja.
                float2 h = float2(q.x+1.5*(noise(float2(q.y*.03,boil))-.5),q.y);
                float needle = min(capsule(h,float2(0,-128),float2(0,128),1.6),max(abs(h.x)*.9+(136-h.y)*.55-10,h.y-144));
                c = lerp(c,Ink,smoothstep(soft,-soft,needle-4));
                c = lerp(c,Mint,smoothstep(soft,-soft,needle));

                // El avance: un rayón de plumón sobre una línea fina.
                float2 b = p-float2(0,-158);
                b.y += 2.4*(noise(float2(p.x*.035,2))-.5);
                float rail = capsule(b,float2(-248,0),float2(248,0),1.6), end = lerp(-248,248,_Song.x);
                float mark = min(capsule(b,float2(-248,0),float2(end,0),4.6+1.6*noise(float2(p.x*.09,8))),length(b-float2(end,0))-(9+2.5*beat));
                c = lerp(c,Bone*.55,smoothstep(soft,-soft,rail));
                c = lerp(c,Ink,smoothstep(soft,-soft,mark-4));
                c = lerp(c,paint,smoothstep(soft,-soft,mark));

                // El volumen: diez rayas que crecen.
                float2 v = p-float2(142,247);
                float tick = clamp(floor(v.x/12.5+.5),0,9), high = 5+2.5*tick, x = tick*12.5;
                float bar = capsule(v,float2(x,0),float2(x+1.2*sin(tick*5),high*2),3.2);
                float on = step(tick+.5,_State.z*10);
                c = lerp(c,Ink,smoothstep(soft,-soft,bar-3.5));
                c = lerp(c,lerp(Bone*.22,Mint,on),smoothstep(soft,-soft,bar));

                // Otra canción: un manchón tapa todo y se abre con la nueva.
                float t = _State.w;
                if (t < .9)
                {
                    float r = length(p*float2(1,.9)), rag = 120*(cloud(p*.012+20)-.5)+20*(noise(p*.07)-.5);
                    float grow = 520*saturate(t/.24), hole = 560*pow(saturate((t-.3)/.5),1.6);
                    float cover = min(grow+rag-r,t < .3 ? 1e3 : r-hole-rag);
                    float over = max(smoothstep(-soft,soft,cover),step(dust,.6*exp(min(cover,0)/20)));
                    c = lerp(c,lerp(_Paint.rgb,_Light.rgb,step(hash(floor(p*1.25)+90),.5*smoothstep(-100,260,p.y-p.x*.3))),over);
                }

                // Vidrio: un reflejo corto y las esquinas más oscuras.
                float glass = p.x*.55+p.y;
                c += .05*(smoothstep(300,302,glass)-smoothstep(372,374,glass)+smoothstep(388,389,glass)-smoothstep(402,403,glass));
                float2 rim = abs(p)/Size*2;
                c *= 1-.45*pow(max(rim.x,rim.y),9);
                return half4(c,1);
            }
            ENDHLSL
        }
    }
}
