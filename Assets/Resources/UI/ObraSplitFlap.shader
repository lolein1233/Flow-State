Shader "FLOWSTATE/Panel de solapas"
{
    Properties
    {
        [PerRendererData] _MainTex ("Registro de la obra", 2D) = "black" {}
        _Campaign ("Campaña completa", 2D) = "black" {}
        _Title ("Ciudad Clara", 2D) = "white" {}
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
            sampler2D _MainTex, _Campaign, _AdA, _AdB, _Order;
            float _Reveal, _Return, _From, _To, _Rotated, _Loop;
            float _Rows;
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
            float cloud(float2 p)
            {
                float2 c=floor(p), f=p-c;
                f*=f*(3-2*f);
                return lerp(lerp(randCell(c),randCell(c+float2(1,0)),f.x),lerp(randCell(c+float2(0,1)),randCell(c+1),f.x),f.y);
            }
            // El encuadre se calcula al fotografiar la pieza. La cámara del diario
            // comparte la textura, pero aquí se respeta la proporción de la pancarta.
            float3 muralPrint(float2 uv, float2 dx, float2 dy, bool ordered)
            {
                float2 st=(uv-.5)*_PrintScale.xy+.5;
                // Para piezas altas prolongar el papel del margen del negativo.
                float3 ink=tex2Dgrad(_MainTex,saturate(st),dx*_PrintScale.xy,dy*_PrintScale.xy).rgb;
                float grain=randCell(floor(uv*float2(1820,866)));
                ink*=.988+.024*grain;
                if (!ordered) return ink;
                // Un timbre de goma entintado a mano: carga más de un lado y se come los bordes.
                float2x2 turn=float2x2(.9962,.0872,-.0872,.9962);
                float2x2 frame=mul(float2x2(.728,0,0,2.27),mul(turn,float2x2(2.08,0,0,1)));
                float2 q=mul(frame,uv-.5)+.5;
                float2 edge=min(q,1-q)*float2(3.12,1);
                float d=min(edge.x,edge.y);
                float2 flat=uv*float2(2.08,1);
                float worn=cloud(flat*17)*.5+cloud(flat*43)*.3+cloud(flat*118)*.2;
                float pressure=smoothstep(-.007,.007,d+(worn-.52)*.03);
                float text=tex2Dgrad(_Order,q,mul(frame,dx),mul(frame,dy)).r;
                float rule=1-smoothstep(.004,.010,abs(d-.045));
                float mask=saturate(max(rule,text)+(worn-.5)*.35*step(.2,max(rule,text)));
                float3 red=float3(.70,.018,.028)*(.80+.34*worn);
                float3 stamp=lerp(red,float3(1,.93,.80),mask);
                float dry=smoothstep(.60,.74,worn+.10*(q.x-.5));
                return lerp(ink,stamp,pressure*(.97-.55*dry));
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
                    // El afiche del Ocre va entero, con su borde; la campaña vieja trae aire arriba y abajo.
                    float2 scale=_Loop<=0 && _To==1 ? float2(1,1) : float2(.997,.86);
                    float2 st=uv*scale+(1-scale)*float2(0,.5);
                    ad=tex2Dgrad(_Campaign,st,dx*scale,dy*scale).rgb;
                }
                else if (frame > 2.5)
                    ad = tex2Dgrad(_AdB,float2(uv.x,.49+.5*uv.y),dx,dy).rgb;
                else if (frame > 1.5)
                    ad = tex2Dgrad(_AdA,uv,dx,dy).rgb;
                else ad=muralPrint(uv,dx,dy,false);
                return ad;
            }
            static const float Bars=36;
            // Cuánto giró esta barra en una pasada, en caras. La fila arranca de izquierda a derecha,
            // ninguna engancha justo a tiempo, y cada una se pasa un poco antes de calzar.
            float barTurn(float n, float went)
            {
                float lag=.02+.58*n/(Bars-1)+.036*(randCell(float2(n,3.7))-.5);
                float u=saturate((went-lag)/.36);
                return smoothstep(0,.70,u)+.05*sin(UNITY_PI*saturate((u-.70)/.30))*step(.70,u);
            }
            // El Ocre es un cartel de prismas. Cada barra tiene tres caras: la campaña, la foto de la pieza
            // y la misma foto con la orden encima.
            float3 prisms(float2 uv, float2 dx, float2 dy)
            {
                const float r=.57735, third=2.0943951;
                float at=uv.x*Bars, home=floor(at), best=-9, side=0, face=0, lean=0, bar=0, spin=0;
                for (int k=-1;k<=1;k++)
                {
                    float n=home+k;
                    if (n<0 || n>=Bars) continue;
                    float turn=barTurn(n,saturate(_Reveal/.45))+barTurn(n,saturate((_Reveal-.62)/.38))+barTurn(n,_Return);
                    float x=(at-n-.5)*2;
                    for (int j=0;j<3;j++)
                    {
                        float a=(j-turn)*third;
                        a-=6.2831853*round(a/6.2831853);
                        float c=cos(a), sn=sin(a);
                        if (c<.03) continue;
                        float s=(x-r*sn)/c, z=r*c-s*sn;
                        if (abs(s)<=1 && z>best) { best=z; side=s; face=j; lean=a; bar=n; spin=saturate(abs(turn-round(turn))*9); }
                    }
                }
                // Entre barra y barra se ve el fondo del cajón.
                if (best<-8) return float3(.010,.014,.018);
                float2 st=float2((bar+.5+side*.5)/Bars,uv.y);
                float wide=1/max(.18,cos(lean));
                dx.x*=wide; dy.x*=wide;
                float3 color=face<.5 ? printFrame(0,st,dx,dy) : muralPrint(st,dx,dy,face>1.5);
                // La lona brilla justo cuando la cara pasa frente a los focos, y se apaga de canto.
                float lit=saturate(cos(lean));
                float gleam=exp2(-pow((lean-.42)/.15,2))+.6*exp2(-pow((lean+.36)/.13,2));
                color=color*lerp(.10,1,lit*lit)+gleam*spin*float3(.30,.31,.34)*(.45+.55*cloud(float2(bar*7.3,uv.y*9)));
                float aa=2*Bars*fwidth(uv.x);
                float rim=smoothstep(.93-aa*.5,.93+aa*.5,abs(side));
                color=lerp(color,float3(.30,.32,.35)*lit,rim*spin*.85);
                return color*(1-.17*smoothstep(1-aa*1.4,1,abs(side)));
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
                float glint=saturate(1-abs(seam/aa-1))*step(0,y);
                float pin=step(abs(y),.085)*step(min(uv.x,1-uv.x),.014);
                color*=1-(gap*.87+hinge*.49)*detail;
                color+=.062*glint*detail+depth*.14*saturate(1-abs(y-h)/aa);
                color=lerp(color,float3(.12,.13,.15),pin*detail);
                bool ocre=_Loop<=0 && _To==1;
                if (ocre) color=prisms(uv,dx,dy);
                // Keep the metal surround still even when the display is flipping.
                float2 corner=abs((uv-.5)*float2(2.08,1))-float2(.995,.455);
                float sd=length(max(corner,0))+min(max(corner.x,corner.y),0)-.045;
                float border=smoothstep(-.018,-.007,sd);
                float metal=.024+.22*exp(-abs(sd+.006)*395);
                color=lerp(color,metal.xxx,border);
                if (ocre) color=floodlight(uv,color);
                return half4(color,1-smoothstep(-.002,0,sd));
            }
            ENDCG
        }
    }
}
