Shader "UI/ActionButtonBorder"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        [Header(Button Type Settings)]
        [KeywordEnum(NormalAttack, ActiveSkill)] _ButtonType ("Button Type", Float) = 0
        _EffectMode ("Effect Mode (0=Normal/Off, 1=Active/Ready, 2=Selected/Toggled On, 3=Disabled)", Float) = 0

        [Header(Glow And Dynamics)]
        _GlowIntensity ("Glow Intensity", Range(0.5, 4.0)) = 1.8
        _PulseSpeed ("Pulse Speed", Float) = 2.8
        _RotationSweepSpeed ("Sweep Speed", Float) = 3.5
        _FlashIntensity ("Flash Intensity", Range(0.0, 1.0)) = 0.0

        [Header(Color Palette)]
        _NormalAttackGlow ("Normal Attack Glow (Cyan)", Color) = (0.2, 0.75, 1.0, 1.0)
        _ActiveSkillCoreColor ("Active Skill Core (Gold)", Color) = (1.0, 0.85, 0.25, 1.0)
        _ActiveSkillFlameColor ("Active Skill Flame (Amber)", Color) = (1.0, 0.42, 0.05, 1.0)
        _GoldenOnColor ("Toggled On Golden Core", Color) = (1.0, 0.88, 0.22, 1.0)
        _DisabledTint ("Disabled Tint", Color) = (0.50, 0.53, 0.60, 1.0)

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
                float2 localPos : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float4 _MainTex_ST;

            float _ButtonType;
            float _EffectMode;
            float _GlowIntensity;
            float _PulseSpeed;
            float _RotationSweepSpeed;
            float _FlashIntensity;

            fixed4 _NormalAttackGlow;
            fixed4 _ActiveSkillCoreColor;
            fixed4 _ActiveSkillFlameColor;
            fixed4 _GoldenOnColor;
            fixed4 _DisabledTint;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                OUT.color = v.color * _Color;
                OUT.localPos = v.vertex.xy;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                half4 texColor = (tex2D(_MainTex, IN.texcoord) + _TextureSampleAdd) * IN.color;

                if (texColor.a < 0.005)
                {
                    discard;
                }

                // Góc quay quanh tâm (sử dụng local vertex coordinate nếu có để hỗ trợ 9-slice và mọi kích thước)
                float2 centerOffset = length(IN.localPos) > 0.001 ? IN.localPos : (IN.texcoord - float2(0.5, 0.5));
                float angle = atan2(centerOffset.y, centerOffset.x);
                half lum = max(texColor.r, max(texColor.g, texColor.b));

                if (_EffectMode >= 2.5) // Mode 3: Disabled / Không đủ điều kiện
                {
                    // Tĩnh lặng hoàn toàn
                    half lumFactor = max(0.4, lum);
                    texColor.rgb = _DisabledTint.rgb * lumFactor;
                    texColor.a *= _DisabledTint.a;
                }
                else if (_EffectMode >= 1.5) // Mode 2: Selected / Toggled ON (Nút chuyển vàng & ánh sáng chạy quanh viền)
                {
                    // ══════════════════════════════════════════════════════════════════════════════
                    // MODE 2: TOGGLED ON / ACTIVE (HIỆU ỨNG VÀNG KIM & ÁNH SÁNG CHẠY QUANH VIỀN)
                    // ══════════════════════════════════════════════════════════════════════════════
                    float sweepAngle = angle - _Time.y * _RotationSweepSpeed;

                    // 1. Tia sáng chính chạy dọc viền cực mạnh (Leading sweep beam)
                    float beam1 = pow(max(0.0, cos(sweepAngle)), 8.0) * 2.4;

                    // 2. Vệt sao băng đuôi mềm mại (Trailing comet tail)
                    float beamTail = pow(max(0.0, cos(sweepAngle - 0.4)), 4.0) * 1.0;

                    // 3. Tia sáng phụ đối xứng tạo nhịp trôi (Secondary accent sweep)
                    float beam2 = pow(max(0.0, cos(sweepAngle + 3.14159)), 12.0) * 1.2;

                    // 4. Nhịp thở năng lượng vàng kim (Golden energy pulse)
                    float pulse = (sin(_Time.y * _PulseSpeed) + 1.0) * 0.5;

                    // 5. Phối màu Vàng Kim rực rỡ (Lõi vàng sáng #FFE033 + Ánh cam hổ phách)
                    half3 goldCore = _GoldenOnColor.rgb;
                    half3 goldFlame = _ActiveSkillFlameColor.rgb;
                    half3 goldTint = lerp(goldCore, goldFlame, 0.25 + 0.25 * pulse);

                    // Tia sáng chạy có độ chói sáng vàng trắng (Brilliant hot white-gold beam)
                    float totalSweep = beam1 + beamTail + beam2;
                    half3 runningLight = half3(totalSweep * 1.2, totalSweep * 1.1, totalSweep * 0.65);

                    half3 baseColor = texColor.rgb;

                    // Nhuộm viền / nút sang màu vàng rực rỡ và đè tia sáng chạy lướt trên bề mặt
                    half3 energizedGold = goldTint * 1.4 + runningLight;
                    texColor.rgb = lerp(baseColor * goldTint, energizedGold, 0.7 + 0.3 * pulse);
                    texColor.rgb += runningLight * _GlowIntensity * lum;

                    if (_FlashIntensity > 0.01)
                    {
                        texColor.rgb = lerp(texColor.rgb, half3(2.5, 2.5, 2.5), _FlashIntensity);
                    }
                }
                else if (_EffectMode >= 0.5) // Mode 1: Ready to Cast / Sẵn sàng
                {
                    float pulse = (sin(_Time.y * _PulseSpeed) + 1.0) * 0.5;
                    float sweep = pow(max(0.0, cos(angle - _Time.y * _RotationSweepSpeed)), 7.0) * 1.2;

                    half3 baseColor = texColor.rgb;
                    if (_ButtonType < 0.5) // Normal Attack
                    {
                        half3 cyanGlow = _NormalAttackGlow.rgb * (0.6 + 0.4 * pulse + sweep);
                        texColor.rgb = lerp(baseColor, cyanGlow, saturate(lum * 0.35 * _GlowIntensity));
                    }
                    else // Active Skill
                    {
                        float swirl = sin(angle * 4.0 - _Time.y * _RotationSweepSpeed * 2.0);
                        half3 runeColor = lerp(_ActiveSkillCoreColor.rgb, _ActiveSkillFlameColor.rgb, swirl * 0.5 + 0.5);
                        half3 glowBeams = half3(sweep, sweep * 0.85, sweep * 0.3);
                        texColor.rgb = baseColor + (runeColor * (0.3 + 0.3 * pulse) + glowBeams) * _GlowIntensity * lum;
                    }

                    if (_FlashIntensity > 0.01)
                    {
                        texColor.rgb = lerp(texColor.rgb, half3(2.5, 2.5, 2.5), _FlashIntensity);
                    }
                }
                else // Mode 0: Normal / Toggled OFF
                {
                    // Trạng thái bình thường / Đã tắt: Giữ nguyên màu gốc ban đầu, không có vệt sáng chạy
                    if (_FlashIntensity > 0.01)
                    {
                        texColor.rgb = lerp(texColor.rgb, half3(1.4, 1.4, 1.4), _FlashIntensity);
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
