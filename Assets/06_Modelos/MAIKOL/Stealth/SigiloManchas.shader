// Modo sigilo: el mundo se apaga y alrededor van reventando manchas de aerosol, una tras otra, hasta cerrar el marco.
// Cada mancha es un cuadrado propio, así el centro de la pantalla no cuesta nada. Va antes que las pisadas y salta a los personajes.
Shader "FLOWSTATE/UI/Sigilo Manchas"
{
    Properties
    {
        _Crouch ("Cuánto se agachó", Range(0, 1)) = 0
        _Intensity ("Cuánto está escuchando", Range(0, 1)) = 0
        _Paint ("Cuántas manchas ya reventaron", Range(0, 1)) = 0
        _Motion ("Cuánto se renuevan las manchas de color", Range(0, 1)) = 1
        _Ink ("Tinta", Color) = (.022,.012,.05,1)
        _Mint ("Menta", Color) = (.045,.48,.4,1)
        _Pink ("Rosado", Color) = (.55,.075,.32,1)
        _Violet ("Violeta", Color) = (.24,.1,.44,1)
        _Coral ("Coral", Color) = (.62,.23,.17,1)
        _Sky ("Celeste", Color) = (.09,.31,.5,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+39" "RenderType"="Transparent" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask RGB
        Stencil { Ref 1 ReadMask 1 WriteMask 0 Comp NotEqual }

        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Ink, _Mint, _Pink, _Violet, _Coral, _Sky;
                float _Crouch, _Intensity, _Paint, _Motion;
            CBUFFER_END

            // Las mismas que dibuja StealthListenFocus: color y tinta entreverados, tres de color por dos de tinta, y al final las que se renuevan.
            #define FIXED 46
            #define TOTAL 52

            struct Blot
            {
                float4 at : SV_POSITION;
                float2 p : TEXCOORD0;                      // desde el centro de la mancha, en medias alturas de pantalla
                nointerpolation float4 shape : TEXCOORD1;  // radio, semilla, edad, chorreo
                nointerpolation half4 color : TEXCOORD2;
            };

            float hash(float n) { return frac(sin(n*127.1+11.7)*43758.5453); }
            float hash2(float2 p)
            {
                float3 h = frac(p.xyx*float3(.1031,.1030,.0973));
                h += dot(h,h.yzx+33.33);
                return frac((h.x+h.y)*h.z);
            }

            // Un punto del borde de la pantalla: da la vuelta entera entre 0 y 1.
            float2 Around(float u, float2 extent)
            {
                float2 size = extent*2;
                float d = frac(u)*2*(size.x+size.y);
                if (d < size.x) return float2(d-extent.x,extent.y);
                d -= size.x;
                if (d < size.y) return float2(extent.x,extent.y-d);
                d -= size.y;
                if (d < size.x) return float2(extent.x-d,-extent.y);
                return float2(-extent.x,d-size.x-extent.y);
            }

            Blot Vert(uint id : SV_VertexID)
            {
                Blot o = (Blot)0;
                if (id < 3) { o.at = GetFullScreenTriangleVertexPosition(id); return o; }
                id -= 3;
                int i = id/6;
                uint corner = id%6;
                float2 extent = float2(_ScreenParams.x/_ScreenParams.y,1), quad = float2(corner == 1 || corner == 2 || corner == 4,corner == 2 || corner == 4 || corner == 5)*2-1;
                bool live = i >= FIXED, ink = !live && (i%5 == 0 || i%5 == 2);
                float seed = i*3.7+1, order = hash(seed+2), turn = 0, dry = 1;
                float born = order*.78;
                if (live)
                {
                    // Revienta, se queda un rato y se seca; la siguiente cae en otra parte.
                    float beat = _Time.y*.17*_Motion+order;
                    turn = floor(beat);
                    beat = lerp(.5,frac(beat),_Motion);
                    dry = smoothstep(0,.02,beat)*smoothstep(1,.72,beat);
                    born = .8;
                    seed += turn*17.3;
                }
                float age = saturate((_Paint-born)/.2);
                float u = live ? hash(seed+5) : frac(i*.61803+.03*hash(seed+5));
                float2 rim = Around(u,extent), inward = -normalize(rim/extent);
                float corners = smoothstep(.35,1,abs(rim.x)/extent.x*abs(rim.y)), big = hash(seed+7);
                float radius = ink ? lerp(.12,.19,big)+.1*corners : live ? lerp(.025,.05,big) : lerp(.12,.2,big)+.09*corners;
                float depth = ink ? -.02+.07*hash(seed+9) : live ? .14+.1*hash(seed+9)+.14*corners : -.01+.08*hash(seed+9)+.03*corners;
                float2 centre = rim+inward*depth;
                // Sale del pico de golpe, se pasa un poco y se asienta.
                float pop = age <= 0 ? 0 : 1+.16*sin(age*6.2832)*(1-age)-.55*pow(1-age,4);
                radius *= pop;
                float drip = !live && hash(seed+13) > .45 ? (.1+.2*hash(seed+15))*smoothstep(.35,1,age) : 0;
                float2 half_ = radius*1.9, p = quad*half_;
                if (quad.y < 0) p.y -= drip;
                o.p = p;
                o.shape = float4(radius,seed,age*dry,drip);
                // Los cinco colores se turnan alrededor del marco.
                int hue = (i*3+i/5)%5;
                half3 tint = ink ? _Ink.rgb : hue == 0 ? _Mint.rgb : hue == 1 ? _Pink.rgb : hue == 2 ? _Violet.rgb : hue == 3 ? _Coral.rgb : _Sky.rgb;
                o.color = half4(tint,ink ? .95 : .9);
                float2 at = (centre+p)/extent;
                // Al dibujar en una textura la proyección viene dada vuelta: aquí también, para que el chorreo caiga.
                o.at = age*dry <= 0 ? float4(2,2,2,1) : float4(at.x,at.y*_ProjectionParams.x,UNITY_NEAR_CLIP_VALUE,1);
                return o;
            }

            half4 Frag(Blot i) : SV_Target
            {
                float radius = i.shape.x, seed = i.shape.y;
                if (radius <= 0)
                {
                    float2 r = abs(i.at.xy/_ScreenParams.xy*2-1);
                    float rim = pow(max(r.x*r.x*r.x+r.y*r.y*r.y,1e-6),1/3.0);
                    return half4(_Ink.rgb,saturate(.16*_Crouch+.48*_Intensity+.1*_Intensity*smoothstep(.5,1.2,rim)));
                }
                float2 p = i.p;
                float far = length(p), turn = atan2(p.y,p.x), pixel = 2/_ScreenParams.y;
                // Contorno de mano alzada, con lenguas de distinto largo donde el chorro salpicó.
                float edge = .8+.07*sin(turn*3+seed)+.045*sin(turn*5+seed*2.3)+.03*sin(turn*9+seed*4.1);
                float rays = 9+floor(5*hash(seed+31)), ray = (turn/6.2832+.5)*rays, tongue = hash(floor(ray)+seed*3.3);
                edge += .4*tongue*tongue*tongue*smoothstep(.5,.08,abs(frac(ray)-.5))*smoothstep(.03,.1,radius);
                float r = far/(radius*edge);
                // Aerosol: pleno al centro, y en la orilla se abre en grano fino.
                float body = smoothstep(1.04,.9,r);
                float grain = hash2(floor(i.at.xy*1080/_ScreenParams.y*.5)+floor(seed)*7);
                float mist = step(grain,.62*pow(saturate(1-(r-.86)/.75),2.6))*step(.86,r);
                // Gotas que saltaron lejos.
                float spots = 0;
                for (int k = 0; k < 7; k++)
                {
                    float a = 6.2832*hash(seed+k*5.3+41), h = hash(seed+k*3.1+43), size = radius*(.02+.085*h*h*h);
                    float2 way = float2(cos(a),sin(a))*radius*(1.02+.75*hash(seed+k*7.7+47));
                    spots = max(spots,smoothstep(pixel,-pixel,length(p-way)-size));
                }
                // Dos chorreos delgados que terminan en gota.
                float run = 0;
                if (i.shape.w > 0)
                    for (int d = 0; d < 2; d++)
                    {
                        float x = radius*.9*(hash(seed+d*9+51)-.5), length_ = radius*.6+i.shape.w*(d == 0 ? 1 : .55), wide = .0055+.005*hash(seed+d*9+53);
                        float tip = saturate((-p.y-length_+.05)/.05), side = abs(p.x-x-.002*sin(p.y*40+seed));
                        float stem = smoothstep(pixel,-pixel,side-wide*(1+.35*tip))*step(-length_,p.y)*step(p.y,0);
                        run = max(run,max(stem,smoothstep(pixel,-pixel,length(p-float2(x,-length_))-wide*1.55)));
                    }
                float paint = max(max(body,mist*.85),max(spots,run));
                // Pintura mate: apenas más clara donde la mano pasó una sola vez.
                float coat = .5+.5*sin(p.x*31+seed)*sin(p.y*27+seed*1.7+p.x*9);
                half3 color = i.color.rgb*(1+.22*step(.68,coat)*(1-smoothstep(.55,.95,r)));
                return half4(color,paint*i.color.a*saturate(i.shape.z*4));
            }
            ENDHLSL
        }
    }
}
