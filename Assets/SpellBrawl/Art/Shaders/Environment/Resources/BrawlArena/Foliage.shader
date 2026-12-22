Shader "SpellBrawl/Arena/Foliage"
{
    Properties
    {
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

            CBUFFER_START(UnityPerMaterial)
                float _Dest, _Depth, _Radius, _Clock, _Type;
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
                    size = clamp(72/max(1.,-TransformWorldToView(TransformObjectToWorld(vertex.xyz)).z),1,12);
                }
                o.pos = TransformObjectToHClip(vertex.xyz);
                o.pos.xy += (uv*2-1)*size*o.pos.w/GetScaledScreenParams().xy;
                return o;
            }

            float4 frag(Varyings i) : SV_Target
            {
                if (_Type==2)
                {
                    float2 d = abs(i.uv-.5);
                    clip(.43-max(d.x,d.y));
                    return i.color;
                }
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
                return float4(BrawlToDisplay(col),1);
            }
            ENDHLSL
        }
    }
}
