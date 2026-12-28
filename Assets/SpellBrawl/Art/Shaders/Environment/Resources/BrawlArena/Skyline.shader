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
                float _MenuShade;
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
                // The original floating landmarks sit between the tree line
                // and the snowy ridge. The baked alpine palette uses alpha 0.
                bool alpine = color.a < .5;
                if (!alpine) vertex.y = vertex.y*.75 - 1.0;
                float d = length(TransformWorldToView(TransformObjectToWorld(vertex.xyz)));
                float layer = smoothstep(56,98,length(vertex.xz));
                o.cell = vertex.xyz * float3(1,1,-1);
                float3 paint = alpine ? SRGBToLinear(color.rgb) : color.rgb*float3(.45,.84,.93);
                float mist = alpine ? .09+.26*smoothstep(27,98,d)+.08*layer : .27+.48*layer;
                o.color = float4(paint,mist);
                o.pos = TransformObjectToHClip(vertex.xyz);
                return o;
            }

            float4 frag(Varyings i) : SV_Target
            {
                float3 p = frac(floor(i.cell*float3(2,2.2,2))*float3(.1031,.11369,.13787));
                p += dot(p,p.yzx+19.19);
                float grain = frac((p.x+p.y)*p.z);
                float3 tile = i.color.rgb*(.91+.045*floor(grain*5));
                float3 col = lerp(tile,_Mist.rgb,lerp(i.color.a,.92,exp(-max(0.,i.cell.y)*.40)));
                if(i.cell.y<0) col = lerp(col,_Mist.rgb*1.18,smoothstep(0,4,-i.cell.y));
                return float4(ArenaDisplay(col,i.pos,_MenuShade),1);
            }
            ENDHLSL
        }
    }
}
