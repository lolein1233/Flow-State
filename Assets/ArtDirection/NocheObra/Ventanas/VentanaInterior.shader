// Ventanas con cuarto adentro. Usa el truco y las texturas de Fake Interiors FREE, pero arma el cuarto
// desde cada ventana y no desde el edificio: así calza en cualquier escala, giro o tamaño.
// No escribe profundidad: lo que se pinte en el muro queda siempre por encima.
Shader "FLOWSTATE/Ventana con interior"
{
    Properties
    {
        [NoScaleOffset] _Marco ("Marco (alfa 0 donde hay vidrio)", 2D) = "white" {}
        [NoScaleOffset] _Muro ("Muro de los lados", 2D) = "gray" {}
        [NoScaleOffset] _Fondo ("Muro del fondo A: dos filas", 2D) = "gray" {}
        [NoScaleOffset] _FondoB ("Muro del fondo B: fila de abajo", 2D) = "gray" {}
        [NoScaleOffset] _Piso ("Piso", 2D) = "gray" {}
        [NoScaleOffset] _Cielo ("Cielo", 2D) = "gray" {}
        [Toggle] _Persiana ("Persiana en vez de cortina", Float) = 0
        _Tela ("Cortina o persiana", Color) = (.54,.35,.24,1)
        _Calida ("Luz de casa", Color) = (.80,.60,.43,1)
        _Tele ("Luz de tele", Color) = (.50,.53,.64,1)
        _Apagada ("Cuarto apagado", Color) = (.30,.37,.50,1)
        _Reflejo ("Reflejo del vidrio", Color) = (.35,.42,.52,1)
        _Brillo ("Brillo de las encendidas", Range(0,2)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+10" "UniversalMaterialType"="Lit" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            ZWrite Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tela, _Calida, _Tele, _Apagada, _Reflejo;
                float _Persiana, _Brillo;
            CBUFFER_END
            TEXTURE2D(_Marco); SAMPLER(sampler_Marco);
            TEXTURE2D(_Muro); TEXTURE2D(_Fondo); TEXTURE2D(_FondoB); TEXTURE2D(_Piso); TEXTURE2D(_Cielo);

            struct Attributes
            {
                float3 at : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                float4 uv : TEXCOORD0;      // uv, y ancho y alto en metros
                float4 room : TEXCOORD1;    // semilla, estado (0 apagada, 1 cortina, 2 casa, 3 tele)
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 ray : TEXCOORD2;
                nointerpolation float2 room : TEXCOORD3;
                float3 normalWS : TEXCOORD4;
                float fog : TEXCOORD5;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.at);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normal);
                float3 side = TransformObjectToWorldDir(v.tangent.xyz), up = cross(o.normalWS,side)*v.tangent.w;
                float3 look = o.positionWS-GetCameraPositionWS();
                // Hacia la derecha, arriba y adentro de la ventana, en metros.
                o.ray = float3(dot(look,side),dot(look,up),-dot(look,o.normalWS));
                o.uv = v.uv;
                o.room = v.room.xy;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float Dice(float seed, float n) { return frac(sin(seed*91.7+n*37.31)*4375.85); }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 frame = SAMPLE_TEXTURE2D(_Marco,sampler_Marco,i.uv.xy);
                float2 size = i.uv.zw;
                float seed = i.room.x, state = i.room.y;
                float3 p = float3(i.uv.xy*size,0), d = i.ray;
                float2 px = ddx(p.xy), py = ddy(p.xy);
                float metre = max(length(px),length(py));   // metros de ventana por píxel
                d.z = max(d.z,1e-3);
                d.xy = abs(d.xy) < 1e-4 ? 1e-4 : d.xy;

                // La caja del cuarto, algo más grande que la ventana.
                float deep = clamp(size.x*lerp(.8,1.05,Dice(seed,1)),2.2,4.4);
                float wide = max(size.x*.5+.5,1.7);
                float3 low = float3(size.x*.5-wide,-.95,0), high = float3(size.x*.5+wide,size.y+.4,deep), box = high-low;
                float3 way = ((d > 0 ? high : low)-p)/d;
                float t = min(way.x,min(way.y,way.z));
                float3 hit = p+t*d, in01 = saturate((hit-low)/box);
                float lod = metre*(1+t);
                float flip = Dice(seed,2) < .5 ? in01.x : 1-in01.x;

                half3 base, facing;
                #define ROOM(tex,uv,texels) SAMPLE_TEXTURE2D_LOD(tex,sampler_TrilinearRepeat,uv,log2(max(lod*(texels),1))+.5).rgb
                float pick = Dice(seed,3);
                half3 paint = pick < .4 ? half3(.86,.77,.62) : pick < .72 ? half3(.64,.72,.66) : half3(.79,.62,.56);
                if (t == way.z)
                {
                    float2 at = float2(flip,in01.y*.5);
                    float kind = Dice(seed,4);
                    base = (kind < .45 ? ROOM(_FondoB,at,512/box.x) : ROOM(_Fondo,at+float2(0,kind < .7 ? .5 : 0),512/box.x))*paint*1.15;
                    facing = half3(0,0,-1);
                }
                else if (t == way.x)
                {
                    base = ROOM(_Muro,hit.zy*.35,180)*paint*1.7;
                    facing = half3(-sign(d.x),0,0);
                }
                else
                {
                    base = d.y > 0 ? ROOM(_Cielo,hit.xz*.22,56)*paint*1.1 : ROOM(_Piso,hit.xz*.3,150)*.8;
                    facing = half3(0,-sign(d.y),0);
                }

                // Una ampolleta que cuelga; la tele alumbra desde abajo.
                bool tv = state > 2.5;
                float3 bulb = tv ? float3(lerp(low.x,high.x,.3+.4*Dice(seed,5)),.2,deep*.75) : float3(size.x*lerp(.35,.65,Dice(seed,5)),high.y-1.1,deep*.5);
                float3 to = bulb-hit;
                float far2 = dot(to,to);
                float glow = (.35+.65*saturate(dot(to*rsqrt(far2+1e-3),facing)))/(1+.16*far2);
                float pulse = tv ? 1+.15*sin(_Time.y*2.1+seed*40)*sin(_Time.y*3.7+seed*17) : 1;
                float lit = step(.5,state);
                half3 lamp = tv ? _Tele.rgb*1.5*pulse : _Calida.rgb*1.45;
                half3 dim = _Apagada.rgb*1.2*lerp(1,.45,saturate(hit.z/deep));
                half3 room = base*lerp(dim,lamp*glow+lamp*.05,lit);

                // La ampolleta se ve si el rayo pasa cerca antes de chocar.
                if (lit > .5 && !tv)
                {
                    float3 line_ = normalize(d);
                    float3 off = bulb-p;
                    float reach = dot(off,line_);
                    float miss = length(off-line_*reach);
                    room += (_Calida.rgb*.8+.12)*(1-smoothstep(.11,.17+lod,miss))*step(reach,t*length(d));
                    room += _Calida.rgb*.10*exp(-miss*miss*3);
                }

                // Cortina o persiana, a 14 cm del vidrio.
                float3 cloth = p+d*(.14/d.z);
                float cover;
                half3 fabric = _Tela.rgb*lerp(.8,1.15,Dice(seed,6));
                float behind = lit*lerp(.55,1,exp(-dot(cloth.xy-bulb.xy,cloth.xy-bulb.xy)*.12));
                if (_Persiana > .5)
                {
                    float drop = state > .5 && state < 1.5 ? .82 : lerp(.05,.55,Dice(seed,7));
                    float hang = step(size.y*(1-drop),cloth.y);
                    float slat = abs(frac(cloth.y/.24)-.5)*2;
                    float gap = lerp(smoothstep(.72,.86,slat),.2,saturate(metre*12-.4));
                    cover = hang*(1-gap);
                    fabric *= .75+.35*frac(cloth.y/.24);
                }
                else
                {
                    float open = state > .5 && state < 1.5 ? -.1 : lerp(.4,.98,Dice(seed,7));
                    float edge = abs(cloth.x-size.x*.5)-open*size.x*.5;
                    // Recogida: se angosta a media altura.
                    edge -= .10*size.x*open*saturate(1-abs(cloth.y/size.y-.35)*2.5);
                    cover = smoothstep(-lod,lod+.01,edge);
                    float fold = sin(cloth.x*13+seed*30+sin(cloth.y*1.3)*.4);
                    fabric *= .82+lerp(.22*fold,0,saturate(metre*18-.3));
                }
                half3 hanging = fabric*(_Apagada.rgb*.7+(tv ? _Tele.rgb*pulse : _Calida.rgb*1.5)*behind*.62);
                room = lerp(room,hanging,cover);

                // De lejos, cada ventana es un color liso: así no hormiguea.
                half3 plain = state < .5 ? _Apagada.rgb*.2 : tv ? _Tele.rgb*.95*pulse : state < 1.5 ? fabric*_Calida.rgb*2.1 : _Calida.rgb*1.35;
                float close = smoothstep(12,40,size.x/max(metre,1e-4));
                room = lerp(plain,room,close);
                room *= lit > .5 ? _Brillo : 1;

                // Sombra del marco sobre el vidrio y reflejo de la noche al mirar de costado.
                room *= lerp(.55,1,smoothstep(0,.4,size.y-cloth.y));
                float graze = pow(1-saturate(d.z/length(d)),4);
                room = lerp(room,_Reflejo.rgb*.3,.10+.75*graze);
                room = min(room,lerp(1.4,.7,close));

                InputData light = (InputData)0;
                light.positionWS = i.positionWS;
                light.positionCS = i.positionCS;
                light.normalWS = normalize(i.normalWS);
                light.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                light.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                light.fogCoord = i.fog;
                light.bakedGI = SampleSH(light.normalWS);
                light.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                light.shadowMask = half4(1,1,1,1);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = frame.rgb*frame.a;
                surface.smoothness = lerp(.35,.08,frame.a);
                surface.occlusion = 1;
                surface.alpha = 1;
                surface.normalTS = half3(0,0,1);
                surface.emission = room*(1-frame.a);
                half4 color = UniversalFragmentPBR(light,surface);
                color.rgb = MixFog(color.rgb,i.fog);
                return half4(color.rgb,1);
            }
            ENDHLSL
        }
    }
}
