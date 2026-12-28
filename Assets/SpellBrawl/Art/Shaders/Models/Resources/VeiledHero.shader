Shader "SpellBrawl/VeiledHero"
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
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+7" }
        HLSLINCLUDE
        #define VEILED_HERO
        #include "HeroSurface.hlsl"
        ENDHLSL

        // Write the nearest surface first. Folds, hair and overlapping limbs
        // then contribute the same opacity as a single layer of cloth.
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            ColorMask 0
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment depthOnly
            half4 depthOnly(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            ZWrite Off
            ZTest Equal
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
    }
}
