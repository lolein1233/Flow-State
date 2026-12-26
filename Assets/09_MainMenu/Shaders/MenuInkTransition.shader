Shader "FLOWSTATE/Menu/Ink Transition"
{
 // A plain black fade. The loading logo and word are drawn over it by MenuTransition.
 Properties
 {
  _Progress("Fade",Range(0,1))=0
 }
 SubShader { Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Overlay+100" "RenderType"="Transparent"} Pass {
 ZWrite Off ZTest Always Cull Off Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float _Progress;
 CBUFFER_END
 float4 vert(float4 positionOS:POSITION):SV_POSITION{return TransformObjectToHClip(positionOS.xyz);}
 half4 frag():SV_Target{return half4(0,0,0,smoothstep(0,1,saturate(_Progress)));}
 ENDHLSL
 } }
}
