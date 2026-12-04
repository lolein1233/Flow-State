#ifndef FLOW_STATE_FSSRS_COMMON_INCLUDED
#define FLOW_STATE_FSSRS_COMMON_INCLUDED

half4 _FSSRS_PaperColor;
half4 _FSSRS_InkColor;
half4 _FSSRS_ShadowColor;
half4 _FSSRS_MidColor;
half4 _FSSRS_HighlightColor;
half4 _FSSRS_AccentColor;
half _FSSRS_EmotionIndex;
half _FSSRS_EmotionEnergy;

inline half FSSRS_Luminance(half3 color)
{
    return dot(color, half3(0.2126h, 0.7152h, 0.0722h));
}

inline half FSSRS_Quantize(half value, half steps)
{
    steps = max(steps, 2.0h);
    return floor(saturate(value) * (steps - 1.0h) + 0.5h) / (steps - 1.0h);
}

inline half3 FSSRS_PaletteRamp(half value, half3 shadowColor, half3 midColor, half3 highlightColor)
{
    half shadowToMid = saturate(value * 2.0h);
    half midToHighlight = saturate(value * 2.0h - 1.0h);
    return lerp(lerp(shadowColor, midColor, shadowToMid), highlightColor, midToHighlight);
}

inline float FSSRS_Hash21(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

inline float FSSRS_ComicPose(float tick)
{
    return floor(tick) + smoothstep(0.35, 1.0, frac(tick));
}

inline half3 FSSRS_ComicPigmentCycle(float2 pixelPosition, float time)
{
    float cycle = frac((pixelPosition.x + pixelPosition.y * 1.37h) * 0.007h - time * 0.32h);
    half3 color = lerp(_FSSRS_AccentColor.rgb, _FSSRS_MidColor.rgb, smoothstep(0.0, 0.40, cycle));
    color = lerp(color, _FSSRS_HighlightColor.rgb, smoothstep(0.40, 0.75, cycle));
    return lerp(color, _FSSRS_AccentColor.rgb, smoothstep(0.75, 1.0, cycle));
}

#endif
