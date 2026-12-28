Shader "SpellBrawl/Arena/Ground"
{
    Properties
    {
        _Grass ("Terrain", 2D) = "white" {}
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
            TEXTURE2D(_Fire);
            SAMPLER(sampler_Fire);

            CBUFFER_START(UnityPerMaterial)
                float _Clock, _Radius, _Map;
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

            // Same signed distance as the simulation and the meteor scorch decal.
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
                float3 horizon = BrawlFromDisplay(_Horizon.rgb);
                float3 col;
                if (_Map == 3)
                {
                    col = painting(TEXTURE2D_ARGS(_Fire,sampler_Fire),p/43+float2(_Clock*.006,0),dx/43,dy/43,_Fire_TexelSize.z);
                    col = lerp(col,horizon,smoothstep(20,70,farDist));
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
                    float sun = .5+.5*sin(dot(p,float2(.29,.176))+_Clock*.11);
                    col *= lerp(float3(.91,.93,1.08),float3(1.11,1.03,.96),sun);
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
                    float glow = .5+.5*sin(dot(p,float2(.73,.41))-_Clock*1.6);
                    col *= lerp(float3(.94,.88,.94),float3(1.11,1.05,1),glow);
                    float depth = min(length(p),farDist+max(0.,29-length(camera)));
                    col = lerp(col,horizon,smoothstep(24,58,depth));
                }
                if (abs(d)<2.5)
                {
                    if (_Map == 1)
                    {
                        col += float3(.9,.06,.02)*exp(-abs(d)*3);
                        col = lerp(col,float3(1,.43,.28),1-smoothstep(.085,.15,abs(d)));
                    }
                    else
                    {
                        float wave = sin(p.x*2+_Clock*2)*cos(p.y*2.7-_Clock*1.5);
                        col += float3(1,.22,.02)*exp(-abs(d)*(3.1+wave));
                        col = lerp(col,float3(1,.92,.48),1-smoothstep(.065,.14,abs(d)));
                        col = lerp(col,float3(1,.69,.2),.75*(1-smoothstep(.017,.048,abs(d+.29))));
                    }
                }
                return float4(BrawlToDisplay(col),1);
            }
            ENDHLSL
        }
    }
}
