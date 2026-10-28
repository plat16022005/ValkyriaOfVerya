
Shader "Custom/StaticUIBlur"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _BlurSize ("Blur Size", Range(0, 5)) = 1
        _Direction ("Direction", Vector) = (1, 0, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            ZTest Always
            ZWrite Off
            Cull Off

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
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            float4 _MainTex_TexelSize;
            float _BlurSize;
            float4 _Direction;

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionHCS =
                    TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 offset =
                    _MainTex_TexelSize.xy *
                    _BlurSize *
                    _Direction.xy;

                half4 color = 0;

                color += SAMPLE_TEXTURE2D(
                    _MainTex, sampler_MainTex,
                    input.uv - offset * 4) * 0.05;

                color += SAMPLE_TEXTURE2D(
                    _MainTex, sampler_MainTex,
                    input.uv - offset * 3) * 0.09;

                color += SAMPLE_TEXTURE2D(
                    _MainTex, sampler_MainTex,
                    input.uv - offset * 2) * 0.12;

                color += SAMPLE_TEXTURE2D(
                    _MainTex, sampler_MainTex,
                    input.uv - offset) * 0.15;

                color += SAMPLE_TEXTURE2D(
                    _MainTex, sampler_MainTex,
                    input.uv) * 0.18;

                color += SAMPLE_TEXTURE2D(
                    _MainTex, sampler_MainTex,
                    input.uv + offset) * 0.15;

                color += SAMPLE_TEXTURE2D(
                    _MainTex, sampler_MainTex,
                    input.uv + offset * 2) * 0.12;

                color += SAMPLE_TEXTURE2D(
                    _MainTex, sampler_MainTex,
                    input.uv + offset * 3) * 0.09;

                color += SAMPLE_TEXTURE2D(
                    _MainTex, sampler_MainTex,
                    input.uv + offset * 4) * 0.05;

                return color;
            }
            ENDHLSL
        }
    }
}
