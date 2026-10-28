Shader "Valkyria/VFX/ParticleAlwaysOnTop"
{
    Properties
    {
        [Header(Base Texture)]
        _BaseMap ("Texture (Alpha / Grayscale)", 2D) = "white" {}

        [Header(Color and Emission)]
        [HDR] _BaseColor ("Color Tint (HDR)", Color) = (1.0, 1.0, 1.0, 1.0)
        _EmissionMultiplier ("Cường Độ Phát Sáng (Emission Multiplier)", Range(1.0, 5.0)) = 1.5

        [Header(Depth and Blend Options)]
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest (Always = 8 để không bị che bởi Model 3D)", Float) = 8
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend (5 = SrcAlpha, 1 = One)", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend (10 = OneMinusSrcAlpha, 1 = One)", Float) = 10
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+500"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "ParticleAlwaysOnTopForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            ZTest [_ZTest]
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

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float _EmissionMultiplier;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.color = input.color * _BaseColor;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half4 texColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half4 finalColor = texColor * input.color;
                finalColor.rgb *= _EmissionMultiplier;
                return finalColor;
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
