Shader "RoyalRush/CandleFlameGlow"
{
    Properties
    {
        _MainTex ("Flame Texture (Alpha Mask)", 2D) = "white" {}
        [HDR] _ColorInner ("Inner Flame Color", Color) = (2.5, 1.35, 0.25, 1)
        [HDR] _ColorOuter ("Outer Flame Color", Color) = (1.4, 0.25, 0.02, 1)
        _GlowIntensity ("Glow Intensity", Range(1, 8)) = 3.2
        _FlickerSpeed ("Flicker Speed", Float) = 15.0
        _FlickerStrength ("Flicker Strength", Range(0, 0.1)) = 0.05
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderPipeline" = "UniversalPipeline"
        }

        ZWrite Off
        Blend One One
        Cull Off

        Pass
        {
            Name "FlameGlow"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _ColorInner;
                half4 _ColorOuter;
                half _GlowIntensity;
                half _FlickerSpeed;
                half _FlickerStrength;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                float flicker = sin(_Time.y * _FlickerSpeed) * input.uv.y * _FlickerStrength;
                input.positionOS.x += flicker;
                input.positionOS.y += flicker * 0.5;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half4 mask = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                half4 flameColor = lerp(_ColorInner, _ColorOuter, input.uv.y);
                return mask * flameColor * _GlowIntensity;
            }
            ENDHLSL
        }
    }
}
