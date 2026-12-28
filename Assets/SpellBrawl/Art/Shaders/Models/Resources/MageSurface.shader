Shader "SpellBrawl/MageSurface"
{
    Properties
    {
        _Fabric ("Fabric swatches", 2D) = "white" {}
        _Dyes ("Linear palette", 2D) = "white" {}
        _Row ("Palette row", Float) = 0
        _Stage ("Arena, daylight or wardrobe", Float) = 0
        _Mode ("Unlit, lit, lit with rim, or motes", Float) = 1
        _Emission ("Jewel light", Vector) = (0,0,0,0)
        _Brightness ("Brightness", Float) = 1
        _Saturation ("Dye saturation", Range(0,1)) = 1
        _RageEyes ("Red eyes", Float) = 0
        _Opacity ("Opacity", Float) = 1
        [HideInInspector] _Channels ("Color channels", Float) = 15
        [HideInInspector] _Src ("Source blend", Float) = 1
        [HideInInspector] _Dst ("Destination blend", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Off
            ColorMask [_Channels]
            Blend [_Src] [_Dst], One [_Dst]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "MageColor.hlsl"

            TEXTURE2D(_Fabric);
            SAMPLER(sampler_Fabric);
            TEXTURE2D(_Dyes);
            SAMPLER(sampler_Dyes);

            CBUFFER_START(UnityPerMaterial)
                float4 _Emission;
                float _Row, _Stage, _Mode, _Brightness, _RageEyes, _Opacity, _Saturation;
            CBUFFER_END

            struct InputVertex
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                float2 pigment : TEXCOORD1;
            };
            struct Interpolator
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                float3 normal : TEXCOORD2;
                float3 tint : TEXCOORD3;
                float depth : TEXCOORD4;
            };

            Interpolator vert(InputVertex v)
            {
                Interpolator o;
                if (_Mode > 2.5)
                {
                    float t = _Time.y, index = floor(v.pigment.y);
                    float h = fmod(frac(v.pigment.y) * 3 + t * .13, 3.1);
                    float a = v.uv.y + t * .115;
                    float s = (.005 + .009 * sin(h * 1.00531)) * (.68 + sin(t * 3 + index) * .3);
                    v.vertex.y *= fmod(index,6) < .5 ? 2.6 : 1.33;
                    v.vertex.xyz = v.vertex.xyz * s + float3(-cos(a) * v.uv.x, h - .12, sin(a) * v.uv.x);
                    v.normal = float3(0,1,0);
                    v.uv = float2(.5,.5) / 128;
                }
                o.world = TransformObjectToWorld(v.vertex.xyz);
                o.pos = TransformWorldToHClip(o.world);
                o.depth = o.pos.w;
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.uv = v.uv;
                o.tint = SAMPLE_TEXTURE2D_LOD(_Dyes, sampler_Dyes, float2(v.pigment.x, _Row), 0).rgb;
                o.tint = lerp(Luminance(o.tint).xxx, o.tint, _Saturation);
                return o;
            }

            // Original hemisphere, sun, backlight and crystal. The constants
            // are linear radiance times intensity divided by pi for Lambert.
            float3 MageLighting(float3 n, float3 world)
            {
                float hemi = .5 * n.y + .5;
                if (_Stage < 1.5)
                {
                    float3 c = lerp(float3(.17924,.12782,.28401),float3(.50293,.45922,.50293),hemi);
                    float3 sun = _Stage < .5 ? float3(.65572,.48386,.28829) : float3(.65572,.51378,.36196);
                    c += sun * saturate(dot(n,normalize(float3(-10,17,-7))));
                    c += float3(.09701,.13839,.22918) * saturate(dot(n,normalize(float3(8,6,14))));
                    return c;
                }
                float3 c = lerp(float3(.26007,.17584,.34234),float3(.49338,.43399,.42184),hemi);
                c += float3(.74803,.62144,.49773) * saturate(dot(n,normalize(float3(-4,7,-5))));
                c += float3(1.20958,.5318,.18498) * saturate(dot(n,normalize(float3(2,3,4))));
                c += float3(.12508,.15968,.23299) * saturate(dot(n,normalize(float3(3,3,-2))));
                float3 light = float3(.9,1.8,-.93) - world;
                float d2 = dot(light,light);
                float attenuation = saturate(1 - d2*d2 / 9.37890625);
                c += float3(.08106,.31871,.36924) * saturate(dot(n,normalize(light))) *
                    (attenuation * attenuation / max(.01,d2));
                return c;
            }

            float4 frag(Interpolator i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float3 c = i.tint * SAMPLE_TEXTURE2D(_Fabric, sampler_Fabric, i.uv).rgb * (255.0 / 154.0);
                if (_Mode > .5 && _Mode < 2.5)
                {
                    float3 n = normalize(i.normal) * IS_FRONT_VFACE(face, 1.0, -1.0);
                    c = c * MageLighting(n,i.world) + _Emission.rgb;
                    if (_Mode > 1.5)
                    {
                        float edge = 1 - saturate(abs(dot(n,normalize(GetCameraPositionWS() - i.world))));
                        float side = max(0, .65 * TransformWorldToViewDir(n).x + .65);
                        c += float3(.34,.17,.11) * (edge * edge * edge * side);
                    }
                }
                return float4(MageColor(MageEyes(c,_RageEyes)*_Brightness,_Stage,i.depth),_Opacity);
            }
            ENDHLSL
        }
    }
}
