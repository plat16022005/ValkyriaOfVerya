Shader "Valkyria/VFX/TackleRushCone"
{
    Properties
    {
        [Header(Texture and Mask)]
        _MainTex ("Tunnel Texture (Grayscale / Mask)", 2D) = "white" {}

        [Header(Color and Emission)]
        [HDR] _BaseColor ("Aura Base Color", Color) = (0.15, 0.7, 1.2, 1.0)
        [HDR] _CoreColor ("Core Bright Color", Color) = (2.0, 2.0, 2.0, 1.0)
        _EmissionBoost ("Emission Boost", Range(0.5, 5.0)) = 2.0

        [Header(Dynamics and Twirl)]
        _Speed ("UV Scroll Speed (Tốc Độ Cuộn Gió)", Float) = 18.0
        _NoiseDensity ("Noise Density (Mật Độ Vệt Gió)", Float) = 24.0
        _TwirlStrength ("Twirl Strength (Xoắn Ốc)", Float) = 0.0

        [Header(Falloff and Shape)]
        _FresnelPower ("Fresnel Rim Power (Độ Sáng Viền)", Range(0.0, 8.0)) = 2.2
        _TipSharpness ("Tip Sharpness (Độ Vuốt Mũi Côn)", Range(0.5, 8.0)) = 1.0
        _ThrustProgress ("Thrust Progress (0-1)", Range(0.0, 1.0)) = 1.0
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
            Name "RushForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend One One // Additive Blending (Nền đen trong suốt, sáng cộng dồn)
            ZWrite Off
            Cull Off      // Nhìn thấy cả mặt trong và mặt ngoài của ống nón

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 origUV : TEXCOORD1;
                float3 normalWS : TEXCOORD3;
                float3 viewDirWS : TEXCOORD4;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _BaseColor;
                float4 _CoreColor;
                float _EmissionBoost;
                float _Speed;
                float _NoiseDensity;
                float _TwirlStrength;
                float _FresnelPower;
                float _TipSharpness;
                float _ThrustProgress;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.normalWS = normInputs.normalWS;
                output.viewDirWS = GetWorldSpaceNormalizeViewDir(posInputs.positionWS);
                output.origUV = input.uv;

                // Cuộn UV theo trục dọc và xoắn nhẹ quanh trục ngang
                float scrollOffset = _Time.y * _Speed;
                float twirlOffset = input.uv.y * _TwirlStrength;
                
                output.uv.x = (input.uv.x * _NoiseDensity + twirlOffset);
                output.uv.y = (input.uv.y * _MainTex_ST.y - scrollOffset);
                output.color = input.color;

                return output;
            }

            float4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                // 1. Lấy mẫu Texture (nếu có texture)
                float4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                
                // 2. Tạo vệt sọc xé gió mô phỏng (Procedural Streaks) kết hợp texture
                float streak = sin(input.uv.x * 6.2831853) * 0.5 + 0.5;
                streak = pow(saturate(streak), 1.8);
                float mask = tex.r * (0.35 + 0.65 * streak);

                // 3. Hiệu ứng Fresnel phát quang ở mép viền ống
                float3 normalWS = normalize(input.normalWS);
                float3 viewDirWS = normalize(input.viewDirWS);
                float NdotV = saturate(abs(dot(normalWS, viewDirWS)));
                float fresnel = (_FresnelPower > 0.05) ? pow(1.0 - NdotV, _FresnelPower) : 1.0;

                // 4. Fade đầu nhọn và đuôi ống (Tip Falloff)
                float tipFade = pow(saturate(input.origUV.y), _TipSharpness);
                float progressFade = saturate((_ThrustProgress - input.origUV.y) * 8.0);

                // 5. Tính toán Alpha và Màu sắc cuối
                float finalAlpha = mask * fresnel * tipFade * progressFade * input.color.a;
                float4 auraCol = lerp(_BaseColor, _CoreColor, saturate(fresnel * mask * 1.5));
                float3 finalRgb = auraCol.rgb * finalAlpha * _EmissionBoost;

                return float4(finalRgb, finalAlpha);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
