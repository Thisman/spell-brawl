Shader "SpellBrawl/Spells"
{
    Properties
    {
        _Dest ("Destination", Float) = 10
        _SourceAlpha ("Source alpha factor", Float) = 1
        _AimFog ("Aim fog", Vector) = (0,0,0,1)
        _Sheet ("Sprites", 2D) = "white" {}
        _Type ("Pass", Float) = 0
        _Cells ("Sprite grid", Vector) = (8,26,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            // Source-over for stamps and beams. Only halos use additive blending.
            Blend SrcAlpha [_Dest], [_SourceAlpha] [_Dest]
            Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/SpellBrawl/Art/Shaders/Environment/Resources/BrawlArena/ArenaColor.hlsl"

            TEXTURE2D(_Sheet);
            SAMPLER(sampler_Sheet);

            CBUFFER_START(UnityPerMaterial)
                float4 _Cells, _AimFog;
                float _Dest, _SourceAlpha, _Type;
            CBUFFER_END

            struct Varyings
            {
                float4 pos : SV_POSITION;
                float4 color : TEXCOORD0;
                float4 pattern : TEXCOORD1;
                float2 coord : TEXCOORD2;
                float eyeDepth : TEXCOORD3;
            };

            Varyings vert(float4 vertex:POSITION, float4 tint:COLOR, float4 uv:TEXCOORD0, float4 pattern:TEXCOORD1)
            {
                Varyings o;
                float3 p = TransformWorldToView(TransformObjectToWorld(vertex.xyz));
                o.coord = uv.xy*2-1;
                o.pattern = pattern;
                o.color = tint;
                if (_Type==0)
                {
                    vertex.xz += o.coord*uv.zw;
                    p = TransformWorldToView(TransformObjectToWorld(vertex.xyz));
                }
                else if (_Type==1)
                {
                    // Both endpoints stay in world space. This remains a ribbon
                    // even if its near endpoint travels behind the camera.
                    float3 end = TransformWorldToView(TransformObjectToWorld(pattern.xyz));
                    float2 delta = p.xy*end.z-end.xy*p.z;
                    float2 side = float2(-delta.y,delta.x)/max(.00001,length(delta));
                    p = lerp(p,end,uv.x);
                    p.xy += side*o.coord.y*uv.z*lerp(1,pattern.w,uv.x);
                }
                else if (_Type==4)
                {
                    // Status sprites are anchored to the mage. Offset depth along
                    // the view ray so the front layer can wrap over the robe.
                    float s, c;
                    sincos(pattern.w,s,c);
                    float2 xy = o.coord*uv.zw;
                    p.xy += float2(c*xy.x-s*xy.y,s*xy.x+c*xy.y);
                    p *= max(.1,1-pattern.z/max(.01,-p.z));
                }
                else p.xy += o.coord*uv.zw;
                o.eyeDepth = -p.z;
                o.pos = TransformWViewToHClip(p);
                return o;
            }

            float4 frag(Varyings i) : SV_Target
            {
                // All passes use the same point-sampled atlas. Ribbons carry
                // their world endpoint instead of a tile index in pattern.xyz.
                float2 tile = round(i.pattern.xy);
                if (_Type==1) tile = float2(7,6);
                if (_Type==2) tile = float2(6,6);
                float2 uv = (tile+.5+i.coord*(31.5/64.))/_Cells.xy;
                float4 stamp = SAMPLE_TEXTURE2D(_Sheet,sampler_Sheet,uv);
                // Use ring and shield alpha as masks so the red source pigment
                // cannot hide team, hazard and reticle colours.
                float3 pigment = tile.y==6 && (tile.x==3 || tile.x==2) ? 1 : BrawlFromDisplay(stamp.rgb);
                float3 rgb = BrawlToDisplay(i.color.rgb * pigment);
                if (_Type==0 && round(i.pattern.z)==-5)
                    rgb = lerp(rgb,BrawlToDisplay(_AimFog.rgb),smoothstep(35,115,i.eyeDepth));
                return float4(rgb,i.color.a*stamp.a);
            }
            ENDHLSL
        }
    }
}
