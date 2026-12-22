Shader "FLOWSTATE/Polvo de obra"
{
    Properties
    {
        _Color ("Tungsteno", Color) = (1,.68,.34,1)
        _Drift ("Polvo en suspensión", Range(0,1)) = 0
        _FadeIn ("Entrada de luz difusa", Range(0,1)) = 0
    }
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
            float _Drift;
            float _FadeIn;
            struct v2f { float4 pos:SV_POSITION; float3 eye:TEXCOORD0; float2 radial:TEXCOORD1; float t:TEXCOORD2; };
            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.eye = ObjSpaceViewDir(v.vertex);
                o.radial = v.normal.xy;
                o.t = v.texcoord.y;
                return o;
            }
            float4 frag(v2f i):SV_Target
            {
                float facing = dot(i.radial,normalize(i.eye).xy);
                float edge = smoothstep(0,.75,abs(facing));
                float depth = (1-smoothstep(.48,1,i.t))*smoothstep(0,5,length(i.eye));
                float light = .055+.45*exp(-8*i.t);
                if (_Drift > 0)
                {
                    float2 p = i.radial*i.t;
                    float wave = sin(dot(p,float2(14,6)) + i.t*19 - _Time.y*.42)
                               * sin(dot(p,float2(-8,16)) - i.t*7 + _Time.y*.26);
                    light *= lerp(1, (.94+.16*wave)*edge, _Drift);
                    if (_FadeIn > 0) light *= smoothstep(0,_FadeIn,i.t);
                }
                return float4(_Color.rgb,_Color.a*edge*depth*light);
            }
            ENDCG
        }
    }
}
