#ifndef SPELL_BRAWL_ARENA_COLOR_INCLUDED
#define SPELL_BRAWL_ARENA_COLOR_INCLUDED

#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

// Match the original renderer's sRGB output transfer, including its linear
// segment for dark pixels. Preserve values above 1 until alpha blending.
float3 BrawlToDisplay(float3 color)
{
    #if defined(UNITY_COLORSPACE_GAMMA)
        float3 high = 1.055 * pow(max(color, 0.0), 0.41666) - 0.055;
        return lerp(high, color * 12.92, step(color, 0.0031308));
    #else
        return color;
    #endif
}

float3 BrawlFromDisplay(float3 color)
{
    #if defined(UNITY_COLORSPACE_GAMMA)
        return SRGBToLinear(color);
    #else
        return color;
    #endif
}

#endif
