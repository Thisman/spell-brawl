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

            #include "ArenaColor.hlsl"
            TEXTURE2D(_Sky);
            SAMPLER(sampler_Sky);
            CBUFFER_START(UnityPerMaterial)
                float _MenuShade;
            CBUFFER_END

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
                float2 uv = float2(.5+atan2(d.x,d.z)*.15915494,.12+d.y*2.45);
                float source = SAMPLE_TEXTURE2D(_Sky,sampler_Sky,uv).g;
                // This meridian is clear in all three panoramas. Subtract the
                // local sky ramp so the brighter maps don't turn solid white.
                float clearSky = SAMPLE_TEXTURE2D(_Sky,sampler_Sky,float2(.49,uv.y)).g;
                float3 horizon = float3(.124,.377,.435);
                float3 sky = lerp(horizon,float3(.32,.68,.77),smoothstep(0,.12,d.y));
                sky = lerp(sky,float3(.032,.16,.37),smoothstep(.11,.40,d.y));
                // Reuse the painted cloud silhouettes and the stepped pixel edges.
                float cloud = smoothstep(.015,.09,source-clearSky)*smoothstep(.055,.105,d.y);
                sky = lerp(sky,float3(1,.92,.72),cloud*.80);
                return float4(ArenaDisplay(sky,i.pos,_MenuShade),1);
            }
            ENDHLSL
        }
    }
}
