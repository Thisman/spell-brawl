Shader "SpellBrawl/Arena/Panorama"
{
    Properties { _Sky ("Sky", 2D) = "white" {} }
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

            TEXTURE2D(_Sky);
            SAMPLER(sampler_Sky);

            struct Varyings { float4 pos : SV_POSITION; float3 ray : TEXCOORD0; };

            Varyings vert(float4 vertex : POSITION)
            {
                Varyings o;
                // Keep the horizon centred for both Scene and Game cameras,
                // including when no gameplay updates are running.
                float3 offset = mul((float3x3)unity_ObjectToWorld, vertex.xyz);
                o.pos = TransformWorldToHClip(GetCameraPositionWS() + offset);
                o.ray = vertex.xyz;
                return o;
            }

            float4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.ray);
                float2 uv = float2(.5+atan2(d.x,d.z)*.15915494,.115+d.y*1.52);
                return SAMPLE_TEXTURE2D(_Sky, sampler_Sky, uv);
            }
            ENDHLSL
        }
    }
}
