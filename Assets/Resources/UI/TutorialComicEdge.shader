Shader "FLOWSTATE/UI/Tutorial Comic Edge"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _AuraTime ("Unscaled aura time", Float) = 0
        _AuraMotion ("Motion", Range(0,1)) = 1
        _Paper ("Paper", Color) = (1,0.95,0.86,1)
        _Cyan ("Cool registration", Color) = (0.24,0.86,0.83,1)
        _Magenta ("Warm registration", Color) = (0.98,0.26,0.58,1)
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            #include "Assets/07_StylizedRendering/FSSRS/Shaders/Includes/FSSRSCommon.hlsl"

            float _AuraTime, _AuraMotion;
            half4 _Paper, _Cyan, _Magenta;

            struct Attributes
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                half alpha : TEXCOORD1;
                float4 screenPosition : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                output.screenPosition = ComputeScreenPos(output.vertex);
                output.alpha = input.color.a;
                return output;
            }

            float WaveBar(float sample, float y, float height, float width, float2 antialias)
            {
                float sides = abs(frac(sample) - 0.5);
                return (1.0 - smoothstep(width, width + antialias.x, sides)) *
                    (1.0 - smoothstep(height, height + antialias.y, abs(y)));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 screenUV = input.screenPosition.xy / input.screenPosition.w;
                float row = step(0.5, screenUV.y);
                float sample = input.uv.x * 168.0;
                float bin = floor(sample);
                float y = input.uv.y - 0.5;
                float time = _AuraTime * _AuraMotion;

                // A moving waveform envelope keeps the small bars between each burst readable.
                float phrase = frac(bin / 29.0 - time * 1.9 + row * 0.35);
                float attack = smoothstep(0.0, 0.14, phrase);
                float release = 1.0 - smoothstep(0.22, 0.72, phrase);
                float tail = 0.26 * (1.0 - smoothstep(0.0, 0.14, abs(phrase - 0.76)));
                float envelope = saturate(attack * release + tail);
                float samplePeak = lerp(0.30, 1.0, FSSRS_Hash21(float2(bin, row * 11.0)));
                float height = 0.034 + envelope * (0.07 + 0.29 * samplePeak);
                float2 antialias = max(float2(fwidth(sample), fwidth(y)) * 0.7, 0.006);

                float core = WaveBar(sample, y, height, 0.25, antialias);
                float cool = WaveBar(sample - 0.18, y - 0.047, height * 1.05, 0.23, antialias) * (0.35 + 0.45 * envelope);
                float warm = WaveBar(sample + 0.18, y + 0.044, height * 0.90, 0.23, antialias) * (0.30 + 0.40 * envelope);
                half3 cycle = FSSRS_ComicPigmentCycle(screenUV * _ScreenParams.xy, time);
                half3 paper = lerp(_Paper.rgb, _FSSRS_PaperColor.rgb, saturate(_FSSRS_PaperColor.a));
                half3 signal = lerp(paper, cycle, smoothstep(0.035, height + 0.018, abs(y)) * 0.78);

                // Composite the registered copies behind the high-contrast paper waveform.
                half alpha = core + (1.0h - core) * (cool + (1.0h - cool) * warm);
                half3 color = signal * core + (1.0h - core) *
                    (_Cyan.rgb * cool + (1.0h - cool) * _Magenta.rgb * warm);
                return half4(color / max(alpha, 0.001h), alpha * input.alpha);
            }
            ENDCG
        }
    }
}
