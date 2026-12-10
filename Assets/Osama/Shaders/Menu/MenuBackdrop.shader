// the wall behind the main menu: old striped paper over green plaster, a dark wood rail low down, lit by one oil
// lamp off the top left corner. The lamp uses the same numbers as the cloth (Osama/Menu/Fabric) so both agree
Shader "Osama/Menu/Backdrop"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        [Header(Wall)]
        _WallColor ("Paper Colour", Color) = (0.36, 0.40, 0.31, 1)
        _StripeColor ("Stripe Colour", Color) = (0.27, 0.31, 0.24, 1)
        _StripeWidth ("Stripe Width (screen heights)", Float) = 0.052
        _Stripes ("Stripes", Range(0, 1)) = 0.6
        _Age ("Stains And Damp", Range(0, 1)) = 0.6
        _RailHeight ("Wood Rail Height (0-1)", Range(0, 0.5)) = 0.17
        _WoodColor ("Wood Colour", Color) = (0.17, 0.10, 0.06, 1)

        [Header(Lamp)]
        _LampColor ("Lamp Colour", Color) = (1, 0.8, 0.58, 1)
        _Ambient ("Room Light", Color) = (0.07, 0.075, 0.085, 1)
        _LampPos ("Lamp Position On Screen (0-1)", Vector) = (0.14, 0.82, 0, 0)
        _LampReach ("Lamp Reach", Float) = 0.8
        _LampStrength ("Lamp Strength", Float) = 1.25

        [Header(Screen)]
        _Vignette ("Dark Corners", Range(0, 2)) = 1.1
        _Grain ("Film Grain", Range(0, 0.1)) = 0.025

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
            float4 _WallColor, _StripeColor, _WoodColor, _LampColor, _Ambient, _LampPos;
            float _StripeWidth, _Stripes, _Age, _RailHeight, _LampReach, _LampStrength, _Vignette, _Grain;
            float _MenuLampFlicker;

            float Hash21(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), u.x),
                            lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), u.x), u.y);
            }

            float Fbm(float2 p)
            {
                float sum = 0.0;
                float amp = 0.5;
                for (int k = 0; k < 5; k++)
                {
                    sum += amp * Noise(p);
                    p = p * 2.07 + 13.7;
                    amp *= 0.5;
                }
                return sum / 0.96875;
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
                float2 uv = i.uv;
                float2 p = float2(uv.x * aspect, uv.y);   // wall units, one unit = screen height

                // ---------- paper: two stripes per repeat, a wide pale one and a pair of thin lines, printed long ago
                float sx = p.x / _StripeWidth;
                float cell = frac(sx);
                float wobble = (Noise(float2(sx * 0.5, p.y * 3.0)) - 0.5) * 0.04;
                float wide = smoothstep(0.30, 0.33, abs(cell - 0.5 + wobble));
                float lines = 1.0 - smoothstep(0.012, 0.024, abs(abs(cell - 0.5 + wobble) - 0.39));
                float print = (1.0 - wide) * 0.75 + lines * 0.6;
                float printWorn = print * _Stripes * (0.55 + 0.45 * Noise(p * float2(30.0, 6.0)));
                float3 paper = lerp(_WallColor.rgb, _StripeColor.rgb, saturate(printWorn));

                // age: big damp blooms, tea-coloured tide lines, streaks run down from the top, fine paper fibre
                float bloom = Fbm(p * 2.4 + 3.0);
                float damp = smoothstep(0.52, 0.78, bloom) * _Age;
                float tide = (1.0 - smoothstep(0.0, 0.012, abs(bloom - 0.6))) * _Age * 0.5;
                float streak = Fbm(float2(p.x * 22.0, p.y * 1.1 + 4.0));
                streak = smoothstep(0.55, 0.85, streak) * smoothstep(0.35, 1.0, uv.y) * _Age;
                float fibre = Noise(p * 420.0) * 0.5 + Noise(p * 160.0) * 0.5;
                paper *= 0.86 + 0.28 * Fbm(p * 7.0);
                paper *= 1.0 - damp * 0.35 - streak * 0.25;
                paper = lerp(paper, paper * float3(1.1, 0.95, 0.7), tide + damp * 0.4);
                paper *= 0.94 + 0.12 * fibre;

                // ---------- dado: a wooden rail with a moulding, dark panelling under it
                float rail = _RailHeight;
                float wood = step(uv.y, rail);
                float grain = Fbm(float2(p.x * 1.6, p.y * 90.0)) * 0.6 + Noise(float2(p.x * 3.0, p.y * 300.0)) * 0.4;
                float3 woodCol = _WoodColor.rgb * (0.65 + 0.6 * grain);
                float railBand = smoothstep(rail - 0.032, rail - 0.03, uv.y) * (1.0 - smoothstep(rail - 0.002, rail, uv.y));
                float railLight = smoothstep(rail - 0.012, rail - 0.003, uv.y) * railBand;  // the rounded top catches the lamp
                float railShade = (1.0 - smoothstep(rail - 0.034, rail - 0.026, uv.y)) * step(uv.y, rail - 0.026);
                float3 below = woodCol * (1.0 - railShade * 0.35);
                below = lerp(below, woodCol * 1.25, railBand);
                below += _WoodColor.rgb * railLight * 0.9;
                // a soft shadow the rail throws on the paper just above it
                float railCast = (1.0 - smoothstep(rail, rail + 0.03, uv.y)) * (1.0 - wood);
                float3 wall = lerp(paper * (1.0 - railCast * 0.45), below, wood);

                // ---------- the lamp
                float2 toLamp = (uv - _LampPos.xy) * float2(aspect, 1.0);
                float pool = exp(-dot(toLamp, toLamp) / max(_LampReach * _LampReach, 0.0001));
                float lamp = pool * _LampStrength * (1.0 + _MenuLampFlicker);
                float3 col = wall * (_Ambient.rgb + _LampColor.rgb * lamp);

                // ---------- screen: dark corners, a little grain
                float2 v = (uv - float2(0.4, 0.55)) * float2(1.0, 1.25);
                col *= saturate(1.0 - dot(v, v) * _Vignette);
                float g = Hash21(floor(uv * _ScreenParams.xy) + frac(_Time.y * 7.13) * 517.0) - 0.5;
                col += g * _Grain * (0.4 + col);

                return float4(col, i.color.a);
            }
            ENDCG
        }
    }
}
