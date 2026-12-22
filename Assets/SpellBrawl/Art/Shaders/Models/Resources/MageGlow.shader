Shader "SpellBrawl/MageGlow"
{
    Properties
    {
        _Tint ("Tint", Vector) = (1,1,1,1)
        _DstBlend ("Destination", Float) = 1
        _Shadow ("Shadow", Float) = 0
        _Stage ("Arena, daylight or wardrobe", Float) = 0
        _DepthTest ("Depth test", Float) = 4
        _SkyCoverage ("Sky coverage", Float) = 0
        _Brightness ("Brightness", Float) = 1
        _Opacity ("Opacity", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            ZTest [_DepthTest]
            Blend SrcAlpha [_DstBlend]
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "MageColor.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _DstBlend, _Shadow, _Stage, _DepthTest, _SkyCoverage, _Brightness, _Opacity;
            CBUFFER_END

            struct Varyings { float4 pos : SV_POSITION; float2 radial : TEXCOORD0; float depth : TEXCOORD1; };

            Varyings vert(float4 vertex : POSITION)
            {
                Varyings o;
                o.radial = vertex.xy * 2;
                if (_Shadow > .5) o.pos = TransformObjectToHClip(vertex.xyz);
                else
                {
                    float3 center = TransformWorldToView(TransformObjectToWorld(float3(0,0,0)));
                    float4x4 objectToWorld = GetObjectToWorldMatrix();
                    float2 size = float2(length(objectToWorld._m00_m10_m20),
                        length(objectToWorld._m01_m11_m21));
                    center.xy += vertex.xy * size;
                    o.pos = TransformWViewToHClip(center);
                }
                o.depth = o.pos.w;
                if (_SkyCoverage > .5) o.pos.z = UNITY_RAW_FAR_CLIP_VALUE * o.pos.w;
                return o;
            }

            float4 frag(Varyings i) : SV_Target
            {
                float r = length(i.radial);
                float fade = 1 - .14*saturate(r/.14)
                    - .34*saturate((r-.14)/.18)
                    - .34*saturate((r-.32)/.23)
                    - .135*saturate((r-.55)/.25)
                    - .045*saturate((r-.8)/.2);
                float alpha = _Tint.a * max(0,fade) * _Opacity;
                // SRC_ALPHA, ONE on a transparent surface adds alpha squared.
                if (_SkyCoverage > .5) return float4(0,0,0,alpha*alpha);
                return float4(MageColor(_Tint.rgb*_Brightness,_Stage,i.depth), alpha);
            }
            ENDHLSL
        }
    }
}
