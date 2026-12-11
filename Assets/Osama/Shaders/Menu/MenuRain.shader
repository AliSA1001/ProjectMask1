// the rain between the camera and the shop in the main menu, drawn over the whole screen under the words.
// three sheets of streaks, near to far. rain only shows where light hits it: warm by the porch lamp,
// white for a moment when the lightning goes. the corners of the picture are darkened a little too
Shader "Osama/Menu/Rain"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        [Header(Rain)]
        _RainColor ("Rain In The Dark", Color) = (0.42, 0.5, 0.62, 1)
        _LampTint ("Rain By The Lamp", Color) = (1, 0.72, 0.4, 1)
        _FlashTint ("Rain In The Lightning", Color) = (0.8, 0.88, 1, 1)
        _Amount ("Amount", Range(0, 1)) = 0.55
        _Speed ("Speed", Range(0.2, 4)) = 1.5
        _Slant ("Slant", Range(-0.6, 0.6)) = 0.17
        _Dark ("Seen In The Dark", Range(0, 0.5)) = 0.07

        [Header(Lamp)]
        _LampReach ("Lamp Reach", Float) = 0.45

        [Header(Picture)]
        _Vignette ("Dark Corners", Range(0, 1)) = 0.5

        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="False" }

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
        // rain adds light, the corners take it away
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            fixed4 _Color;
            float4 _RainColor, _LampTint, _FlashTint;
            float _Amount, _Speed, _Slant, _Dark, _LampReach, _Vignette;

            // set by MainMenu (clock, flame), Storm (lightning) and ShopFront (where the lamp is on screen)
            float _MenuTime, _MenuLightning, _MenuLampFlicker, _MenuIndoors, _MenuGust;
            float4 _MenuLampPos;

            float Hash11(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            // one sheet of rain. "columns" is how many drops fit across the screen's height,
            // "len" how long a streak is (1 = the screen's height), "wide" its width in pixels
            float Sheet(float2 p, float columns, float len, float speed, float wide, float seed)
            {
                float x = p.x * columns;
                float column = floor(x);
                float fx = frac(x) - 0.5;
                float r1 = Hash11(column * 1.13 + seed);
                float r2 = Hash11(column * 2.71 + seed + 7.0);

                // every column falls at its own speed, so the sheet never looks like a pattern sliding down
                float gap = len * (2.2 + 2.0 * r2);
                float fall = p.y + _MenuTime * speed * (0.8 + 0.4 * r1) + r2 * 9.0;
                float drop = floor(fall / gap);
                float along = frac(fall / gap) * gap;      // 0 at the head of the streak, grows up its tail

                float here = step(Hash11(column * 3.7 + drop * 9.1 + seed), _Amount);
                float sway = (Hash11(column * 5.3 + drop * 1.9 + seed) - 0.5) * 0.7;
                float streak = saturate(1.0 - along / len) * smoothstep(0.0, len * 0.08, along);

                float px = abs(fx - sway) / max(fwidth(x), 0.00001);
                float line_ = 1.0 - smoothstep(wide * 0.5, wide * 0.5 + 1.0, px);
                return here * streak * line_;
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color * _Color;
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float aspect = _ScreenParams.x / _ScreenParams.y;
                // a gust leans the whole fall over
                float2 p = float2(i.uv.x * aspect + i.uv.y * (_Slant + sign(_Slant) * _MenuGust * 0.32), i.uv.y);

                float near = Sheet(p, 34.0, 0.26, 2.3 * _Speed, 1.7, 1.0);
                float mid = Sheet(p + 3.7, 62.0, 0.15, 1.6 * _Speed, 1.2, 2.0);
                float far = Sheet(p + 8.1, 110.0, 0.08, 1.15 * _Speed, 0.9, 3.0);
                // no rain once the camera has walked in under the roof
                float rain = (near * 0.9 + mid * 0.6 + far * 0.38) * (1.0 - _MenuIndoors);

                float2 toLamp = (i.uv - _MenuLampPos.xy) * float2(aspect, 1.0);
                float lamp = exp(-dot(toLamp, toLamp) / max(_LampReach * _LampReach, 0.0001)) * (1.0 + _MenuLampFlicker);

                float3 light = _RainColor.rgb * _Dark + _LampTint.rgb * lamp * 0.9 + _FlashTint.rgb * _MenuLightning * 0.9;
                float3 col = rain * light;
                // the wet air itself lights up for a moment
                col += _FlashTint.rgb * _MenuLightning * 0.035;

                float2 c = (i.uv - 0.5) * float2(1.05, 1.2);
                float corner = smoothstep(0.38, 1.0, dot(c, c) * 2.0) * _Vignette;

                col *= (1.0 - corner) * i.color.a;
                return fixed4(col, corner * i.color.a);
            }
            ENDCG
        }
    }
}
