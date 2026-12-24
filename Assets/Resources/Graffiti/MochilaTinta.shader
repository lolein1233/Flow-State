// El fondo de la mochila: la pintura del útil elegido se vuelca desde una esquina, hace un charco detrás de la mochila y corre hasta su nombre.
// Es una sola masa líquida. Al cambiar de útil, el color nuevo brota de su boca y tapa al anterior.
Shader "FLOWSTATE/Graffiti/Mochila · Tinta"
{
    Properties
    {
        [PerRendererData] _MainTex ("Papel", 2D) = "white" {}
        _Veil ("Velo sobre el juego", Color) = (.086,.047,.125,.72)
        _Body ("Pintura", Color) = (.08,.5,.42,1)
        _Light ("Brillo", Color) = (.31,.92,.77,1)
        _Edge ("Borde", Color) = (.04,.31,.27,1)
        _Body2 ("Pintura anterior", Color) = (.08,.5,.42,1)
        _Light2 ("Brillo anterior", Color) = (.31,.92,.77,1)
        _Edge2 ("Borde anterior", Color) = (.04,.31,.27,1)
        _Spout ("De dónde brota (xy) y cuánto avanzó (z)", Vector) = (300,100,1,0)
        _Pour ("Vertido", Range(0,1)) = 1
        _Tongue ("Lengua hacia el nombre", Range(0,1)) = 1
        _Fall ("Chorreos", Range(0,1)) = 1
        _Clock ("Reloj", Float) = 0
        _Scale ("Encuadre (xy) e inclinación (zw)", Vector) = (1,1,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Veil, _Body, _Light, _Edge, _Body2, _Light2, _Edge2, _Spout, _Scale;
                float _Pour, _Tongue, _Fall, _Clock;
            CBUFFER_END

            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half alpha : COLOR; };

            Varyings Vert(float3 at : POSITION, float2 uv : TEXCOORD0, half4 color : COLOR)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(at);
                o.uv = uv;
                o.alpha = color.a;
                return o;
            }

            float hash(float2 p) { float3 h = frac(p.xyx*float3(.1031,.1030,.0973)); h += dot(h,h.yzx+33.33); return frac((h.x+h.y)*h.z); }
            float noise(float2 p)
            {
                float2 c = floor(p), f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(hash(c),hash(c+float2(1,0)),f.x),lerp(hash(c+float2(0,1)),hash(c+1),f.x),f.y);
            }
            float melt(float a, float b, float k) { float h = saturate(.5+.5*(a-b)/k); return lerp(b,a,h)+k*h*(1-h); }
            // Tramo de grosor variable entre dos puntos. Positivo adentro.
            float run(float2 p, float2 a, float2 b, float from, float to)
            {
                float2 v = b-a;
                float t = saturate(dot(p-a,v)/max(dot(v,v),1));
                return lerp(from,to,t)-length(p-a-v*t);
            }

            static const float3 Drips[3] = { float3(-40,150,15), float3(395,215,20), float3(640,95,12) };
            static const float3 Drops[12] = { float3(-250,310,17), float3(-205,362,8), float3(-318,262,7), float3(-300,-235,13), float3(-372,-190,7), float3(-235,-318,8),
                float3(905,-210,16), float3(872,-292,8), float3(840,90,9), float3(120,470,9), float3(-930,-62,10), float3(-820,-88,6) };

            // Pintura en píxeles de la pantalla de referencia: positiva adentro.
            float field(float2 p)
            {
                float pour = 1-pow(1-saturate(_Pour*1.5),3), spread = 1-pow(1-saturate(_Pour*1.35-.35),2), tongue = 1-pow(1-_Tongue,2);
                float sway = 5*sin(_Clock*.9+p.x*.006);
                float2 q = p-float2(310,4);
                q = float2(.978*q.x-.208*q.y,.208*q.x+.978*q.y);
                float2 size = float2(520,398)*lerp(.05,1,spread);
                float f = (1-length(q/size))*min(size.x,size.y)+(66*(noise(p*.0052+3)-.5)+30*(noise(p*.0135+9)-.5))*spread+sway*.6;
                f = melt(f,run(p,float2(1010,620),lerp(float2(1010,620),float2(560,240),pour),150,112)-14*noise(p*.011+20),90);
                if (_Tongue > 0)
                {
                    float2 tip = lerp(float2(-60,60),float2(-890,104),tongue);
                    float wave = 16*sin(p.x*.0078+1.2)+9*sin(p.x*.021);
                    f = melt(f,run(p-float2(0,wave),float2(-60,60),tip,112,74)+22*(noise(p*.014+31)-.5)+sway*.4,84);
                }
                [unroll] for (int i=0; i<3; i++)
                {
                    float fall = saturate(_Fall*1.5-.25*i), len = Drips[i].y*fall*(2-fall), thick = Drips[i].z*smoothstep(0,.3,fall);
                    float2 d = p-float2(Drips[i].x+3*sin(p.y*.02+i),-318);
                    f = melt(f,max(thick*.68-length(float2(d.x,max(d.y,0)+min(d.y+len,0))),thick-length((d+float2(0,len))*float2(1,.86))),34);
                }
                [unroll] for (int j=0; j<12; j++)
                    f = max(f,Drops[j].z*saturate(spread*2-1)-length((p-Drops[j].xy)*float2(1,j%2 ? .84 : 1.1)));
                return f;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = (i.uv-.5)*_Scale.xy*float2(1920,1080)+_Scale.zw*26;
                float pixel = max(fwidth(p.x),fwidth(p.y)), f = field(p);
                const float e = 3;
                float2 slope = float2(field(p+float2(e,0))-f,field(p+float2(0,e))-f)/e;
                float steep = length(slope);
                float2 out_ = -slope/max(steep,.25);
                pixel *= max(steep,.5);

                // El color nuevo avanza desde la boca del útil con un frente líquido.
                float front = _Spout.z*2100-length(p-_Spout.xy)-120*(noise(p*.007+5)-.5)-46*(noise(p*.02)-.5);
                float fresh = _Spout.z > .999 ? 1 : saturate(front/pixel+.5);
                float3 body = lerp(_Body2.rgb,_Body.rgb,fresh), shine = lerp(_Light2.rgb,_Light.rgb,fresh), edge = lerp(_Edge2.rgb,_Edge.rgb,fresh);
                // La orilla del frente trae más pintura.
                float lip = _Spout.z > .999 ? 0 : fresh*(1-smoothstep(0,26,front));

                float lit = saturate(.5+.6*dot(out_,float2(-.35,.94)));
                float ridge = saturate(f/70), roll = (1-ridge)*(1-ridge);
                float2 drift = float2(.014,-.022)*_Clock;
                float flow = noise(p*float2(.0042,.0066)+drift+noise(p*.011)*.9), veins = smoothstep(.4,.56,flow)*(1-smoothstep(.56,.76,flow));
                float3 c = lerp(body,edge,.42*veins+.5*roll*(1-lit));
                c = lerp(c,shine,.34*roll*lit);
                // Brillos largos y cortados, cerca de la orilla y sobre las ondas de adentro.
                float cut = noise(p*.0072+float2(.03*_Clock,4)), band = 1-smoothstep(2.4,5.2,abs(f-24-7*noise(p*.02)));
                c = lerp(c,shine,band*smoothstep(.46,.54,cut)*(.25+.75*lit));
                float inner = abs(flow-.61)/max(fwidth(flow),.0008);
                c = lerp(c,shine,.5*(1-smoothstep(1.2,2.6,inner))*smoothstep(.5,.6,noise(p*.0055+17))*smoothstep(50,95,f));
                c = lerp(c,shine,.75*lip);
                c = lerp(edge*.55,c,smoothstep(7-pixel,7+pixel,f));

                float paint = saturate(f/pixel+.5), shade = .42*smoothstep(-34,0,f);
                float3 back = lerp(_Veil.rgb,float3(.004,.002,.008),shade);
                float veil = max(_Veil.a,shade);
                float alpha = paint+veil*(1-paint);
                return half4(lerp(back,c,paint/max(alpha,.001)),alpha*i.alpha);
            }
            ENDHLSL
        }
    }
}
