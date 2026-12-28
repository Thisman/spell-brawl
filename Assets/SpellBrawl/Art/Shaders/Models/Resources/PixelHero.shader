Shader "SpellBrawl/PixelHero"
{
    Properties
    {
        _MainTex ("Paint", 2D) = "white" {}
        _Height ("Bind height in metres", Float) = 2.4
        _PixelHeight ("Target height in pixels", Range(48,192)) = 120
        _Stage ("Arena, daylight or wardrobe", Float) = 0
        _StatusGlow ("Shield, reflection, freeze", Vector) = (0,0,0,0)
        _Rage ("Rage", Float) = 0
        _Opacity ("Visibility", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "HeroSurface.hlsl"
            ENDHLSL
        }
    }
}
