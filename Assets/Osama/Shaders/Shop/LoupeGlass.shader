// the glass of the appraisal loupe, on the picture the lens camera makes. A real lens is not a flat window:
// the middle swells (things under it look bigger than at the rim), the colours split a hair at the edge
// where the glass is thickest, the brass throws a warm shadow just inside the ring, and the room's light
// sits on the glass as a soft crescent. Everything is strongest at the rim and nothing in the middle,
// so the marks the player is hunting stay sharp
Shader "Osama/UI/Loupe Glass"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        [Header(Glass)]
        _Bulge ("Swell In The Middle", Range(0, 0.4)) = 0.16
        _Fringe ("Colour Split At The Rim", Range(0, 0.05)) = 0.018
        _RimStart ("Thick Glass From", Range(0.3, 1)) = 0.72
        _RimDark ("Shadow Of The Brass", Range(0, 1)) = 0.55
        _RimTint ("Brass Tint", Color) = (0.62, 0.44, 0.22, 1)
        _Shine ("Light On The Glass", Range(0, 1)) = 0.22
        _ShineColor ("Light Colour", Color) = (1, 0.93, 0.8, 1)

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

        // the round mask over the lens clips this through the stencil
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

            sampler2D _MainTex;
            fixed4 _Color, _RimTint, _ShineColor;
            float _Bulge, _Fringe, _RimStart, _RimDark, _Shine;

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
                float2 d = i.uv - 0.5;
                float r = length(d) * 2.0;          // 0 in the middle, 1 where the brass starts

                // a convex lens: near the middle it reaches in less far, so what is there comes out bigger
                float bend = lerp(1.0 - _Bulge, 1.0, r * r);
                float2 at = d * bend;

                // the colours part only where the glass is thick, red out and blue in
                float split = _Fringe * r * r * r;
                fixed3 col;
                col.r = tex2D(_MainTex, 0.5 + at * (1.0 + split)).r;
                col.g = tex2D(_MainTex, 0.5 + at).g;
                col.b = tex2D(_MainTex, 0.5 + at * (1.0 - split)).b;

                // the ring's shadow on the inside of the glass, warm from the brass, darkest right at the edge
                float rim = smoothstep(_RimStart, 1.02, r);
                col = lerp(col, col * _RimTint.rgb, rim * _RimDark);
                col *= 1.0 - 0.35 * rim * rim;

                // the room's light caught on the curved glass: a thin crescent up and to the left,
                // and a small soft spot where the curve faces the lamp
                float angle = atan2(d.y, d.x);
                float side = saturate(cos(angle - 2.25));
                float crescent = smoothstep(0.6, 0.86, r) * (1.0 - smoothstep(0.88, 0.98, r)) * side * side;
                float2 s = d - float2(-0.17, 0.2);
                float spot = exp(-dot(s, s) / 0.0035) * 0.55 + exp(-dot(s, s) / 0.03) * 0.18;
                col += _ShineColor.rgb * _Shine * (crescent * 0.9 + spot);

                return fixed4(col, i.color.a);
            }
            ENDCG
        }
    }
}
