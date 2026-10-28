Shader "UI/FrostedGlassPanel"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint Color & Tint Alpha", Color) = (0.1, 0.12, 0.18, 0.7)

        [Header(Frosted Glass Blur)]
        _BlurRadius ("Blur Radius", Range(0.0, 25.0)) = 6.0
        _GlassDarken ("Brightness Adjust", Range(-0.5, 0.5)) = 0.0
        _FrostNoise ("Frosted Surface Grain", Range(0.0, 0.15)) = 0.02

        [Header(Border and Edge Glow)]
        _EdgeGlowColor ("Edge Highlight Color", Color) = (1.0, 1.0, 1.0, 0.25)
        _EdgeGlowThickness ("Edge Thickness", Range(0.0, 0.5)) = 0.02

        [Header(UI Stencil and Masking)]
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255

        _ColorMask ("Color Mask", Float) = 15

        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "UIFrostedGlass"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float4 color        : COLOR;
                float2 uv           : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                float4 color        : COLOR;
                float2 uv           : TEXCOORD0;
                float4 screenPos    : TEXCOORD1;
                float4 worldPos     : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float4 _TextureSampleAdd;
                float4 _ClipRect;
                float4 _MainTex_ST;
                float4 _EdgeGlowColor;
                float _BlurRadius;
                float _GlassDarken;
                float _FrostNoise;
                float _EdgeGlowThickness;
            CBUFFER_END

            inline float UnityGet2DClipping(float2 position, float4 clipRect)
            {
                float2 inside = step(clipRect.xy, position) * step(position.xy, clipRect.zw);
                return inside.x * inside.y;
            }

            inline float SimpleNoise(float2 uv)
            {
                return frac(sin(dot(uv, float2(12.9898, 78.233))) * 43758.5453);
            }

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = vertexInput.positionCS;
                output.screenPos = ComputeScreenPos(output.positionCS);
                output.color = input.color;
                output.uv = input.uv;
                output.worldPos = input.positionOS;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 screenUV = input.screenPos.xy / max(input.screenPos.w, 0.00001);

                // Multi-tap Gaussian-disk background blur
                float2 texel = _CameraOpaqueTexture_TexelSize.xy * _BlurRadius;
                
                half3 sceneCol = SampleSceneColor(screenUV) * 0.16;

                // Ring 1 (Radius 0.35)
                float2 r1 = texel * 0.35;
                sceneCol += SampleSceneColor(screenUV + float2(-r1.x, 0.0)) * 0.08;
                sceneCol += SampleSceneColor(screenUV + float2( r1.x, 0.0)) * 0.08;
                sceneCol += SampleSceneColor(screenUV + float2(0.0, -r1.y)) * 0.08;
                sceneCol += SampleSceneColor(screenUV + float2(0.0,  r1.y)) * 0.08;

                // Ring 2 (Radius 0.70)
                float2 r2 = texel * 0.70;
                sceneCol += SampleSceneColor(screenUV + float2(-r2.x, -r2.y)) * 0.06;
                sceneCol += SampleSceneColor(screenUV + float2( r2.x, -r2.y)) * 0.06;
                sceneCol += SampleSceneColor(screenUV + float2(-r2.x,  r2.y)) * 0.06;
                sceneCol += SampleSceneColor(screenUV + float2( r2.x,  r2.y)) * 0.06;

                // Ring 3 (Radius 1.0)
                float2 r3 = texel * 1.0;
                float2 diag = r3 * 0.7071;
                sceneCol += SampleSceneColor(screenUV + float2(-r3.x, 0.0)) * 0.035;
                sceneCol += SampleSceneColor(screenUV + float2( r3.x, 0.0)) * 0.035;
                sceneCol += SampleSceneColor(screenUV + float2(0.0, -r3.y)) * 0.035;
                sceneCol += SampleSceneColor(screenUV + float2(0.0,  r3.y)) * 0.035;
                sceneCol += SampleSceneColor(screenUV + float2(-diag.x, -diag.y)) * 0.035;
                sceneCol += SampleSceneColor(screenUV + float2( diag.x, -diag.y)) * 0.035;
                sceneCol += SampleSceneColor(screenUV + float2(-diag.x,  diag.y)) * 0.035;
                sceneCol += SampleSceneColor(screenUV + float2( diag.x,  diag.y)) * 0.035;

                // Blend blurred background with Tint Color
                half3 blended = lerp(sceneCol, _Color.rgb, _Color.a);
                blended += _GlassDarken;

                // Subtle frosted surface noise
                if (_FrostNoise > 0.001)
                {
                    float noise = (SimpleNoise(input.uv * 150.0) - 0.5) * _FrostNoise;
                    blended += noise;
                }

                // Elegant edge highlight / border glow
                if (_EdgeGlowThickness > 0.001)
                {
                    float2 edgeDist = min(input.uv, 1.0 - input.uv);
                    float minEdge = min(edgeDist.x, edgeDist.y);
                    float edgeFactor = 1.0 - smoothstep(0.0, _EdgeGlowThickness, minEdge);
                    blended += _EdgeGlowColor.rgb * (_EdgeGlowColor.a * edgeFactor);
                }

                // Sprite texture (supports 9-slice rounded corners)
                half4 spriteCol = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) + _TextureSampleAdd;
                
                half4 finalColor;
                finalColor.rgb = blended * input.color.rgb * spriteCol.rgb;
                finalColor.a = input.color.a * spriteCol.a;

                #ifdef UNITY_UI_CLIP_RECT
                finalColor.a *= UnityGet2DClipping(input.worldPos.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(finalColor.a - 0.001);
                #endif

                return finalColor;
            }
            ENDHLSL
        }
    }
}
