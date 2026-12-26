Shader "FLOWSTATE/Menu/Living Logo"
{
 // One layer per material, drawn back to front by render queue. Every layer shares the same canvas UVs.
 Properties
 {
  [Enum(Shadow,0,Arrow,1,Liquid,2,Letters,3,ArrowOver,4,LiquidOver,5,Star,6)] _Layer("Layer",Float)=3
  _MainTex("Layer art",2D)="white"{}
  _Masks("Letters face / mid / extrusion, star",2D)="black"{}
  _LiquidMap("Liquid time / leap / height / over",2D)="black"{}
  _StampMap("Arrow, letters, star time / arrow over",2D)="black"{}
  _ShadowTex("Arrow, liquid, letters, star shadow",2D)="black"{}
  _FaceColor("Letter face",Color)=(.6,.085,.065,1)
  _MidColor("Letter mid",Color)=(.7,.102,.075,1)
  _ExtrusionColor("Letter extrusion",Color)=(.965,.314,.188,1)
  _StarColor("Star",Color)=(.024,.667,.439,1)
  _HeroPosition("Hero camera position",Vector)=(0,0,-10,0)
  // Defaults show the finished logo outside Play Mode.
  _LogoClock("Animation clock (s)",Float)=60
  _LogoExit("Tear off before repainting",Range(0,1))=0
  _LogoTravel("Stroke travel",Range(0,1))=1
  _BackdropMotion("Motion amount",Range(0,1))=.82
  [ToggleUI] _PrintTone("Compensate the tonemapper",Float)=1
 }
 SubShader { Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"} Pass {
 ZWrite Off ZTest LEqual Cull Off Blend One OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma target 3.5
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "MenuTone.hlsl"
 struct A{float4 positionOS:POSITION;float2 uv:TEXCOORD0;};
 struct V{float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;};
 TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
 TEXTURE2D(_Masks); SAMPLER(sampler_Masks);
 TEXTURE2D(_LiquidMap); SAMPLER(sampler_LiquidMap);
 TEXTURE2D(_StampMap); SAMPLER(sampler_StampMap);
 TEXTURE2D(_ShadowTex); SAMPLER(sampler_ShadowTex);
 CBUFFER_START(UnityPerMaterial)
 float4 _FaceColor,_MidColor,_ExtrusionColor,_StarColor,_HeroPosition,_BackdropParallax;
 float _Layer,_LogoClock,_LogoExit,_LogoTravel,_BackdropMotion,_BackdropImpulse,_BackdropDirection,_PrintTone;
 CBUFFER_END
 // Baked times are stored as 0-1 over this many seconds.
 #define TIMELINE 4.0
 #define ARROW_HIT 2.34
 #define STAR_DONE 3.6
 static const float2 StarCentre=float2(.0658,.2045);
 float Hash21(float2 p){p=frac(p*float2(123.34,345.45));p+=dot(p,p+34.345);return frac(p.x*p.y);}
 float3 FoilSpectrum(float phase){return pow(saturate(.5+.5*cos(6.2831853*(phase+float3(0,.67,.33)))),1.28);}
 float Ring(float t,float decay,float speed){return t<0?1:exp(-t*decay)*cos(t*speed);}

 V vert(A i)
 {
  V o;o.uv=i.uv;
  int layer=(int)(_Layer+.5);
  float3 ws=TransformObjectToWorld(i.positionOS.xyz);
  float depth=0;          // toward the hero camera along its own ray: invisible at rest, real under parallax
  float3 leap=0;          // free 3D travel while a stroke is fresh
  float follow=0;         // mouse response, near layers travel further
  // Baked times are read from a low mip here: crossing strokes then bend the grid instead of tearing it.
  if(layer==0){depth=-.35;follow=-.012;}
  else if(layer==1||layer==4)
  {
   float age=_LogoClock-SAMPLE_TEXTURE2D_LOD(_StampMap,sampler_StampMap,i.uv,3).r*TIMELINE;
   depth=-.18;follow=-.004;
   leap=float3(.05,.05,-.9)*(1-smoothstep(0,.13,age));
  }
  else if(layer==2||layer==5)
  {
   float4 map=SAMPLE_TEXTURE2D_LOD(_LiquidMap,sampler_LiquidMap,i.uv,3.5);
   float age=_LogoClock-map.r*TIMELINE;
   depth=.05+map.b*.24;follow=.03;
   leap=float3(0,.13,-.8)*smoothstep(-.08,.05,age)*(1-smoothstep(.05,.6,age));
   // Loose ends lean with the can; anything touching the letters stays put.
   float loose=1-smoothstep(.02,.45,SAMPLE_TEXTURE2D_LOD(_ShadowTex,sampler_ShadowTex,i.uv,2).b);
   leap.x-=_BackdropDirection*_BackdropImpulse*.09*loose;
   leap.xy+=float2(sin(_Time.y*1.25+i.uv.y*9),cos(_Time.y*1.05+i.uv.x*8))*.012*loose*_BackdropMotion;
  }
  else if(layer==3)
  {
   float age=_LogoClock-SAMPLE_TEXTURE2D_LOD(_StampMap,sampler_StampMap,i.uv,3).g*TIMELINE;
   leap.z=-.75*Ring(age,9,13)*step(age,1);
   float hit=_LogoClock-ARROW_HIT;
   float shake=hit>0?exp(-hit*13)*sin(hit*62):0;
   leap.xy+=float2(.045,-.03)*shake*(1-smoothstep(.36,.44,i.uv.y));
  }
  else if(layer==6)
  {
   depth=.3;follow=.045;
   float t=_LogoClock-STAR_DONE;
   float angle=radians(-9)*Ring(t,6,14)+radians(2)*sin(_Time.y*1.4)*saturate(t)*_BackdropMotion+radians(12)*_BackdropDirection*_BackdropImpulse;
   float scale=1+.14*Ring(t,7,17);
   float3 centre=TransformObjectToWorld(float3(StarCentre-.5,0));
   float s,c;sincos(angle,s,c);float2 d=(ws.xy-centre.xy)*scale;
   ws.xy=centre.xy+float2(d.x*c-d.y*s,d.x*s+d.y*c);
  }
  ws=lerp(ws,_HeroPosition.xyz,depth/max(.01,distance(ws,_HeroPosition.xyz)));
  ws+=leap*_LogoTravel;
  // The logo partly follows the camera so it never leaves the frame at full mouse travel.
  ws.xy+=_BackdropParallax.xy*(float2(.85,.3)-follow)*_BackdropMotion;
  o.positionCS=TransformWorldToHClip(ws);
  return o;
 }

 float4 Over(float4 below,float3 colour,float alpha){return float4(colour*alpha+below.rgb*(1-alpha),alpha+below.a*(1-alpha));}
 // Paint dots thrown around a fresh stroke. nearness is the blurred coverage of that stroke.
 float Splatter(float2 uv,float nearness,float age,float seed)
 {
  float2 p=uv*float2(116,58)+seed,id=floor(p);
  float r=Hash21(id+seed);
  float2 jitter=(float2(Hash21(id+3.1),Hash21(id+7.7))-.5)*.55;
  float size=.07+.33*pow(Hash21(id+11.3),3);
  float drop=1-smoothstep(size-.07,size,length(frac(p)-.5-jitter));
  float life=smoothstep(-.05,.01,age)*(1-smoothstep(.12,.55,age));
  float grain=step(1-nearness*.42,Hash21(floor(uv*float2(1300,650))+seed));
  return (drop*step(.74,r)*step(.035,nearness)+grain*.55)*life;
 }

 half4 frag(V i):SV_Target
 {
  float2 uv=i.uv;
  // Before each repaint the print tears off in strips, like the glitch on the wall.
  float peel=Hash21(float2(floor(uv.y*46),17));
  float gone=saturate(_LogoExit*1.7-peel*.7);
  uv.x+=(Hash21(float2(floor(uv.y*46),5))-.5)*.3*gone*gone*_LogoTravel;
  float keep=step(gone,Hash21(floor(i.uv*float2(900,450)))*.98+.01);
  int layer=(int)(_Layer+.5);
  float clock=_LogoClock;float4 result=0;
  float3 parallax=float3(_BackdropParallax.xy*_BackdropMotion,0);
  if(layer==0)
  {
   float2 from=uv+float2(.0059,.0312);
   float4 cast=SAMPLE_TEXTURE2D(_ShadowTex,sampler_ShadowTex,from);
   float3 stamp=SAMPLE_TEXTURE2D_LOD(_StampMap,sampler_StampMap,from,0).rgb;
   float liquid=SAMPLE_TEXTURE2D_LOD(_LiquidMap,sampler_LiquidMap,from,0).r;
   float4 age=clock-float4(stamp.r,liquid,stamp.g,stamp.b)*TIMELINE;
   // The liquid shadow closes only when its stroke lands.
   cast*=float4(smoothstep(0,.1,age.r),smoothstep(.04,.5,age.g),smoothstep(.05,.3,age.b),smoothstep(0,.08,age.a));
   result=float4(0,0,0,.72*max(max(cast.r,cast.g),max(cast.b,cast.a)));
  }
  else if(layer==1||layer==4)
  {
   float4 art=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv);
   float4 stamp=SAMPLE_TEXTURE2D_LOD(_StampMap,sampler_StampMap,uv,0);
   float age=clock-stamp.r*TIMELINE;
   float bristle=Hash21(float2(floor(uv.y*340+uv.x*26),3));
   float alpha=art.a*smoothstep(0,.014,age-bristle*.022);
   if(layer==4)alpha*=stamp.a;
   float wet=exp(-max(age,0)*7)*step(0,age);
   float3 colour=lerp(art.rgb,float3(.65,.26,.02),wet*.75);
   if(layer==1)
   {
    float splat=Splatter(uv,SAMPLE_TEXTURE2D(_ShadowTex,sampler_ShadowTex,uv).r,age,19)*(1-art.a);
    result=Over(result,float3(1,.17,0),splat*.8);
   }
   result=Over(result,colour,alpha);
  }
  else if(layer==2||layer==5)
  {
   float4 art=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv);
   float4 map=SAMPLE_TEXTURE2D_LOD(_LiquidMap,sampler_LiquidMap,uv,0);
   float age=clock-map.r*TIMELINE;
   float edge=1-map.b;
   float wet=exp(-max(age,0)*2.3);
   // Rounded tip: the centre of the stroke leads, its edges catch up.
   float alpha=art.a*smoothstep(0,.012,age-edge*edge*.05);
   float2 e=float2(1.6/1024,1.6/512);
   float2 slope=float2(
    SAMPLE_TEXTURE2D_LOD(_LiquidMap,sampler_LiquidMap,uv+float2(e.x,0),0).b-SAMPLE_TEXTURE2D_LOD(_LiquidMap,sampler_LiquidMap,uv-float2(e.x,0),0).b,
    SAMPLE_TEXTURE2D_LOD(_LiquidMap,sampler_LiquidMap,uv+float2(0,e.y),0).b-SAMPLE_TEXTURE2D_LOD(_LiquidMap,sampler_LiquidMap,uv-float2(0,e.y),0).b);
   float3 normal=normalize(float3(-slope*3.4,1));
   float3 light=normalize(float3(.42+_BackdropParallax.x*.5,.62+_BackdropParallax.y*.4,.62));
   float facing=dot(normal,light);
   float spec=pow(saturate(dot(normal,normalize(light+float3(0,0,1)))),70);
   float rim=pow(saturate(1-normal.z),2);
   // A gleam keeps travelling along the painted path after it dries.
   float flow=frac(_Time.y/6-map.r*1.9);
   float gleam=exp(-pow((flow-.5)*13,2))*_BackdropMotion;
   float3 colour=art.rgb*lerp(1,.55+.75*saturate(facing),.55+.3*wet);
   colour+=float3(.72,1,.86)*spec*(.2+.95*wet+.45*gleam+.3*_BackdropImpulse);
   colour+=float3(.02,.34,.22)*rim*(.15+wet*.6);
   float tip=exp(-pow(max(age,0)*15,2))*step(0,age);
   colour=lerp(colour,float3(.07,.65,.31),tip*.7);
   if(layer==5)
   {
    // Fresh paint leaps over alternate letters, its tail thinning as it dives back behind them.
    float gate=smoothstep(.42,.58,map.g);
    float comet=1-smoothstep(0,.03,age-(.42-edge*.34));
    alpha*=max(map.a,gate*comet);
    float2 from=uv+float2(.007,.024);
    float4 castMap=SAMPLE_TEXTURE2D_LOD(_LiquidMap,sampler_LiquidMap,from,0);
    float castAge=clock-castMap.r*TIMELINE;
    float cast=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,from).a*smoothstep(.42,.58,castMap.g)*smoothstep(0,.05,castAge)*(1-smoothstep(.1,.4,castAge));
    result=float4(0,0,0,cast*.5);
    float splat=Splatter(uv,SAMPLE_TEXTURE2D(_ShadowTex,sampler_ShadowTex,uv).g,age,5)*(1-art.a);
    result=Over(result,float3(.05,.5,.29),splat);
   }
   result=Over(result,colour,alpha);
  }
  else if(layer==3)
  {
   float age=clock-SAMPLE_TEXTURE2D_LOD(_StampMap,sampler_StampMap,uv,0).g*TIMELINE;
   float speck=Hash21(floor(uv*float2(1024,512)));
   float strip=floor(uv.y*64),tick=floor(_Time.y*15);
   float tear=(Hash21(float2(strip,tick))-.5)*step(.55,Hash21(float2(strip+9,tick)))*_BackdropImpulse*.011;
   float2 at=uv+float2(tear,0);
   float face=SAMPLE_TEXTURE2D(_Masks,sampler_Masks,at).r;
   float mid=SAMPLE_TEXTURE2D(_Masks,sampler_Masks,at-parallax.xy*float2(.0008,.0016)).g;
   float back=SAMPLE_TEXTURE2D(_Masks,sampler_Masks,at-parallax.xy*float2(.0017,.0034)).b;
   float3 spray=smoothstep(-.015,.05,age-float3(.1,.05,0)-speck*.085);
   float splat=Splatter(uv,SAMPLE_TEXTURE2D(_ShadowTex,sampler_ShadowTex,uv).b,age,31);
   result=Over(result,_ExtrusionColor.rgb,splat*.8*(1-back));
   result=Over(result,_ExtrusionColor.rgb,back*spray.z);
   result=Over(result,_MidColor.rgb,mid*spray.y);
   result=Over(result,_FaceColor.rgb,face*spray.x);
   // One foil pass when the logo locks, then a quiet repeat.
   float along=uv.x+uv.y*.45;
   float lock=(clock-STAR_DONE)*2.1-.1;
   float quiet=frac(_Time.y/9)*7-.2;
   float sheen=exp(-pow((along-lock)*10,2))+exp(-pow((along-quiet)*8,2))*.4*step(6,clock)*_BackdropMotion;
   result.rgb+=(FoilSpectrum(along*1.3+uv.y)*.34+.05)*(sheen+_BackdropImpulse*.14)*result.a;
  }
  else
  {
   float cover=SAMPLE_TEXTURE2D(_Masks,sampler_Masks,uv).a;
   float age=clock-SAMPLE_TEXTURE2D_LOD(_StampMap,sampler_StampMap,uv,0).b*TIMELINE;
   float wet=exp(-max(age,0)*5)*step(0,age);
   float splat=Splatter(uv,SAMPLE_TEXTURE2D(_ShadowTex,sampler_ShadowTex,uv).a,age,47)*(1-cover);
   result=Over(result,_StarColor.rgb,splat);
   result=Over(result,lerp(_StarColor.rgb,float3(.09,.65,.36),wet*.8),cover*smoothstep(0,.012,age));
   float t=clock-STAR_DONE;
   if(t>0)
   {
    float twinkle=pow(saturate(sin(_Time.y*1.05)),30)*_BackdropMotion+_BackdropImpulse*.6;
    float size=.036*smoothstep(0,.07,t)*(.95+.9*exp(-t*5)+.45*twinkle);
    float2 p=(uv-StarCentre)*float2(2,1)/size;
    float s,c;sincos(.785398*(1+exp(-t*5))+twinkle*.5,s,c);
    float2 q=abs(float2(p.x*c-p.y*s,p.x*s+p.y*c));
    float flare=smoothstep(0,.5,1-sqrt(q.x)-sqrt(q.y));
    float glow=exp(-dot(p,p)*2.6)*(.28+.5*exp(-t*4)+.3*twinkle);
    float dots=0;
    dots+=1-smoothstep(.03,.07,length(p-float2(-.42,.62)));
    dots+=1-smoothstep(.02,.055,length(p-float2(.02,.78)));
    dots+=1-smoothstep(.02,.05,length(p-float2(-.68,.18)));
    float light=saturate(flare+dots*.8);
    result.rgb=result.rgb*(1-light)+float3(1.35,1.35,1.4)*light+float3(1,.93,.95)*glow;
    result.a=max(result.a,saturate(light+glow));
   }
  }
  result*=keep;
  if(_PrintTone>.5)result.rgb=PrintTone(result.rgb/max(result.a,.001))*result.a;
  return half4(result);
 }
 ENDHLSL
 } }
}
