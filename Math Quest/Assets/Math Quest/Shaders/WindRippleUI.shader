// Makes a UI Image ripple like a gust of wind: each row of sprite pixels slides sideways (and each column a little up
// and down) on a travelling wave. Shifts are whole sprite pixels, so the art stays crisp pixel art.
// Keep the amplitudes small (about 3 sprite pixels or less): a bigger shift can reach into the next sprite in the sheet.
Shader "MathQuest/UI/WindRipple"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [Header(Ripple)]
        _AmplitudeX ("Sideways Shift (sprite pixels)", Range(0, 3)) = 1
        _AmplitudeY ("Up and Down Shift (sprite pixels)", Range(0, 3)) = 0.5
        _Wavelength ("Wave Length (sprite pixels)", Float) = 16
        _Speed ("Speed (waves per second)", Float) = 0.8
        _FrameRate ("Frame Rate (0 = smooth)", Float) = 10

        [Header(Flicker)]
        _Flicker ("Fade In and Out", Range(0, 1)) = 0.15

        // Standard UI settings, so masks and clipping keep working.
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
        Blend SrcAlpha OneMinusSrcAlpha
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

            float _AmplitudeX;
            float _AmplitudeY;
            float _Wavelength;
            float _Speed;
            float _FrameRate;
            float _Flicker;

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
                // A stepped clock gives the ripple a hand-animated, frame-by-frame look.
                float time = _Time.y;
                if (_FrameRate > 0)
                {
                    time = floor(time * _FrameRate) / _FrameRate;
                }

                // Which sprite pixel this is: the wave is the same across a whole row or column of sprite pixels.
                float2 texel = floor(IN.texcoord * _MainTex_TexelSize.zw);
                float phase = time * _Speed * UNITY_TWO_PI;
                float wave = UNITY_TWO_PI / max(_Wavelength, 1.0);

                // Rows slide sideways, columns bob; both rounded to whole sprite pixels.
                float shiftX = round(sin(texel.y * wave - phase) * _AmplitudeX);
                float shiftY = round(sin(texel.x * wave * 0.5 - phase * 0.7) * _AmplitudeY);
                float2 uv = IN.texcoord - float2(shiftX, shiftY) * _MainTex_TexelSize.xy;

                half4 color = (tex2D(_MainTex, uv) + _TextureSampleAdd) * IN.color;

                // A gentle fade in and out that drifts along with the wave.
                color.a *= 1.0 - _Flicker * (0.5 + 0.5 * sin(texel.x * wave * 0.25 - phase * 0.5));

                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip (color.a - 0.001);
                #endif

                return color;
            }
        ENDCG
        }
    }
}
