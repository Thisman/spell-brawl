Shader "SpellBrawl/MageSurface"
{
    Properties
    {
        _Fabric ("Fabric swatches", 2D) = "white" {}
        _Dyes ("Linear palette", 2D) = "white" {}
        _Row ("Palette row", Float) = 0
        _Stage ("Arena, daylight or wardrobe", Float) = 0
        _Mode ("Unlit, lit or showcase", Float) = 1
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
                o.world = TransformObjectToWorld(v.vertex.xyz);
                o.pos = TransformWorldToHClip(o.world);
                o.depth = o.pos.w;
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.uv = v.uv;
                o.tint = SAMPLE_TEXTURE2D_LOD(_Dyes, sampler_Dyes, float2(v.pigment.x, _Row), 0).rgb;
                o.tint = lerp(Luminance(o.tint).xxx, o.tint, _Saturation);
                return o;
            }

            // Restrict the key light to broad planes so even the smaller
            // low-poly silhouettes retain a clear light and shadow side.
            float3 MageLighting(float3 n)
            {
                float3 light = normalize(float3(-.72,.94,-.46));
                float key = saturate(dot(n,light));
                key = lerp(key,floor(key*3.99)/3.,.62);
                float sky = saturate(.5*n.y+.5);
                float3 c = lerp(float3(.113,.087,.17),float3(.41,.44,.55),sky);
                c += float3(.98,.78,.51)*key;
                float back = saturate(dot(n,normalize(float3(.54,.42,.8))));
                c += (_Stage>1.5 ? float3(.74,.49,.22) : float3(.14,.26,.38))*back*back;
                return c;
            }

            float4 frag(Interpolator i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float3 c = i.tint * SAMPLE_TEXTURE2D(_Fabric, sampler_Fabric, i.uv).rgb * (255.0 / 154.0);
                if (_Mode > .5)
                {
                    float3 n = normalize(i.normal) * IS_FRONT_VFACE(face, 1.0, -1.0);
                    float facing = abs(dot(n,normalize(GetCameraPositionWS() - i.world)));
                    float edge = smoothstep(.055,.36,facing);
                    c *= MageLighting(n)*lerp(.33,1.,edge);
                    c += _Emission.rgb;
                }
                return float4(MageColor(MageEyes(c,_RageEyes)*_Brightness,_Stage,i.depth),_Opacity);
            }
            ENDHLSL
        }
    }
}
