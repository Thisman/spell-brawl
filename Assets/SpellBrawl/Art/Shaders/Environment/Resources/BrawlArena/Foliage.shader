Shader "SpellBrawl/Arena/Foliage"
{
    Properties
    {
        _Sheet ("Super Pixel Effects", 2D) = "white" {}
        _Scorch ("Burned ground", 2D) = "black" {}
        _Dest ("Destination", Float) = 0
        _Depth ("Write depth", Float) = 1
        _Clock ("Time", Float) = 0
        _Radius ("Safe radius", Float) = 24
        _Type ("Foliage type", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Off
            Blend SrcAlpha [_Dest]
            ZWrite [_Depth]
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ArenaColor.hlsl"

            TEXTURE2D(_Sheet);
            SAMPLER(sampler_Sheet);
            TEXTURE2D(_Scorch);
            SAMPLER(sampler_Scorch);

            CBUFFER_START(UnityPerMaterial)
                float _Dest, _Depth, _Radius, _Clock, _Type, _MenuShade;
            CBUFFER_END

            struct Varyings
            {
                float4 pos : SV_POSITION;
                float4 color : TEXCOORD0;
                float2 uv : TEXCOORD1;
            };
            Varyings vert(float4 vertex:POSITION, float4 color:COLOR, float2 uv:TEXCOORD0)
            {
                Varyings o;
                o.color = color;
                o.uv = uv;
                if (_Type<1.5)
                {
                    float2 at = .5+vertex.xz*float2(1,-1)/48;
                    float burned = SAMPLE_TEXTURE2D_LOD(_Scorch,sampler_Scorch,at,0).r;
                    float2 world = TransformObjectToWorld(vertex.xyz).xz;
                    o.color.a = burned>.28 || (_MenuShade>0 && dot(world,world)<1.25) ? 0 : 1;
                }
                if (_Type==0)
                {
                    float h = _Radius-length(vertex.xz);
                    vertex.y = vertex.y*smoothstep(.04,.4,h)-.1*(1-smoothstep(0,.08,h));
                    o.pos = TransformObjectToHClip(vertex.xyz);
                    return o;
                }
                float size;
                if (_Type==1)
                {
                    float depth = -TransformWorldToView(TransformObjectToWorld(vertex.xyz)).z;
                    size = clamp(GetScaledScreenParams().y*.42/max(.01,depth),2,60);
                    if (length(vertex.xz)>_Radius-.17) size=0;
                }
                else
                {
                    float angle = vertex.x+_Clock*.015;
                    float f = frac(vertex.y+_Clock*(.2+.22*vertex.z));
                    float r = _Radius+.08+vertex.z*vertex.z*4;
                    vertex = float4(cos(angle)*r+.24*sin(_Clock+angle),f*(1+vertex.z*3),
                                    -sin(angle)*r-.22*cos(_Clock+angle),1);
                    o.color = float4(1,.77,.35,sin(f*3.1416));
                    size = clamp(135/max(1.,-TransformWorldToView(TransformObjectToWorld(vertex.xyz)).z),2,17);
                }
                o.pos = TransformObjectToHClip(vertex.xyz);
                o.pos.xy += (uv*2-1)*size*o.pos.w/GetScaledScreenParams().xy;
                return o;
            }

            float4 frag(Varyings i) : SV_Target
            {
                if (_Type==2)
                {
                    float2 uv = (float2(.5,6.5)+(i.uv-.5)*(63./64.))/float2(8,26);
                    return SAMPLE_TEXTURE2D(_Sheet,sampler_Sheet,uv)*i.color;
                }
                clip(i.color.a-.5);
                float3 col = i.color.rgb;
                if (_Type==1)
                {
                    float2 p = floor(float2(i.uv.x,1-i.uv.y)*5)-float2(2,1);
                    float d = abs(p.x)+abs(p.y);
                    if (d<.5) col = float3(.95,.33,.06);
                    else if (d>=1.5)
                    {
                        if (p.x==0 && p.y>1) col = float3(.14,.28,.08);
                        else if (abs(p.x)==1 && p.y==2) col = float3(.38,.52,.11);
                        else discard;
                    }
                }
                col *= _Type==1 ? float3(.72,.64,.65) : float3(.56,.57,.45);
                return float4(ArenaDisplay(col,i.pos,_MenuShade),1);
            }
            ENDHLSL
        }
    }
}
