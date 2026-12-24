// Modo sigilo: pintura fresca que entra desde las esquinas y enmarca la pantalla. Es una sola masa con volumen,
// un labio menta donde termina, chorreos que nacen de ella y unas pocas gotas. El centro queda siempre limpio.
Shader "FLOWSTATE/UI/Stealth Halftone"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI Texture", 2D) = "white" {}
        _Intensity ("Cuánto entró", Range(0, 1)) = 0
        _Fall ("Cuánto bajaron los chorreos", Range(0, 1)) = 0
        _Reduced ("Movimiento reducido", Float) = 0
        _Body ("Pintura", Color) = (.075,.042,.135,1)
        _Vein ("Lomo de la pintura", Color) = (.255,.153,.435,1)
        _Glint ("Brillo del lomo", Color) = (.62,.53,.86,1)
        _Lip ("Capa de menta", Color) = (.09,.627,.494,1)
        _Rim ("Contorno", Color) = (.02,.075,.085,1)
        _Shine ("Brillo de la menta", Color) = (.306,.918,.769,1)
        _Spark ("Destello", Color) = (.91,1,.969,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask RGB

        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Body, _Vein, _Glint, _Lip, _Rim, _Shine, _Spark;
                float _Intensity, _Fall, _Reduced;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS);
                output.uv = uv;
                return output;
            }

            float hash1(float n) { return frac(sin(n*127.1+3.7)*43758.5453); }
            float hash2(float2 p) { float3 h = frac(p.xyx*float3(.1031,.1030,.0973)); h += dot(h,h.yzx+33.33); return frac((h.x+h.y)*h.z); }
            float wave(float x) { float c = floor(x), f = frac(x); f = f*f*f*(f*(f*6-15)+10); return lerp(hash1(c),hash1(c+1),f); }
            float noise(float2 p)
            {
                float2 c = floor(p), f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(hash2(c),hash2(c+float2(1,0)),f.x),lerp(hash2(c+float2(0,1)),hash2(c+1),f.x),f.y);
            }
            // Une dos formas como líquido.
            float melt(float a, float b, float k) { float h = saturate(.5+.5*(a-b)/k); return lerp(b,a,h)+k*h*(1-h); }

            // x en medias pantallas, largo y radio del chorreo. Ninguno en el centro ni sobre el cartel de objetivo.
            static const float3 Drips[6] = { float3(-.945,.09,.019), float3(.365,.06,.013), float3(.53,.15,.021), float3(.615,.08,.0165), float3(.79,.115,.017), float3(.915,.17,.0235) };
            // Lóbulos que rompen el contorno cerca de las esquinas: x en medias pantallas, y, radio.
            static const float3 Lobes[8] = { float3(-.965,.63,.1), float3(-.98,-.46,.09), float3(-.72,-.975,.085), float3(-.945,-.86,.13), float3(.985,.47,.085), float3(.79,-.985,.095), float3(.965,-.66,.105), float3(.95,.84,.13) };
            // x en medias pantallas, y, radio.
            static const float3 Drops[9] = { float3(-.862,.575,.017), float3(-.885,.49,.0105), float3(-.855,-.62,.0135), float3(-.79,-.76,.0105), float3(-.655,-.83,.011),
                float3(.855,.42,.0125), float3(.86,-.56,.016), float3(.8,-.7,.0105), float3(.69,-.82,.0115) };

            // Metros de pintura hacia adentro del contorno, en medias alturas de pantalla: positivo dentro.
            float field(float2 p, float2 extent)
            {
                float2 a = abs(p), away = extent-a;
                float live = 1-_Reduced, breath = .006*live*sin(_Time.y*1.5708);
                // Ondas anchas con una ondulación menor. Cada lado tiene su grosor.
                float along = p.x*2.6, up = p.y*2.7;
                float top = .1+.055*(wave(along+11)-.5)+.03*(wave(along*2.7+4)-.5);
                float bottom = lerp(.034,.074,smoothstep(.3,.62,a.x/extent.x))+.02*(wave(along*1.7+40)-.5)+.045*exp(-49*(p.x/extent.x+.74)*(p.x/extent.x+.74))+.035*exp(-64*(p.x/extent.x-.66)*(p.x/extent.x-.66));
                float left = .085+.045*(wave(up+23)-.5)+.02*(wave(up*2.6+7)-.5)+.032*exp(-25*(p.y+.28)*(p.y+.28));
                float right = .085+.045*(wave(up+61)-.5)+.02*(wave(up*2.4+17)-.5)+.036*exp(-25*(p.y-.2)*(p.y-.2));
                // Entra desde las esquinas y se junta en los centros, con un poco de vuelo.
                float corner = exp(-1.5*max(away.x,away.y));
                float still = step(.5,_Reduced), u = max(still,saturate(_Intensity*1.75-.75*(1-corner)))-1;
                float gone = .3*(-u*u*(2.1*u+1.1));
                float f = melt(melt((p.y > 0 ? top : bottom)-away.y,(p.x < 0 ? left : right)-away.x,.1),.19-length(away),.1);
                [unroll] for (int n=0; n<8; n++) f = melt(f,Lobes[n].z-length((p-float2(Lobes[n].x*extent.x,Lobes[n].y))*(n%2 ? float2(1.15,.8) : float2(.95,1))),.085);
                f += breath-gone;
                if (p.y > .3)
                {
                    [unroll] for (int i=0; i<6; i++)
                    {
                        float x = Drips[i].x*extent.x, fall = max(still,saturate(_Fall*1.7-.7*hash1(i+2))), len = Drips[i].y*fall*(2-fall), thick = Drips[i].z*smoothstep(0,.4,fall);
                        float lead = extent.y-top-len, d = p.x-x-.004*sin(p.y*19+i*2);
                        // Cuello que se angosta y punta redonda más gorda.
                        float body = thick*lerp(.92,.6,saturate((p.y-lead)/.08))-length(float2(d,min(0,p.y-lead)));
                        float tip = thick-length(float2(d,p.y-lead)*float2(1,.86));
                        f = melt(f,melt(body,tip,.012),.05);
                    }
                }
                float pop = max(still,saturate(_Intensity*3-2));
                [unroll] for (int j=0; j<9; j++)
                    f = max(f,Drops[j].z*pop*(2-pop)-length((p-float2(Drops[j].x*extent.x,Drops[j].y))*float2(1,j%2 ? .84 : 1.08)));
                return f;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 extent = float2(_ScreenParams.x/_ScreenParams.y,1), p = (input.uv*2-1)*extent;
                float2 away = extent-abs(p);
                if (min(away.x,away.y) > .44) return 0;
                float pixel = 1.2/_ScreenParams.y, f = field(p,extent);
                if (f < -.03) return 0;
                const float e = .003;
                float2 slope = float2(field(p+float2(e,0),extent)-f,field(p+float2(0,e),extent)-f)/e;
                float steep = length(slope), live = 1-_Reduced;
                float2 out_ = -slope/max(steep,.2);
                pixel *= max(steep,.5);
                // La luz viene de arriba y de la imagen: todo el canto recibe algo.
                float facing = dot(out_,float2(-.35,.94)), lit = .5+.5*facing;

                // Bajo la pintura asoma una capa de menta: fina en partes, acumulada en otras, siempre con contorno oscuro.
                float pool = noise(p*2.3+7)+.35*(noise(p*6.1+2)-.5), coat = .0075+.034*smoothstep(.42,.86,pool);
                // Los chorreos y las gotas son de pura menta.
                float loose = smoothstep(.1,.15,min(away.x,away.y));
                float across = saturate((f-.0035)/lerp(coat,.018,loose));
                coat += .04*loose;
                float3 mint = lerp(_Lip.rgb,_Rim.rgb,.55*smoothstep(.55,1,across+.25*(1-lit)));
                float streak = noise(float2(p.x*5+.12*_Time.y*live,p.y*5));
                mint = lerp(mint,_Shine.rgb,smoothstep(.25,.75,lit)*(1-smoothstep(.16,.3,abs(across-.36)))*smoothstep(.34,.46,streak));
                mint = lerp(mint,_Spark.rgb,(1-smoothstep(.05,.13,abs(across-.33)))*smoothstep(.62,.68,streak)*smoothstep(.45,.8,lit));

                // La pintura de encima: lomo redondeado, vetas y un reflejo largo y cortado.
                float deep = f-.0035-coat, ridge = saturate(deep/.055);
                float flow = noise(p*float2(3.1,4.3)+float2(.05,-.09)*_Time.y*live+noise(p*7)*.8);
                float3 body = lerp(_Body.rgb,_Vein.rgb,(1-ridge)*(1-ridge)*(.35+.65*lit)+.28*smoothstep(.36,.56,flow)*(1-smoothstep(.56,.8,flow)));
                float run = noise(float2(p.x*3.4-.1*_Time.y*live,p.y*3.4+5)), gloss = (1-smoothstep(.0022,.0052,abs(deep-.015-.005*noise(p*9))))*smoothstep(.5,.6,run);
                body = lerp(body,_Glint.rgb,gloss*(.35+.65*lit));

                float3 c = lerp(mint,_Rim.rgb*.5,smoothstep(coat-pixel,coat+pixel,f-.0035));
                c = lerp(c,body,smoothstep(.0035-pixel,.0035+pixel,deep));
                c = lerp(_Rim.rgb,c,smoothstep(.0035-pixel,.0035+pixel,f));

                // Una sombra corta despega la pintura de la imagen. Sin movimiento todo se funde; con él, sólo el último instante.
                float paint = saturate(f/pixel+.5), shadow = .35*smoothstep(-.026,0,f), alpha = paint+shadow*(1-paint);
                return half4(c*paint/max(alpha,1e-4),alpha*(_Reduced > .5 ? _Intensity : saturate(_Intensity*6)));
            }
            ENDHLSL
        }
    }
}
