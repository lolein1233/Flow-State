// Gas de aerosol dentro de un cubo: se recorre por pasos entre la cámara y lo que haya detrás. El cubo es sólo el espacio que ocupa;
// los bordes los come el ruido, medido en metros del mundo, así que se puede estirar sin que la nube se deforme.
Shader "FLOWSTATE/Ambiente/Niebla de graffiti"
{
    Properties
    {
        [NoScaleOffset] _Bulto ("Ruido: nube, detalle y manchas de color", 3D) = "white" {}
        _Uno ("Pintura 1", Color) = (.957,.18,.439,1)
        _Dos ("Pintura 2", Color) = (.306,.918,.769,1)
        _Tres ("Pintura 3", Color) = (.48,.27,.95,1)
        _Density ("Densidad", Range(.2,3)) = 1
        _Puff ("Tamaño de las volutas (metros)", Range(2,40)) = 15
        _Soft ("Borde deshecho (metros)", Range(.5,12)) = 5
        _Speed ("Velocidad", Range(0,4)) = 1
        [HideInInspector] _Playing ("Sigue el color de la emoción", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        // Las caras de atrás, para que siga ahí cuando la cámara entra.
        Cull Front ZWrite Off ZTest Always
        Blend One OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE3D(_Bulto); SAMPLER(sampler_Bulto);
            CBUFFER_START(UnityPerMaterial)
                float4 _Uno, _Dos, _Tres;
                float _Density, _Puff, _Soft, _Speed, _Playing;
            CBUFFER_END
            half _FSSRS_EmotionIndex;

            struct Varyings { float4 pos:SV_POSITION; float3 world:TEXCOORD0; };
            Varyings Vert(float3 at:POSITION)
            {
                Varyings o;
                o.world = TransformObjectToWorld(at);
                o.pos = TransformWorldToHClip(o.world);
                return o;
            }

            float3 noise(float3 p) { return SAMPLE_TEXTURE3D_LOD(_Bulto,sampler_Bulto,p,0).rgb; }

            // La nube sube despacio y se revuelve: dos capas que se cruzan, una torcida por la otra. En raw.b queda qué pintura toca.
            float cloud(float3 w, out float3 raw)
            {
                float t = _Time.y*_Speed;
                float3 p = w/(_Puff*3);
                raw = noise(p+float3(.006,-.013,.004)*t);
                float3 fine = noise(p*2.7+(raw.b-.5)*.22+float3(-.012,-.034,.009)*t);
                raw.b = raw.b*.6+fine.b*.4;
                return raw.r*.66+fine.g*.34;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 eye = _WorldSpaceCameraPos, ray = i.world-eye;
                float3 o = TransformWorldToObject(eye), d = TransformWorldToObjectDir(ray,false);
                // De 0, la cámara, a 1, la cara de atrás.
                float3 near = min((-.5-o)/d,(.5-o)/d);
                float from = max(max(near.x,max(near.y,near.z)),0), forward = dot(ray,-UNITY_MATRIX_V[2].xyz);
                float behind = LinearEyeDepth(SampleSceneDepth(i.pos.xy/_ScaledScreenParams.xy),_ZBufferParams)/max(forward,.001);
                float to = min(1,behind);
                clip(to-from-.0001);

                float metres = length(ray), run = (to-from)*metres;
                int steps = clamp((int)(run/.8),6,30);
                float pace = run/steps, dither = InterleavedGradientNoise(i.pos.xy,0);
                float3 size = float3(length(UNITY_MATRIX_M._m00_m10_m20),length(UNITY_MATRIX_M._m01_m11_m21),length(UNITY_MATRIX_M._m02_m12_m22));
                float3 way = ray/metres, light = normalize(float3(.35,.85,-.4));
                float3 colour = 0;
                float clear = 1;
                [loop] for (int k = 0; k < steps; k++)
                {
                    float at = from*metres+(k+dither)*pace;
                    float3 w = eye+way*at, p = o+d*(at/metres);
                    // Metros hasta la cara más cercana. Abajo no se deshace: descansa en el piso.
                    float3 gap = (.5-abs(p))*size;
                    if (p.y < 0) gap.y = _Soft;
                    float edge = 1-length(saturate(1-gap/_Soft));
                    if (edge <= 0) continue;
                    float3 raw;
                    float puff = cloud(w,raw), body = saturate((puff*1.15+edge*1.5-1.25)*2.6);
                    if (body <= .002) continue;
                    // Luz: donde la nube se abre hacia arriba, aclara; donde se cierra, queda en sombra. En tres tonos, como dibujada.
                    float open = saturate(.5+(raw.r-noise((w+light*(_Puff*.16))/(_Puff*3)+float3(.006,-.013,.004)*_Time.y*_Speed).r)*2.1+(puff-.5)*.5);
                    float tone = lerp(open,(smoothstep(.26,.34,open)+smoothstep(.5,.58,open)+smoothstep(.74,.8,open))/3,.6);
                    float spot = raw.b+(puff-.5)*.16;
                    float3 paint = lerp(lerp(_Uno.rgb,_Tres.rgb,smoothstep(.36,.46,spot)),_Dos.rgb,smoothstep(.6,.7,spot));
                    paint = lerp(paint*lerp(.22,1.02,tone),1,.2*smoothstep(.75,1,tone));
                    float a = 1-exp(-body*_Density*pace*.62);
                    colour += clear*a*paint;
                    clear *= 1-a;
                    if (clear < .015) { clear = 0; break; }
                }
                float alpha = 1-clear;
                // En la orilla se ven las gotitas del aerosol.
                float grain = InterleavedGradientNoise(floor(i.pos.xy*.5)+floor(_Time.y*8)*float2(5.6,3.1),0);
                float speck = lerp(1,smoothstep(grain-.25,grain+.25,alpha),.55*(1-alpha));
                colour *= speck; alpha *= speck;
                // Con la emoción en cómic todo se ve en blanco y negro, y la nube se dibuja después de esa pasada.
                float grey = _Playing*(1-smoothstep(0,.5,abs(_FSSRS_EmotionIndex)));
                colour = lerp(colour,dot(colour,float3(.3,.59,.11)),grey);
                return half4(colour,alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
