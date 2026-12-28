Shader "SpellBrawl/MageEcho"
{
    Properties
    {
        _Sheet ("Spell sprites", 2D) = "black" {}
        _Cell ("Sprite cell", Vector) = (6,14,0,0)
        _Stage ("Stage", Float) = 0
        _Brightness ("Brightness", Float) = 1
        _Opacity ("Opacity", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+5" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "MageColor.hlsl"
            TEXTURE2D(_Sheet);
            SAMPLER(sampler_Sheet);

            CBUFFER_START(UnityPerMaterial)
                float4 _Cell;
                float _Stage, _Brightness, _Opacity;
            CBUFFER_END

            struct Varyings
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float depth : TEXCOORD1;
            };

            Varyings vert(float4 vertex : POSITION)
            {
                float3 center = TransformWorldToView(TransformObjectToWorld(float3(0,0,0)));
                float4x4 objectToWorld = GetObjectToWorldMatrix();
                center.xy += vertex.xy * length(objectToWorld._m00_m10_m20);
                Varyings o;
                o.pos = TransformWViewToHClip(center);
                o.depth = o.pos.w;
                // Quad spans [-.5,.5]. Inset by half a texel on the 64 px tiles.
                o.uv = (_Cell.xy + .5 + vertex.xy * (63.0/64.0)) / float2(8,26);
                return o;
            }

            float4 frag(Varyings i) : SV_Target
            {
                float4 sprite = SAMPLE_TEXTURE2D(_Sheet, sampler_Sheet, i.uv);
                float3 color = BrawlFromDisplay(sprite.rgb) * _Brightness;
                return float4(MageColor(color,_Stage,i.depth), sprite.a * _Opacity);
            }
            ENDHLSL
        }
    }
}
