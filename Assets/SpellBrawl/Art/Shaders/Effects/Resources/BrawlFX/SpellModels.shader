Shader "SpellBrawl/SpellModels"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZWrite On
            Cull Back
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/SpellBrawl/Art/Shaders/Environment/Resources/BrawlArena/ArenaColor.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 tint : COLOR;
            };

            Varyings vert(float3 position : POSITION, half4 color : COLOR)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(position);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.tint = color.rgb;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // A fixed key light keeps the facets readable in every arena and the inspector.
                float3 eye = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float3 n = SafeNormalize(cross(ddy(i.positionWS),ddx(i.positionWS)));
                if (dot(n,eye) < 0) n = -n;
                half3 light = normalize(half3(-.48,.86,-.33));
                half diffuse = .74 + .51 * dot(n,light);
                half sparkle = pow(saturate(dot(n,normalize(light+eye))),18);
                return half4(BrawlToDisplay(i.tint*diffuse + .28*sparkle),1);
            }
            ENDHLSL
        }
    }
}
