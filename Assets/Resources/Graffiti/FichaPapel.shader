// Un papel de borde mordido que aparece detrás de un brochazo de pintura fresca. El trazo se difumina y su pintura revienta en el borde,
// salpicado como el de las fichas. Al irse, todo se recoge en el sentido del brochazo. El color del papel es el de la imagen.
Shader "FLOWSTATE/UI/Ficha papel"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI Texture", 2D) = "white" {}
        _Size ("Papel (xy) y margen alrededor (z), en la unidad de la tarjeta", Vector) = (1200,214,90,0)
        _Beat ("Seconds since it appeared", Float) = 9
        _Leave ("0 en pantalla, 1 se fue", Range(0,1)) = 0
        _Reduced ("Movimiento reducido", Float) = 0
        _Bare ("Sólo el papel, sin pintura", Float) = 0
        _Seed ("Which set of stains", Float) = 0
        _Main ("Pintura", Color) = (.957,.18,.439,1)
        _Edge ("Borde", Color) = (.478,.059,.235,1)
        _Shine ("Brillo", Color) = (1,.667,.776,1)
        _Splat ("Pintura de las teclas usadas y del rastro", Color) = (.306,.918,.769,1)
        _Route ("Rastro al objetivo: desde, hasta, altura y segundos (-1 no hay)", Vector) = (0,0,0,-1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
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
                float4 _Size, _Main, _Edge, _Shine, _Splat, _Route;
                float _Beat, _Leave, _Reduced, _Seed, _Bare;
            CBUFFER_END
            // Una mancha por tecla usada: lugar, segundos desde el golpe y semilla (0 no hay).
            float4 _Hits[6];

            struct Corner { float3 at:POSITION; float4 tint:COLOR; float2 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; float4 tint:COLOR; float2 uv:TEXCOORD0; };

            Varyings Vert(Corner v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.at);
                o.tint = v.tint;
                o.uv = v.uv;
                return o;
            }

            float noise(float2 p)
            {
                float2 c = floor(p), f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(hash(c),hash(c+float2(1,0)),f.x),lerp(hash(c+float2(0,1)),hash(c+1),f.x),f.y);
            }

            // El borde salpicado de las fichas, promediado para que no salga dentado.
            float frame(float2 p, float2 extent, float spread, float fallen, float2 dx, float2 dy)
            {
                const float2 tap[4] = { float2(.125,.375), float2(-.375,.125), float2(.375,-.125), float2(-.125,-.375) };
                float ink = 0;
                [unroll] for (int k=0; k<4; k++) ink += inkFrame(p+dx*tap[k].x+dy*tap[k].y,extent,spread,.45,fallen,_Seed);
                return ink*.25;
            }

            // Pinta encima de lo que ya hay.
            void Over(inout float4 below, float3 c, float a)
            {
                float whole = a+below.a*(1-a);
                below.rgb = whole > .0001 ? (c*a+below.rgb*below.a*(1-a))/whole : c;
                below.a = whole;
            }

            // Reventón de pintura: lenguas desparejas y gotas que salen volando. Hacia abajo es corto, para no tapar la palabra. Positivo adentro.
            float burstOf(float2 p, float age, float seed)
            {
                p.y *= p.y < 0 ? 1.75 : 1;
                float grow = 1-exp(-11*age), turn = atan2(p.y,p.x);
                float tongue = pow(saturate(.5+.5*sin(turn*5+seed*2.3)),5)*(.5+.5*sin(turn*2+seed))+.5*pow(saturate(.5+.5*sin(turn*7-seed*1.7)),7);
                float paint = 47*grow*(.86+.07*sin(turn*3+seed)+.62*tongue)-length(p*float2(.74,1.06));
                [loop] for (int k=0; k<7; k++)
                {
                    float h = hash(float2(k+3,seed*7)), s, c;
                    sincos(k*.9+seed+h*.7,s,c);
                    float2 at = float2(c*1.1,s)*(38+52*h*grow+10*k%3*grow);
                    paint = max(paint,(3+6*hash(float2(seed,k)))*smoothstep(0,.05,age)-length(p-at));
                }
                return paint;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 extent = _Size.xy*.5, p = (i.uv*2-1)*(extent+_Size.z);
                float pixel = max(fwidth(p.x),fwidth(p.y)), live = 1-_Reduced;
                // La mano parte rápido y frena al final. Al irse, todo se recoge desde donde empezó.
                float u = saturate(_Beat/.34), reach = 2*extent.x+110;
                float head = _Reduced > .5 ? extent.x+400 : -extent.x-55+reach*(1-(1-u)*(1-u)), tail = -extent.x-160+_Leave*(reach+220);

                // El papel: contorno mordido, con mordiscos anchos y dientes chicos de tijera.
                float line_ = -extent.y+17+5*sin(p.x*.0071+_Seed)+2.6*sin(p.x*.019+_Seed*2)+live*.8*sin(p.x*.03-_Beat*1.6), drop = p.y-line_;
                float2 away = extent-abs(p);
                float bite = 5+7*noise(p*.021+_Seed)+4*noise(p*.075+_Seed*3)+1.6*noise(p*.31);
                float sheet = min(away.x,away.y)-bite+2;
                // El frente por donde va apareciendo es líquido y va un poco detrás de la punta.
                float curl = 34*(noise(float2(p.y*.017+_Seed,_Beat*3))-.5)+13*(noise(float2(p.y*.06,_Seed+9))-.5)+.1*p.y;
                float front = head-58+curl-p.x, back = p.x-tail-46+curl;
                if (_Bare > .5)
                {
                    float3 plain = i.tint.rgb*(1-.035*noise(p*.9)-.03*noise(p*.05))*lerp(.8,1,smoothstep(0,5,sheet));
                    return half4(plain,saturate(sheet/pixel+.5)*i.tint.a);
                }
                float cut = min(min(sheet,drop),min(front,back));
                half4 o = half4(i.tint.rgb*(1-.035*noise(p*.9)-.03*noise(p*.05)),saturate(cut/pixel+.5));
                // Un canto apenas más oscuro le da cuerpo al papel; la pintura mojada asoma mientras avanza.
                o.rgb *= lerp(.8,1,smoothstep(0,5,sheet));
                float wetEdge = (1-smoothstep(7,7+2*pixel,min(front,back)))*(1-_Reduced)*max(step(u,.999),step(.001,_Leave));
                o.rgb = lerp(o.rgb,_Main.rgb,wetEdge);

                // La pintura del borde: oscura en la orilla y con brillo arriba. Revienta mientras el trazo se borra.
                float burst = _Reduced > .5 ? 1 : saturate((_Beat-.36)/.34);
                if (burst > 0)
                {
                    float2 g = p/250, whole = extent/250-.02, dx = ddx(g), dy = ddy(g);
                    float fallen = .5*smoothstep(.6,1.7,_Beat), here = frame(g,whole,burst,fallen,dx,dy);
                    float deep = frame(g+float2(.006,-.008),whole,burst,fallen,dx,dy)*frame(g-float2(.006,-.008),whole,burst,fallen,dx,dy);
                    float3 tone = lerp(_Edge.rgb,_Main.rgb,.35+.65*deep);
                    tone = lerp(tone,_Shine.rgb,.7*deep*smoothstep(.62,.7,noise(p*.05+3))*(1-frame(g+float2(-.004,.012),whole,burst,fallen,dx,dy)));
                    o.rgb = lerp(o.rgb,tone,here*saturate(burst*4-.4));
                }

                // Lo que el jugador ya usó queda pintado, aunque se salga del papel.
                float inside = saturate(min(front,back)/pixel+.5);
                [loop] for (int n=0; n<6; n++)
                {
                    float4 hit = _Hits[n];
                    if (hit.w < .5 || abs(p.x-hit.x) > 150) continue;
                    float2 q = p-hit.xy;
                    float splat = burstOf(q,hit.z,hit.w);
                    Over(o,_Edge.rgb*.4,saturate((burstOf(q-float2(3,-4),hit.z,hit.w)+2)/pixel+.5)*inside);
                    float3 wet = lerp(_Splat.rgb*.72,_Splat.rgb,smoothstep(-.35,.25,q.y/60+.5*(noise(q*.05+hit.w)-.5)));
                    wet = lerp(wet,1,.75*smoothstep(9,12,splat)*smoothstep(.6,.66,noise(q*.045+hit.w*3))*step(0,q.y));
                    Over(o,wet,saturate(splat/pixel+.5)*inside);
                }
                // Lo que hace esa tecla, en chico: sale un rastro, corre ondeando y revienta en el blanco.
                if (_Route.z > 0 && _Route.w >= 0)
                {
                    float go = saturate(_Route.w/.75), run = _Route.x+(_Route.y-_Route.x)*(1-(1-go)*(1-go)), fade = 1-smoothstep(2.1,2.6,_Route.w);
                    float lane = _Route.z+9*sin(p.x*.045-_Beat*3*live)*smoothstep(0,40,p.x-_Route.x)*smoothstep(0,40,_Route.y-p.x);
                    float x = clamp(p.x,_Route.x+6,max(_Route.x+6,run-6)), trail = (5.2+2.2*sin(p.x*.09-_Beat*7*live)+6*exp(-pow((p.x-run+9)/11,2))*(1-go))-length(float2(p.x-x,p.y-lane));
                    float land = _Route.w-.72, away_ = length(p-float2(_Route.y,_Route.z));
                    if (land > 0)
                    {
                        float swell = 1+.7*exp(-7*land)*cos(land*19);
                        trail = max(trail,8*swell-away_);
                        trail = max(trail,3.6-abs(away_-21*swell));
                        float2 arm = abs(p-float2(_Route.y,_Route.z));
                        trail = max(trail,min(2.6-min(arm.x,arm.y),min(max(arm.x,arm.y)-24*swell,33*swell-max(arm.x,arm.y))));
                    }
                    Over(o,_Edge.rgb*.4,saturate((trail+3)/pixel+.5)*fade*inside);
                    Over(o,_Splat.rgb,saturate(trail/pixel+.5)*fade*inside);
                    if (land > 0) Over(o,_Splat.rgb,saturate((4*(1-land*1.6)-abs(away_-21-95*land))/pixel+.5)*saturate(1-land*1.6)*inside);
                }

                // El brochazo: gordo al apoyar, con carga dispareja, siempre dentro del margen de abajo.
                // Al frenar, la brocha suelta y el final queda en cerdas de distinto largo.
                float hairs = live*smoothstep(.2,.4,_Beat)*(105*noise(float2(drop*.34+_Seed,p.x*.004))+26*noise(float2(drop*.95,_Seed+7)));
                float from = max(-extent.x-16,tail), to = min(extent.x+46,head)-hairs, tip = to-p.x-18;
                float wet = .4*exp(-tip*tip/500)*step(u,.999);
                float width = (8+9*noise(float2(p.x*.0085,_Seed+3))+3*noise(float2(p.x*.031,_Seed)))*(1+wet)*lerp(.72,1,smoothstep(0,190,to-p.x))*(1+.25*exp(-(p.x-from)*.02));
                // Las dos puntas son redondas, como de pincel cargado.
                float close = min(p.x-from,to-p.x), end = 1-saturate(close/lerp(20,46,smoothstep(.2,.4,_Beat)*step(0,p.x)));
                float paint = close < 0 ? -length(float2(drop,close)) : width*sqrt(1-end*end)-abs(drop);
                // Un chorreo corto que baja una vez y se queda.
                float long_ = 30*live*smoothstep(.5,1.5,_Beat)*(1-smoothstep(0,.3,_Leave)), at = -extent.x*.79;
                float2 run = float2(p.x-at,p.y-line_+9);
                float bead = max(3.4-length(float2(run.x,max(run.y,0)+min(run.y+long_,0))),4.6-length(run+float2(0,long_)))*step(.6,long_);
                float k = saturate(.5+.5*(paint-bead)/7);
                if (long_ > .6) paint = lerp(bead,paint,k)+7*k*(1-k);
                // Cinco gotas que se sueltan al frenar, hacia afuera, y se achican.
                [unroll] for (int j=0; j<5; j++)
                {
                    float age = saturate((_Beat-.29-.02*j)/.36);
                    float2 fly = float2(34+15*j-8*(j%2),20-14*j+10*(j%3))*(1-(1-age)*(1-age))-float2(0,18*age*age);
                    float r = (9-1.1*j)*step(.001,age)*(1-age*age)*live;
                    if (r > .5) paint = max(paint,r-length(p-float2(extent.x-20,line_)-fly));
                }
                // Se difumina: pierde el filo, se abre en motas y desaparece.
                float melt_ = _Reduced > .5 ? 1 : smoothstep(.42,.86,_Beat);
                float grain = noise(p*.16+7)*.55+noise(p*.5)*.45, keep = saturate((grain-melt_*1.25+.25)/.25)*(1-melt_);
                float blur = 1+melt_*16;
                float rim = paint+3.4+melt_*7;
                pixel *= blur;
                if (keep > 0 && rim > -pixel)
                {
                    Over(o,_Edge.rgb,saturate(rim/pixel+.5)*keep*(1-melt_));
                    float side = clamp(drop/max(width,1),-1,1);
                    float3 c = lerp(_Main.rgb,_Edge.rgb,.5*(1-smoothstep(-.72,-.4,side+.16*sin(p.x*.06-.8*_Beat*live))));
                    float vein = noise(float2(p.x*.026-_Beat*.35*live,side*1.3+_Seed));
                    c = lerp(c,_Edge.rgb,.16*(1-smoothstep(.02,.08,abs(vein-.52))));
                    // Raya de brillo cortada, que corre lento: lo único que se mueve con la tarjeta quieta.
                    float streak = (1-smoothstep(.12,.24,abs(side-.38)))*smoothstep(.46,.54,noise(float2(p.x*.0135-_Beat*.4*live,_Seed*5)));
                    Over(o,lerp(c,_Shine.rgb,streak),saturate(paint/pixel+.5)*keep);
                }
                return half4(o.rgb,o.a*i.tint.a);
            }
            ENDHLSL
        }
    }
}
