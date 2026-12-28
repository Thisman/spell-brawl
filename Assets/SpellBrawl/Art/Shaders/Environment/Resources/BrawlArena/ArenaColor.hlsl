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

// Preserve a pool of light behind the preview. Keep the menu column and
// lower corners quiet without tinting the character, UI or match camera.
float3 ArenaDisplay(float3 color, float4 position, float menuShade)
{
    if (menuShade > 0)
    {
        float2 uv = GetNormalizedScreenSpaceUV(position);
        float2 delta = (uv-float2(.67,.38))*float2(1.42,1.1);
        float vignette = smoothstep(.10,.99,length(delta));
        float strength = .24+.54*vignette+.14*(1-smoothstep(.22,.55,uv.x));
        color = lerp(color,float3(.006,.021,.028),strength);
    }
    return BrawlToDisplay(color);
}

#endif
