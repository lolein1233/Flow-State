Shader "FLOWSTATE/UI/BlackbookStock"
{
    Properties
    {
        [PerRendererData] _MainTex("Texture",2D)="white"{}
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
            sampler2D _MainTex;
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
            // Head and tail dip where the leaf rolls into the binding.
            float trimmed(float2 q)
            {
                float dip=15*exp(-q.x/26)+5*exp(-q.x/120)+3*q.x*q.x/502681;
                return aa(max(dip-918+q.y,.7*dip-q.y));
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
            float3 usedSheet(float3 col,float2 q,float seed,float grain)
            {
                float2 s=seed*float2(31.81,12.68);
                float2 r=q+s;
                float broad=noisePaper(r*.009);
                float tooth=noisePaper(r*.082);
                float patch=.58*broad+.30*tooth+.12*grain;
                float2 edge=min(q,float2(709,918)-q);
                float end=hash(s+35);
                col*=1-float3(.035,.05,.08)*patch;
                col*=1-exp(-min(edge.x,edge.y)/15)*(.25+tooth)*float3(.10,.13,.18);

                // Print left by the base of a can, and thumbs next to the gutter.
                float2 ring=q-float2(99+507*hash(s+47),154+604*hash(s+9));
                float circle=length(ring*float2(1,1.04))-(62+28*end)+tooth*4;
                float stain=.76*exp(-abs(circle)*.24)+.33*exp(-abs(circle+7)*.59);
                col*=1-.5*stain*smoothstep(.12,.6,patch+grain*.28)*float3(.75,.91,1);

                // Cap tests: a coloured cloud at the fore-edge, black mist in a corner.
                float2 sp=q-float2(690-64*end,76+766*hash(s+16));
                float2 soot=q-float2(71+83*hash(s+31),hash(s+8)>.5?887:36);
                // Keep the title and keyboard prompts legible without stamping
                // a clean rectangle onto the stock.
                float lower=smoothstep(12,41,abs(q.y-62));
                float upper=smoothstep(30,70,abs(q.y-823));
                float clearance=lerp(lower*upper,1,smoothstep(536,665,q.x));
                float ink=saturate(1-length(sp*float2(.0052,.0038))+.41*(tooth-.5));
                float black=saturate(1-length(soot*float2(.005,.007))+.46*(broad-.5));
                float2 spray=r+float2(0,q.x*.28);
                float dots=flecks(spray*.075,ink*1.19);
                float spatter=flecks(r*.044,black*1.42);
                float dust=step(.47-.35*ink*ink,grain);
                float3 paint=hash(s+17)>.5?float3(.93,.05,.33):float3(.02,.62,.72);
                float mask=saturate(ink*ink*(.64+dust*.62)+dots*.93);
                col=lerp(col,paint,mask*clearance*.9);
                float dry=black*black*(.4+.6*step(.31,grain));
                return lerp(col,float3(.03,.025,.04),saturate(dry+spatter*.9)*clearance);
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
                    float2 q=float2(fold*709,uv.y*918);
                    a=trimmed(q);
                    col*=.985+.05*grain-.03*hash(floor(uv*float2(246,370)));
                    if(seed<100) col=usedSheet(col,q,seed,grain);
                    // The leaf arches: a light crest, then a slow fall to its cut edge.
                    col*=1-.05*smoothstep(.45,1,fold)-.38*aa(707.7-q.x);
                }
                else if(kind<3)
                {
                    // Black vinyl with stitched, double embossed edge.
                    float d=box(p,float2(.997,.997),.033);
                    a=aa(d);
                    col*=.8+grain*.25+.13*sin(uv.y*1260)+.58*saturate(1-abs(p.x+p.y*.63));
                    col+=.028*exp(-abs(d+.022)*181)-.015*exp(-abs(d+.03)*220);
                    col+=.037*aa(abs(d+.047)-.0015)*step(.41,frac((uv.x+uv.y)*84));
                }
                else if(kind<4)
                {
                    // Fore-edge of the block: sections of leaves, each a little lower
                    // than the last and shaded by the one above. 70 units wide.
                    float x=70*(seed>99?1-uv.x:uv.x);
                    float slot=floor(x/4.6);
                    float gap=x-(slot+.75*hash(slot+seed))*4.6;
                    float leaf=slot+step(0,gap)+seed*7;
                    float drop=4+.17*x+3*hash(leaf+3);
                    a=aa(max(drop-918+uv.y*918,.55*drop-uv.y*918));
                    float depth=lerp(.22,.85,hash(slot+seed+19));
                    col*=1-.30*step(0,gap)*exp(-gap*.55)*depth-.10*x/70+grain*.05;
                    // Photographs printed to the edge show as slivers of colour.
                    float bleed=step(.62,hash(leaf+41))*smoothstep(.5,.62,noisePaper(float2(leaf*9,uv.y*21)));
                    float3 dye=.12+.75*float3(hash(leaf+floor(uv.y*9)),hash(leaf+5+floor(uv.y*7)),hash(leaf+9+floor(uv.y*11)));
                    col=lerp(col,dye,bleed*step(0,gap)*exp(-gap*.9)*.8);
                    col*=1-depth*exp(-abs(gap)*1.35);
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
                    a=pow(uv.x,2)*trimmed(float2((1-uv.x)*709,uv.y*918));
                }
                else if(kind<12)
                {
                    // Gutter: a deep crease, a wide soft shadow and the glow on the arch.
                    float x=(1-uv.x)*230;
                    float shade=.66*exp(-x/5)+.25*exp(-x/30)+.09*exp(-x/85)*(1-x/230);
                    float glow=.04*exp(-pow((x-118)/42,2));
                    a=saturate(shade+glow);
                    col=glow/max(a,.001);
                    a*=trimmed(float2(x,uv.y*918));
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
                else if(kind<14)
                {
                    float2 q=float2(p.x,p.y-.22*sin(p.x*3));
                    float main=slash(q,float2(-.94,.08),float2(.99,.21),.29);
                    float tail=slash(q,float2(.74,-.13),float2(-.55,-.56),.16);
                    float progress=i.tint.r;
                    a=max(main*step(uv.x,1.48*progress),tail*step(1-uv.x,3*progress-1.96));
                    a*=.87+.25*grain;
                    col=lerp(float3(.012,.009,.022),float3(.92,.024,.12),tail);
                }
                else
                {
                    // Offset print on matt stock. frac() breaks the derivatives at the border.
                    fixed4 photo=tex2Dgrad(_MainTex,uv,ddx(i.uv),ddy(i.uv));
                    col*=photo.rgb*(.985+.06*grain)+.012;
                    a=photo.a*aa(box(p,1,0));
                }
                return fixed4(col,a*i.tint.a);
            }
            ENDCG
        }
    }
}
