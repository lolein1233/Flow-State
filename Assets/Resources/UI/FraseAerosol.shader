// DEJA TU HUELLA pintado con aerosol. La textura trae: R distancia al borde de la letra, G en qué momento pasa la lata, B cercanía a la letra y A los chorreos.
Shader "FLOWSTATE/FraseAerosol"
{
    Properties
    {
        _MainTex ("Frase", 2D) = "black" {}
        _Written ("Escrito", Range(0,1.1)) = 1.1
        _Age ("Segundos", Float) = 60
        _Face ("Pintura", Color) = (.298,1,.827,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _Written, _Age;
            fixed4 _Face;
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };

            V vert(appdata_full i)
            {
                V o;
                o.pos = UnityObjectToClipPos(i.vertex);
                o.uv = i.texcoord.xy;
                o.color = i.color;
                return o;
            }

            float seed(float2 p) { p = frac(p*float2(123.34,345.45)); p += dot(p,p+34.345); return frac(p.x*p.y); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f *= f*(3-2*f);
                return lerp(lerp(seed(i),seed(i+float2(1,0)),f.x),lerp(seed(i+float2(0,1)),seed(i+1),f.x),f.y);
            }
            fixed4 frag(V i) : SV_Target
            {
                float2 px = i.uv*_MainTex_TexelSize.zw;
                float4 map = tex2D(_MainTex,i.uv);
                float passed = _Written-map.g, on = smoothstep(0,.03,passed+.02*(noise(px*.05)-.5));
                float d = (map.r-.5)*64;
                // Aerosol de verdad: lleno al centro del trazo y con el canto que se deshace en grano fino.
                float grain = seed(floor(px*1.3)), core = smoothstep(-1.5,3.5,d+1.6*(noise(px*.09)-.5));
                float fade = smoothstep(-13,2,d), edge = fade*fade*step(grain,.16+.7*fade*fade);
                float face = max(core,edge*.8);
                // El chorreo baja de a poco, cada uno desde que su letra ya está escrita.
                float fall = saturate((_Age-.7-map.g*2.4)*.3);
                fall = 1-(1-fall)*(1-fall);
                float drip = smoothstep(1-fall,1-fall+.05,map.a)*step(.004,map.a);
                float mist = map.b*map.b*map.b*(.1+.16*noise(px*.03))*(.6+.4*grain);

                // La mano carga más en unas partes que en otras: ahí la pintura cubre más.
                float load = noise(px*float2(.012,.02)+7);
                float3 mint = _Face.rgb*lerp(.74,1.03,smoothstep(.15,.85,load)*.7+.3*smoothstep(0,14,d));
                mint *= .97+.06*grain;
                float a = max(max(face,drip),mist)*on;
                // La lata: un golpe de luz que va justo en la punta.
                float flare = exp(-abs(passed)*45)*step(_Written,1.02)*step(.001,_Written)*map.b*map.b*map.b*(.5+.5*seed(floor(px*.5)+floor(_Age*24)));
                return fixed4(mint+flare*float3(.7,1,.9),saturate(max(a,flare*.8)))*i.color;
            }
            ENDCG
        }
    }
}
