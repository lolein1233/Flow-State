Shader "FLOWSTATE/ObraPress"
{
    Properties
    {
        [PerRendererData] _MainTex ("Foto", 2D) = "white" {}
        _Stock ("Papel", Float) = 0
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
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _Stock;
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; fixed4 col:COLOR; };
            v2f vert(appdata_full v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.col = v.color;
                return o;
            }
            float4 frag(v2f i):SV_Target
            {
                float2 uv = i.uv;
                float3 rgb=tex2D(_MainTex,uv).rgb;
                if (_Stock < .5)
                {
                    // Recuperar los contornos al reducir el original al tamaño de columna.
                    float2 d=_MainTex_TexelSize.xy*3;
                    float3 blur=tex2D(_MainTex,uv+d).rgb+tex2D(_MainTex,uv-d).rgb
                        +tex2D(_MainTex,uv+float2(d.x,-d.y)).rgb+tex2D(_MainTex,uv+float2(-d.x,d.y)).rgb;
                    rgb=saturate(rgb+.48*(rgb-blur*.25));
                }
                #ifndef UNITY_COLORSPACE_GAMMA
                    rgb=LinearToGammaSpace(rgb);
                #endif
                // Trama de imprenta sobre la toma completa, con los negros de la máscara
                // y las tintas del graffiti separados del tono del papel.
                float2 size=float2(lerp(480,236,_Stock),330);
                float2 p=mul(float2x2(.94,-.342,.342,.94),uv*size);
                float grain=frac(52.982*frac(dot(floor(p*2),float2(.06711,.005837))));
                float lum=dot(rgb,float3(.27,.60,.13));
                float tone=saturate((lum-.055)*lerp(1.21,1.19,_Stock));
                float screen=sin(p.x*2.32)*sin(p.y*2.32);
                float raster=smoothstep(.34,.66,tone+.4*screen);
                float3 paper=lerp(float3(.055,.054,.064),float3(.952,.928,.86),
                    lerp(tone,raster,lerp(.11,.26,_Stock)));
                paper+=(rgb-lum)*lerp(.87,.42,_Stock)+.045*(grain-.5);
                #ifndef UNITY_COLORSPACE_GAMMA
                    paper=GammaToLinearSpace(max(paper,0));
                #endif
                return float4(paper,1)*i.col;
            }
            ENDCG
        }
    }
}
