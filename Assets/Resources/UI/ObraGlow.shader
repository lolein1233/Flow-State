Shader "FLOWSTATE/Lentes de obra"
{
    SubShader
    {
        Tags { "Queue"="Transparent+1" "RenderType"="Transparent" "DisableBatching"="True" }
        ZWrite Off Cull Off Blend One One ColorMask RGB
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Input { float4 vertex:POSITION; float2 uv:TEXCOORD0; float4 light:COLOR; };
            struct Varyings { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half3 tint:COLOR; };
            Varyings vert(Input v)
            {
                Varyings o;
                float4 eye = mul(UNITY_MATRIX_MV,v.vertex);
                eye.xy += v.uv * v.light.a;
                o.pos = mul(UNITY_MATRIX_P,eye);
                o.uv = v.uv;
                o.tint = v.light.rgb * smoothstep(.6,3.2,-eye.z);
                return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                float d = dot(i.uv,i.uv);
                float glow = .37*exp2(-9*d);
                float glass = 2.8*exp2(-135*d);
                float flare = .29*exp2(-dot(i.uv*i.uv,float2(6,780)));
                return half4(i.tint*(glow+glass+flare),0);
            }
            ENDCG
        }
    }
}
