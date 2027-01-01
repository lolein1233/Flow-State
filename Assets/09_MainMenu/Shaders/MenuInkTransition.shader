Shader "FLOWSTATE/Menu/Ink Transition"
{
 // Full-screen game captures that fade in and out. The loading logo and word are drawn over them by MenuTransition.
 Properties
 {
  _Progress("Fade",Range(0,1))=0
  _PhotoA("Outgoing capture",2D)="black"{}
  _PhotoB("Incoming capture",2D)="black"{}
  _Blend("Crossfade",Range(0,1))=1
  _Veil("Black veil",Range(0,1))=.72
  _ZoomA("Outgoing zoom",Float)=1
  _ZoomB("Incoming zoom",Float)=1
 }
 SubShader { Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Overlay+100" "RenderType"="Transparent"} Pass {
 ZWrite Off ZTest Always Cull Off Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_PhotoA);TEXTURE2D(_PhotoB);
 CBUFFER_START(UnityPerMaterial)
 float4 _PhotoA_TexelSize,_PhotoB_TexelSize;
 float _Progress,_Blend,_Veil,_ZoomA,_ZoomB;
 CBUFFER_END
 float4 vert(float4 positionOS:POSITION):SV_POSITION{return TransformObjectToHClip(positionOS.xyz);}
 // Fills the screen at any aspect ratio, cropping instead of stretching.
 float2 Cover(float2 uv,float4 texel,float zoom)
 {
  float ratio=(_ScaledScreenParams.x/_ScaledScreenParams.y)/(texel.z/texel.w);
  return (uv-.5)*float2(min(1,ratio),min(1,1/ratio))/zoom+.5;
 }
 half4 frag(float4 positionCS:SV_POSITION):SV_Target
 {
  float2 uv=GetNormalizedScreenSpaceUV(positionCS);
  half3 a=SAMPLE_TEXTURE2D(_PhotoA,sampler_LinearClamp,Cover(uv,_PhotoA_TexelSize,_ZoomA)).rgb;
  half3 b=SAMPLE_TEXTURE2D(_PhotoB,sampler_LinearClamp,Cover(uv,_PhotoB_TexelSize,_ZoomB)).rgb;
  // A black veil over the whole capture, heavier along the bottom: the logo and the word lead.
  float shade=smoothstep(0,.5,uv.y)*smoothstep(.2,.65,length(uv));
  half3 photo=lerp(a,b,_Blend)*(1-_Veil)*lerp(.12,1,shade);
  return half4(photo,smoothstep(0,1,saturate(_Progress)));
 }
 ENDHLSL
 } }
}
