Shader "FLOWSTATE/Graffiti/Mochila · Tinta"
{
    Properties
    {
        [PerRendererData] _MainTex ("Papel", 2D) = "white" {}
        _Paint ("Tinta", Color) = (1,1,1,1)
        _Open ("Entrada", Float) = 1
        _Kick ("Impacto", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ FLICKS
            #include "UnityCG.cginc"

            float4 _Paint, _Scale;
            float _Open, _Kick;

            struct Varyings
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                half alpha : COLOR;
            };

            Varyings Vert(float4 pos : POSITION, float2 uv : TEXCOORD0, half4 color : COLOR)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(pos);
                o.uv = uv;
                o.alpha = color.a;
                return o;
            }

            float noiseAt(float2 coord)
            {
                float3 p = frac(coord.xyx * float3(.11369,.1031,.13787));
                p += dot(p,p.yzx + 19.19);
                return frac((p.x+p.y)*p.z);
            }

            // Screen print dots on a rotated grid, with a feathered edge.
            float printDots(float2 p, float coverage)
            {
                float2 cell = float2(.87*p.x + .5*p.y, .87*p.y - .5*p.x) / 13;
                float radius = .56 * saturate(coverage);
                return saturate((radius - length(frac(cell) - .5)) * 12);
            }

            // Tapered pass with dry, split ends.
            float swipe(float2 p, float width, float drift, float grain)
            {
                float x = p.x / width;
                float offset = p.y - drift*x - 11*x*x;
                float bristle = noiseAt(floor(float2(offset, offset * .38)));
                float edge = abs(offset) + 12 * x + 4 * grain;
                return saturate(19 - edge) * saturate(12 * (1 - abs(x) - .27 * bristle));
            }

            #if defined(FLICKS)
            // Three short nib marks angled away from the selected tool.
            float nib(float2 p, float slope, float reach, float thickness)
            {
                float t = p.x / reach;
                float edge = abs(p.y - p.x * slope - 4 * t * t) - thickness * t;
                return max(edge, max(39 - p.x, p.x - reach + p.y * .17));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = (i.uv - .5) * 250;
                float a = nib(p,0,113,9);
                float b = nib(p,.5,89,7);
                float c = nib(p,-.58,70,7);
                float dist = min(a,min(b,c)) + noiseAt(floor(p)) * 1.5;
                float3 ink = lerp(float3(.004,.002,.014), a < b && a < c ? 1 : _Paint.rgb, saturate(1-dist));
                return half4(ink, saturate(3.5-dist)*i.alpha);
            }
            #else
            half4 Frag(Varyings i) : SV_Target
            {
                float2 xy = (i.uv - .5) * _Scale.xy * float2(1920,1080);
                float grain = noiseAt(floor(xy * .92));
                float2 p = xy - float2(352,5) + _Scale.zw * 36;
                p.y -= .31 * p.x;
                p *= 1 - .06 * _Kick;
                float d = length(p * float2(.68,1));
                float stain = 1 - smoothstep(280,565,d);
                float sweep = smoothstep(-1,0,_Open * 3 - 1.2 - p.x / 610);
                float drops = noiseAt(floor(p * .032));
                float scatter = noiseAt(floor(p * .184));
                float mist = saturate(stain + (grain-.5)*.20 + (drops-.5)*.13);
                float dots = printDots(p, 1.26 * mist);
                float face = saturate(1 - (d-260) * .019 + .4 * grain + .28 * scatter);
                float fill = max(face, dots) * sweep;
                float3 midnight = float3(.003,.002,.012);
                float3 ink = lerp(midnight, float3(.025,.044,.68), fill * (.73 + .27*grain));
                ink += float3(.006,.002,.08) * stain * sweep;

                float spray = step(.91,scatter) * step(.82,grain) * step(.19,mist);
                float stroke = swipe(p-float2(66,-158),682,75,grain);
                float top = swipe(p-float2(62,195),599,47,grain);
                float cut = swipe(p-float2(146,228),591,48,grain);
                float paint = max(spray, max(stroke, max(top,.68*cut)));
                ink = lerp(ink, _Paint.rgb, paint * sweep * (.67 + .33 * grain));

                // A loop of paint sits behind the bag and breaks into overspray.
                float radius = length(p * float2(.77,1));
                float drag = 5 * sin(.023*p.x) + 4*sin(.036*p.y);
                float ring = abs(radius - 364 - drag - 8 * _Kick);
                float curve = saturate(4.7 - ring - 2.2*grain) * smoothstep(-280,175,p.x+p.y);
                ink = lerp(ink, float3(.83,.91,1), curve * sweep);

                float2 mark = xy - float2(-607,294);
                float underline = swipe(mark * float2(1,1.5),287,49,grain);
                ink = lerp(ink, _Paint.rgb, underline * sweep);

                float edge = smoothstep(.76,.92,abs(i.uv.y - .5)*2);
                float shade = .62 + .22 * smoothstep(-70,450,-xy.x);
                float alpha = max(max(shade, edge), max(fill, max(max(paint,curve),underline)*sweep));
                return half4(ink, saturate(alpha * i.alpha));
            }
            #endif
            ENDHLSL
        }
    }
}
