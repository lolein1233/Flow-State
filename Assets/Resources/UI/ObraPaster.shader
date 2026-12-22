Shader "FLOWSTATE/ObraPaster"
{
    Properties
    {
        [PerRendererData] _MainTex ("Retrato",2D) = "black" {}
        _Reveal ("Retrato impreso",Float) = 0
        _Cross ("Tachadura",Float) = 0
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
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Reveal, _Cross;
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            v2f vert(appdata_full v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                return o;
            }

            float hash(float2 p)
            {
                float3 v = frac(float3(p.xyx)*float3(.1031,.1030,.0973));
                v += dot(v,v.yzx+33.33);
                return frac((v.x+v.y)*v.z);
            }

            float noise(float2 p)
            {
                float2 cell=floor(p), t=smoothstep(0.,1.,frac(p));
                return lerp(lerp(hash(cell),hash(cell+float2(1,0)),t.x),
                            lerp(hash(cell+float2(0,1)),hash(cell+1),t.x),t.y);
            }

            float3 readPrint(sampler2D source,float2 uv)
            {
                float3 rgb = tex2D(source,uv).rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    rgb = LinearToGammaSpace(rgb);
                #endif
                return rgb;
            }

            // Condensed sign lettering in a 100 by 160 unit em, cut corners and tight counters.
            float slab(float2 v,float2 size)
            {
                return max(abs(v.x)-size.x,abs(v.y)-size.y);
            }

            float notch(float2 v,float2 size,float chamfer)
            {
                return max(slab(v,size),abs(v.x)+abs(v.y)-size.x-size.y+chamfer);
            }

            float letterC(float2 p)
            {
                float outside=notch(p,float2(47,80),18);
                float inside=min(notch(p,float2(10,51),5),slab(p-float2(30,1),float2(30,19)));
                return max(outside,-inside);
            }

            float letterD(float2 p)
            {
                float outside=notch(p,float2(47,80),p.x>0?21:0);
                float inside=notch(p+float2(2,0),float2(11,51),p.x>0?7:0);
                return max(outside,-inside);
            }

            float letterA(float2 p)
            {
                float w=abs(p.x);
                float outside=max(max(w-49,w-(37-p.y*.18)),abs(p.y)-80);
                float counter=max(w-(8-p.y*.085),max(p.y-51,-10-p.y));
                float foot=max(w-14,p.y+39);
                return max(outside,-min(counter,foot));
            }

            float letterR(float2 p)
            {
                float bowl=notch(p-float2(0,29),float2(46,51),p.x>0?17:0);
                bowl=max(bowl,-notch(p-float2(0,29),float2(10,22),4));
                float leg=slab(float2(p.x+p.y*.28-9,p.y+46),float2(19,34));
                return min(min(bowl,leg),slab(p+float2(28,0),float2(18,80)));
            }

            float title(float2 p)
            {
                p.y -= (p.x-380)*.071;
                p.x -= (p.y-130)*.097;
                float d=2000;
                if (p.y>330)
                {
                    float2 t=float2((p.x-92)/1.18,(p.y-430)/1.19);
                    d=letterC(t);
                    d=min(d,slab(t-float2(74,0),float2(20,80)));
                    float2 u=t-float2(148,0);
                    d=min(d,max(notch(u,float2(47,80),u.y<0?18:0),
                        -notch(u-float2(0,18),float2(10,68),5)));
                    d=min(d,letterD(t-float2(249,0)));
                    d=min(d,letterA(t-float2(349,0)));
                    d=min(d,letterD(t-float2(450,0)));
                }
                else
                {
                    float2 b=float2((p.x-103)/1.326,(p.y-234)/1.13);
                    d=letterC(b);
                    d=min(d,slab(b-float2(72,0),float2(19,80)));
                    d=min(d,slab(b-float2(99,-64),float2(46,16)));
                    d=min(d,letterA(b-float2(198,0)));
                    d=min(d,letterR(b-float2(298,0)));
                    d=min(d,letterA(b-float2(398,0)));
                }
                return d;
            }

            float stroke(float2 p,float slope,float progress,float grit)
            {
                float across=p.y-slope*p.x;
                float along=p.x/495+.5;
                float edge=abs(across+3*sin(.05*p.x))+along*10;
                float bristle=hash(floor(float2(across*.6,p.x*.023)));
                return step(edge,29+bristle*13-grit*10) *
                    step(0,along)*step(along,progress*1.1-.08*bristle);
            }

            float4 frag(v2f i):SV_Target
            {
                float2 px = i.uv*float2(1240,590);
                float grain=hash(floor(px*.96));
                float pulp=noise(px*.123);
                float scuff=noise(px*.019);
                float fibre=noise(float2(px.x*.024,px.y*.82));
                float2 jitter=float2(pulp,grain)-.5;
                float2 p=px+2.6*jitter;
                float3 stock=float3(.945,.891,.715);
                float3 ink=float3(.05,.073,.066);
                float3 gold=float3(.997,.735,.088);
                float3 petrol=float3(.055,.303,.263);
                float3 vermilion=float3(1,.168,.057);

                float seam=px.x+5*(fibre-.5)+8*(scuff-.5)+grain*2;
                float edge=min(min(px.x,1240-px.x),min(px.y,590-px.y));
                float tear=1+2.7*grain+6*scuff+7*pulp;
                float cover=smoothstep(0,2,edge-tear);
                float crease=min(abs(seam-404),abs(seam-798));

                // Screen-printed cutout against an off-register circular sun.
                float2 faceUV=(p-float2(706,1))/float2(525,641);
                float3 photo=readPrint(_MainTex,faceUV);
                float inPhoto=step(0,faceUV.x)*step(faceUV.x,1);
                float silhouette=(1-smoothstep(.22,.57,photo.g-max(photo.r,photo.b)))*inPhoto;
                float density=dot(photo,float3(.26,.61,.13));
                float dots=sin(p.x*.75+p.y*.35)*sin(p.y*.75-p.x*.35);
                float light=smoothstep(.56,.64,density+(photo.b-photo.r)*.54+dots*.12+grain*.045);
                float3 face=lerp(ink,petrol,smoothstep(.22,.27,density+.13*dots)*.87);
                face=lerp(face,stock,light);
                float2 sun=p-float2(1004,336);
                float rays=sin(29*atan2(sun.y,sun.x));
                float3 back=lerp(ink,petrol,step(.52,rays)*.86);
                back=lerp(back,stock,step(length(sun),233));
                back=lerp(back,gold,step(length(sun),219));
                // The old municipal seal stays in the sun until the portrait is overprinted.
                float2 city=sun/215;
                float range=max(.42-abs(city.x+.4)*.94,.32-abs(city.x-.52)*1.18);
                float peak=city.y-range;
                float3 skyline=lerp(gold,stock,step(peak,0));
                skyline=lerp(skyline,petrol,step(peak,-.075));
                float lot=(city.x+.075)*5;
                float roof=-.27+.23*cos(floor(lot)*3.52)+.20*step(abs(city.x),.21);
                if(city.y<roof+.032) skyline=stock;
                if(city.y<roof && frac(lot)>.13)
                {
                    skyline=ink;
                    if (frac(lot*2)>.49 && frac((city.y-roof)*10)>.53) skyline=stock;
                }
                if (city.y<-.54) skyline=ink;
                if (city.y<-.61 && city.y>-.68) skyline=vermilion;
                // Each pass travels independently across the halftone rather than across the lettering.
                float inkLine=faceUV.y+.115*faceUV.x+.12*(scuff-.5)+.07*(grain-.5);
                float erase=smoothstep(-.05,.04,inkLine+_Reveal*2.23-1.44);
                float develop=smoothstep(-.03,.04,_Reveal*2.23-inkLine-.85);
                back=lerp(back,skyline,(1-erase)*step(length(sun),214));
                float3 page=lerp(back,face,silhouette*develop);

                // Torn gold sheet. The black panel at the foot carries the campaign slogan.
                float border=744+.09*(px.y-300)+22*(scuff-.5)+10*(pulp-.5);
                if (p.x < border)
                {
                    page = p.x>border-8 ? stock : gold;
                    float shade=title(p+float2(6,5));
                    float type=title(p);
                    float aa=clamp(fwidth(px.y)*.5,.65,4);
                    page=lerp(page,stock,1-smoothstep(-aa,aa,shade));
                    page=lerp(page,ink,1-smoothstep(-aa,aa,type));
                }
                float baseline=p.y-(p.x-402)*.07;
                if (p.x<766+fibre*38 && baseline<131+7*(fibre-.5) && baseline>43+fibre*4)
                    page=ink;
                float cross1=stroke(p-float2(989,354),.52,saturate(_Cross*2.12),pulp);
                float cross2=stroke(p-float2(991,365),-.53,saturate(_Cross*2.2-1.04),grain);
                page=lerp(page,vermilion,max(cross1,cross2)*(.89+.11*grain));

                page+=.12*(grain-.5)+.10*(scuff-.5)+.09*(pulp-.5);
                page=lerp(page,stock,.68*step(1.51,grain+pulp*.84));
                page-=.18*exp(-crease*.23);
                page+=.11*exp(-abs(crease-4)*.55);
                float3 result=page;
                #ifndef UNITY_COLORSPACE_GAMMA
                    result=GammaToLinearSpace(saturate(result));
                #endif
                return float4(result,cover);
            }
            ENDCG
        }
    }
}
