Shader "Valkyria/VFX/UniversalSlashTrail"
{
    Properties
    {
        [Header(Texture and Mask)]
        _MainTex ("Slash Texture (Grayscale Mask)", 2D) = "white" {}

        [Header(Color and Emission)]
        [HDR] _BaseColor ("Aura Glow Color (Màu Vỏ Tỏa Sáng)", Color) = (0.2, 0.8, 1.0, 1.0)
        [HDR] _CoreColor ("Blade Core Color (Màu Lõi Bén)", Color) = (1.5, 1.5, 1.5, 1.0)
        _CoreSharpness ("Độ Sắc Lõi Kiếm (Core Sharpness)", Range(0.5, 8.0)) = 2.5
        _EmissionBoost ("Cường Độ Phát Sáng (Emission Boost)", Range(0.5, 5.0)) = 1.5

        [Header(Fading and Falloff)]
        _TailFadePower ("Độ Vuốt Mờ Đuôi (Tail Falloff)", Range(0.5, 4.0)) = 1.2
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+100"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "SlashForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend One One // Additive Blending (Nền đen biến mất 100%, phát sáng cộng dồn)
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _BaseColor;
                float4 _CoreColor;
                float _CoreSharpness;
                float _EmissionBoost;
                float _TailFadePower;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                output.color = input.color;
                return output;
            }

            float4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                // Sample Texture Mask (Grayscale)
                float4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);

                // input.uv.y: V = 1 là mép mũi kiếm (Lõi bén nhất), V = 0 là gốc kiếm
                float coreMask = pow(saturate(input.uv.y), _CoreSharpness);
                float4 bladeColor = lerp(_BaseColor, _CoreColor, coreMask);

                // input.uv.x: U = 0 là đuôi cũ, U = 1 là đầu nhát chém mới
                float tailFade = pow(saturate(input.uv.x), _TailFadePower);

                // input.color.a được truyền từ UniversalWeaponSlashTrail (độ tuổi của đoạn chém)
                float finalAlpha = tex.r * input.color.a * tailFade;

                // Tính toán màu cuối kết hợp độ sáng Bloom
                float3 finalRgb = bladeColor.rgb * finalAlpha * _EmissionBoost;

                return float4(finalRgb, finalAlpha);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
