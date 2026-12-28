Shader "SpellBrawl/Arena/Ground"
{
    Properties
    {
        _Grass ("Terrain", 2D) = "white" {}
        _Scorch ("Burned ground", 2D) = "black" {}
        _Fire ("Lava or mist", 2D) = "white" {}
        _Clock ("Time", Float) = 0
        _Radius ("Safe radius", Float) = 24
        _Map ("Map", Float) = 0
        _Horizon ("Horizon", Color) = (0.09411765, 0.18431373, 0.19607843, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ArenaColor.hlsl"

            TEXTURE2D(_Grass);
            SAMPLER(sampler_Grass);
            TEXTURE2D(_Scorch);
            SAMPLER(sampler_Scorch);
            TEXTURE2D(_Fire);
            SAMPLER(sampler_Fire);

            CBUFFER_START(UnityPerMaterial)
                float _Clock, _Radius, _Map, _MenuShade;
                float4 _Grass_TexelSize, _Fire_TexelSize, _Horizon;
            CBUFFER_END

            struct Varyings { float4 pos : SV_POSITION; float2 ground : TEXCOORD0; };

            Varyings vert(float4 vertex : POSITION)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(vertex.xyz);
                o.ground = vertex.xz * float2(1,-1);
                return o;
            }

            // Same signed distance as the simulation.
            float islands(float2 ground)
            {
                float2 p = abs(ground);
                float u = max(p.x,p.y), v = min(p.x,p.y);
                return min(length(p)-12, min(length(float2(u-19.5,v))-4.5,max(max(11-u,u-16),v-2)));
            }

            // NEAREST_MIPMAP_LINEAR keeps the painted pixels sharp up close and
            // blends two point samples at distance. Unity's Trilinear would
            // also filter the neighbouring pixels within each mip.
            float3 painting(TEXTURE2D_PARAM(tex,smp),float2 uv,float2 dx,float2 dy,float width)
            {
                float rho2 = max(dot(dx,dx),dot(dy,dy))*width*width;
                float lod = .5*log2(max(1.,rho2));
                float level = floor(lod);
                float3 base = BrawlFromDisplay(SAMPLE_TEXTURE2D_LOD(tex,smp,uv,level).rgb);
                if (lod <= 0.) return base;
                float3 next = BrawlFromDisplay(SAMPLE_TEXTURE2D_LOD(tex,smp,uv,level+1.).rgb);
                return lerp(base,next,frac(lod));
            }

            float4 frag(Varyings i) : SV_Target
            {
                float2 p = i.ground;
                float2 camera = GetCameraPositionWS().xz * float2(1,-1);
                float d = _Radius>0 ? length(p)-_Radius : 100;
                float2 dx = ddx(p), dy = ddy(p);
                float farDist = length(p-camera);
                float3 horizon = lerp(BrawlFromDisplay(_Horizon.rgb),float3(.124,.377,.435),.93);
                float3 col;
                if (_Map == 3)
                {
                    col = painting(TEXTURE2D_ARGS(_Fire,sampler_Fire),p/43+float2(_Clock*.006,0),dx/43,dy/43,_Fire_TexelSize.z);
                    col = lerp(col,float3(.346,.482,.65),smoothstep(18,42,farDist));
                    return float4(BrawlToDisplay(col),1);
                }
                if (_Map == 2)
                {
                    d = max(d,islands(p));
                    clip(-d);
                }
                if (d<=0)
                {
                    col = painting(TEXTURE2D_ARGS(_Grass,sampler_Grass),.5+p/48,dx/48,dy/48,_Grass_TexelSize.z);
                    // Broad sun patches sit under the point-sampled grass.
                    float2 field = floor(p*3.)/3.;
                    float sun = smoothstep(-.55,.59,sin(dot(field,float2(.32,.23)))+.45*cos(field.y*.73));
                    if (_Map == 0 || _Map == 2)
                    {
                        col *= _Map == 0 ? lerp(float3(.65,.65,.53),float3(1.18,.92,.44),sun)
                                         : lerp(float3(.55,.65,.72),float3(.88,.96,.8),sun);
                    }
                    else
                    {
                        col *= lerp(float3(.59,.62,.75),float3(.9,.89,.83),sun);
                    }
                    // Change the surface itself. Scorch never covers the lava,
                    // holes in the islands, safe edge, characters or spell cues.
                    float burned = SAMPLE_TEXTURE2D_LOD(_Scorch,sampler_Scorch,.5+p/48,0).r;
                    float3 cell = frac(floor(p.xyx*8.)*float3(.1031,.11369,.13787));
                    cell += dot(cell,cell.yzx+19.19);
                    float ash = floor(frac((cell.x+cell.y)*cell.z)*5.)*.25;
                    float value = dot(col,float3(.27,.62,.11));
                    float3 charred = float3(.014,.010,.015)+float3(.20,.15,.13)*value*(.48+.92*ash);
                    float3 baked = lerp(float3(.185,.068,.025),charred,smoothstep(.35,.91,burned));
                    col = lerp(col,baked,burned);
                }
                else if (_Map == 1)
                {
                    col = painting(TEXTURE2D_ARGS(_Fire,sampler_Fire),p/43,dx/43,dy/43,_Fire_TexelSize.z);
                    col = lerp(col,horizon,smoothstep(3,34,d));
                    col = lerp(col,float3(.8,.3,.22),.48*exp(-d*.37));
                }
                else
                {
                    col = painting(TEXTURE2D_ARGS(_Fire,sampler_Fire),.5+p/20,dx/20,dy/20,_Fire_TexelSize.z);
                    col *= float3(.82,.58,.54);
                    col = lerp(col,float3(.07,.043,.088),smoothstep(.25,5.5,d)*.83);
                    col = lerp(col,horizon,smoothstep(1.5,23,d));
                }
                if (d<=0) col = lerp(col,horizon,.39*smoothstep(14,48,farDist));
                if (abs(d)<2.5)
                {
                    if (_Map == 1)
                    {
                        col += float3(.9,.06,.02)*exp(-abs(d)*3);
                        col = lerp(col,float3(1,.43,.28),1-smoothstep(.085,.15,abs(d)));
                    }
                    else
                    {
                        col += float3(.85,.16,.01)*exp(-abs(d)*3.35);
                        col = lerp(col,float3(1,.92,.48),1-smoothstep(.065,.14,abs(d)));
                        col = lerp(col,float3(1,.69,.2),.75*(1-smoothstep(.017,.048,abs(d+.29))));
                    }
                }
                return float4(ArenaDisplay(col,i.pos,_MenuShade),1);
            }
            ENDHLSL
        }
    }
}
