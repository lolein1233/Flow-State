// Pintura líquida que da la vuelta a algo para señalarlo: el útil dentro de la mochila o un graffiti recién terminado.
// Todo se dibuja en un solo plano. Usa los mismos trazos con borde oscuro, brillo y chorreo de FichaTrazo.
Shader "FLOWSTATE/Graffiti/Cerco"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI Texture", 2D) = "white" {}
        _Size ("Medio plano (xy) y medio cerco (zw), en la unidad del trazo", Vector) = (1.5,1.5,1,1)
        _Round ("2 es un óvalo; más alto, más cuadrado", Float) = 2.8
        _Width ("Medio ancho del trazo", Float) = .06
        _Beat ("Segundos desde que parte", Float) = 0
        _Leave ("0 en pantalla, 1 se fue", Range(0,1)) = 0
        _Reduced ("Movimiento reducido", Float) = 0
        _Second ("Con el segundo trazo", Float) = 0
        _Main ("Pintura", Color) = (.96,.18,.44,1)
        _Edge ("Borde", Color) = (.48,.06,.24,1)
        _Shine ("Brillo", Color) = (1,.67,.78,1)
        _Main2 ("Pintura 2", Color) = (.31,.92,.77,1)
        _Edge2 ("Borde 2", Color) = (.04,.31,.27,1)
        _Shine2 ("Brillo 2", Color) = (.91,1,.97,1)
        [HideInInspector] _ZTest ("ZTest", Float) = 4
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+60" "RenderType"="Transparent" "DisableBatching"="True" }
        Cull Off ZWrite Off ZTest [_ZTest]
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
                float4 _Size, _Main, _Edge, _Shine, _Main2, _Edge2, _Shine2;
                float _Width, _Beat, _Leave, _Reduced, _Second, _Round;
            CBUFFER_END

            struct Corner { float3 at:POSITION; float2 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; };
            Varyings Vert(Corner v) { Varyings o; o.positionCS = TransformObjectToHClip(v.at); o.uv = v.uv; return o; }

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

            // Un trazo que da más de una vuelta, a pulso: cada vuelta pasa un poco más afuera que la anterior.
            void Loop(inout float4 o, float2 p, float pixel, float from, float way, float turns, float delay, float wide, float seed, float4 main, float4 edge, float4 shine)
            {
                float live = 1-_Reduced;
                float2 q = p/_Size.zw;
                // Entre óvalo y rectángulo: abraza la pieza sin alejarse por los lados.
                float2 far = max(abs(q),1e-4);
                float reach = pow(pow(far.x,_Round)+pow(far.y,_Round),1/_Round);
                float2 rise = pow(far/reach,_Round-1)/_Size.zw;
                float slope = max(length(rise),1e-4);
                float round_ = frac(way*(from-atan2(q.y,q.x))/6.2831853);
                float u = saturate((_Beat-delay)/.62), head = _Reduced > .5 ? turns+.2 : lerp(-.03,turns+.14,1-(1-u)*(1-u)), tail = _Leave*(turns+.25)-.12;
                [unroll] for (int k=0; k<2; k++)
                {
                    float s = round_+k;
                    float line_ = 1+.05*sin(s*5.1+seed)+.035*sin(s*11.3+seed*2.3)+.2*(s-.5)+live*.006*sin(s*21-_Beat*1.9);
                    float away = (reach-line_)/slope;
                    float wet = .5*exp(-pow((head-s-.05)/.06,2))*step(u,.999);
                    // Pincelada: gorda al apoyar, fina donde la mano corre.
                    float load = noise(float2(s*6.1,seed)), rush = .5+.5*sin(s*7.9+seed*3);
                    float width = _Width*wide*(.3+.75*load+.55*rush)*(1+wet)*smoothstep(0,.07,s)*smoothstep(0,.3,min(head,turns)-s+.02)*smoothstep(0,.12,s-tail);
                    if (width <= 0) continue;
                    float rim = width+_Width*.3*saturate(width/(_Width*.35))-abs(away), body = width-abs(away);
                    Over(o,edge.rgb,saturate(rim/pixel+.5));
                    // La luz viene de arriba: sombra abajo, vetas adentro y una raya de brillo cortada.
                    float side = clamp(away/width,-1,1)*clamp(2*dot(rise*sign(q)/slope,float2(-.3,.95)),-1,1);
                    float3 c = lerp(main.rgb,edge.rgb,.5*(1-smoothstep(-.66,-.4,side+.16*sin(31*s-.8*_Beat*live+seed*7))));
                    float vein = noise(float2(s*19-_Beat*.3*live,side*1.6+seed*17));
                    c = lerp(c,edge.rgb,.3*(1-smoothstep(.02,.05,abs(vein-.52))));
                    float streak = (1-smoothstep(.1,.2,abs(side-.42)))*smoothstep(.48,.6,noise(float2(s*21-_Beat*.4*live,seed*5)));
                    Over(o,lerp(c,shine.rgb,streak),saturate(body/pixel+.5));
                }
                // Dos chorreos que cuelgan del borde de abajo.
                [unroll] for (int d=0; d<2; d++)
                {
                    float x = lerp(-.5,.55,hash(float2(d*3.1+1,seed+2)))+d*.12, late = _Beat-delay-.7-.35*d;
                    float long_ = _Width*(3.2+4*hash(float2(d,seed)))*(_Reduced > .5 ? 1 : 1-exp(-1.5*max(0,late)))*(1-smoothstep(.1,.6,_Leave))*step(0,late+_Reduced*9);
                    if (long_ <= 0) continue;
                    float2 top = float2(x,-pow(1-pow(abs(x),_Round),1/_Round)*1.02)*_Size.zw;
                    float2 g = p-top; g.y += clamp(-g.y,0,long_);
                    float gone = saturate((top.y-p.y)/long_), thick = _Width*lerp(.34,.2,gone)+_Width*.2*smoothstep(.75,1,gone);
                    float drip = thick-length(g);
                    Over(o,edge.rgb,saturate((drip+_Width*.14)/pixel+.5));
                    Over(o,main.rgb,saturate(drip/pixel+.5));
                }
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = (i.uv*2-1)*_Size.xy;
                float pixel = max(length(float2(ddx(p.x),ddy(p.x))),1e-5);
                float4 o = 0;
                // El golpe: gotas de tinta y de pintura que salen disparadas hacia afuera y se achican.
                float t = _Beat-.1;
                if (t > 0 && t < 1.1 && _Reduced < .5)
                    for (int n=0; n<18; n++)
                    {
                        float a = 6.2831853*(n+.7*hash(float2(n,3)))/18, h = hash(float2(n,7)), fly = 1-exp(-6*t);
                        float2 dir = float2(cos(a),sin(a));
                        float edge0 = 1/pow(pow(abs(dir.x),_Round)+pow(abs(dir.y),_Round),1/_Round);
                        float2 start = dir*edge0*_Size.zw*1.02, room = _Size.xy-abs(start);
                        float2 at = start+normalize(dir*_Size.wz)*min(room.x,room.y)*(.25+.6*h)*fly;
                        float2 along = p-at, back = normalize(dir*_Size.wz);
                        // Una cola corta que apunta al origen mientras vuela.
                        along += back*clamp(-dot(along,back),0,_Width*5*exp(-7*t));
                        float size = _Width*(.25+.9*h*h)*(1-smoothstep(.45,1.1,t));
                        float3 tone = n%3 == 0 ? float3(.012,.006,.02) : n%3 == 1 || _Second < .5 ? _Main.rgb : _Main2.rgb;
                        // La cola se afina, como una gota tirada.
                        size *= 1-.7*saturate(-dot(p-at,back)/(_Width*5*exp(-7*t)+size));
                        Over(o,tone,saturate((size-length(along))/pixel+.5)*step(1e-4,size));
                    }
                if (_Second > .5) Loop(o,p,pixel,-.7,-1,1.05,.12,.8,5.9,_Main2,_Edge2,_Shine2);
                Loop(o,p,pixel,2.3,1,1.3,0,1,1.3,_Main,_Edge,_Shine);
                clip(o.a-.004);
                return half4(o.rgb,o.a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
