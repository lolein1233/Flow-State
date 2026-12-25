Shader "FLOWSTATE/Menu/Living Wall"
{
 Properties
 {
  _PaintTex("Accumulated paint",2D)="black"{}
  _MainTex("Paper grain",2D)="white"{}
  _FreshMask("Current stencil",2D)="black"{}
  _BackdropMask("Monumental mask",2D)="black"{}
  _BackdropGlitch("Glitch plate",2D)="gray"{}
  _BackdropPaint("Painted plate, scan print in alpha",2D)="gray"{}
  _BaseColor("Wall",Color)=(.035,.038,.045,1)
  _BackdropAccent("Holo accent",Color)=(1,.015,.31,1)
  _BackdropMotion("Motion amount",Range(0,1))=.82
  _BackdropHoloIntensity("Hologram intensity",Range(0,1))=.88
  _BackdropFoilStrength("Sticker foil strength",Range(0,1))=.74
  _BackdropFoilDarkness("Sticker foil darkness",Range(0,1))=.28
 }
 SubShader { Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"} Pass {
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
 #include "MenuTone.hlsl"
 struct A{float4 positionOS:POSITION;float2 uv:TEXCOORD0;};
 struct V{float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;};
 TEXTURE2D(_PaintTex); SAMPLER(sampler_PaintTex);
 TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
 TEXTURE2D(_FreshMask); SAMPLER(sampler_FreshMask);
 TEXTURE2D(_BackdropMask); SAMPLER(sampler_BackdropMask);
 TEXTURE2D(_BackdropGlitch); SAMPLER(sampler_BackdropGlitch);
 TEXTURE2D(_BackdropPaint); SAMPLER(sampler_BackdropPaint);
 CBUFFER_START(UnityPerMaterial)
 float4 _BaseColor,_BackdropAccent;
 float4 _FreshRect,_FreshColor,_FreshAccent;
 float4 _BackdropParallax,_PaintOffset;
 float _FreshAngle,_FreshReveal,_FreshGrain,_Wetness;
 float _BackdropMotion,_BackdropHoloIntensity,_BackdropFoilStrength,_BackdropFoilDarkness,_BackdropImpulse,_BackdropDirection;
 CBUFFER_END
 V vert(A i){V o;o.positionCS=TransformObjectToHClip(i.positionOS.xyz);o.uv=i.uv;return o;}
 float Hash21(float2 p){p=frac(p*float2(123.34,345.45));p+=dot(p,p+34.345);return frac(p.x*p.y);}
 float3 FoilSpectrum(float phase)
 {
  float3 spectrum=.5+.5*cos(6.2831853*(phase+float3(0,.67,.33)));
  return pow(saturate(spectrum),1.28);
 }
 half4 frag(V i):SV_Target{
 float grain=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv*3).r;
 float vignette=pow(saturate(length((i.uv-.5)*float2(1,.7))),2)*.35;
 float motion=_BackdropMotion;
 float time=_Time.y;
 float scan=.5+.5*sin((i.uv.y+time*.018)*620);
 float maskBreath=1+sin(time*.48)*.008*motion;
 // The hero camera sees 91.8% of the wall: that window is the 0-1 canvas of the artwork, mirrored beyond it.
 // It partly follows the camera, so it reads as far behind the logo and its mirrored border stays off screen.
 float2 parallax=_BackdropParallax.xy*motion;
 float2 art=(i.uv-.5)/.918+.5-parallax*.05;
 float2 maskUV=(art-float2(.79,.5))/maskBreath+float2(.79,.5)+parallax*.009;
 float maskStrip=floor(maskUV.y*118);
 float maskTick=floor(time*7);
 float maskGlitchGate=step(.93,Hash21(float2(maskStrip,maskTick)));
 float maskGlitch=(Hash21(float2(maskStrip+11,maskTick))-.5)*.034*maskGlitchGate*motion;
 maskGlitch+=_BackdropDirection*_BackdropImpulse*.012;
 maskUV.x+=maskGlitch;
 float strip=floor(art.y*92+time*3);
 float tearGate=step(.93,Hash21(float2(strip,floor(time*6))));
 float2 tear=float2((Hash21(float2(strip+7,floor(time*6)))-.5)*.05*tearGate*motion+_BackdropDirection*_BackdropImpulse*.02,0);
 float2 drift=float2(sin(time*.11),cos(time*.09))*.01*motion;
 float3 glitchPlate=SAMPLE_TEXTURE2D(_BackdropGlitch,sampler_BackdropGlitch,art+tear*1.6-drift).rgb;
 float3 paintPlate=SAMPLE_TEXTURE2D(_BackdropPaint,sampler_BackdropPaint,art+drift*1.5).rgb;
 float printPlate=SAMPLE_TEXTURE2D(_BackdropPaint,sampler_BackdropPaint,art+tear+parallax*.004).a;
 // Weights fitted to the approved composition; the plates are gamma-space data.
 float3 plate=SRGBToLinear(saturate(glitchPlate*.16+paintPlate*.303+printPlate*.298-.142));
 float4 maskPlate=SAMPLE_TEXTURE2D(_BackdropMask,sampler_BackdropMask,maskUV);
 // Past the canvas the mirrored mask breaks into torn print strips instead of growing a second face (ultrawide).
 float torn=step(maskUV.x,1.015+.05*Hash21(float2(floor(maskUV.y*64),3)));
 maskPlate.a*=torn;
 maskPlate.rgb=lerp(plate,maskPlate.rgb,maskPlate.a);
 float chromaShift=(.0015+_BackdropImpulse*.0035)*motion;
 float maskRed=SAMPLE_TEXTURE2D(_BackdropMask,sampler_BackdropMask,maskUV+float2(chromaShift,0)).r;
 float maskBlue=SAMPLE_TEXTURE2D(_BackdropMask,sampler_BackdropMask,maskUV-float2(chromaShift,0)).b;
 float3 chromaticMask=lerp(maskPlate.rgb,float3(maskRed,maskPlate.g,maskBlue),maskPlate.a);
 float maskLuma=dot(maskPlate.rgb,float3(.299,.587,.114));
 float4 neighbor=SAMPLE_TEXTURE2D(_BackdropMask,sampler_BackdropMask,maskUV+float2(.0025,0));
 float neighborLuma=dot(lerp(plate,neighbor.rgb,neighbor.a*torn),float3(.299,.587,.114));
 float holoEdge=saturate(abs(maskLuma-neighborLuma)*9+fwidth(maskLuma)*2.4);
 float pointerPhase=dot(_BackdropParallax.xy,float2(.34,-.26));
 float foilPhase=dot(maskUV,float2(1.38,.92))+pointerPhase-time*.032*motion;
 float3 foilSpectrum=FoilSpectrum(foilPhase);
 float foilBand=.34+.66*pow(.5+.5*sin(foilPhase*6.2831853),1.45);
 float foilReflection=pow(saturate(1-abs(frac(foilPhase*.52)-.5)*2),3.2);
 float pointerEnergy=saturate(length(_BackdropParallax.xy));
 float sparkle=step(.994,Hash21(floor(maskUV*float2(720,405))+maskTick))*maskLuma*motion;
 float foilAmount=_BackdropFoilStrength*_BackdropHoloIntensity;
 float3 darkSpectrum=foilSpectrum*(.1+maskLuma*.75);
 float3 foilPlate=chromaticMask*(.8+darkSpectrum*.7);
 foilPlate=lerp(foilPlate,darkSpectrum,foilBand*foilAmount*.14);
 foilPlate=lerp(foilPlate,foilSpectrum*(.07+maskLuma*.95),foilReflection*foilAmount*(.2+pointerEnergy*.18));
 foilPlate*=lerp(1,.58,_BackdropFoilDarkness);
 float3 holoColor=lerp(maskPlate.rgb,foilPlate,foilAmount);
 holoColor=lerp(holoColor,_BackdropAccent.rgb,holoEdge*(.12+_BackdropImpulse*.22));
 holoColor+=foilSpectrum*(sparkle*.26+foilReflection*.035)*motion*_BackdropHoloIntensity;
 float maskFlicker=1.8+scan*.075*motion+_BackdropImpulse*.1;
 float3 wall=PrintTone(holoColor*maskFlicker*(.94+grain*.12-vignette));

 // The option words float in front of the wall.
 float2 paintUV=i.uv-_PaintOffset.xy;
 float4 paint=SAMPLE_TEXTURE2D(_PaintTex,sampler_PaintTex,paintUV);
 paint*=step(abs(paintUV.x-.5),.5)*step(abs(paintUV.y-.5),.5);
 // Dry pigment stays legible over the light plates.
 paint*=.93;
 float3 result=paint.rgb+wall*(1-paint.a);
 float2 d=paintUV-_FreshRect.xy;
 float2 p=float2(d.x*cos(_FreshAngle)-d.y*sin(_FreshAngle),d.x*sin(_FreshAngle)+d.y*cos(_FreshAngle))/max(_FreshRect.zw,.001)+.5;
 float inside=step(0,p.x)*step(p.x,1)*step(0,p.y)*step(p.y,1);
 float reveal=(1-smoothstep(_FreshReveal*1.18-.09,_FreshReveal*1.18+.02,p.x))*step(.001,_FreshReveal);
 float4 mask=SAMPLE_TEXTURE2D(_FreshMask,sampler_FreshMask,p)*inside*reveal;
 float noise=frac(sin(dot(floor(p*float2(1100,360)),float2(12.9898,78.233)))*43758.5453);
 float a=mask.r*lerp(1,step(_FreshGrain*.64,noise),.68);
 result=lerp(result,float3(.86,.84,.79),mask.g*.58);
 float shadow=SAMPLE_TEXTURE2D(_FreshMask,sampler_FreshMask,p+float2(-.01,.023)).r*inside*reveal;
 result=lerp(result,_FreshAccent.rgb,shadow*.86);
 float sheen=pow(saturate(1-abs(p.y-.6)*7),8)*_Wetness*.22;
 result=lerp(result,lerp(_FreshColor.rgb,_FreshAccent.rgb,sheen),a);
 return half4(result,1);
 }
 ENDHLSL
 } }
}
