Shader "SpellBrawl/Arena/Props"
{
    Properties
    {
        _Depth ("Write depth", Float) = 1
        _Alpha ("Opacity", Float) = 1
        _Tile ("Tile sheet", 2D) = "white" {}
        _FogColor ("Fog", Vector) = (0,0,0,1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite [_Depth]
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ArenaColor.hlsl"

            TEXTURE2D(_Tile);
            SAMPLER(sampler_Tile);

            CBUFFER_START(UnityPerMaterial)
                float4 _FogColor;
                float _Depth, _Alpha;
            CBUFFER_END

            struct Varyings
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 tint : TEXCOORD1;
                float depth : TEXCOORD2;
            };

            Varyings vert(float4 vertex:POSITION, float4 color:COLOR, float2 uv:TEXCOORD0)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(vertex.xyz);
                o.depth = -TransformWorldToView(TransformObjectToWorld(vertex.xyz)).z;
                o.tint = color.rgb;
                o.uv = uv;
                return o;
            }

            float4 frag(Varyings i) : SV_Target
            {
                float3 col = i.tint * SAMPLE_TEXTURE2D(_Tile, sampler_Tile, i.uv).rgb;
                col *= float3(.62,.67,.76);
                float3 fog = lerp(_FogColor.rgb,float3(.34,.62,.69),.55);
                return float4(lerp(BrawlToDisplay(col),fog,smoothstep(9,53,i.depth)),_Alpha);
            }
            ENDHLSL
        }
    }
}
