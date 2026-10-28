Shader "Valkyria/VFX/IceCrystalSpike"
{
    Properties
    {
        [Header(Blend and Depth)]
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5 // SrcAlpha
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 10 // OneMinusSrcAlpha (1 for Additive)
        [Enum(Off, 0, On, 1)] _ZWrite ("ZWrite", Float) = 1 // On for solid crystal occlusion
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0 // Off (Double-sided)

        [Header(Ice Colors and Emission)]
        [HDR] _BaseColor ("Base Ice Color (Thân Băng Lam)", Color) = (0.2, 0.72, 1.1, 0.75)
        [HDR] _CoreColor ("Core Deep Color (Lõi Băng Đậm)", Color) = (0.05, 0.35, 0.7, 0.95)
        [HDR] _RimColor ("Facet Edge Glow (Viền Giác Cắt Rực Sáng)", Color) = (1.8, 2.4, 3.0, 1.0)
        [HDR] _TipColor ("Needle Tip Glow (Mũi Băng Nhọn Phát Quang)", Color) = (2.2, 2.7, 3.2, 1.0)
        _EmissionBoost ("Emission Boost (Cường Độ Phát Quang)", Range(0.5, 4.0)) = 1.6

        [Header(Crystal Shading and Falloff)]
        _FresnelPower ("Fresnel Rim Sharpness (Độ Sắc Viền)", Range(0.5, 8.0)) = 2.6
        _TipGlowPower ("Tip Glow Power (Độ Gom Sáng Mũi Kim)", Range(0.5, 6.0)) = 2.2
        _ThrustProgress ("Thrust Progress (Độ Trồi / Dissolve)", Range(0.0, 1.0)) = 1.0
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
            Name "IceCrystalForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull [_Cull]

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
                float3 normalWS : TEXCOORD1;
                float3 viewDirWS : TEXCOORD2;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _CoreColor;
                float4 _RimColor;
                float4 _TipColor;
                float _EmissionBoost;
                float _FresnelPower;
                float _TipGlowPower;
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
                output.uv = input.uv;
                output.color = input.color;

                return output;
            }

            float4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                // 1. Dissolve / Trồi đất theo UV Y
                float dissolve = saturate((_ThrustProgress - input.uv.y) * 12.0);
                clip(dissolve - 0.001);

                // 2. Phản chiếu viền tinh thể (Fresnel on Facet Normals)
                float3 normalWS = normalize(input.normalWS);
                float3 viewDirWS = normalize(input.viewDirWS);
                float NdotV = saturate(abs(dot(normalWS, viewDirWS)));
                float fresnel = pow(1.0 - NdotV, _FresnelPower);

                // 3. Độ phát sáng ở mũi nhọn kim (Tip Glow)
                float tipGlow = pow(saturate(input.uv.y), _TipGlowPower);

                // 4. Pha trộn màu lõi và màu thân băng
                float3 col = lerp(_CoreColor.rgb, _BaseColor.rgb, NdotV);
                // Viền giác cắt phát quang rực rỡ
                col = lerp(col, _RimColor.rgb, fresnel * 0.85);
                // Đỉnh kim chói sáng cực quang
                col += _TipColor.rgb * tipGlow * 1.5;
                col *= _EmissionBoost;

                // 5. Alpha tính toán (Trong suốt pha lê nhưng rõ khối)
                float alpha = lerp(_CoreColor.a, _BaseColor.a, NdotV);
                alpha = max(alpha, fresnel);
                alpha = saturate(alpha * input.color.a * dissolve);

                return float4(col, alpha);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
