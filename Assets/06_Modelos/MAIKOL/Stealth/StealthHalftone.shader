Shader "FLOWSTATE/UI/Stealth Halftone"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI Texture", 2D) = "white" {}
        _Intensity ("Intensity", Range(0, 1)) = 0
        _DotDensity ("Dot Density (per screen height)", Range(8, 160)) = 55
        _DotColor ("Ink", Color) = (0.105, 0.066, 0.16, 0.94)
        _OvalScaleX ("Oval Scale X", Range(0.1, 2)) = 1.08
        _OvalScaleY ("Oval Scale Y", Range(0.1, 2)) = 0.815
        _Softness ("Softness", Range(0.01, 1)) = 0.32
        _PulseStrength ("Spray Accent", Range(0, 1)) = 0.95
        _PulseSpeed ("Spray Passes per Second", Range(0, 2)) = 0.48
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask RGB

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/07_StylizedRendering/FSSRS/Shaders/Includes/FSSRSCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _DotColor;
                float _Intensity, _DotDensity, _OvalScaleX, _OvalScaleY, _Softness;
                float _PulseStrength, _PulseSpeed;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS);
                output.uv = uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv * 2.0 - 1.0;
                float edge = length(uv / float2(_OvalScaleX, _OvalScaleY)) - 1.0;
                if (edge <= 0.0) return 0;

                // Tilt the printed screen, keeping the pattern fixed in pixel space.
                float pitch = _ScreenParams.y / _DotDensity;
                float2 grid = mul(float2x2(0.94, 0.342, -0.342, 0.94), uv * 0.5 * _ScreenParams.xy / pitch);
                float2 cell = floor(grid);
                float seed = FSSRS_Hash21(cell);
                float2 local = frac(grid) - 0.5;
                float ink = smoothstep(0.0, _Softness, edge);

                // Short diagonal passes of a fat cap, on the same held poses as the comic shaders.
                float time = FSSRS_ComicPose(_Time.y * 12.0) / 12.0;
                float lane = floor(cell.y / 3.0);
                float phase = frac(time * _PulseSpeed - cell.x * 0.013 + FSSRS_Hash21(lane.xx));
                float spray = smoothstep(0.0, 0.09, phase) * (1.0 - smoothstep(0.10, 0.43, phase));
                spray *= _PulseStrength;
                // Let the outer rows bleed together into black ink, keeping the inner print open.
                float corners = smoothstep(0.26, 0.53, edge);
                // Seal only the last few pixels at the top and bottom. Let the ink
                // follow the dot pattern without flickering as the spray moves.
                float lip = smoothstep(0.917, 0.993, abs(uv.y) + (seed - 0.5) * 0.012);
                float rim = lerp(corners, 1.0, lip);
                float radius = min(0.405, (0.095 + ink * 0.25) * (0.78 + 0.22 * seed) + spray * 0.075);
                radius = lerp(radius, 0.74, rim * rim);
                float grain = FSSRS_Hash21(floor(grid * 8.0));
                float dotMask = saturate((radius - length(local)) * pitch + 0.5);
                float mist = step(0.93, grain) * spray * (1.0 - smoothstep(0.25, 0.5, length(local)));
                half3 accent = uv.y > 0 ? half3(0.07, 0.92, 0.71) : half3(1.0, 0.09, 0.34);
                half3 pigment = FSSRS_ComicPigmentCycle(cell * pitch, time);
                half3 paint = lerp(accent, pigment, 0.22);
                // Offset a second ink plate so the pattern reads against dark scenery too.
                float2 shifted = local - float2(0.075, 0.045 * sign(uv.y));
                float registration = saturate((radius - length(shifted)) * pitch + 0.5);
                float accentMask = max(mist, registration * (0.32 + 0.55 * spray));
                float inkMask = dotMask * (0.7 + 0.3 * ink);
                half3 inkColor = lerp(_DotColor.rgb, paint, spray * smoothstep(0.15, 0.76, seed));
                half3 color = lerp(paint, inkColor, dotMask);
                float coverage = _DotColor.a * max(inkMask, accentMask);
                float black = smoothstep(0.16, 0.98, rim);
                float opacity = lerp(coverage, 1.0, black);
                color *= coverage * (1.0 - black) / max(opacity, 0.001);
                return half4(color, _Intensity * smoothstep(0.0, 0.16, edge) * opacity);
            }
            ENDHLSL
        }
    }
}
