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
            CBUFFER_START(UnityPerMaterial)
            float4 _UVRect, _MainTex_TexelSize, _Size, _Nozzle;
            half4 _Tint, _Spray;
            float _RotateArtwork, _Finish, _Drip, _Opacity;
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
            // El borde de cada pasada se deshace en motas; con carga completa queda sólido.
            float Reveal(float load, float grain) { return smoothstep(grain*0.7, grain*0.7+0.12, load); }

            half4 Frag(Varyings i):SV_Target
            {
                // El plano mira hacia afuera del muro: visto de frente, su derecha queda a la izquierda.
                float2 face = float2(1.0-i.uv.x, i.uv.y), metres = face*_Size.xy;
                half4 art = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, ArtUV(face));
                // Bajo la pieza sólo hay chorreados.
                art.a *= step(0.0,face.y);
                float2 spray = SAMPLE_TEXTURE2D_LOD(_Paint, sampler_LinearClamp, i.uv, 0).rg;
                float before = SAMPLE_TEXTURE2D_LOD(_Before, sampler_LinearClamp, i.uv, 0).r;
                float mote = Seed(floor(metres*150.0));
                float grain = saturate(mote*0.5 + Cloud(metres*58.0)*0.38 + Cloud(metres*19.0)*0.24);
                // El último toque cierra los huecos que dejaron las pasadas.
                float load = max(spray.r, _Finish);
                float shown = Reveal(load, grain), kept = Reveal(before, grain);

                // Recién puesta brilla y se ve más clara; al secar toma su color.
                half wet = spray.g*(1.0-_Finish*0.5)*_Spray.a;
                half3 colour = art.rgb*(1.0+0.22*wet) + 0.06*wet;
                colour += 0.2*wet*smoothstep(0.55,0.95,Cloud(metres*float2(64,41)));

                float alpha = art.a*shown, base = art.a*kept;
                // Motas sueltas alrededor del trazo, más ralas hacia el borde de la pieza.
                float2 rim = smoothstep(0.0,0.16,face)*smoothstep(0.0,0.16,1.0-face);
                float jet = length(metres-_Nozzle.xy)/_Nozzle.z;
                jet = _Nozzle.w*_Spray.a*exp(-3.2*jet*jet)*min(rim.x,rim.y);
                jet *= 0.2+0.75*smoothstep(0.45,0.8,mote*0.6+Cloud(metres*34.0)*0.5);
                float2 dot_ = metres*110.0;
                float stray = step(0.93,Seed(floor(dot_)+7.0))*(1.0-smoothstep(0.18,0.42,length(frac(dot_)-0.5)))*0.6*rim.x*rim.y*_Spray.a;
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
                clip(result-0.002);
                return half4(colour,result);
            }
            ENDHLSL
        }
    }
}
