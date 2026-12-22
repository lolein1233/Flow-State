Shader "FLOWSTATE/RastroPintura"
{
    Properties
    {
        _Mint ("Aerosol", Color) = (.12,1,.74,1)
        _Carmine ("Contratinta", Color) = (1,.14,.29,1)
        _Ink ("Contorno", Color) = (.055,.025,.095,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" "DisableBatching"="True" }
        Cull Off ZWrite Off ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            // x = recorrido hasta el sello, y = segundos desde la primera llegada,
            // z = segundos desde el último golpe, w = reloj local de este destino.
            float4 _Flight;
            half3 _Mint, _Carmine, _Ink;
            struct Interpolator { float4 pos:SV_POSITION; float3 uv:TEXCOORD0; };
            Interpolator vert(appdata_base v)
            {
                Interpolator o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=v.texcoord.xyz;
                return o;
            }
            float seed(float2 p)
            {
                float3 a=frac(p.xyx*float3(.1031,.1099,.1371));
                a+=dot(a,a.yzx+31.3);
                return frac((a.x+a.y)*a.z);
            }
            float noise(float2 p)
            {
                float2 q=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(seed(q),seed(q+float2(1,0)),f.x),
                            lerp(seed(q+float2(0,1)),seed(q+1),f.x),f.y);
            }
            // Las motas quedan rezagadas respecto de la boquilla.
            float spray(float2 uv)
            {
                float2 id=floor(uv);
                float2 offset=float2(seed(id),seed(id+27))-.5;
                float size=seed(id+9);
                float d=length(frac(uv)-.5-.53*offset);
                return (1-smoothstep(.09*size,.11+.13*size,d))*step(.47,size);
            }

            half4 paint(float2 uv)
            {
                float x=uv.x, y=uv.y;
                float lag=_Flight.x-x;
                float t=_Flight.w;
                float2 p=float2(32*x-2.4*t,y*3.8);
                float dust=seed(floor(p*float2(12,15)));
                float grain=noise(p*3.9)-.5;
                float cloud=noise(p)+.48*noise(p*2.3);
                float d=y-.12*sin(13*x-t*1.9)-.10*(cloud-.7);
                float head=exp2(-abs(lag)*26);
                float aa=clamp(fwidth(d)*.62,.012,.12);
                float width=(.16+.054*sin(28*x-t*4)+.06*cloud+.094*head)
                            *(1-smoothstep(.15,.78,lag));
                float edge=abs(d)+.068*grain+.038*(dust-.5)-width;
                float fill=1-smoothstep(-aa,aa,edge);
                float key=1-smoothstep(.041,.041+aa,edge);
                // Un segundo trazo a pulso y una pasada fina de blanco sobre la pintura.
                float twin=abs(d-.32-.09*sin(17*x+t*2))+.065*grain;
                float echo=(1-smoothstep(.022,.047+aa,twin))*smoothstep(.18,.77,cloud);
                float streak=abs(d+.087+.039*sin(14*x-t*2))+.026*grain;
                float glint=(1-smoothstep(.013,.031+aa,streak))*smoothstep(.31,.69,cloud);
                float gaps=smoothstep(.18,.62,lag);
                float wet=1-smoothstep(.11,.64,lag+grain*.18);
                float dots=spray(float2(x*70-t*3,y*11))+.67*spray(float2(x*137-t*6,y*17));
                float haze=saturate((.96-abs(d))*cloud);
                float sprayAlpha=haze*(.21+dust*.32+dots*1.64+head*.35);
                float tail=1-smoothstep(.38,.87,lag+.27*grain);
                float lead=1-smoothstep(-.035,.014,-lag+.026*grain+.065*abs(d));
                float ends=smoothstep(0,.065,x)*(1-smoothstep(.78,1,abs(y)));
                float a=max(sprayAlpha*tail,max(key*wet,echo*tail));
                half3 c=lerp(_Mint,_Ink,key);
                c=lerp(c,_Mint*(.83+.22*dust),fill);
                c=lerp(c,_Carmine,echo);
                c=lerp(c,half3(1,1,.88),saturate(glint*fill*.86+head*fill*.86));
                c=lerp(c,_Mint,gaps*(1-wet));
                return half4(c,saturate(a*lead*ends));
            }

            #include "SelloMaikol.cginc"
            half4 frag(Interpolator i):SV_Target
            {
                if (i.uv.z>.5) return stamp(i.uv.xy);
                return paint(i.uv.xy);
            }
            ENDCG
        }
    }
}
