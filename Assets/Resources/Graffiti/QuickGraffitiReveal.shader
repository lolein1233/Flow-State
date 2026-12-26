Shader "FLOWSTATE/Graffiti/Quick Painted Artwork"
{
    Properties
    {
        _MainTex ("Artwork", 2D) = "white" {}
        _UVRect ("Sprite UV rectangle", Vector) = (0,0,1,1)
        _RotateArtwork ("Rotate trimmed artwork", Float) = 0
        // Pasadas de la lata: rojo, cuánta pintura; verde, qué tan fresca.
        [HideInInspector] _Paint ("Spray passes", 2D) = "white" {}
        [HideInInspector] _Before ("Passes at layer start", 2D) = "black" {}
        [HideInInspector] _Size ("Metres", Vector) = (2,1,0,0)
        [HideInInspector] _Nozzle ("Jet on the wall", Vector) = (0,0,1,0)
        [HideInInspector] _Spray ("Overspray", Color) = (1,1,1,0)
        [HideInInspector] _Finish ("Last touch", Range(0,1)) = 0
        [HideInInspector] _Drip ("Drips", Range(0,1)) = 0
        [HideInInspector] _Guide ("Template of what is left", Range(0,1)) = 0
        _Opacity ("Opacity", Range(0,1)) = 1
        _Tint ("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+10" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_Paint); TEXTURE2D(_Before);
            float4 _Paint_TexelSize;
            CBUFFER_START(UnityPerMaterial)
            float4 _UVRect, _MainTex_TexelSize, _Size, _Nozzle;
            half4 _Tint, _Spray;
            float _RotateArtwork, _Finish, _Drip, _Opacity, _Guide;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; float2 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; };
            Varyings Vert(Attributes i)
            {
                Varyings o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.uv = i.uv; return o;
            }
            float Seed(float2 p) { return frac(sin(dot(p,float2(12.9898,78.233)))*43758.5453); }
            float Cloud(float2 p)
            {
                float2 q = floor(p), f = frac(p); f = f*f*(3.0-2.0*f);
                return lerp(lerp(Seed(q),Seed(q+float2(1,0)),f.x),lerp(Seed(q+float2(0,1)),Seed(q+1.0),f.x),f.y);
            }
            float2 ArtUV(float2 face)
            {
                float2 art = _RotateArtwork > 0.5 ? float2(1.0-face.y, face.x) : face;
                float2 uv = _UVRect.xy + art*_UVRect.zw;
                return clamp(uv, _UVRect.xy + _MainTex_TexelSize.xy*0.5, _UVRect.xy + _UVRect.zw - _MainTex_TexelSize.xy*0.5);
            }
            bool Solid(float x, float y) { return SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, ArtUV(float2(x,y)), 0).a > 0.8; }
            // Ruido girado en cada escala, para que nunca se note su cuadrícula.
            float Haze(float2 p)
            {
                float2 a = float2(p.x*0.8-p.y*0.6,p.x*0.6+p.y*0.8), b = float2(p.x*0.28+p.y*0.96,p.y*0.28-p.x*0.96);
                return Cloud(a)*0.5+Cloud(b*2.3+7.0)*0.32+Cloud(a*5.1+19.0)*0.18;
            }
            // Gotas redondas de lata, una por casilla. Positivo dentro de la gota, en la unidad de p.
            float Drops(float2 p, float seed, float size)
            {
                float2 id = floor(p);
                float2 at = id+0.3+0.4*float2(Seed(id+seed),Seed(id+seed+5.0));
                return size*(0.35+0.65*Seed(id+seed+11.0))-length(p-at);
            }
            // El mapa de pasadas es chico: se lee con una curva suave, no con sus cuadros.
            float2 Passes(TEXTURE2D_PARAM(map,smp), float2 uv)
            {
                float2 size = _Paint_TexelSize.zw, p = uv*size-0.5, i = floor(p), f = p-i;
                float2 w0 = (1-f)*(1-f)*(1-f)/6, w1 = (4-6*f*f+3*f*f*f)/6, w3 = f*f*f/6, w2 = 1-w0-w1-w3;
                float2 g0 = w0+w1, g1 = w2+w3, h0 = (i-0.5+w1/g0)/size, h1 = (i+1.5+w3/g1)/size;
                return (SAMPLE_TEXTURE2D_LOD(map,smp,h0,0).rg*g0.x+SAMPLE_TEXTURE2D_LOD(map,smp,float2(h1.x,h0.y),0).rg*g1.x)*g0.y
                    +(SAMPLE_TEXTURE2D_LOD(map,smp,float2(h0.x,h1.y),0).rg*g0.x+SAMPLE_TEXTURE2D_LOD(map,smp,h1,0).rg*g1.x)*g1.y;
            }
            // Carga completa, sólido; en la orilla se deshace en gotas redondas.
            float Reveal(float load, float2 p, float haze)
            {
                float core = smoothstep(0.4,0.58,load+0.34*(haze-0.5));
                float2 a = float2(p.x*0.8-p.y*0.6,p.x*0.6+p.y*0.8), b = float2(p.x*0.28+p.y*0.96,p.y*0.28-p.x*0.96);
                float size = min(0.34,1.1*load), drops = max(Drops(a*38.0,3.0,size),Drops(b*52.0,31.0,size)), fine = max(Drops(b*83.0,47.0,size),Drops(a*117.0,61.0,size));
                float edge = smoothstep(0.03,0.16,load);
                return max(core,edge*max(smoothstep(-0.04,0.05,drops),smoothstep(-0.06,0.08,fine)));
            }

            half4 Frag(Varyings i):SV_Target
            {
                // El plano mira hacia afuera del muro: visto de frente, su derecha queda a la izquierda.
                float2 face = float2(1.0-i.uv.x, i.uv.y), metres = face*_Size.xy;
                half4 art = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, ArtUV(face));
                // Bajo la pieza sólo hay chorreados.
                art.a *= step(0.0,face.y);
                float2 spray = Passes(TEXTURE2D_ARGS(_Paint,sampler_LinearClamp), i.uv);
                float before = Passes(TEXTURE2D_ARGS(_Before,sampler_LinearClamp), i.uv).r;
                // En una pieza grande la gota crece con ella.
                float2 at_ = metres/max(1.0,_Size.x/2.4);
                float haze = Haze(at_*13.0);
                // El último toque cierra los huecos que dejaron las pasadas.
                float load = max(spray.r, _Finish);
                float shown = Reveal(load, at_, haze), kept = Reveal(before, at_, haze);

                // Recién puesta brilla y se ve más clara; al secar toma su color. Terminada, ya no queda nada fresco.
                half wet = spray.g*(1.0-_Finish)*_Spray.a;
                half3 colour = art.rgb*(1.0+0.2*wet) + 0.05*wet;
                colour += 0.05*wet*smoothstep(0.42,0.75,Haze(at_*float2(3.2,7.0)));

                float alpha = art.a*shown, base = art.a*kept;
                // Motas sueltas alrededor del trazo, más ralas hacia el borde de la pieza.
                float2 rim = smoothstep(0.0,0.16,face)*smoothstep(0.0,0.16,1.0-face);
                float jet = length(metres-_Nozzle.xy)/_Nozzle.z;
                jet = _Nozzle.w*_Spray.a*exp(-3.2*jet*jet)*min(rim.x,rim.y);
                jet *= 0.35+0.5*haze+0.5*smoothstep(-0.05,0.06,Drops(at_*52.0,17.0,0.9*jet));
                float stray = step(0.9,Seed(floor(at_*60.0)+7.0))*smoothstep(-0.04,0.08,Drops(at_*60.0,23.0,0.42))*0.6*rim.x*rim.y*_Spray.a;
                colour = lerp(_Spray.rgb,colour,saturate(art.a*3.0));
                alpha = max(alpha,stray*smoothstep(0.25,0.8,spray.r+_Finish));
                base = max(base,stray*smoothstep(0.25,0.8,before));

                // Chorreados: algunos hilos caen derechos desde el borde de más abajo de la pieza.
                float column = floor(metres.x/0.05), chance = Seed(float2(column,3.7)), middle = (column+0.5)*0.05/_Size.x;
                [branch] if (_Drip > 0.0 && chance > 0.8 && art.a < 0.6 && middle < 1.0)
                {
                    // Alturas fijas para toda la columna: así el hilo entero sale del mismo borde.
                    float low = 0.0, high = -1.0;
                    for (int k = 0; k < 24; k++)
                    {
                        float at = (k+0.5)/24.0;
                        if (Solid(middle,at)) { high = at; break; }
                        low = at;
                    }
                    [branch] if (high > 0.0)
                    {
                        for (int s = 0; s < 6; s++) { float half_ = (low+high)*0.5; if (Solid(middle,half_)) high = half_; else low = half_; }
                        float reach = (0.05+0.17*Seed(float2(column,9.1)))*_Drip, fallen = (high-face.y)*_Size.y, tip = reach-fallen;
                        // Se afina al bajar y termina en gota.
                        float width = tip < 0.007 ? sqrt(max(0.0,0.000049-(0.007-tip)*(0.007-tip))) : lerp(0.0075,0.0048,smoothstep(0.0,0.1,fallen));
                        float body = step(0.0,fallen)*step(0.0,tip)*(1.0-smoothstep(width-0.0012,width+0.0008,abs(metres.x-(column+0.5)*0.05)));
                        half3 source = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, ArtUV(float2(middle,min(1.0,high+0.015/_Size.y))), 0).rgb;
                        colour = lerp(colour,source*0.92,body*(1.0-art.a));
                        alpha = max(alpha,body*0.96);
                    }
                }
                // El chorro va por encima de todo mientras se aprieta.
                colour = lerp(colour,_Spray.rgb*1.05,jet*(alpha > 0.0 ? 1.0-0.55*alpha : 1.0));
                alpha = max(alpha,jet);
                colour *= _Tint.rgb;
                float result = saturate((alpha-base)/max(0.001,1.0-base))*_Opacity*_Tint.a;
                // La plantilla: lo que falta se ve calcado en la pared, con su contorno a trazos.
                [branch] if (_Guide > 0.0 && face.y > 0.0)
                {
                    float2 away = 0.016*max(1.0,_Size.x/2.4)/_Size.xy;
                    float a = SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_MainTex,ArtUV(saturate(face+float2(away.x,0))),0).a, b = SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_MainTex,ArtUV(saturate(face-float2(away.x,0))),0).a;
                    float c = SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_MainTex,ArtUV(saturate(face+float2(0,away.y))),0).a, d = SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_MainTex,ArtUV(saturate(face-float2(0,away.y))),0).a;
                    float outline_ = smoothstep(0.25,0.7,max(max(a,b),max(c,d))-min(min(a,b),min(c,d)));
                    float dash = smoothstep(-0.25,0.05,sin((at_.x-at_.y)*62.0));
                    float template_ = max(art.a*0.3,outline_*dash*0.85)*_Guide*_Opacity;
                    half3 sketch = lerp(art.rgb,lerp(art.rgb,_Spray.rgb,0.5),outline_);
                    float whole = result+template_*(1.0-result);
                    colour = (colour*result+sketch*template_*(1.0-result))/max(whole,0.001);
                    result = whole;
                }
                clip(result-0.002);
                return half4(colour,result);
            }
            ENDHLSL
        }
    }
}
