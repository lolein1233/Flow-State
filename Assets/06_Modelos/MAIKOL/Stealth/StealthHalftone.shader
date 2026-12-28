// Modo sigilo: tinta de cómic que entra desde los bordes. Manchones negros con el canto roto, una pasada de menta corrida
// de registro que asoma por debajo y una trama de puntos que se achica hacia la imagen. El centro queda siempre limpio.
Shader "FLOWSTATE/UI/Stealth Halftone"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI Texture", 2D) = "white" {}
        _Intensity ("Cuánto entró", Range(0, 1)) = 0
        _Fall ("Cuánto bajaron los chorreos", Range(0, 1)) = 0
        _Reduced ("Movimiento reducido", Float) = 0
        _Ink ("Tinta", Color) = (.03,.018,.062,1)
        _Brush ("Brocha seca sobre la tinta", Color) = (.125,.07,.23,1)
        _Dots ("Trama", Color) = (.062,.032,.13,1)
        _Mint ("Pasada de menta", Color) = (.09,.72,.56,1)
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
            #include "Assets/Resources/Graffiti/Tinta.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Ink, _Brush, _Dots, _Mint;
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

            float noise(float2 p)
            {
                float2 c = floor(p), f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(hash(c),hash(c+float2(1,0)),f.x),lerp(hash(c+float2(0,1)),hash(c+1),f.x),f.y);
            }

            // x en medias pantallas, largo y grosor. Ninguno en el centro ni sobre el cartel de objetivo.
            static const float3 Drips[4] = { float3(-.93,.11,.0105), float3(.47,.07,.0075), float3(.71,.16,.01), float3(.89,.09,.0125) };

            // La masa sin detalle, en medias alturas de pantalla: positiva dentro. Pesa en las esquinas y casi no pisa los costados.
            float mass(float2 p, float2 extent)
            {
                float2 away = extent-abs(p);
                float corner = exp(-2.1*(away.x+away.y));
                return .028+.03*noise(p*1.9+3)+.27*corner-min(away.x,away.y);
            }

            // Con el canto roto, los manchones y los chorreos.
            float ink(float2 p, float2 extent, float gone)
            {
                float2 away = extent-abs(p);
                float corner = exp(-2.1*(away.x+away.y));
                float f = mass(p,extent)+(.05*(noise(p*8)-.5)+.026*(noise(p*21+5)-.5)+.012*(noise(p*55)-.5))*(.6+.8*corner);
                f = max(f,splats(p,extent,.21,.2+.14*corner,.5+.35*corner,17)-.006);
                f = max(f,splats(p,extent,.075,.17+.2*corner,.42,29)-.004);
                if (p.y > .5)
                    [unroll] for (int i=0; i<4; i++)
                    {
                        float x = Drips[i].x*extent.x, lead = extent.y-.03-Drips[i].y*_Fall*(2-_Fall), d = abs(p.x-x-.003*sin(p.y*23+i*2));
                        float thick = Drips[i].z*(.55+.45*smoothstep(.09,0,p.y-lead));
                        if (_Fall > .01) f = max(f,min(thick-d,(p.y-lead)+sqrt(max(0,thick*thick-d*d))));
                    }
                return f-gone;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 extent = float2(_ScreenParams.x/_ScreenParams.y,1), p = (input.uv*2-1)*extent, away = extent-abs(p);
                if (min(away.x,away.y) > .5) return 0;
                float pixel = 2/_ScreenParams.y, live = 1-saturate(_Reduced);
                // Entra rápido y se frena. Tiembla de a saltos, como dibujado a mano.
                float gone = .42*pow(1-_Intensity,2.2), beat = floor(_Time.y*5)*live;
                float2 boil = .0045*live*(float2(noise(p*6+beat*3.7),noise(p*6+beat*5.3+40))-.5);
                float2 q = p+boil;

                // La menta asoma a brochazos: ancha en unos tramos y nada en otros. Nunca es un contorno.
                float slip = 2.1*smoothstep(.47,.74,noise(p*float2(1.7,2.3)+21));
                float f = ink(q,extent,gone), under = ink(q+float2(p.x > 0 ? .012 : -.009,p.y > 0 ? .009 : -.012)*slip,extent,gone);
                float body = smoothstep(-pixel,pixel,f), mint = smoothstep(-pixel,pixel,under);

                // Trama a 45 grados: llena junto a la tinta y se apaga hacia adentro.
                const float cell = .0265;
                float2 grid = float2(p.x+p.y,p.x-p.y)*.7071/cell;
                float2 centre = (floor(grid)+.5)*cell, back = float2(centre.x+centre.y,centre.x-centre.y)*.7071;
                float tone = saturate(1+(mass(back,extent)-gone-.012)/(.115+.12*exp(-2.1*(extent.x-abs(back.x)+extent.y-abs(back.y)))));
                float radius = .7*sqrt(tone*tone*(3-2*tone)), dotted = smoothstep(pixel/cell,-pixel/cell,length(frac(grid)-.5)-radius)*step(.06,tone);
                // Rocío de menta, sólo pegado al canto.
                float near = smoothstep(-.085,.01,mass(q,extent)-gone), dust = step(.0002,dots(q,.026,.3*near*near,11))+step(.0002,dots(q,.012,.2*near,23));

                // La brocha seca deja vetas en la diagonal del trazo.
                float along = q.x*(q.y > 0 ? .55 : -.55)+q.y, across = q.x-q.y*(q.y > 0 ? .55 : -.55);
                float dry = smoothstep(.6,.78,noise(float2(along*2.3,across*46)))*smoothstep(.35,.7,noise(q*2.6+9))*smoothstep(.01,.05,f);
                float3 dark = lerp(_Ink.rgb,_Brush.rgb,dry);

                float3 c = _Dots.rgb;
                float a = .82*dotted;
                float paint = max(mint,saturate(dust)*.9);
                c = lerp(c,_Mint.rgb*(.8+.35*noise(q*13)),paint);
                a = max(a,paint);
                c = lerp(c,dark,body);
                a = max(a,body);
                return half4(c,a*(_Reduced > .5 ? _Intensity : saturate(_Intensity*5)));
            }
            ENDHLSL
        }
    }
}
