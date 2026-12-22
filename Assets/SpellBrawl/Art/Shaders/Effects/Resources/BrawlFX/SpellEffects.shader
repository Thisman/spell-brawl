Shader "SpellBrawl/Spells"
{
    Properties
    {
        _Dest ("Destination", Float) = 10
        _SourceAlpha ("Source alpha factor", Float) = 1
        _AimFog ("Aim fog", Vector) = (0,0,0,1)
        _Sheet ("Sprites", 2D) = "white" {}
        _Type ("Pass", Float) = 0
        _SafeRadius ("Safe radius", Float) = 24
        _Isles ("Islands", Float) = 0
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
                float _Dest, _SourceAlpha, _Type, _SafeRadius, _Isles;
            CBUFFER_END

            struct Varyings
            {
                float4 pos : SV_POSITION;
                float4 color : TEXCOORD0;
                float4 pattern : TEXCOORD1;
                float2 coord : TEXCOORD2;
                float2 worldXZ : TEXCOORD3;
                float texels : TEXCOORD4;
                float eyeDepth : TEXCOORD5;
            };

            Varyings vert(float4 vertex:POSITION, float4 tint:COLOR, float4 uv:TEXCOORD0, float4 pattern:TEXCOORD1)
            {
                Varyings o;
                float3 p = TransformWorldToView(TransformObjectToWorld(vertex.xyz));
                o.coord = uv.xy*2-1;
                o.pattern = pattern;
                o.color = tint;
                o.worldXZ = float2(0,0);
                o.texels = 0;
                if (_Type==0)
                {
                    vertex.xz += o.coord*uv.zw;
                    p = TransformWorldToView(TransformObjectToWorld(vertex.xyz));
                    o.worldXZ = vertex.xz;
                    o.texels = clamp(uv.z*9,16,92);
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

            float SpellGrain(float2 p)
            {
                float3 hash = frac(p.xyx*float3(.1031,.1030,.0973));
                hash += dot(hash,hash.yzx+33.33);
                return frac((hash.x+hash.y)*hash.z);
            }

            float4 SpellDecal(Varyings i)
            {
                float4 shape = i.pattern;
                float4 c = i.color;
                if (shape.z < -4.5)
                {
                    // The aim meshes used 36 straight segments per ring. Measure
                    // distance to each chord rather than smoothing the outline.
                    const float sector = TWO_PI/36.0;
                    float2 p = abs(i.coord);
                    float angle = atan2(p.y,max(.000001,p.x));
                    float normal = (floor(angle/sector)+.5)*sector;
                    float d = dot(p,float2(cos(normal),sin(normal)))/cos(.5*sector);
                    clip(min(1-d,d-1+shape.x));
                    return c;
                }
                float2 cell = floor(i.coord*i.texels);
                float2 pixel = (cell+.5)/i.texels;
                float d = length(pixel);
                float rim = step(1-max(shape.x,.95/i.texels),d);
                if (shape.z>0)
                {
                    float wave = cos((atan2(pixel.y,pixel.x)-shape.w)*shape.z);
                    rim *= step(-.47,wave);
                }
                c.a *= (1-step(1.,d))*lerp(shape.y*(.76+.24*d*d),1,rim);
                if (shape.z < -3.5)
                {
                    float arc = frac((atan2(pixel.y,pixel.x)*.159155+d*.76+shape.w)*4);
                    float trail = step(arc,.32)*(1-d);
                    c.rgb = lerp(float3(.026,.007,.063),c.rgb,.23+trail*.62);
                    c.rgb += float3(.26,.13,.4)*step(arc,.05);
                    c.a *= .43+.56*(1-d)+trail*.2;
                }
                else if (shape.z < -2.5)
                {
                    // Scorch marks never extend onto the lava or bridge islands.
                    clip(_SafeRadius-.13-length(i.worldXZ));
                    if (_Isles==1)
                    {
                        float2 p = abs(i.worldXZ);
                        float2 q = float2(max(p.x,p.y),min(p.x,p.y));
                        float dist = min(length(p)-12,min(length(q-float2(19.5,0))-4.5,max(max(11-q.x,q.x-16),q.y-2)));
                        clip(-.13-dist);
                    }
                    float ash = SpellGrain(floor(cell/4)), speck = SpellGrain(cell);
                    float r = d+.12*ash+.055*speck;
                    float crack = abs(sin(atan2(pixel.y,pixel.x)*6+sin(d*16)*.41+.43*ash));
                    float hot = 1-step(.14+.14*speck,crack);
                    hot *= step(.09,r)*step(r,.9)*step(.26,ash+speck*.22);
                    hot = max(hot,step(.975,speck));
                    c.rgb = float3(.005,.003,.008)+.022*ash+.02*step(.91,r);
                    c.rgb = lerp(c.rgb,float3(1,.092+.18*speck,.014),hot*shape.w);
                    c.a = i.color.a*(1-step(1.,r))*(.96-.38*step(.91,r));
                    rim = 0;
                }
                else if (shape.z < 0)
                {
                    float facet = SpellGrain(floor(cell/float2(4,3))), fleck = SpellGrain(cell);
                    if (shape.z > -1.5)
                    {
                        float catching = sin(shape.w+pixel.x*8+pixel.y*11+facet*1.35);
                        c.rgb *= .59+.54*facet;
                        c.rgb += .29*step(.85,catching)+.12*step(.94,fleck);
                    }
                    else
                    {
                        c.rgb = lerp(float3(.15,.014,.028),c.rgb,.29+.47*facet+.25*step(.89,fleck));
                        c.rgb = lerp(c.rgb,float3(1,.34,.04),rim);
                    }
                }
                c.rgb += .16*rim;
                return c;
            }

            float4 frag(Varyings i) : SV_Target
            {
                float4 c = i.color;
                if (_Type==0) c = SpellDecal(i);
                else if (_Type==2)
                {
                    float d = max(0.,1-length((floor(i.coord*9)+.5)/9));
                    c.a *= floor(6*d*d)/6;
                }
                else if (_Type>=3)
                {
                    // Inset half a texel to avoid leaking across adjacent frames.
                    float4 stamp = SAMPLE_TEXTURE2D(_Sheet, sampler_Sheet, (i.pattern.xy+.5+i.coord*.4921875)/_Cells.xy);
                    stamp.rgb = BrawlFromDisplay(stamp.rgb);
                    c *= stamp;
                }
                c.rgb = BrawlToDisplay(c.rgb);
                // Only the original unlit aim meshes received the scene fog.
                if (_Type==0 && i.pattern.z < -4.5)
                    c.rgb = lerp(c.rgb,BrawlToDisplay(_AimFog.rgb),smoothstep(35,115,i.eyeDepth));
                return c;
            }
            ENDHLSL
        }
    }
}
