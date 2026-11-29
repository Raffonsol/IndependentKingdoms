Shader "IndependentKingdoms/WaterSurface"
{
    Properties
    {
        [PerRendererData] _MainTex ("Water Tile", 2D) = "white" {}
        _WaterEffectMainTex ("Moving Water Pattern", 2D) = "white" {}
        _WaterEffectSpumeTex ("Stationary Water Overlay", 2D) = "black" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _PatternWorldSize ("Pattern World Size", Vector) = (32, 26, 0, 0)
        _VerticalScrollSpeed ("Vertical Scroll Speed", Float) = 0.2
        _MainLayerOpacity ("Main Layer Opacity", Range(0, 1)) = 1
        _SpumeLayerOpacity ("Spume Layer Opacity", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "CanUseSpriteAtlas" = "True"
        }

        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex WaterVertex
            #pragma fragment WaterFragment
            #pragma multi_compile_instancing
            #pragma multi_compile _ SKINNED_SPRITE

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_WaterEffectMainTex);
            SAMPLER(sampler_WaterEffectMainTex);
            TEXTURE2D(_WaterEffectSpumeTex);
            SAMPLER(sampler_WaterEffectSpumeTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _PatternWorldSize;
                float _VerticalScrollSpeed;
                float _MainLayerOpacity;
                float _SpumeLayerOpacity;
            CBUFFER_END

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 worldPosition : TEXCOORD1;
                half4 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings WaterVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.worldPosition = TransformObjectToWorld(input.positionOS).xy;
                output.uv = input.uv;
                output.color = input.color * _Color * unity_SpriteColor;
                return output;
            }

            half4 WaterFragment(Varyings input) : SV_Target
            {
                half4 source = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                half4 baseColor = source * input.color;

                float2 patternUv = input.worldPosition / _PatternWorldSize.xy;
                float2 movingPatternUv = patternUv;
                movingPatternUv.y +=
                    _Time.y * _VerticalScrollSpeed / _PatternWorldSize.y;

                half3 movingWater = SAMPLE_TEXTURE2D(
                    _WaterEffectMainTex,
                    sampler_WaterEffectMainTex,
                    movingPatternUv).rgb;
                half4 spume = SAMPLE_TEXTURE2D(
                    _WaterEffectSpumeTex,
                    sampler_WaterEffectSpumeTex,
                    patternUv);

                half3 waterColor = lerp(
                    baseColor.rgb,
                    movingWater,
                    _MainLayerOpacity);
                waterColor = lerp(
                    waterColor,
                    spume.rgb,
                    saturate(spume.a * _SpumeLayerOpacity));

                // Water art is blue while its shoreline pixels are cream-colored.
                half waterMask = smoothstep(0.06, 0.22, source.b - source.r) * source.a;
                return half4(lerp(baseColor.rgb, waterColor, waterMask), baseColor.a);
            }
            ENDHLSL
        }
    }
}
