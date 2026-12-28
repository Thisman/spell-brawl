#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "MageColor.hlsl"

TEXTURE2D(_MainTex);
SAMPLER(sampler_MainTex);
CBUFFER_START(UnityPerMaterial)
    float _Height, _PixelHeight, _Stage, _Rage, _Opacity;
    float4 _StatusGlow; // shield, reflection, freeze intensity
CBUFFER_END

// A missing global (e.g. a prefab preview) keeps the authored midpoint.
float _SpellBrawlHeroPixelationOffset;

float Pixelation()
{
    return saturate(.5 + _SpellBrawlHeroPixelationOffset);
}

struct Varyings
{
    float4 pos : SV_POSITION;
    float2 uv : TEXCOORD0;
    float3 normal : TEXCOORD1;
    float3 view : TEXCOORD2;
    float pitch : TEXCOORD3;
    float dissolvePitch : TEXCOORD4;
};

Varyings vert(float3 position : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0)
{
    Varyings o;
    o.pos = TransformObjectToHClip(position);
    o.normal = TransformObjectToWorldNormal(normal);
    o.view = GetWorldSpaceViewDir(TransformObjectToWorld(position));
    o.uv = uv;

    // One integer screen grid for all triangles of this actor, including
    // when the wardrobe camera or rage enlarges it. Never shrink the UI.
    float scale = length(mul((float3x3)unity_ObjectToWorld,float3(0,1,0)));
    float depth = max(.1,abs(TransformObjectToHClip(float3(0,0,0)).w));
    float pixels = .5 * _ScaledScreenParams.y * abs(UNITY_MATRIX_P._m11) * scale * _Height / depth;
    o.dissolvePitch = max(1,round(pixels/_PixelHeight));
    float strength = Pixelation();
    o.pitch = 1;
    if (strength <= 0) return o;

    float amount = saturate(strength*2);
    float coarse = saturate(strength*2-1);
    float target = lerp(_PixelHeight,44,coarse);
    o.pitch = max(1,round(pixels*amount/target));

    // The coarser surface grid must not collapse small triangles or
    // move the silhouette more than it does at the default setting.
    float contourPitch = min(o.pitch,o.dissolvePitch);
    float2 screen = _ScaledScreenParams.xy * (.5 + .5*o.pos.xy/o.pos.w);
    float2 snapped = round(screen/contourPitch)*contourPitch;
    float snap = .22*amount*smoothstep(1,4,contourPitch);
    o.pos.xy = (2*lerp(screen,snapped,snap)/_ScaledScreenParams.xy-1)*o.pos.w;
    return o;
}

half4 frag(Varyings i) : SV_Target
{
    #if !defined(VEILED_HERO)
    // Ordered dissolve avoids alpha sorting artifacts across a folded pose.
    if (_Opacity < 1)
    {
        float2 cell = floor(i.pos.xy/i.dissolvePitch);
        float2 pair = fmod(cell,2);
        float2 high = fmod(floor(cell*.5),2);
        float threshold = dot(float2(abs(pair.x-pair.y),pair.y),float2(8,4))
            + dot(float2(abs(high.x-high.y),high.y),float2(2,1));
        clip(_Opacity - (threshold+.5)/16);
    }

    #endif

    float strength = Pixelation();
    float amount = saturate(strength*2);
    float coarse = saturate(strength*2-1);
    float3 paint;
    float3 surface = i.normal;
    if (strength <= 0)
        paint = SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_LinearClamp,i.uv,0).rgb;
    else
    {
        float2 cell = floor(i.pos.xy/i.pitch);
        float2 offset = (cell+.5)*i.pitch-i.pos.xy;
        // Bound the offset to about one texel on the 256px maps.
        // The atlas has narrow gaps between separate UV islands.
        float2 shift = ddx(i.uv)*offset.x + ddy(i.uv)*offset.y;
        float limit = .002*(1+coarse);
        float2 uv = i.uv + clamp(shift,-limit,limit)*amount;
        paint = SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_MainTex,uv,0).rgb;
        float soften = i.pitch < 1.5 ? .35*(1-coarse) : 0;
        float filterWeight = lerp(1,soften,amount);
        if (filterWeight > 0)
            paint = lerp(paint,SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_LinearClamp,uv,0).rgb,filterWeight);

        // Sample diffuse lighting on the same grid, even where an
        // island is too small to safely move the texture coordinate.
        if (coarse > 0)
        {
            float3 delta = ddx(i.normal)*offset.x + ddy(i.normal)*offset.y;
            surface += clamp(delta,-.25,.25)*coarse;
        }
    }

    float3 albedo = BrawlFromDisplay(paint);
    float3 eye = normalize(i.view);
    float facing = saturate(dot(normalize(i.normal),eye));
    float light = dot(normalize(surface),normalize(float3(-.5,.85,.25)+eye*.65));
    float diffuse = saturate(.55+.55*light);
    float band = lerp(diffuse,floor(diffuse*4)/4,amount);
    float3 color = albedo * lerp(float3(.56,.59,.79),float3(1.65,1.58,1.46),band);
    float rim = lerp(smoothstep(0,.48,facing),step(.24,facing),amount);
    color *= lerp(.42,1,rim);
    // Concurrent effects share the rim in separate bands. Reflection gets
    // the outer edge and a dark inner border so it reads on pale costumes.
    float shield = _StatusGlow.x, mirror = _StatusGlow.y, ice = _StatusGlow.z;
    float warm = _Rage + shield;
    float width = .48 + .12*mirror;
    float count = warm + mirror + step(.01,ice);
    if (count > 0 && facing < width)
    {
        float bandIndex = facing * count / width;
        if (bandIndex < mirror)
            color = float3(1.35,1.35,1.35);
        else if (bandIndex < mirror + warm)
            color += float3(1,.045,.009)*_Rage + float3(.02,1,.12)*shield;
        else
            color = color*.6 + float3(.025,.52,1.42)*ice;
    }
    else if (mirror > 0 && facing < width+.055)
        color *= .38;

    #if defined(VEILED_HERO)
        half alpha = _Opacity;
    #else
        half alpha = 1;
    #endif
    return half4(MageColor(color,_Stage,i.pos.w > 0 ? 1/i.pos.w : 0),alpha);
}
