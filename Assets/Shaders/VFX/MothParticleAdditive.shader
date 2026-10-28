Shader "Valkyria/VFX/MothParticleAdditive"
{
    Properties
    {
        [Header(Base Texture)]
        _MainTex ("Moth Texture (RGB on Black)", 2D) = "white" {}

        [Header(Color and Emission)]
        [HDR] _TintColor ("Màu Sắc Phát Sáng (Tint Color)", Color) = (1.0, 1.0, 1.0, 1.0)
        _EmissionBoost ("Cường Độ Hào Quang (Emission Multiplier)", Range(0.5, 10.0)) = 2.0

        [Header(Wing Flap Animation)]
        _FlapSpeed ("Tốc Độ Đập Cánh (Flap Speed)", Float) = 0.0
        _FlapIntensity ("Biên Độ Đập Cánh (Flap Intensity)", Range(0.0, 0.5)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+100"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "MothAdditiveForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend One One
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
                float4 _TintColor;
                float _EmissionBoost;
                float _FlapSpeed;
                float _FlapIntensity;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 pos = input.positionOS.xyz;

                // Subtle wing flapping animation if enabled
                if (_FlapIntensity > 0.001)
                {
                    float distFromCenter = abs(input.uv.x - 0.5) * 2.0;
                    float flapCycle = sin(_Time.y * _FlapSpeed) * _FlapIntensity;
                    pos.z += flapCycle * distFromCenter;
                }

                output.positionCS = TransformObjectToHClip(pos);
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                output.color = input.color;
                return output;
            }

            float4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                float2 uv = input.uv;

                // Subtle UV flap distortion if flap speed > 0
                if (_FlapSpeed > 0.001 && _FlapIntensity > 0.001)
                {
                    float distCenter = abs(uv.x - 0.5);
                    float wave = sin(_Time.y * _FlapSpeed) * _FlapIntensity * 0.1;
                    uv.x += wave * distCenter;
                }

                float4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);

                // Additive color composition: Texture * Tint * VertexColor (Particle life) * Boost
                float3 finalColor = tex.rgb * _TintColor.rgb * input.color.rgb * input.color.a * _EmissionBoost;

                return float4(finalColor, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
