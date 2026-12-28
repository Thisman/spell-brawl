Shader "SpellBrawl/MageEcho"
{
    Properties
    {
        _MainTex ("Paint", 2D) = "white" {}
        _Stage ("Stage", Float) = 0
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
            Cull Back
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "MageColor.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float _Stage, _Opacity;
            CBUFFER_END

            struct Varyings
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 lightEdgeDepth : TEXCOORD1;
            };

            Varyings vert(float3 vertex : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0)
            {
                float3 world = TransformObjectToWorld(vertex);
                float3 n = TransformObjectToWorldNormal(normal);
                float3 view = normalize(GetWorldSpaceViewDir(world));
                float edge = 1 - saturate(abs(dot(n,view)));
                float sun = saturate(dot(n,normalize(float3(-10,17,-7))));
                Varyings o;
                o.pos = TransformWorldToHClip(world);
                o.uv = uv;
                o.lightEdgeDepth = float3(.78 + .45*sun,edge,o.pos.w);
                return o;
            }

            float4 frag(Varyings i) : SV_Target
            {
                float3 paint = SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_MainTex,i.uv,0).rgb;
                float edge = smoothstep(.54,.74,i.lightEdgeDepth.y);
                float3 color = BrawlFromDisplay(paint)*i.lightEdgeDepth.x + float3(.46,.69,.84)*edge;
                return float4(MageColor(color,_Stage,i.lightEdgeDepth.z),_Opacity*(1+.35*edge));
            }
            ENDHLSL
        }
    }
}
