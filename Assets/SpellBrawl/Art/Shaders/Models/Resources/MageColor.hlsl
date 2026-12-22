#ifndef SPELL_BRAWL_MAGE_COLOR_INCLUDED
#define SPELL_BRAWL_MAGE_COLOR_INCLUDED
#include "Assets/SpellBrawl/Art/Shaders/Environment/Resources/BrawlArena/ArenaColor.hlsl"

float3 MageEyes(float3 color, float rage)
{
    return lerp(color, float3(1, .004+.03*color.g, .007), rage);
}

// MageParts.Stage selects the arena sun, daylight on the other two maps,
// or a fog-free showcase. Fog is applied after output colour conversion.
float3 MageColor(float3 linearColor, float stage, float depth)
{
    float3 c = BrawlToDisplay(linearColor);
    if (stage > 1.5 || depth <= 35) return c;
    float3 fog = (stage < .5 ? float3(204,134,170) : float3(178,185,205)) / 255.0;
    #if !defined(UNITY_COLORSPACE_GAMMA)
        fog = SRGBToLinear(fog);
    #endif
    return lerp(c, fog, smoothstep(35,115,depth));
}
#endif
