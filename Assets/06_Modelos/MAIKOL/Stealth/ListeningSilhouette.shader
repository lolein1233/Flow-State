Shader "FLOWSTATE/Stealth/Spray Footstep"
{
    Properties
    {
        _Signal("Señal", Range(0, 1)) = 0
        [HideInInspector] _Stamp("Age, side, seed, newest", Vector) = (0,1,0,0)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+40" "RenderType" = "Transparent" }

        Pass
        {
            Name "Footstep ink"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            // Reveal the splash through scenery, never over a visible character.
            ZTest Always
            Stencil
            {
                Ref 1
                ReadMask 1
                WriteMask 0
                Comp NotEqual
            }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/07_StylizedRendering/FSSRS/Shaders/Includes/FSSRSCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Signal;
                float4 _Stamp;
            CBUFFER_END

            // El aro ocupa el doble que la mancha; lo demás se achica para quedar igual.
            #define RINGS 1.8

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 local : TEXCOORD0;
                float3 ink : TEXCOORD1; // stamp seed, droplet index, pigment
            };

            Varyings Vert(float3 vertex : POSITION)
            {
                Varyings o;
                float id = vertex.z;
                float seed = frac(_Stamp.z * 1.731) * 23.0;
                o.local = vertex.xy * 2.0;
                o.ink = float3(seed, id, 0);
                // The whole stain stays on the floor plane, even at grazing angles.
                if (id == 0)
                {
                    o.positionCS = TransformObjectToHClip(vertex);
                    return o;
                }

                // Short, low arcs of individual beads kicked out sideways and back.
                float a = FSSRS_Hash21(float2(id, seed));
                float b = FSSRS_Hash21(float2(seed, id + 13.0));
                float c = FSSRS_Hash21(float2(id + 5.0, seed + 1.0));
                float t = saturate(_Stamp.x / (0.19 + 0.15 * b));
                float angle = lerp(-1.52, 0.94, a);
                float2 dir = float2(cos(angle) * _Stamp.y, sin(angle));
                if (id > 10.0) dir.x = -dir.x;
                float2 spread = dir * (0.065 + (0.24 + 0.15 * c) * t);
                float height = (0.052 + 0.088 * b) * (4.0 * t * (1.0 - t));
                float3 center = float3(spread, -height);
                float radius = (0.014 + 0.023 * c) * (1.0 - smoothstep(0.44, 0.9, _Stamp.x));
                float3 offset = float3(o.local * radius, 0);
                if (t < 1.0)
                {
                    // Only airborne beads face the viewer. On landing they flatten.
                    float3 right = TransformWorldToObjectDir(UNITY_MATRIX_V[0].xyz);
                    float3 up = TransformWorldToObjectDir(UNITY_MATRIX_V[1].xyz);
                    offset = radius * (right * o.local.x + up * o.local.y * (1.0 + abs(1.0 - 2.0 * t)));
                }
                o.positionCS = TransformObjectToHClip((center + offset) / RINGS);
                o.ink.z = a;
                return o;
            }

            // Continuous noise keeps the ink edge organic and locked to the surface.
            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(FSSRS_Hash21(i), FSSRS_Hash21(i + float2(1,0)), f.x),
                            lerp(FSSRS_Hash21(i + float2(0,1)), FSSRS_Hash21(i + 1.0), f.x), f.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float age = _Stamp.x;
                float seed = input.ink.x;
                float fresh = _Stamp.w * (1.0 - smoothstep(0.06, 0.34, age));
                float fade = 1.0 - smoothstep(0.38, 1.0, age);
                half3 dark = half3(0.009, 0.003, 0.024);
                half3 mint = half3(0.002, 0.96, 0.71);
                half3 pink = half3(1.34, 0.004, 0.18);
                half3 wet = half3(1.6, 1.67, 1.23);
                if (input.ink.y > 0.0)
                {
                    float r = length(input.local);
                    float aa = clamp(fwidth(r) * 0.5, 0.04, 0.55);
                    half3 bead = input.ink.z < 0.42 ? pink : lerp(mint, wet, fresh * 0.32);
                    float alpha = 1.0 - smoothstep(0.86 - aa, 0.86 + aa, r);
                    return half4(lerp(bead, dark, smoothstep(0.54, 0.85, r)), alpha * _Signal * fade);
                }

                // Spread fast from the contact, then dry in place. +X is the outer
                // edge of the shoe and -Y points back along the path.
                float2 p = input.local * float2(_Stamp.y, 1) * RINGS;
                // El golpe suena: un aro a pincel se abre por el suelo y se corta al alejarse.
                float far = length(p), open = 1.0 - pow(1.0 - saturate(age / 0.42), 2.0);
                float2 way = p / max(far, 0.05);
                float brush = 0.075 * (1.0 - 0.7 * open) * (0.55 + 0.9 * Noise(way * 2.6 + seed));
                float ring = abs(far - lerp(0.35, RINGS - 0.12, open)) - brush;
                float ringAA = clamp(fwidth(ring), 0.012, 0.14);
                float ringOn = 1.0 - smoothstep(0.24, 0.42, age);
                float ringFill = (1.0 - smoothstep(-ringAA, ringAA, ring)) * ringOn;
                float ringEdge = (1.0 - smoothstep(-ringAA, ringAA, ring - 0.035)) * ringOn;
                float spread = 1.0 - pow(1.0 - saturate(age / 0.14), 3.0);
                float2 q = p / lerp(0.36, 1.0, spread);
                float grain = FSSRS_Hash21(floor(p * 38.0) + seed);
                float rough = Noise(q * 8.0 + seed) - 0.5;
                float2 center = q - float2(0.06, -0.04);
                // Vary the lobes around the perimeter without a seam at the angle wrap.
                float2 dir = center / max(length(center), 0.08);
                float lobes = Noise(dir * 3.1 + seed);
                float kick = saturate(0.55 + 0.34 * dir.x - 0.33 * dir.y);
                float reach = 0.275 + kick * (0.12 + 0.37 * smoothstep(0.45, 0.92, lobes));
                float edge = length(center * float2(0.98, 1.12)) - reach + 0.145 * rough + 0.028 * (grain - 0.5);
                float aa = clamp(0.55 * fwidth(edge), 0.012, 0.105);
                float fill = 1.0 - smoothstep(-aa, aa, edge);
                float border = 1.0 - smoothstep(0.048 - aa, 0.048 + aa, edge);

                // Scattered satellite spots with a screen-printed magenta underlayer.
                float2 grid = q * 4.2;
                float2 cell = floor(grid);
                float rnd = FSSRS_Hash21(cell + seed);
                float2 jitter = float2(rnd, FSSRS_Hash21(cell - seed)) - 0.5;
                float speck = length(frac(grid) - 0.5 - jitter * 0.4);
                float spots = (1.0 - smoothstep(0.12, 0.30, speck)) * step(0.59, rnd)
                            * (1.0 - smoothstep(0.49, 0.94, length(q)));
                float fringe = 1.0 - smoothstep(0.088 - aa, 0.088 + aa, edge + 0.09 * q.y - 0.05 * q.x);
                half3 ink = lerp(mint * 0.42, mint, smoothstep(0.035, 0.14, -edge));
                ink = lerp(ink, wet, fresh * smoothstep(0.05, 0.38, rough - q.y * 0.25));
                half3 color = lerp(lerp(pink, dark, border), ink, fill);
                color = lerp(color, rnd > 0.82 ? mint : pink, spots * (1.0 - border));
                float coverage = max(spots, max(fringe, border));
                color = lerp(lerp(dark, mint, ringFill), color, coverage);
                coverage = max(coverage, ringEdge);
                float dry = 1.0 - fade;
                coverage *= smoothstep(-0.25, 0.0, grain - dry * 0.93);
                return half4(color, coverage * _Signal * fade);
            }
            ENDHLSL
        }
    }
}
