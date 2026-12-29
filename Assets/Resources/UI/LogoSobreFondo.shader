// Una imagen filmada con fondo transparente: el color ya viene multiplicado por su alfa.
Shader "FLOWSTATE/LogoSobreFondo"
{
    Properties { _MainTex ("Imagen", 2D) = "black" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
            Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };

            V vert(appdata_full i)
            {
                V o;
                o.pos = UnityObjectToClipPos(i.vertex);
                o.uv = i.texcoord.xy;
                o.color = i.color;
                return o;
            }

            fixed4 frag(V i) : SV_Target { return tex2D(_MainTex,i.uv)*i.color.a; }
            ENDCG
        }
    }
}
