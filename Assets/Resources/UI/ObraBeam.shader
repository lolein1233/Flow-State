Shader "FLOWSTATE/ObraBeam"
{
    Properties { _Color ("Luz", Color) = (1,.85,.4,1) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        ZWrite Off Cull Off Blend SrcAlpha One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Color;
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                return o;
            }
            float4 frag(v2f i):SV_Target
            {
                float t = i.uv.y;
                float intensity = i.uv.x > .5 ?
                    .18+.53*smoothstep(.87,.99,t) :
                    .035+.18*pow(1-t,5);
                return float4(_Color.rgb,intensity);
            }
            ENDCG
        }
    }
}
