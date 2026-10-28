Shader "UI/UltimateEnergyBorder"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        [Header(Ultimate Shader Effects)]
        _EffectMode ("Effect Mode (0=Off, 1=Ready, 2=Queued)", Float) = 0
        _GlowIntensity ("Glow Intensity", Float) = 1.8
        _RotationSpeed ("Rotation Speed", Float) = 3.5
        _SweepSpeed ("Sweep Speed", Float) = 6.0
        _SwirlDensity ("Swirl Density", Float) = 4.0
        _FlashIntensity ("Flash Intensity", Float) = 0.0
        _CoreColor ("Core Golden Color", Color) = (1.0, 0.92, 0.25, 1.0)
        _FlameColor ("Flame Amber Color", Color) = (1.0, 0.38, 0.02, 1.0)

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
            Name "Default"
        CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float4 _MainTex_ST;

            float _EffectMode;
            float _GlowIntensity;
            float _RotationSpeed;
            float _SweepSpeed;
            float _SwirlDensity;
            float _FlashIntensity;
            fixed4 _CoreColor;
            fixed4 _FlameColor;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                OUT.color = v.color * _Color;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                half4 texColor = (tex2D(_MainTex, IN.texcoord) + _TextureSampleAdd) * IN.color;

                if (texColor.a < 0.005)
                {
                    discard;
                }

                // Tính tọa độ cực (polar coordinates) từ tâm UV (0.5, 0.5)
                float2 centerOffset = IN.texcoord - float2(0.5, 0.5);
                float radius = length(centerOffset);
                float angle = atan2(centerOffset.y, centerOffset.x); // [-PI, PI]
                float normAngle = (angle / 6.2831853) + 0.5; // [0, 1]

                half ringLum = max(texColor.r, max(texColor.g, texColor.b));

                if (_EffectMode > 1.5)
                {
                    // ══════════════════════════════════════════════════════════
                    // MODE 2: QUEUED / ARMED (Người chơi đã nhấn Tuyệt Kỹ)
                    // Vòng xoáy Lửa Vàng Kim cuộn trào & Tia quét sạc điện năng lượng
                    // ══════════════════════════════════════════════════════════

                    // 1. Sóng xoáy cuộn trào theo góc và bán kính
                    float swirl = angle + sin(radius * 16.0 - _Time.y * _RotationSpeed * 2.0) * 0.45;
                    float wave1 = sin(swirl * _SwirlDensity - _Time.y * _RotationSpeed * 3.5);
                    float wave2 = cos(swirl * (_SwirlDensity * 1.5) + _Time.y * _RotationSpeed * 2.0);
                    float flameMix = saturate((wave1 + wave2) * 0.5 + 0.5);

                    half3 flameGlow = lerp(_CoreColor.rgb, _FlameColor.rgb, flameMix);

                    // 2. Tia quét radar điện cao áp (Charging Power Sweep Beams)
                    float beamAngle = angle - _Time.y * _SweepSpeed;
                    float sweep1 = pow(max(0.0, cos(beamAngle)), 7.0) * 1.8;
                    float sweep2 = pow(max(0.0, cos(beamAngle + 3.14159)), 11.0) * 1.0;
                    half3 chargingLight = half3(sweep1 + sweep2, (sweep1 + sweep2) * 0.9, (sweep1 + sweep2) * 0.45);

                    // 3. Tổng hợp ánh hào quang Vàng Kim nguyên chất (không bị ám sắc xanh của sprite)
                    half3 energizedColor = (flameGlow * _GlowIntensity) + chargingLight;
                    texColor.rgb = energizedColor * (0.45 + 0.9 * ringLum);

                    // 4. Chớp trắng tức thì nếu vừa click (Flash)
                    if (_FlashIntensity > 0.01)
                    {
                        texColor.rgb = lerp(texColor.rgb, half3(2.5, 2.5, 2.5), _FlashIntensity);
                    }
                }
                else if (_EffectMode > 0.5)
                {
                    // ══════════════════════════════════════════════════════════
                    // MODE 1: READY (Đầy 100 nộ, chờ bấm)
                    // Hào quang chuyển sắc cầu vồng quang phổ êm dịu + Vệt quét nhẹ
                    // ══════════════════════════════════════════════════════════

                    float wave = sin(angle * 3.0 - _Time.y * 3.0);
                    float hue = frac(normAngle - _Time.y * 0.35 + wave * 0.08);

                    // Tính RGB từ HSV
                    half3 rainbow = saturate(half3(
                        abs(hue * 6.0 - 3.0) - 1.0,
                        2.0 - abs(hue * 6.0 - 2.0),
                        2.0 - abs(hue * 6.0 - 4.0)
                    ));

                    // Vệt sáng quét nhẹ
                    float sweep = pow(max(0.0, cos(angle - _Time.y * 2.5)), 6.0) * 0.8;

                    half3 readyColor = rainbow * 1.5 + half3(sweep, sweep, sweep);
                    texColor.rgb = readyColor * (0.45 + 0.9 * ringLum);
                }
                else
                {
                    // ══════════════════════════════════════════════════════════
                    // MODE 0: NORMAL (Chưa đủ nộ)
                    // ══════════════════════════════════════════════════════════
                    if (_FlashIntensity > 0.01)
                    {
                        texColor.rgb = lerp(texColor.rgb, half3(1.3, 1.3, 1.3), _FlashIntensity);
                    }
                }

                #ifdef UNITY_UI_CLIP_RECT
                texColor.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(texColor.a - 0.001);
                #endif

                return texColor;
            }
        ENDCG
        }
    }
    FallBack "UI/Default"
}
