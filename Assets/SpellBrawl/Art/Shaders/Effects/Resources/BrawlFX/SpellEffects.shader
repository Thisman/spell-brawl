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
                float texels : TEXCOORD4;
            };

            Varyings vert(float4 vertex:POSITION, float4 tint:COLOR, float4 uv:TEXCOORD0, float4 pattern:TEXCOORD1)
            {
                Varyings o;
                float3 p = TransformWorldToView(TransformObjectToWorld(vertex.xyz));
                o.coord = uv.xy*2-1;
                o.pattern = pattern;
                o.color = tint;
                o.texels = clamp(uv.z*9,16,92);
                if (_Type==4 && pattern.z<0)
                {
                    // The ring and arrow rotate in world space about the floor normal.
                    float s, c;
                    sincos(pattern.w,s,c);
                    float2 xz = o.coord*uv.zw;
                    vertex.xz += float2(c*xz.x-s*xz.y,s*xz.x+c*xz.y);
                    p = TransformWorldToView(TransformObjectToWorld(vertex.xyz));
                }
                else if (_Type==0)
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
                else if (_Type==3 && pattern.z==2)
                {
                    // The fire loop has its core 14 rows below the atlas centre.
                    // Rotate the tail around the core, keeping the hit point fixed.
                    float s, c;
                    sincos(pattern.w,s,c);
                    float2 xy = (o.coord+float2(0,14./31.5))*uv.zw;
                    p.xy += float2(c*xy.x-s*xy.y,s*xy.x+c*xy.y);
                }
                else if (_Type==3 && pattern.z!=0)
                {
                    // Fold the poison stamp at row 48. Its lower ring lies on
                    // the floor, with row 56 centred under the mage. The cloud
                    // rises from the far edge and still faces the camera.
                    bool baseRing = pattern.z<0;
                    float2 forward = float2(-UNITY_MATRIX_V[0].z,UNITY_MATRIX_V[0].x);
                    vertex.xz += forward * (.5*uv.w) * (baseRing ? o.coord.y : 1);
                    p = TransformWorldToView(TransformObjectToWorld(vertex.xyz));
                    p.x += o.coord.x*uv.z;
                    if (!baseRing) p.y += uv.y*1.5*uv.w;
                    float seam = -16./31.5;
                    o.coord.y = baseRing ? lerp(-1,seam,uv.y) : lerp(seam,1,uv.y);
                }
                else if (_Type==4)
                {
                    // Keep the signs above the head legible at any camera angle.
                    p.xy += o.coord*uv.zw;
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

            float IceCracks(float2 p, float d, float thickness)
            {
                // Offset the fixed ice grid in short zigzags. The main fracture
                // crosses the sheet off-centre, changing slope at two joints.
                p += (abs(frac(p.yx*float2(3.1,4.25)+float2(.26,.75))-.5)-.25)*float2(.065,.08);
                float y = .14+.54*p.x-.84*max(0,p.x+.22)+.98*max(0,p.x-.12);
                float spine = max(.86*abs(p.y-y),max(-.87-p.x,p.x-.74));

                // Only one fork can reach each quadrant. Select its starting
                // point, bend height and slope, then the two slopes and lengths
                // beyond the bend. The lower left crack has a single tip.
                float4 stem, tips;
                if (p.y >= 0)
                {
                    stem = p.x < 0 ? float4(-.22,.02,.38,-.32) : float4(.47,.157,.15,-.74);
                    tips = p.x < 0 ? float4(-1.06,.68,.26,.32) : float4(.19,1.18,.39,.19);
                }
                else
                {
                    stem = p.x < 0 ? float4(-.59,.18,.17,.22) : float4(.12,.08,.28,.36);
                    tips = p.x < 0 ? float4(-.43,0,.17,0) : float4(-.15,1.45,.49,.29);
                }
                float along = abs(p.y)-stem.y;
                float bend = along-stem.z;
                float across = p.x-stem.x-stem.w*min(along,stem.z);
                float trunk = max(abs(across-tips.x*max(0,bend)),-along);
                float branch = max(.82*abs(across-tips.y*bend),-bend);
                float2 fork = max(float2(trunk,branch),bend-tips.zw);
                float crack = min(spine,min(fork.x,fork.y));
                return 1-step(thickness,min(crack,abs(d-.96)));
            }

            // Field patterns use a grid in the plane of the arena.
            // pattern.xy carries relative border width and interior opacity.
            float4 Field(Varyings i)
            {
                float2 cell = floor(i.coord*i.texels);
                float2 p = (cell+.5)/i.texels;
                float d = length(p);
                float rim = step(1-max(i.pattern.x,.95/i.texels),d);
                float4 c = i.color;
                c.a *= lerp(i.pattern.y*(.76+.24*d*d),1,rim);
                if (i.pattern.z < -3.5)
                {
                    // Four spirals converge beneath the singularity.
                    float arc = frac((atan2(p.y,p.x)*.159155+d*.76+i.pattern.w)*4);
                    float trail = step(arc,.32)*(1-d);
                    c.rgb = lerp(float3(.026,.007,.063),c.rgb,.23+trail*.62);
                    c.rgb += float3(.26,.13,.4)*step(arc,.05);
                    c.a *= .43+.56*(1-d)+trail*.2;
                }
                else
                {
                    // Facets and flecks remain fixed for the lifetime of the ice.
                    float facet = SpellGrain(floor(cell/float2(4,3)));
                    float fleck = SpellGrain(cell);
                    float glint = sin(p.x*8+p.y*11+facet*1.35);
                    c.rgb *= .59+.54*facet;
                    c.rgb += .29*step(.85,glint)+.12*step(.94,fleck);
                    float frost = IceCracks(p,d,.72/i.texels);
                    c.rgb = lerp(c.rgb,float3(.94,1,1),.72*frost);
                    c.a = lerp(c.a,i.color.a,.66*frost);
                }
                return float4(BrawlToDisplay(c.rgb+.16*rim),saturate(c.a)*(1-step(1.,d)));
            }

            float4 frag(Varyings i) : SV_Target
            {
                if (_Type==0 && (round(i.pattern.z)==-1 || round(i.pattern.z)==-4))
                    return Field(i);
                // Sprites use the same point-sampled atlas. Ribbons carry
                // their world endpoint instead of a tile index in pattern.xyz.
                float2 tile = round(i.pattern.xy);
                if (_Type==1) tile = float2(7,6);
                if (_Type==2) tile = float2(6,6);
                float2 uv = (tile+.5+i.coord*(31.5/64.))/_Cells.xy;
                float4 stamp = SAMPLE_TEXTURE2D_LOD(_Sheet,sampler_Sheet,uv,0);
                if (_Type==3 && tile.y==7)
                {
                    // Warp 001 has a blue outer edge and a yellow-white core.
                    // Keep the highlights while tinting each end of the passage.
                    float3 gate = lerp(i.color.rgb,1.,saturate(stamp.r*.85+stamp.g*.23));
                    float2 cell = (floor(i.coord*32)+.5)/32;
                    float d = dot(cell,cell);
                    float radius = .65+.06*(tile.x-3);
                    float inner = (tile.x>=3 && tile.x<=5 && d<radius*radius) ? .82 : 0;
                    float3 tunnel = float3(.025,.004,.06)+i.color.rgb*.22*d;
                    float alpha = stamp.a+inner*(1-stamp.a);
                    float3 rgb = lerp(tunnel,gate,stamp.a/max(alpha,.001));
                    return float4(BrawlToDisplay(rgb),i.color.a*alpha);
                }
                // Use ring and shield alpha as masks so the red source pigment
                // cannot hide team, hazard and reticle colours.
                float3 pigment = tile.y==6 && (tile.x==3 || tile.x==2 || tile.x==5) ? 1 : BrawlFromDisplay(stamp.rgb);
                float3 rgb = BrawlToDisplay(i.color.rgb * pigment);
                if (_Type==0 && round(i.pattern.z)==-5)
                    rgb = lerp(rgb,BrawlToDisplay(_AimFog.rgb),smoothstep(35,115,i.eyeDepth));
                return float4(rgb,i.color.a*stamp.a);
            }
            ENDHLSL
        }
    }
}
