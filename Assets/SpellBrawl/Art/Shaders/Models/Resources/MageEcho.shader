Shader "SpellBrawl/MageEcho"
{
    Properties
    {
        _Fabric ("Fabric swatches", 2D) = "white" {}
        _Dyes ("Linear palette", 2D) = "white" {}
        _Row ("Palette row", Float) = 0
        _Stage ("Stage", Float) = 0
        _Brightness ("Brightness", Float) = 1
        _Opacity ("Opacity", Float) = 0
        _Eyes ("Eyes part", Float) = -1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+5" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "MageColor.hlsl"
            TEXTURE2D(_Fabric);
            SAMPLER(sampler_Fabric);
            TEXTURE2D(_Dyes);
            SAMPLER(sampler_Dyes);

            CBUFFER_START(UnityPerMaterial)
                float _Row, _Stage, _Brightness, _Opacity;
                float _Eyes;
                float4x4 _Pose[10];
            CBUFFER_END

            struct Varyings
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 color : TEXCOORD1;
                float3 edgeDepthEyes : TEXCOORD2;
            };

            Varyings vert(float4 vertex : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0, float2 pigment : TEXCOORD1)
            {
                float4x4 part = _Pose[(int)round(pigment.y)];
                float3 world = mul(part, vertex).xyz;
                float3 n = normalize(mul((float3x3)part, normal));
                float3 view = normalize(GetCameraPositionWS() - world);
                float edge = 1 - saturate(abs(dot(n, view)));
                // Only the front-facing portion of the trail shows red eyes.
                float eyes = pigment.y == _Eyes ? saturate(3 * dot(view, part._m02_m12_m22)) : 0;
                float sun = saturate(dot(n, normalize(float3(-10,17,-7))));
                Varyings o;
                o.pos = TransformWorldToHClip(world);
                o.uv = uv;
                o.color = SAMPLE_TEXTURE2D_LOD(_Dyes, sampler_Dyes, float2(pigment.x, _Row), 0).rgb;
                o.color *= .62 + .5 * sun;
                o.edgeDepthEyes = float3(edge * edge, o.pos.w, eyes);
                return o;
            }

            float4 frag(Varyings i) : SV_Target
            {
                float3 color = i.color * SAMPLE_TEXTURE2D(_Fabric, sampler_Fabric, i.uv).rgb * (255.0 / 154.0);
                float edge = i.edgeDepthEyes.x, eyes = i.edgeDepthEyes.z;
                color += float3(.21,.32,.38) * edge;
                color = MageEyes(color, eyes);
                return float4(MageColor(color * _Brightness, _Stage, i.edgeDepthEyes.y), _Opacity * (.78 + .62 * edge));
            }
            ENDHLSL
        }
    }
}
