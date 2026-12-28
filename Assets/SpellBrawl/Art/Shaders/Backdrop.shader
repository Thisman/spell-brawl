Shader "SpellBrawl/Backdrop"
{
    Properties { _MainTex ("Sky", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Background" }
        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _MainTex_TexelSize;
            CBUFFER_END

            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(float4 vertex : POSITION) {
                Varyings o;
                o.pos = float4(vertex.xy * 2, 0, 1);
                o.pos.y *= _ProjectionParams.x;
                float ratio = (_ScreenParams.x * _MainTex_TexelSize.w) / (_ScreenParams.y * _MainTex_TexelSize.z);
                float2 crop = min(1.0, float2(ratio, rcp(ratio)));
                o.uv = (vertex.xy * crop + .5) * _MainTex_ST.xy + _MainTex_ST.zw;
                return o;
            }
            float4 frag(Varyings i) : SV_Target {
                return float4(lerp(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).rgb, float3(.149,.09,.216), .08235), 1);
            }
            ENDHLSL
        }
    }
}
