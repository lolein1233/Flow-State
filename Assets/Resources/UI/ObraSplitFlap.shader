Shader "FLOWSTATE/Panel de solapas"
{
    Properties
    {
        [PerRendererData] _MainTex ("Registro de la obra", 2D) = "black" {}
        _Campaign ("Campaña completa", 2D) = "black" {}
        _Title ("Ciudad Clara", 2D) = "white" {}
        _Slogan ("Lema", 2D) = "white" {}
        _Watch ("Vigilancia", 2D) = "white" {}
        _AdA ("Publicidad A", 2D) = "black" {}
        _AdB ("Publicidad B", 2D) = "black" {}
        _Rows ("Filas", Range(3,10)) = 6
        [Toggle] _Rotated ("UV verticales", Float) = 0
        _Loop ("Segundos por anuncio (0 = control manual)", Float) = 0
        _From ("Afiche de salida", Float) = 0
        _To ("Afiche de llegada", Float) = 1
        _Reveal ("Giro", Range(0,1)) = 0
        _Order ("Orden municipal", 2D) = "black" {}
        _Cut ("Dónde se parte la palabra, en la orden", Range(0,1)) = .36
        _Return ("Retorno a la campaña", Range(0,1)) = 0
        _PrintScale ("Encuadre de la pieza", Vector) = (1,.528,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            sampler2D _MainTex, _Campaign, _Slogan, _AdA, _AdB, _Order;
            float _Reveal, _Return, _From, _To, _Rotated, _Loop;
            float _Rows, _Cut;
            float4 _PrintScale;
            // Consecutive slats show the same incoming row until their own row locks.
            // The first blank is the dark reverse of the old advertisement.
            float3 strip(float turn, float row, float total, float from, float to)
            {
                if(turn<.5) return float3(from,0,1);
                if(turn<1.5) return float3(-1,0,.12);
                float delta=max(0,row-(turn-2));
                return float3(to,delta/total,delta<.5 ? 1 : .32);
            }
            struct interpolator { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            interpolator vert(appdata_base v)
            {
                interpolator o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=v.texcoord.xy;
                return o;
            }
            float randCell(float2 p)
            {
                float3 a=frac(p.xyx*float3(.1031,.1099,.1371));
                a+=dot(a,a.yzx+31.3);
                return frac((a.x+a.y)*a.z);
            }
            float sloganPlate(float2 st, float2 dx, float2 dy)
            {
                float grey=tex2Dgrad(_Slogan,st,dx,dy).r;
                // Compensar la rampa de gris del lema original (166..250 sobre blanco).
                float ink=(1-grey)/max(.019,.368-.372*st.x);
                return smoothstep(.15,.79,ink);
            }
            // El encuadre se calcula al fotografiar la pieza. La cámara del diario
            // comparte la textura, pero aquí se respeta la proporción de la pancarta.
            float3 muralPrint(float2 uv, float2 dx, float2 dy)
            {
                float2 st=(uv-.5)*_PrintScale.xy+.5;
                // Para piezas altas prolongar el papel del margen del negativo.
                float3 ink=tex2Dgrad(_MainTex,saturate(st),dx*_PrintScale.xy,dy*_PrintScale.xy).rgb;
                float grain=randCell(floor(uv*float2(1820,866)));
                ink*=.988+.024*grain;
                // Sello en coordenadas del pliego, antes de girar cada solapa. El hueco de la palabra cae en la junta de las dos mitades.
                float2x2 turn=float2x2(.9986,.0523,-.0523,.9986);
                float2x2 frame=mul(float2x2(.728,0,0,2.27),mul(turn,float2x2(2.08,0,0,1)));
                float2 q=mul(frame,uv-.5)+float2(_Cut,.5);
                float2 edge=min(q,1-q)*float2(3.12,1);
                float d=min(edge.x,edge.y);
                float pressure=smoothstep(-.006,.006,d+(grain-.5)*.012);
                float text=tex2Dgrad(_Order,q,mul(frame,dx),mul(frame,dy)).r;
                float rule=1-smoothstep(.003,.009,abs(d-.033));
                float3 red=float3(.67,.016,.023)*(.9+.18*grain);
                float3 stamp=lerp(red,float3(1,.91,.74),max(rule,text));
                return lerp(ink,stamp,pressure*(.97-.28*step(.976,grain)));
            }
            // El lienzo de UI no recibe iluminación de URP. Proyectar la huella
            // de los cinco focos sobre el metal y las láminas en coordenadas fijas.
            float3 floodlight(float2 uv, float3 color)
            {
                float x=abs(uv.x-.5);
                float2 y=float2(1-uv.y,uv.y);
                float2 distanceX=float2(min(x,abs(x-.34)),abs(x-.245))*2.10;
                float2 offset=distanceX/(.058+.62*y);
                float2 pool=exp2(-2.1*offset*offset-5.6*y);
                float3 light=pool.x*float3(1,.59,.22)+pool.y*float3(.22,.57,1);
                float edge=smoothstep(.29,.53,max(x,abs(uv.y-.5)));
                return color*(1-.38*edge+.65*light)+light*.20;
            }
            float3 printFrame(float frame, float2 uv, float2 dx, float2 dy)
            {
                float3 ad = 0;
                if (frame < .5)
                {
                    float2 scale=float2(.997,.86);
                    float2 st=uv*scale+float2(0,.07);
                    ad=tex2Dgrad(_Campaign,st,dx*scale,dy*scale).rgb;
                    // Mantener la fotografía de campaña y realzar sus dos tintas sólo en el Ocre.
                    if (_Loop<=0 && _To==1)
                    {
                        float red=smoothstep(.028,.19,ad.r-ad.b);
                        ad=lerp(ad,min(1,ad*float3(1.62,1.42,1.12)),red);
                        if (st.y>.644 && st.y<.81)
                        {
                            // Separar el lema del título de la campaña.
                            float2 label=float2(st.x,.696+(st.y-.734)*.75);
                            float2 slope=scale*float2(1,.75);
                            float ink=sloganPlate(label,dx*slope,dy*slope);
                            float3 stock=tex2Dgrad(_Campaign,float2(st.x,.807),dx*scale,dy*scale).rgb;
                            float band=smoothstep(.644,.655,st.y)*(1-smoothstep(.793,.81,st.y));
                            ad=lerp(ad,lerp(stock,float3(1,.94,.82),ink),band);
                        }
                    }
                }
                else if (frame > 2.5)
                    ad = tex2Dgrad(_AdB,float2(uv.x,.49+.5*uv.y),dx,dy).rgb;
                else if (frame > 1.5)
                    ad = tex2Dgrad(_AdA,uv,dx,dy).rgb;
                else ad=muralPrint(uv,dx,dy);
                return ad;
            }
            half4 frag(interpolator i):SV_Target
            {
                float2 uv=_Rotated>.5 ? float2(i.uv.y,1-i.uv.x) : i.uv;
                float2 dx=ddx(uv), dy=ddy(uv);
                float from=_From, to=_To, progress=_Reveal;
                if (_Loop>0)
                {
                    float seconds=max(2.0,_Loop);
                    float reel=fmod(_Time.y,seconds*3)/seconds;
                    from=reel<1 ? 2 : (reel<2 ? 3 : 0);
                    to=reel<1 ? 3 : (reel<2 ? 0 : 2);
                    progress=saturate(1-(1-frac(reel))*seconds/1.42);
                }
                float rows=clamp(round(_Rows),3,10);
                float row=rows-1-floor(uv.y*rows);
                float y=frac(uv.y*rows)*2-1;
                float travel=max(0,progress-.024*row/(rows-1));
                float turns=min(row+2,travel*(rows+1)/.86);
                float last=min(floor(turns),row+1);
                float u=turns-last;
                float3 oldStrip=strip(last,row,rows,from,to);
                float3 nextStrip=strip(last+1,row,rows,from,to);
                // Las dos baterías de solapas descubren una única imagen continua.
                // Cada lámina conserva su propia fila de la foto, incluso a medio giro.
                if (_Loop<=0 && to==1)
                {
                    if (_Return>0)
                    {
                        from=1;
                        to=0;
                        progress=_Return;
                    }
                    float bank=step(.5,uv.x);
                    // De ida, primero la izquierda entera, un respiro, y después la derecha: cada una trae su parte de la palabra.
                    float3 beat=_Return>0 ? float3(.27,.49,.235) : float3(.57,.291,.14);
                    float delay=bank*beat.x+beat.y*row/(rows-1);
                    u=saturate((progress-delay)/beat.z);
                    oldStrip=float3(from,0,1);
                    nextStrip=float3(to,0,1);
                }
                float h=cos(UNITY_PI*smoothstep(.04,.92,u));
                float depth=sqrt(saturate(1-h*h));
                float radius=abs(y)/max(.0001,abs(h)+.22*depth*abs(y));
                bool leaf=radius<=1 && y*h>0;
                float3 info=y>=0 ? nextStrip : oldStrip;
                float shade=1;
                float2 sampleUV=uv;
                if (leaf)
                {
                    info=h>0 ? oldStrip : nextStrip;
                    sampleUV.y+=(sign(h)*radius-y)*.5/rows;
                    shade=1-.68*depth+.21*depth*radius;
                }
                else shade=1-.74*depth*saturate(1-abs(y-h));
                sampleUV.y+=info.y;
                float3 steel=float3(.012,.019,.021);
                float3 color=printFrame(max(0,info.x),sampleUV,dx,dy);
                color=lerp(steel,color,info.x<0 ? 0 : info.z)*shade;
                float aa=max(.002,2*rows*fwidth(uv.y));
                float seam=1-abs(y);
                float gap=1-smoothstep(0,aa+.013,seam);
                float hinge=1-smoothstep(0,aa*.67,abs(y));
                float detail=saturate(1.25-aa*3);
                // Las juntas recuperan todo su contraste al moverse las solapas.
                if (_Loop<=0 && _To==1)
                    detail*=lerp(.30,1,depth);
                float glint=saturate(1-abs(seam/aa-1))*step(0,y);
                float pin=step(abs(y),.085)*step(min(uv.x,1-uv.x),.014);
                color*=1-(gap*.87+hinge*.49)*detail;
                color+=.062*glint*detail+depth*.14*saturate(1-abs(y-h)/aa);
                color=lerp(color,float3(.12,.13,.15),pin*detail);
                // Keep the metal surround still even when the display is flipping.
                float2 corner=abs((uv-.5)*float2(2.08,1))-float2(.995,.455);
                float sd=length(max(corner,0))+min(max(corner.x,corner.y),0)-.045;
                float border=smoothstep(-.018,-.007,sd);
                float metal=.024+.22*exp(-abs(sd+.006)*395);
                color=lerp(color,metal.xxx,border);
                if (_Loop<=0 && _To==1) color=floodlight(uv,color);
                return half4(color,1-smoothstep(-.002,0,sd));
            }
            ENDCG
        }
    }
}
