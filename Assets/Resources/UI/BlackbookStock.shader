Shader "FLOWSTATE/UI/BlackbookStock"
{
    Properties
    {
        [PerRendererData] _MainTex("Texture",2D)="white"{}
        _PageLift("Elevación de la hoja",Range(-1,1))=0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float _PageLift;
            struct Vertex { float4 pos : POSITION; float2 uv : TEXCOORD0; fixed4 tint : COLOR; };
            struct Varying { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 tint : COLOR; };
            Varying vert(Vertex v)
            {
                Varying o;
                o.pos = UnityObjectToClipPos(v.pos);
                o.uv = v.uv;
                o.tint = v.tint;
                return o;
            }
            float hash(float2 p)
            {
                float3 v = frac(p.xyx * float3(.1031,.1030,.0973));
                v += dot(v,v.yzx+33.33);
                return frac((v.x+v.y)*v.z);
            }
            float aa(float d) { return saturate(.5-d/max(.001,fwidth(d))); }
            float box(float2 p,float2 halfSize,float r)
            {
                float2 d=abs(p)-halfSize+r;
                return length(max(d,0))+min(max(d.x,d.y),0)-r;
            }
            // Six perforations in the material itself. The UVs follow the bent
            // page, so the metal and the page underneath show through each hole.
            float punch(float margin, float y)
            {
                float row=clamp(round((abs(y)-144)/108),0,2);
                return length(float2(margin-30,abs(y)-(144+108*row)));
            }
            float slash(float2 p,float2 start,float2 end,float width)
            {
                float2 dir=end-start;
                float t=saturate(dot(p-start,dir)/dot(dir,dir));
                return aa(length(p-start-dir*t)-width*(1-t));
            }
            float noisePaper(float2 q)
            {
                float2 cell=floor(q), f=frac(q);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(cell),hash(cell+float2(1,0)),f.x),
                            lerp(hash(cell+float2(0,1)),hash(cell+1),f.x),f.y);
            }
            // Uneven drops with a dense centre and a feathered perimeter.
            float flecks(float2 q,float density)
            {
                float2 cell=floor(q);
                float2 center=.18+.64*float2(hash(cell+12),hash(cell+41));
                float k=hash(cell);
                float radius=.06+.25*k*k*k;
                return aa(length(frac(q)-center)-radius)*smoothstep(.12,.42,density-hash(cell+75));
            }
            // Coordinates are in sheet units, from the binding to the free edge.
            // All wear is locked to the paper, including while the leaf curls.
            float3 wornSheet(float3 col,float2 q,float seed,float grain,inout float alpha)
            {
                float2 s=seed*float2(31.81,12.68);
                float2 r=q+s;
                float broad=noisePaper(r*.009);
                float tooth=noisePaper(r*.082);
                float patch=.58*broad+.30*tooth+.12*grain;
                float2 edge=min(q,float2(709,918)-q);
                float d=min(edge.x,edge.y);
                float rim=1-smoothstep(0,12+100*patch,d);
                float scuff=saturate(.32+patch+.55*grain);
                col*=1-float3(.22,.31,.43)*patch;
                col*=1-rim*scuff*float3(.51,.55,.60);
                col*=1-.47*aa(2.4+3*tooth-d);
                // Creased corner and the finer ridge left by folding it back.
                float end=hash(s+35);
                float corner=709-q.x+(end>.5?q.y:918-q.y)*(.7+.55*end);
                float seam=corner-112-120*hash(s+5)+4*tooth;
                col*=1-.23*exp(-abs(seam)*.21)-.10*exp(-abs(seam-10)*.09);
                col+=.13*exp(-abs(seam-3)*.45);
                float tip=corner-29-25*broad;
                alpha*=aa(-tip+grain*2);
                float flap=aa(tip-45);
                col*=1-.43*exp(-abs(tip-47)*.16);
                col=lerp(col,float3(.82,.77,.66)*(.74+.22*tooth+grain*.16),flap*.86);

                // A broken can-base print, thumbnail rubs and drag marks at the gutter.
                float2 baseMark=float2(99+507*hash(s+47),154+604*hash(s+9));
                if(seed==4) baseMark=float2(143,292);
                if(seed==6) baseMark=float2(516,180);
                float2 ring=q-baseMark;
                float circle=length(ring*float2(1,1.04))-(62+28*end)+tooth*4;
                float stain=(.76*exp(-abs(circle)*.24)+.33*exp(-abs(circle+7)*.59));
                col*=1-stain*smoothstep(.12,.6,patch+grain*.28)*float3(.75,.91,1);
                float rub=noisePaper(float2(r.x*.29+r.y*.024,r.y*.017));
                col*=1-.56*smoothstep(.49,.89,rub)*exp(-abs(q.x-44)*.019)*scuff;

                // A little black cap-test mist and a second, coloured pass.
                float2 sp=q-float2(690-64*end,76+766*hash(s+16));
                float2 soot=q-float2(71+83*hash(s+31),hash(s+8)>.5?887:36);
                if(seed==6) sp=q-float2(684,138);
                // Keep the title and keyboard prompts legible without stamping
                // a clean rectangle onto the coloured stock.
                float lower=smoothstep(12,41,abs(q.y-62));
                float upper=smoothstep(30,70,abs(q.y-823));
                float clearance=lerp(lower*upper,1,smoothstep(536,665,q.x));
                float ink=saturate(1-length(sp*float2(.006,.0045))+.41*(tooth-.5));
                float black=saturate(1-length(soot*float2(.005,.007))+.46*(broad-.5));
                float2 spray=r+float2(0,q.x*.28);
                float dots=flecks(spray*.075,ink*1.19);
                float spatter=flecks(r*.044,black*1.42);
                float dust=step(.47-.35*ink*ink,grain);
                float3 paint=lerp(float3(.005,.32,.36),float3(.65,.014,.12),step(.5,hash(s+17)));
                float mask=saturate(ink*ink*(.64+dust*.62)+dots*.93);
                col=lerp(col,paint,mask*clearance);
                float dry=black*black*(.53+.7*step(.31,grain));
                col=lerp(col,float3(.021,.012,.03),saturate(dry+spatter*.97)*clearance);
                return col;
            }
            fixed4 frag(Varying i) : SV_Target
            {
                // Each strip of UV space describes a different stock or metal fitting.
                float kind=floor(i.uv.x);
                float seed=floor(i.uv.y);
                float2 uv=frac(i.uv);
                float2 p=uv*2-1;
                float grain=hash(floor(uv*float2(931,1163)))-.5;
                float3 col=i.tint.rgb;
                float a=1;
                if(kind<2)
                {
                    float fold=kind<1?1-uv.x:uv.x;
                    float hole=punch(fold*709,p.y*459);
                    a=aa(11.5-hole);
                    col*=1-.47*aa(hole-14);
                    col+=.17*aa(abs(hole-14.5)-.8);
                    col*=.99-.29*exp(-fold*18)+.04*exp(-abs(fold-.115)*26)+grain*.082;
                    float2 lines=abs(frac(uv*float2(25,32))-.5);
                    float grid=1-smoothstep(.005,.042,min(lines.x,lines.y));
                    col*=1-grid*(kind<1?.15:.093);
                    col*=1-.024*hash(floor(uv*float2(246,370)));
                    col=wornSheet(col,float2(fold*709,uv.y*918),seed,grain,a);
                }
                else if(kind<3)
                {
                    // Black vinyl with stitched, double embossed edge.
                    float d=box(p,float2(.997,.997),.033);
                    a=aa(d)*aa(11.5-punch(uv.x*737-8.5,p.y*477));
                    col*=.8+grain*.25+.13*sin(uv.y*1260)+.58*saturate(1-abs(p.x+p.y*.63));
                    col+=.028*exp(-abs(d+.022)*181)-.015*exp(-abs(d+.03)*220);
                    col+=.037*aa(abs(d+.047)-.0015)*step(.41,frac((uv.x+uv.y)*84));
                }
                else if(kind<4)
                {
                    // Project a bent wire between two recessed eyelets. The metal stays
                    // pinned while the distance from its shadow to the sheet changes.
                    float2 xy=p*float2(66,40);
                    float lift=saturate(sign(p.x)*_PageLift);
                    float2 endPoint=float2(abs(xy.x)-29,xy.y+3);
                    float eye=length(endPoint);
                    float hole=aa(eye-10);
                    float3 rim=lerp(.009,.19+.1*endPoint.y/10,smoothstep(6,9,eye))*float3(.91,.93,1);
                    float arch=4-0.008*xy.x*xy.x;
                    float normalY=(xy.y-arch)/6;
                    float wire=aa(length(float2(max(abs(xy.x)-29,0),6*normalY))-6);
                    float reflection=exp(-pow(abs(normalY-.31)*4,2));
                    float sheen=.68+.21*sin(xy.x*.17)+.1*sin(xy.x*.45);
                    float metal=.043+.12*saturate(normalY+.4)+.84*reflection*sheen;
                    metal+=.2*exp(-abs(normalY+.84)*8);
                    metal*=1-.68*smoothstep(23,34,abs(xy.x));
                    float2 offset=float2(8,-12)*(1-.72*lift);
                    float shadow=1-smoothstep(1,16,length(endPoint-offset));
                    float wireShadow=1-smoothstep(2,12,abs(xy.y-arch-offset.y));
                    wireShadow*=1-smoothstep(25,38,abs(xy.x-offset.x));
                    a=max(max(hole,wire),max(shadow*.27,wireShadow*.34));
                    col=lerp(rim*hole,metal*float3(.92,.965,1),wire);
                }
                else if(kind<5)
                {
                    float cut=hash(floor(float2(uv.y*26,p.x>0?1:0)));
                    a=aa(abs(p.x)-.93-.07*cut)*(.8+grain*.26);
                    col*=.95+.09*grain+.08*sin(uv.x*233);
                }
                else if(kind<6)
                {
                    float pattern=fmod(floor(uv.x*15)+floor(uv.y*19),2);
                    col=lerp(float3(.016,.045,.26),float3(.78,.035,.028),pattern)*(.89+.22*grain);
                }
                else if(kind<7)
                {
                    float bar=hash(float2(floor(uv.x*104),12));
                    a=step(.39,bar);
                }
                else if(kind<8)
                {
                    // Torn paper mounts. Keep the central art and captions clean.
                    float2 card=uv*float2(480,210)+seed*13;
                    float rough=noisePaper(card*.17);
                    float dist=min((1-abs(p.x))*240,(1-abs(p.y))*105);
                    a=aa(2.9*rough+.85*grain-dist);
                    float dirt=(1-smoothstep(0,31,dist))*(rough+.3*grain);
                    col*=.94+.11*grain+.045*p.y-dirt*float3(.26,.32,.41);
                    col*=1-.16*aa(abs(dist-3)-.85);
                }
                else if(kind<9)
                {
                    float d=box(p,float2(.88,.87),.105);
                    a=1-smoothstep(-.18,.127,d);
                }
                else if(kind<10)
                {
                    col*=.95+grain*.11+.08*p.y;
                    a=aa(box(p,float2(.994,.994),.042));
                }
                else if(kind<11)
                {
                    a=pow(uv.x,2)*aa(12-punch((1-uv.x)*709,p.y*459));
                }
                else if(kind<12)
                {
                    float x=p.x*66;
                    float strip=aa(abs(x)-17);
                    float lift=saturate(sign(x)*_PageLift);
                    float d=max(0,abs(x)-17);
                    float shadow=(.31+lift*.32)*exp(-d/(10+12*lift));
                    float bevel=.062+.008*grain+.018*uv.y+.063*exp(-abs(x+14));
                    col=lerp(.006,bevel,strip)*float3(.85,.91,1);
                    a=max(strip,shadow);
                }
                else if(kind<13)
                {
                    // Dry paint breakup, a dense core and tapered handstyle accents.
                    float2 q=float2(p.x,p.y-.13*p.x);
                    float fiber=hash(float2(floor(q.y*43),floor(q.x*9)));
                    float d=length(q*float2(1.36,1.65))+.048*grain+.067*fiber;
                    float ink=1-smoothstep(.78,1.05,d);
                    float spray=step(.77+max(0,d-.86)*.91,grain+.5)*.84;
                    float2 r=float2(abs(p.x),p.y*sign(p.x));
                    float extension=.8+.17*i.tint.g;
                    float streak=slash(r,float2(.48,.28),float2(extension,.81),.079);
                    streak=max(streak,slash(r,float2(.52,.11),float2(1,.39),.045));
                    streak=max(streak,slash(r,float2(.42,.36),float2(.70,.91),.028));
                    float flick=slash(r,float2(.71,.15),float2(.95,.14),.036);
                    float wipe=1-smoothstep(i.tint.r*1.31-.25,i.tint.r*1.31,uv.x+.068*grain);
                    a=max(max(ink,spray),max(flick,streak))*wipe;
                    col=lerp(float3(.009,.006,.016),float3(.97,.033,.146),flick);
                }
                else
                {
                    float2 q=float2(p.x,p.y-.22*sin(p.x*3));
                    float main=slash(q,float2(-.94,.08),float2(.99,.21),.29);
                    float tail=slash(q,float2(.74,-.13),float2(-.55,-.56),.16);
                    float progress=i.tint.r;
                    a=max(main*step(uv.x,1.48*progress),tail*step(1-uv.x,3*progress-1.96));
                    a*=.87+.25*grain;
                    col=lerp(float3(.012,.009,.022),float3(.92,.024,.12),tail);
                }
                return fixed4(col,a*i.tint.a);
            }
            ENDCG
        }
    }
}
