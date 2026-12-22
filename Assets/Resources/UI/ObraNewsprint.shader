Shader "FLOWSTATE/ObraNewsprint"
{
    Properties
    {
        [PerRendererData] _MainTex ("Portada", 2D) = "white" {}
        _Inside ("Interior", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Inside;
            struct v2f {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float shade:COLOR;};
            v2f vert(appdata_full v)
            {
                v2f o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=v.texcoord.xy;
                o.shade=v.color.r;
                return o;
            }

            float noise(float2 p)
            {
                return frac(52.982*frac(dot(floor(p),float2(.06711,.005837))));
            }

            float4 frag(v2f i, float winding:VFACE):SV_Target
            {
                float2 uv=i.uv;
                float2 p=uv*float2(790,980);
                float grain=noise(p*1.6);
                float2 edge=min(uv,1-uv)*float2(790,980);
                clip(min(edge.x,edge.y)-.2-.8*grain);
                float3 stock=float3(.932,.886,.775);
                float3 ink=tex2D(_MainTex,uv).rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    ink=LinearToGammaSpace(ink);
                #endif
                if (winding<0 || _Inside>.5)
                {
                    // Interrupted lines of type, gutters and the rule along the spine on the reverse.
                    float2 page=float2(uv.x,1-uv.y);
                    float2 q=(page-.04)/.92;
                    float2 cell=frac(q*float2(4,64));
                    float rowHash=noise(q*float2(4,64));
                    float dots=noise(q*float2(178,64));
                    float margin=min(min(q.x,1-q.x),min(q.y,1-q.y));
                    float text=step(.03,cell.x)*step(cell.x,.95-.28*step(.87,rowHash))*
                        step(.24,cell.y)*step(cell.y,.85)*step(.08,dots);
                    float rule=step(abs(page.y-.963),.002);
                    float3 inside=stock-(.27+.31*dots)*text*step(.0,margin)-rule*.55;
                    ink=lerp(inside,ink,.074);
                }
                float y=p.y-490+sin(uv.x*13)*.72;
                float x=p.x-395+sin(uv.y*22)*.96;
                float wear=.056*(grain-.5)-.13*exp(-.065*min(edge.x,edge.y));
                wear+=.12*sign(y)*exp(-abs(y)*.135)-.115*exp(-abs(y)*1.15);
                wear+=.063*sign(x)*exp(-abs(x)*.163);
                float corner=abs(p.x+p.y-94);
                wear-=.09*exp(-.16*corner);
                float3 rgb=saturate((ink+wear)*i.shade);
                #ifndef UNITY_COLORSPACE_GAMMA
                    rgb=GammaToLinearSpace(rgb);
                #endif
                return float4(rgb,1);
            }
            ENDCG
        }
    }
}
