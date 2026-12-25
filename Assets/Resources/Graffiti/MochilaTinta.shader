// La mancha de graffiti detrás de la mochila. ManchaViva la pinta de verdad, pasada por pasada, sobre un lienzo;
// aquí están las dos partes: mostrar el lienzo sobre el juego y rociar un tramo de spray en él.
Shader "FLOWSTATE/Graffiti/Mochila · Tinta"
{
    Properties
    {
        [PerRendererData] _MainTex ("Papel", 2D) = "white" {}
        _Veil ("Velo sobre el juego", Color) = (.086,.047,.125,.8)
        [HideInInspector] _Lienzo ("Mancha", 2D) = "black" {}
        [HideInInspector] _Anterior ("Mancha anterior", 2D) = "black" {}
        _Queda ("Cuánto queda de la anterior", Range(0,1)) = 0
        _Punta ("Chorro: lugar (xy) y fuerza (z)", Vector) = (0,0,0,0)
        _Niebla ("Color del chorro", Color) = (1,1,1,1)
        _Clock ("Reloj", Float) = 0
        _Scale ("Encuadre (xy) e inclinación (zw)", Vector) = (1,1,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off
        HLSLINCLUDE
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        // Lo que abarca el lienzo, en píxeles de la pantalla de referencia: un poco más que ella.
        static const float2 Canvas = float2(2112,1188);
        float hash(float2 p) { float3 h = frac(p.xyx*float3(.1031,.1030,.0973)); h += dot(h,h.yzx+33.33); return frac((h.x+h.y)*h.z); }
        float noise(float2 p)
        {
            float2 c = floor(p), f = frac(p);
            f = f*f*(3-2*f);
            return lerp(lerp(hash(c),hash(c+float2(1,0)),f.x),lerp(hash(c+float2(0,1)),hash(c+1),f.x),f.y);
        }
        // Gotitas redondas de lata, una por casilla: más ralas mientras más lejos del chorro cae su centro.
        float2 grano(float2 p, float cell, float seed, out float size)
        {
            float2 id = floor(p/cell);
            float h = hash(id+seed);
            size = cell*(.08+.3*h*h);
            return (id+.32+.36*float2(hash(id+seed+3),hash(id+seed+5)))*cell;
        }
        ENDHLSL

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZTest [unity_GUIZTestMode]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            TEXTURE2D(_Lienzo); TEXTURE2D(_Anterior);
            CBUFFER_START(UnityPerMaterial)
                float4 _Veil, _Punta, _Niebla, _Scale;
                float _Queda, _Clock;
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
            float4 Pintura(float2 p)
            {
                float2 uv = p/Canvas+.5;
                float4 old = SAMPLE_TEXTURE2D_LOD(_Anterior,sampler_LinearClamp,uv,0)*_Queda, now = SAMPLE_TEXTURE2D_LOD(_Lienzo,sampler_LinearClamp,uv,0);
                return now+old*(1-now.a);
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = (i.uv-.5)*_Scale.xy*float2(1920,1080)+_Scale.zw*26;
                float4 o = float4(_Veil.rgb*_Veil.a,_Veil.a);
                // Sombra despegada: la mancha flota sobre el juego como el resto de los recortes.
                float drop = .7*Pintura(p+float2(-14,18)).a;
                o = float4(float3(.004,.002,.008)*drop,drop)+o*(1-drop);
                float4 paint = Pintura(p);
                o = paint+o*(1-paint.a);
                // El chorro de la lata: niebla y gotitas que cambian cuadro a cuadro.
                float size, away = length(p-_Punta.xy);
                float2 speck = grano(p,11,floor(_Clock*30)*7.3,size);
                float mist = _Punta.z*(.55*exp(-away*away/7000)+.8*step(hash(floor(p/11)+floor(_Clock*30)),.8*exp(-away*away/16000))*saturate(size-length(p-speck)+.5));
                o = float4(_Niebla.rgb*mist,mist)+o*(1-mist);
                return half4(o.rgb/max(o.a,.001),o.a*i.alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Blend One OneMinusSrcAlpha
            ZTest Always
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            // Cada tramo: de dónde a dónde; color; y boquilla: medio ancho, borde irregular y si es sólo polvo.
            float4 _Tramo[24], _Tinta[24], _Boquilla[24];
            float _Semilla;
            int _Tramos;
            struct Varyings { float4 pos : SV_POSITION; float2 p : TEXCOORD0; };
            Varyings Vert(float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.pos = float4(uv*2-1,0,1);
                #if UNITY_UV_STARTS_AT_TOP
                o.pos.y = -o.pos.y;
                #endif
                o.p = (uv-.5)*Canvas;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.p;
                // El borde y el polvo dependen sólo del lugar: todos los disparos se funden en una misma mancha.
                float ragged = 150*(noise(p*.0075+_Semilla)-.5)+46*(noise(p*.026+_Semilla)-.5)+12*(noise(p*.09)-.5), dust = hash(floor(p/1.1));
                float4 o = 0;
                for (int k=0; k<_Tramos; k++)
                {
                    float2 a = _Tramo[k].xy, v = _Tramo[k].zw-a;
                    float wide = _Boquilla[k].x, rough = _Boquilla[k].y, inside = wide-length(p-a-v*saturate(dot(p-a,v)/max(dot(v,v),1e-3)));
                    if (inside < -260*max(rough,_Boquilla[k].z)-2) continue;
                    float a_;
                    if (_Boquilla[k].z > 0)
                    {
                        float deep = saturate(1+(inside-wide)/(wide*1.25));
                        a_ = step(dust,_Boquilla[k].z*deep*deep);
                    }
                    else
                    {
                        inside += rough*ragged;
                        a_ = saturate(inside+.5);
                        if (rough > 0)
                        {
                            a_ = max(a_,step(dust,.7*exp(min(inside,0)/24)));
                            [unroll] for (int n=0; n<2; n++)
                            {
                                float size, cell = n ? 10 : 25;
                                float2 at = grano(p,cell,n*41+3,size);
                                a_ = max(a_,step(hash(floor(p/cell)+n*17+60+_Semilla),(n ? .8 : .42)*exp(min(wide-length(at-a)+ragged,0)/(n ? 34 : 62)))*saturate(size-length(p-at)+.5));
                            }
                        }
                    }
                    o = float4(_Tinta[k].rgb*a_,a_)+o*(1-a_);
                }
                clip(o.a-.004);
                return o;
            }
            ENDHLSL
        }
    }
}
