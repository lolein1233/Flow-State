// La pintura líquida que envuelve lo recogido, con la misma receta del logo del menú: salta hacia la cámara recién salida, salpica, y al asentarse
// sigue corriendo con brillo mojado. Son tubos con volumen en un anillo alrededor del objeto: la profundidad decide qué pasa por delante y qué por detrás.
Shader "FLOWSTATE/Graffiti/FichaTrazo"
{
    Properties
    {
        _Beat ("Seconds after contact", Float) = 0
        _Leave ("0 on screen, 1 gone", Range(0,1)) = 0
        _Motion ("Motion amount, 0 is a still", Range(0,1)) = 1
        _Fit ("Scale on narrow screens", Float) = 1
        _Spin ("Turn around the object", Float) = 0
        _Stretch ("Lo que se estira el recorrido, sin deformar el trazo. w: 1 si el anillo va tendido contra un muro", Vector) = (1,1,1,0)
        _Around ("0 pegado a la pantalla; si no, envuelve algo en su sitio y dice cuánto engorda el trazo", Float) = 0
        _Main ("Paint", Color) = (.09,.63,.49,1)
        _Edge ("Shadow and outline", Color) = (.04,.31,.27,1)
        _Lit ("Lit side", Color) = (.31,.92,.77,1)
        _Shine ("Highlight", Color) = (.9,1,.97,1)
        _Bounce ("Light reflected by the sheet", Color) = (.95,.18,.44,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+70" "RenderType"="Transparent" "DisableBatching"="True" }
        ZTest LEqual ZWrite On
        HLSLINCLUDE
        #pragma target 3.0
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _Main, _Edge, _Lit, _Shine, _Bounce, _Stretch;
            float _Beat, _Leave, _Motion, _Fit, _Spin, _Around;
        CBUFFER_END

        // at: ángulo en el anillo, altura y radio (1 es el borde). along: recorrido, vuelta del tubo, grosor y largo total; en una gota, las dos
        // vueltas de la esfera, su radio y -1. when: inicio y fin del trazo, semilla y segundo en que nace ese punto. next: hacia dónde sigue, o vuela.
        struct Point { float3 at:POSITION; float4 along:TEXCOORD0; float4 when:TEXCOORD1; float3 next:TEXCOORD2; };
        struct Varyings { float4 positionCS:SV_POSITION; float4 paint:TEXCOORD0; float3 normal:TEXCOORD1; float3 tangent:TEXCOORD2; float2 seen:TEXCOORD3; };

        #define WIDE .82
        #define DEEP .68

        float hash(float2 p) { float3 h = frac(p.xyx*float3(.1031,.1030,.0973)); h += dot(h,h.yzx+33.33); return frac((h.x+h.y)*h.z); }
        float noise(float2 p)
        {
            float2 c = floor(p), f = frac(p);
            f = f*f*(3-2*f);
            return lerp(lerp(hash(c),hash(c+float2(1,0)),f.x),lerp(hash(c+float2(0,1)),hash(c+1),f.x),f.y);
        }

        // Cuánto encogió FichaTrazo.Nearness lo que se dibujó en ese punto.
        float near(float3 at) { return 1-abs(cos(at.x))*.41*at.z; }

        // Un punto del anillo ya girado, en medias alturas de pantalla a la distancia del objeto; z hacia la cámara.
        // El ancho se fija en pantalla: por mucho que gire, nunca se sale hacia los textos.
        float3 onRing(float3 at, float lift, float half0)
        {
            float s, c;
            sincos(at.x+_Spin,s,c);
            // Tendido, lo recién pintado no salta hacia adentro del dibujo que rodea.
            if (_Around > 0 && _Stretch.w > .5) lift = 0;
            float z = min(c*DEEP*at.z+lift,1.05);
            float depth = clamp(1.6-z*half0,.55,2.16);
            // El aro va inclinado, con la espalda más arriba, y cabecea.
            float tilt = (.1*(1-c)+_Motion*.05*s*sin(_Beat*.8))*step(.001,_Motion), y = at.y+tilt;
            // En su sitio la perspectiva la pone la cámara, y se deshace la que trae el dibujo.
            if (_Around > 0) return float3(WIDE*at.z*s*(1+.35*lift),at.y/near(at)+tilt,z);
            return float3(WIDE*at.z*s*(1+.35*lift)*depth/1.6,y,(1.6-depth)/half0);
        }

        Varyings Vert(Point v)
        {
            Varyings o;
            float2 lens = abs(float2(UNITY_MATRIX_P._m00,UNITY_MATRIX_P._m11));
            float half0 = 1.6/lens.y, seed = v.when.z, width = v.along.z, still = step(_Motion,.001);
            float age = still > .5 ? 99 : _Beat-v.when.w;
            float3 middle, dir, way = 0;
            o.seen = 1;
            if (_Around > 0) width *= _Around/(v.along.w < 0 ? 1 : near(v.at));
            if (v.along.w < 0)
            {
                // Gota: sale disparada, frena, cae y se achica. Las que duran quedan flotando en la órbita.
                float life = v.when.y, t = max(age,0), k = 1-exp(-3.2*t), stays = step(20,life);
                float3 at = v.at+float3(v.next.x*k,v.next.y*k-lerp(.32*t*t,-.03*_Motion*sin(_Beat*1.3+seed*9),stays),0);
                middle = onRing(at,v.next.z*k*lerp(1,.2,stays),half0);
                width *= smoothstep(0,.09,age)*lerp(1-smoothstep(.45*life,life,age),1+.12*_Motion*sin(_Beat*2.3+seed*20),stays)*(1-smoothstep(0,.7,_Leave));
                if (still > .5 && stays < .5) width = 0;
                float s, c, a, b;
                sincos(v.along.x,s,c);
                sincos(v.along.y,a,b);
                dir = float3(c*b,a,s*b);
                o.paint = float4(v.along.x*.2+seed,v.along.y*.3,saturate(1-age),seed);
            }
            else
            {
                float s = v.along.x, whole = v.along.w, u = still > .5 ? 1 : saturate((_Beat-v.when.x)/max(.01,v.when.y-v.when.x));
                // La mano parte rápido y frena al final. Al irse, el trazo se recoge desde donde empezó.
                float head = lerp(-.02,whole+.12,1-(1-u)*(1-u)), tail = _Leave*(whole+.2)-.1;
                // Recién salida salta hacia la cámara y cae en su sitio. Un chorreo lento sólo baja.
                float lift = _Motion*.5*step(v.when.y-v.when.x,1)*smoothstep(-.05,.06,age)*(1-smoothstep(.06,.62,age));
                float3 at = v.at+float3(.025*_Motion*sin(s*4.2+_Beat*1.2+seed*3),.017*_Motion*sin(s*5.5-_Beat*2.1+seed*9)+.16*lift,0);
                middle = onRing(at,lift,half0);
                way = onRing(at+v.next*.012,lift,half0)-middle;
                if (_Around > 0) way *= _Stretch.xyz;
                way /= max(length(way),1e-5);
                // Bultos que viajan por dentro: eso es lo que hace que se vea correr.
                float run = frac(s*.62-_Beat*.24*_Motion+seed*.37)-.5, around = v.along.y;
                float lumps = .9+.62*exp(-run*run*42)+.15*sin(s*15+around+seed*5-_Beat*.9*_Motion)+.09*sin(s*37-around*2+seed);
                lumps += .9*exp(-pow(abs(head-s-.05)/.045,2))*step(u,.999);
                width *= lumps*sqrt(saturate((head-s)/.06))*sqrt(saturate((s-tail)/.08));
                float sa, ca;
                sincos(around,sa,ca);
                float turn = v.at.x+_Spin;
                float3 away = float3(sin(turn),0,cos(turn));
                float3 up = normalize(cross(way,away)+float3(0,1e-4,0));
                away = cross(up,way);
                dir = away*ca*.86+up*sa;
                o.paint = float4(s,around,exp(-max(age,0)*2.3),seed);
                o.seen = float2(head-s,s-tail);
            }
            #ifdef RIM
            // El contorno es el mismo tubo, más gordo y corrido hacia abajo: grueso en la sombra y fino a la luz, como línea de tinta.
            float body = saturate(width/.012);
            width += .0115*body;
            middle += float3(.0025,-.0045,-.004)*body;
            #endif
            if (_Around > 0) middle *= _Stretch.xyz;
            float3 p = middle+dir*width;
            o.normal = dir;
            o.tangent = way;
            // El dibujo mira por +z del objeto, que se orienta hacia la cámara: su derecha es la izquierda del anillo.
            if (_Around > 0)
            {
                o.positionCS = TransformObjectToHClip(float3(-p.x,p.y,p.z));
                // La luz se mide desde la cámara, aunque el anillo esté tendido.
                o.normal = mul((float3x3)UNITY_MATRIX_V,TransformObjectToWorldNormal(float3(-dir.x,dir.y,dir.z)));
                o.tangent = dot(way,way) > 0 ? mul((float3x3)UNITY_MATRIX_V,TransformObjectToWorldDir(float3(-way.x,way.y,way.z))) : 0;
                return o;
            }
            float depth = 1.6-p.z*half0*_Fit;
            float2 seen = p.xy*_Fit*1.6/depth+float2(0,-.29*_Fit);
            o.positionCS = mul(UNITY_MATRIX_P,float4(seen*depth/lens.y,-depth,1));
            return o;
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            HLSLPROGRAM
            #define RIM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target
            {
                clip(min(i.seen.x,i.seen.y));
                return half4(_Edge.rgb*.35,1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            // Ondas de la superficie, que corren a lo largo. Se usa el seno de la vuelta para que el tubo no muestre costura.
            float skin(float s, float around, float seed)
            {
                float2 p = float2(s*7-_Beat*.55*_Motion,sin(around+seed)*1.1+seed*13);
                return noise(p)+.4*noise(p*2.7+5);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                clip(min(i.seen.x,i.seen.y));
                float s = i.paint.x, around = i.paint.y, wet = i.paint.z*_Motion, seed = i.paint.w;
                float3 n = normalize(i.normal), side = normalize(cross(n,i.tangent)+1e-5);
                float here = skin(s,around,seed);
                // Las gotas, sin dirección, quedan lisas.
                n = normalize(n-dot(i.tangent,i.tangent)*(i.tangent*(skin(s+.02,around,seed)-here)*1.5+side*(skin(s,around+.25,seed)-here)*.9));
                const float3 light = normalize(float3(-.38,.74,.56));
                float facing = dot(n,light)+.1*(here-.7), shine = dot(n,normalize(light+float3(0,0,1)));
                // Tres tonos de tinta con el corte apenas blando.
                float3 c = lerp(_Edge.rgb,_Main.rgb,smoothstep(-.22,-.02,facing));
                c = lerp(c,_Lit.rgb,smoothstep(.5,.72,facing));
                // Vetas de pigmento sin mezclar.
                c = lerp(c,_Edge.rgb,.38*(1-smoothstep(.015,.05,abs(noise(float2(s*5-_Beat*.3*_Motion,sin(around)*1.4+seed*17))-.52)))*step(facing,.5));
                // El papel se refleja en la panza, y el contraluz despega el borde.
                float rim = pow(saturate(1-n.z),2.2);
                c += _Bounce.rgb*.42*smoothstep(.25,.95,-n.y)*(.35+rim);
                c += _Lit.rgb*.3*rim*saturate(n.y+.3);
                // Brillo de pintura mojada, y un destello que no deja de recorrerla.
                float gleam = exp(-pow(abs(frac(s*.42-_Beat*.33*_Motion+seed*.61)-.5)*8,2))*_Motion;
                float spot = smoothstep(.955-.05*gleam-.05*wet,.972-.04*gleam-.04*wet,shine);
                c = lerp(c,_Shine.rgb,saturate(spot+.3*pow(saturate(shine),14)*(.35+wet+gleam)));
                return half4(c,1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
