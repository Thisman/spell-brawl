Shader "SpellBrawl/Arena/MenuFocus"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-100" "DisableBatching"="True" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off ZWrite Off ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            struct Varyings { float4 position : SV_POSITION; float height : TEXCOORD0; };

            Varyings vert(float4 vertex : POSITION)
            {
                Varyings o;
                // Draw behind the entire roster, including the back of a turning
                // character. The regular depth buffer protects the silhouette.
                float4 plane = TransformWViewToHClip(float3(0,0,-9));
                o.position = float4(vertex.xy * (2*plane.w),plane.zw);
                o.height = .5 + vertex.y * _ProjectionParams.x;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(i.position);
                float2 stepUV = float2(1./(_ScaledScreenParams.x/_ScaledScreenParams.y),1.) * (2.35/720.);
                // The opaque texture is already bilinearly downsampled by URP.
                // Keep the ground in front of the hero sharp as it approaches.
                half3 col = SampleSceneColor(uv)*4;
                col += (SampleSceneColor(uv+stepUV*float2(1,0))+SampleSceneColor(uv-stepUV*float2(1,0)))*2;
                col += (SampleSceneColor(uv+stepUV*float2(0,1))+SampleSceneColor(uv-stepUV*float2(0,1)))*2;
                col += SampleSceneColor(uv+stepUV)+SampleSceneColor(uv-stepUV);
                col += SampleSceneColor(uv+stepUV*float2(1,-1))+SampleSceneColor(uv-stepUV*float2(1,-1));
                return half4(col/16.,smoothstep(.34,.55,i.height));
            }
            ENDHLSL
        }
    }
}
