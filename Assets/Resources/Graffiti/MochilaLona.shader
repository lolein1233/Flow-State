Shader "FLOWSTATE/Graffiti/Mochila · Lona"
{
    Properties
    {
        _MainTex ("Lona", 2D) = "white" {}
        _Stickers ("Blackbook", 2D) = "black" {}
        _Pieces ("Piezas de la libreta", 2D) = "black" {}
        _Paint ("Tinta", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "DisableBatching"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            sampler2D _MainTex, _Stickers, _Pieces;
            CBUFFER_START(UnityPerMaterial)
                float4x4 _Print;
                float4 _Paint;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 printPos : TEXCOORD1;
                float3 normalVS : TEXCOORD2;
            };

            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(position);
                o.normalVS = TransformWorldToViewDir(TransformObjectToWorldNormal(normal));
                o.uv = uv;
                o.printPos = (mul(_Print, float4(position,1)).xy * 0.5 + 0.5) * float2(1160,652.5);
                return o;
            }

            float speckle(float2 p)
            {
                float3 s = frac(p.xyx * float3(.1031,.11369,.13787));
                s += dot(s, s.yzx + 19.19);
                return frac((s.x + s.y) * s.z);
            }

            float4 sticker(float2 p, float2 size, float angle, float4 rect)
            {
                float2 q = float2(p.x + angle * p.y, p.y - angle * p.x) / size + 0.5;
                float4 ink = tex2D(_Stickers, rect.xy + saturate(q) * rect.zw);
                ink.a *= all(q >= 0) && all(q <= 1);
                return ink;
            }

            // graffitis.png stores each piece sideways. Use its sprite rect in atlas pixels.
            float4 piece(float2 local, float4 rect)
            {
                float2 uv = (rect.xy + saturate(local) * rect.zw) / float2(1920,1080);
                float4 ink = tex2Dlod(_Pieces, float4(uv,0,0));
                ink.a *= all(local >= 0) && all(local <= 1);
                return ink;
            }

            void paste(inout float3 fabric, float2 p, float width, float angle, float4 rect)
            {
                float2 axis = float2(cos(angle),sin(angle));
                float2 size = width * float2(rect.z/rect.w,1);
                float2 q = float2(dot(p, float2(axis.y,-axis.x)),dot(p,axis)) / size + .5;
                if (any(abs(q-.5) > .58)) return;
                float4 ink = piece(q,rect);
                float2 lip = 1.55 / size;
                float paper = max(max(piece(q + float2(lip.x,0),rect).a, piece(q - float2(lip.x,0),rect).a),
                                  max(piece(q + float2(0,lip.y),rect).a, piece(q - float2(0,lip.y),rect).a));
                fabric = lerp(fabric,float3(1,.94,.81),paper);
                fabric = lerp(fabric,ink.rgb,ink.a);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalVS);
                float3 base = tex2D(_MainTex, i.uv).rgb;
                float key = saturate(.52 + dot(n.xy, float2(-.42,.74)));
                float rim = pow(saturate(1 - abs(n.z)), 2.35);
                float3 denim = base * float3(1.37,1.55,2.34) * (.64 + key);
                denim += float3(.01,.015,.055) * key + float3(.03,.08,.22) * pow(key, 6);
                denim += rim * lerp(float3(.04,.49,.92), _Paint.rgb * .62, smoothstep(-.68,.42,n.x));

                float2 p = i.printPos;
                float dust = speckle(floor(p * 1.8));
                float2 spot = p - float2(447,191);
                float2 tile = p / 9;
                float chance = speckle(floor(tile));
                float dotInk = 1-smoothstep(.11,.18,length(frac(tile)-float2(.28,.49)-.3*chance));
                float spray = saturate(1 - length(spot * float2(1.45,1)) / 117);
                float splatter = saturate((spray - .24 - dust) * 3) + dotInk * step(1 - spray, chance);
                denim = lerp(denim, float3(.01,.87,.61), saturate(splatter));
                float4 fist = sticker(p - float2(706,261), float2(79,62), -.19, float4(.092,.4,.372,.55));
                float4 book = sticker(p - float2(405,155), float2(66,49), .27, float4(.56,.393,.415,.587));
                denim = lerp(denim, fist.rgb * 1.2, fist.a);
                denim = lerp(denim, book.rgb * 1.2, book.a);
                paste(denim, p - float2(453,254), 83, .32, float4(307,615,272,465));
                paste(denim, p - float2(550,128), 113, -.16, float4(34,566,244,507));
                paste(denim, p - float2(658,115), 120, .16, float4(898,502,280,578));
                paste(denim, p - float2(801,148), 71, 1.21, float4(1210,19,238,514));
                return half4(denim,1);
            }
            ENDHLSL
        }
    }
}
