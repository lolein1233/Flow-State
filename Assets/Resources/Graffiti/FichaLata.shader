// Una lata acostada. La foto se ve tal cual y se corta en tres: los extremos conservan su forma y el tramo del medio se estira lo que pida el texto.
// Del tinte de la RawImage sólo se usa la transparencia.
Shader "FLOWSTATE/UI/Ficha lata"
{
    Properties
    {
        [PerRendererData] _MainTex ("Foto de la lata", 2D) = "white" {}
        _Size ("Lata entera (xy) y margen alrededor (z), en la unidad de la tarjeta", Vector) = (1200,240,150,0)
        _Cut ("Fondo y boquilla: ancho de cada uno, y dónde los corta la foto (0..1)", Vector) = (70,170,.2,.5)
        _Tip ("Desde el borde derecho: boquilla que se hunde y punta. Altura de la punta", Vector) = (99,6,-6,0)
        _Press ("Cuánto está hundida la boquilla", Range(0,1)) = 0
        _Puff ("Segundos desde el último disparo", Float) = 9
        _Beat ("Seconds since it appeared", Float) = 9
        _Reduced ("Movimiento reducido", Float) = 0
        _Seed ("Para que dos disparos no salgan iguales", Float) = 0
        _Main ("Pintura", Color) = (.957,.18,.439,1)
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

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _Size, _Cut, _Tip, _Main, _Splat, _Route;
                float _Press, _Puff, _Beat, _Reduced, _Seed;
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

            // La foto, en la medida de la tarjeta. Las derivadas van fijas: en los cortes el salto pediría la imagen más chica.
            float4 can(float2 p, float2 dx, float2 dy)
            {
                float2 half_ = _Size.xy*.5, scale = float2(_Cut.z/_Cut.x,1/_Size.y);
                float x = p.x+half_.x, end = _Size.x-x;
                // La boquilla baja y la cúpula la tapa.
                float sunk = _Press*7;
                if (end < _Tip.x) end -= sunk;
                float u = x < _Cut.x ? x*scale.x : end < _Cut.y ? 1-end*(1-_Cut.w)/_Cut.y :
                    lerp(_Cut.z,_Cut.w,(x-_Cut.x)/(_Size.x-_Cut.x-_Cut.y));
                float2 uv = float2(u,p.y/_Size.y+.5);
                float4 c = SAMPLE_TEXTURE2D_GRAD(_MainTex,sampler_MainTex,uv,dx*scale,dy*scale);
                c.a *= step(0,uv.x)*step(uv.x,1)*step(0,uv.y)*step(uv.y,1);
                return c;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 extent = _Size.xy*.5, p = (i.uv*2-1)*(extent+_Size.z), dx = ddx(p), dy = ddy(p);
                float pixel = max(fwidth(p.x),fwidth(p.y)), live = 1-_Reduced;
                float2 tip = float2(extent.x-_Tip.y,_Tip.z);
                float4 o = float4(_Main.rgb,0);

                // El disparo: una nube que se abre hacia la derecha.
                float2 q = p-tip;
                if (_Puff < 1.6 && live > .5)
                {
                    float front = 250*(1-exp(-6*_Puff)), wide = 9+.5*max(q.x,0), side = q.y/wide;
                    float swirl = noise(q*.035-float2(_Puff*5,_Seed))*.6+noise(q*.09-float2(_Puff*8,3))*.4;
                    float cloud = smoothstep(1.15,.1,abs(side)+.55*(swirl-.4))*smoothstep(-4,8,q.x)*smoothstep(front,front*.45,q.x)*smoothstep(_Size.z+20,_Size.z*.35,q.x)*(1-smoothstep(.3,1.15,_Puff));
                    float drop = saturate((dots(q-float2(front*.8,0),11,.75*saturate(1.2-abs(side)),_Seed+floor(_Puff*2))-.15)/pixel+.5)*step(0,q.x)*step(q.x,front)*(1-smoothstep(.3,.9,_Puff))*smoothstep(_Size.z+10,_Size.z*.5,q.x);
                    Over(o,lerp(_Main.rgb,1,.25*swirl),saturate(cloud*1.25));
                    Over(o,_Main.rgb,drop);
                }

                // La lata, con su sombra dura.
                float4 shade = can(p-float2(9,-10),dx,dy), body = can(p,dx,dy);
                Over(o,float3(.035,.015,.05),shade.a*.85);
                // Un reflejo la recorre de lado a lado cada tanto, como cuando se la gira en la mano.
                float sweep = p.x+p.y*.35-lerp(-extent.x-200,extent.x+200,frac(_Beat/4.6)*2.4);
                float metal = min(body.g,body.b);
                body.rgb += live*(exp(-sweep*sweep/2600)*(.05+.35*metal)+.5*exp(-sweep*sweep/260)*metal);
                Over(o,body.rgb,body.a);

                // Lo que el jugador ya usó queda pintado sobre la etiqueta.
                [loop] for (int n=0; n<6; n++)
                {
                    float4 hit = _Hits[n];
                    if (hit.w < .5 || abs(p.x-hit.x) > 150) continue;
                    float2 d = p-hit.xy;
                    float splat = burstOf(d,hit.z,hit.w);
                    float3 wet = lerp(_Splat.rgb*.72,_Splat.rgb,smoothstep(-.35,.25,d.y/60+.5*(noise(d*.05+hit.w)-.5)));
                    wet = lerp(wet,1,.75*smoothstep(9,12,splat)*smoothstep(.6,.66,noise(d*.045+hit.w*3))*step(0,d.y));
                    Over(o,wet,saturate(splat/pixel+.5));
                }
                // Lo que hace esa tecla, en chico: sale un rastro, corre ondeando y revienta en el blanco.
                if (_Route.w >= 0)
                {
                    float go = saturate(_Route.w/.75), run = _Route.x+(_Route.y-_Route.x)*(1-(1-go)*(1-go)), fade = 1-smoothstep(2.1,2.6,_Route.w);
                    float wave = _Route.z+9*sin(p.x*.045-_Beat*3*live)*smoothstep(0,40,p.x-_Route.x)*smoothstep(0,40,_Route.y-p.x);
                    float x = clamp(p.x,_Route.x+6,max(_Route.x+6,run-6)), trail = (5.2+2.2*sin(p.x*.09-_Beat*7*live)+6*exp(-pow((p.x-run+9)/11,2))*(1-go))-length(float2(p.x-x,p.y-wave));
                    float land = _Route.w-.72, gap = length(p-float2(_Route.y,_Route.z));
                    if (land > 0)
                    {
                        float swell = 1+.7*exp(-7*land)*cos(land*19);
                        trail = max(trail,8*swell-gap);
                        trail = max(trail,3.6-abs(gap-21*swell));
                        float2 arm = abs(p-float2(_Route.y,_Route.z));
                        trail = max(trail,min(2.6-min(arm.x,arm.y),min(max(arm.x,arm.y)-24*swell,33*swell-max(arm.x,arm.y))));
                    }
                    Over(o,_Splat.rgb,saturate(trail/pixel+.5)*fade);
                    if (land > 0) Over(o,_Splat.rgb,saturate((4*(1-land*1.6)-abs(gap-21-95*land))/pixel+.5)*saturate(1-land*1.6));
                }
                return half4(o.rgb,o.a*i.tint.a);
            }
            ENDHLSL
        }
    }
}
