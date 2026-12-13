// Makes a UI Image glow: it is added on top of what is behind it (it only brightens), pulsing slowly, with an
// occasional glint that sweeps across in whole sprite pixels. Meant for a layer that copies the bright parts of a
// character (gems, runes) exactly on top of the character, so those parts light up.
Shader "MathQuest/UI/GlowPulse"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [Header(Pulse)]
        _MinGlow ("Glow at Dimmest", Range(0, 2)) = 0.1
        _MaxGlow ("Glow at Brightest", Range(0, 2)) = 0.7
        _PulseSpeed ("Pulses per Second", Float) = 0.4
        _Whiten ("Whiten (0 = own colour, 1 = white)", Range(0, 1)) = 0.25

        [Header(Glint)]
        _GlintStrength ("Glint Brightness", Range(0, 3)) = 1
        _GlintWidth ("Glint Width (sprite pixels)", Float) = 2
        _GlintEvery ("Seconds Between Glints", Float) = 3
        _GlintSpan ("Glint Travel (sprite pixels, about 3x the sprite's width + height)", Float) = 768
        _FrameRate ("Glint Frame Rate (0 = smooth)", Float) = 24

        // Standard UI settings, so masks and clipping keep working.
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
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
        Blend One One
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
        CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex        : SV_POSITION;
                fixed4 color         : COLOR;
                float2 texcoord      : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            float4 _MainTex_TexelSize;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;

            float _MinGlow;
            float _MaxGlow;
            float _PulseSpeed;
            float _Whiten;
            float _GlintStrength;
            float _GlintWidth;
            float _GlintEvery;
            float _GlintSpan;
            float _FrameRate;

            v2f vert (appdata_t v)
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

            fixed4 frag (v2f IN) : SV_Target
            {
                half4 tex = tex2D(_MainTex, IN.texcoord) + _TextureSampleAdd;
                half3 glowColor = lerp(tex.rgb, half3(1, 1, 1), _Whiten);

                // Slow breathing pulse between the dimmest and brightest glow.
                float pulse = 0.5 + 0.5 * sin(_Time.y * _PulseSpeed * UNITY_TWO_PI);
                float glow = lerp(_MinGlow, _MaxGlow, pulse);

                // The glint: a diagonal band of sprite pixels that sweeps across once every few seconds.
                float time = _Time.y;
                if (_FrameRate > 0)
                {
                    time = floor(time * _FrameRate) / _FrameRate;
                }

                // The band travels round a loop of Glint Travel sprite pixels; a sprite covers only part of the loop,
                // so the band is on it for a moment and away the rest of the time. Measuring round the loop keeps the
                // band in one piece wherever the sprite sits in its sheet.
                float2 texel = floor(IN.texcoord * _MainTex_TexelSize.zw);
                float span = max(_GlintSpan, 1.0);
                float bandAt = frac(time / max(_GlintEvery, 0.01)) * span;
                float apart = abs(frac((texel.x + texel.y - bandAt) / span + 0.5) - 0.5) * span;
                float glint = step(apart, _GlintWidth * 0.5) * _GlintStrength;

                half3 color = glowColor * (glow + glint);

                // The image's colour and alpha (a CanvasGroup or a fade) still dim the glow.
                half alpha = tex.a * IN.color.a;
                #ifdef UNITY_UI_CLIP_RECT
                alpha *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                return half4(color * IN.color.rgb * alpha, 0);
            }
        ENDCG
        }
    }
}
