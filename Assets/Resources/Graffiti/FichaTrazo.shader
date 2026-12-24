// El trazo de pintura que envuelve lo recogido. Es una cinta en un anillo alrededor del objeto: se dibuja a lo largo de su recorrido, como un graffiti,
// y después gira y sigue corriendo. Lo que pasa por detrás del objeto lo tapa la profundidad, sea cual sea el modelo.
Shader "FLOWSTATE/Graffiti/FichaTrazo"
{
    Properties
    {
        _Beat ("Seconds after contact", Float) = 0
        _Leave ("0 on screen, 1 gone", Range(0,1)) = 0
        _Reduced ("Reduced motion", Float) = 0
        _Fit ("Scale on narrow screens", Float) = 1
        _Spin ("Turn around the object", Float) = 0
        _Main ("Paint", Color) = (.09,.63,.49,1)
        _Edge ("Dark rim", Color) = (.04,.31,.27,1)
        _Shine ("Highlight", Color) = (.31,.92,.77,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+70" "RenderType"="Transparent" "DisableBatching"="True" }
        ZTest LEqual ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
        HLSLINCLUDE
        #pragma target 3.0
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _Main, _Edge, _Shine;
            float _Beat, _Leave, _Reduced, _Fit, _Spin;
        CBUFFER_END

        // Posición alrededor del objeto, en medias alturas de pantalla a su distancia; z hacia la cámara. next: hacia dónde sigue el trazo.
        struct Point { float3 at:POSITION; float4 along:TEXCOORD0; float4 when:TEXCOORD1; float3 next:TEXCOORD2; };
        struct Varyings { float4 positionCS:SV_POSITION; float4 paint:TEXCOORD0; float2 seen:TEXCOORD1; float lit:TEXCOORD2; };

        float hash(float2 p) { float3 h = frac(p.xyx*float3(.1031,.1030,.0973)); h += dot(h,h.yzx+33.33); return frac((h.x+h.y)*h.z); }
        float noise(float2 p)
        {
            float2 c = floor(p), f = frac(p);
            f = f*f*(3-2*f);
            return lerp(lerp(hash(c),hash(c+float2(1,0)),f.x),lerp(hash(c+float2(0,1)),hash(c+1),f.x),f.y);
        }

        // along: recorrido, lado (-1..1), medio ancho y largo total del trazo. when: compensación del ancho, -, inicio y fin en segundos.
        // Un punto del anillo ya girado, visto desde la cámara: xy en medias alturas de pantalla, z en metros.
        float3 seenFrom(float3 p, float half0)
        {
            float s, c;
            sincos(_Spin,s,c);
            p.xz = float2(p.x*c+p.z*s,p.z*c-p.x*s);
            // Apenas inclinado, como un aro que cabecea.
            p.y += .22*p.x*_Spin*.35;
            float depth = min(2.2,1.6-p.z*half0*_Fit);
            return float3((p.xy*_Fit)*1.6/depth+float2(0,-.29*_Fit),depth);
        }
        Varyings Vert(Point v)
        {
            Varyings o;
            float s = v.along.x, side = v.along.y, half0 = v.along.z, whole = v.along.w;
            float u = saturate((_Beat-v.when.z)/max(.01,v.when.w-v.when.z));
            // La mano parte rápido y frena al final. Al irse, el trazo se recoge desde donde empezó.
            float head = _Reduced > .5 ? whole+1 : lerp(-.02,whole+.16,1-(1-u)*(1-u));
            float tail = _Leave*(whole+.2)-.1;
            float live = 1-_Reduced;
            // Pintura fresca: la punta va gorda y el resto respira.
            float wet = .45*exp(-pow((head-s-.05)/.07,2))*step(u,.999);
            float width = half0*(1+wet+live*.1*sin(s*13-_Beat*2.1))*smoothstep(0,.09,head-s)*smoothstep(0,.12,s-tail);
            // El borde oscuro es la misma cinta, más ancha y pintada antes: así los cruces se funden como líquido.
            #ifdef RIM
            width += .0095*saturate(width/.01);
            #endif
            float2 lens = abs(float2(UNITY_MATRIX_P._m00,UNITY_MATRIX_P._m11));
            float half1 = 1.6/lens.y;
            float3 here = seenFrom(v.at,half1), ahead = seenFrom(v.at+v.next*.01,half1);
            // La cinta mira siempre a la cámara, aunque el recorrido se vaya hacia el fondo.
            float2 way = ahead.xy-here.xy;
            float2 normal = normalize(float2(-way.y,way.x)+float2(0,1e-5));
            float2 p = here.xy+normal*(side*width*v.when.x*1.6/here.z*_Fit+live*.007*sin(s*8-_Beat*1.5+v.when.z*9));
            o.positionCS = mul(UNITY_MATRIX_P,float4(p*here.z/lens.y,-here.z,1));
            o.paint = float4(s,side,width,v.when.z);
            o.seen = float2(head-s,s-tail);
            // Qué borde de la cinta mira a la luz, que viene de arriba. Cambia de a poco en las curvas, sin cortes.
            o.lit = clamp(2*dot(normal,float2(-.3,.95)),-1,1);
            return o;
        }

        ENDHLSL
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            HLSLPROGRAM
            #define RIM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target
            {
                clip(min(i.seen.x,i.seen.y));
                float width = max(i.paint.z,.0005), edge = (1-abs(i.paint.y))*width;
                return half4(_Edge.rgb,smoothstep(0,max(fwidth(edge),.0006)*1.4,edge));
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target
            {
                clip(min(i.seen.x,i.seen.y));
                float s = i.paint.x, side = i.paint.y, width = max(i.paint.z,.0005), live = 1-_Reduced;
                float edge = (1-abs(side))*width;
                side *= i.lit;
                float alpha = smoothstep(0,max(fwidth(edge),.0006)*1.4,edge);
                // Más oscura por abajo, con vetas que corren lento dentro de la pintura.
                float shade = 1-smoothstep(-.62,-.36,side+.18*sin(23*s-.8*_Beat*live+i.paint.w*7));
                float3 c = lerp(_Main.rgb,_Edge.rgb,.55*shade);
                float flow = noise(float2(s*8-_Beat*.3*live,side*1.8+i.paint.w*17));
                c = lerp(c,_Edge.rgb,.35*(1-smoothstep(.03,.03+fwidth(flow)*1.5,abs(flow-.52)))*step(.014,width));
                // Brillo de pintura fresca: rayas finas y cortadas del lado de la luz.
                float streak = (1-smoothstep(.08,.08+fwidth(side)*1.5,abs(side-.42))) * step(.6,abs(i.lit));
                streak *= smoothstep(.5,.62,noise(float2(s*9-_Beat*.4*live,i.paint.w*5)))*step(.009,width);
                return half4(lerp(c,_Shine.rgb,streak),alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
