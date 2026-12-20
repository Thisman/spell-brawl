Shader "SpellBrawl/Arena/Skyline"
{
    Properties { _Mist ("Mist", Vector) = (0,0,0,1) }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Back
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ArenaColor.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Mist;
            CBUFFER_END

            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 cell : TEXCOORD0;
                float4 color : TEXCOORD1;
            };

            Varyings vert(float4 vertex : POSITION, float4 color : COLOR)
            {
                Varyings o;
                float d = length(TransformWorldToView(TransformObjectToWorld(vertex.xyz)));
                float layer = smoothstep(56,95,length(vertex.xz));
                o.cell = vertex.xyz * float3(1,1,-1);
                o.color = float4(color.rgb,clamp(.06+.36*smoothstep(34,105,d)+.43*layer,.06,.88));
                o.pos = TransformObjectToHClip(vertex.xyz);
                return o;
            }

            float4 frag(Varyings i) : SV_Target
            {
                float3 p = frac(floor(i.cell*float3(2,2.2,2))*float3(.1031,.11369,.13787));
                p += dot(p,p.yzx+19.19);
                float grain = frac((p.x+p.y)*p.z);
                float3 tile = i.color.rgb*(.84+.085*floor(grain*5));
                float3 col = lerp(tile,_Mist.rgb,lerp(i.color.a,.78,exp(-max(0.,i.cell.y)*.87)));
                if(i.cell.y<0) col = lerp(col,_Mist.rgb*1.18,smoothstep(0,4,-i.cell.y));
                return float4(BrawlToDisplay(col),1);
            }
            ENDHLSL
        }
    }
}
