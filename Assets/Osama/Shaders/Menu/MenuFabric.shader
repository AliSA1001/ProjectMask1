// the cloth behind a main menu option, its loose threads and the shadow it throws on the wall.
// FabricStrip sends one UI mesh with three kinds of pieces in it (uv1.x): 0 cloth, 1 thread, 2 shadow.
// every pattern lives in the cloth's own pixels (uv0), so the weave and the stains move and fold with the cloth
Shader "Osama/Menu/Fabric"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        [Header(Cloth)]
        _BaseColor ("Cloth Colour", Color) = (0.32, 0.05, 0.05, 1)
        _ShadeColor ("Colour Deep In The Folds", Color) = (0.06, 0.01, 0.015, 1)
        _SheenColor ("Sheen Colour", Color) = (0.85, 0.32, 0.26, 1)
        _SheenAmount ("Sheen Amount", Range(0, 2)) = 0.8
        _SheenPower ("Sheen Tightness", Range(0.5, 8)) = 2.4
        _Wrap ("Soft Light Wrap", Range(0, 1)) = 0.25
        _Crush ("Crushed Pile (velvet)", Range(0, 1)) = 0
        _Slub ("Uneven Yarn (wool, linen)", Range(0, 1)) = 0.4
        _Felt ("Felted Fuzz (baize)", Range(0, 1)) = 0
        _Crinkle ("Crinkle (crepe)", Range(0, 1)) = 0
        _Weave ("Weave", Range(0, 1)) = 0.3
        _WeaveSize ("Weave Thread Size (px)", Range(1.5, 8)) = 3
        _Wear ("Wear And Stains", Range(0, 1)) = 0.3
        _Fray ("Frayed Edge (px)", Range(0, 10)) = 4
        _Seed ("Pattern Seed", Float) = 0

        [Header(Threads)]
        _ThreadColor ("Thread Colour", Color) = (0.55, 0.16, 0.12, 1)

        [Header(Lamp)]
        _LightDir ("Lamp Direction", Vector) = (-0.8, 0.45, 0.4, 0)
        _LampColor ("Lamp Colour", Color) = (1, 0.8, 0.58, 1)
        _Ambient ("Room Light", Color) = (0.07, 0.075, 0.085, 1)
        _LampPos ("Lamp Position On Screen (0-1)", Vector) = (0.14, 0.82, 0, 0)
        _LampReach ("Lamp Reach", Float) = 0.8
        _ShadowStrength ("Shadow On The Wall", Range(0, 1)) = 0.6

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
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float4 uv0 : TEXCOORD0;   // cloth pixels: x along the strip from the leading edge, y down from the top
                float4 uv1 : TEXCOORD1;   // x kind, y cloth height (thread: width), z shadow blur (thread: 0 root..1 tip), w seed
                float4 uv2 : TEXCOORD2;   // x open (1) or deep in a crease (0), y out of the slit (0 hidden..1 in the light)
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : COLOR;
                float4 uv0 : TEXCOORD0;
                float4 uv1 : TEXCOORD1;
                float4 uv2 : TEXCOORD2;
                float3 normal : TEXCOORD3;
                float4 local : TEXCOORD4;
                float4 screen : TEXCOORD5;
            };

            fixed4 _Color;
            float4 _ClipRect;

            float4 _BaseColor, _ShadeColor, _SheenColor, _ThreadColor;
            float _SheenAmount, _SheenPower, _Wrap;
            float _Crush, _Slub, _Felt, _Crinkle, _Weave, _WeaveSize, _Wear, _Fray, _Seed;
            float4 _LightDir, _LampColor, _Ambient, _LampPos;
            float _LampReach, _ShadowStrength;

            // set by MainMenu, the flame of the lamp (0 = steady)
            float _MenuLampFlicker;

            float Hash11(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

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
                for (int k = 0; k < 4; k++)
                {
                    sum += amp * Noise(p);
                    p = p * 2.03 + 17.1;
                    amp *= 0.5;
                }
                return sum / 0.9375;
            }

            // plain weave: threads along the strip and across it take turns on top. fades to flat before it
            // gets as small as a pixel, so it never shimmers
            float Weave(float2 m, float size, float footprint)
            {
                float2 w = m / size;
                float2 c = floor(w);
                float2 f = frac(w) - 0.5;
                float over = fmod(abs(c.x + c.y), 2.0);
                float warp = cos(f.y * 3.14159);
                float weft = cos(f.x * 3.14159);
                float h = lerp(weft, warp, over);
                return lerp(h, 0.64, saturate((footprint / size - 0.2) * 2.5));
            }

            // crepe's crinkle: thin sharp ridges, bent so they never line up
            float Crinkle(float2 m)
            {
                float2 warp = float2(Noise(m * 0.05 + 3.0), Noise(m * 0.05 + 9.0)) * 14.0;
                float r1 = 1.0 - abs(Noise((m + warp) * 0.16) * 2.0 - 1.0);
                float r2 = 1.0 - abs(Noise((m - warp) * 0.33 + 5.0) * 2.0 - 1.0);
                return r1 * r1 * 0.65 + r2 * r2 * 0.35;
            }

            // loose fibres standing out past a cut edge. "along" runs along the edge, "outside" is how far past it
            float Fringe(float along, float outside, float spacing, float maxLen, float seed, float aa)
            {
                float id = floor(along / spacing);
                float f = frac(along / spacing) - 0.5;
                float h = Hash11(id * 1.37 + seed);
                float len = maxLen * h * h * h;
                float lean = (Hash11(id * 2.11 + seed + 3.0) - 0.5) * 0.7 * outside / max(maxLen, 1.0);
                float d = abs(f - lean) * spacing;
                float halfW = 0.45;
                float fibre = 1.0 - smoothstep(halfW - aa * 0.5, halfW + aa * 0.5, d);
                fibre *= saturate(0.9 / max(aa, 0.001));
                float reach = 1.0 - smoothstep(len - 0.8, len, outside);
                return fibre * reach * step(0.0, outside) * (1.0 - 0.6 * saturate(outside / max(len, 0.5)));
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.local = v.vertex;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color * _Color;
                o.uv0 = v.uv0;
                o.uv1 = v.uv1;
                o.uv2 = v.uv2;
                o.normal = v.normal;
                o.screen = ComputeScreenPos(o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float kind = i.uv1.x;
                float2 m = i.uv0.xy;
                float2 aa2 = max(fwidth(m), 0.0001);
                float aa = max(aa2.x, aa2.y);
                float height = i.uv1.y;
                float outOfSlit = saturate(i.uv2.y);

                // the oil lamp: a warm pool of light from the top left, shared with the wall behind
                float2 sp = i.screen.xy / max(i.screen.w, 0.00001);
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float2 toLamp = (sp - _LampPos.xy) * float2(aspect, 1.0);
                float lamp = exp(-dot(toLamp, toLamp) / max(_LampReach * _LampReach, 0.0001)) * (1.0 + _MenuLampFlicker);

                // patterns up front, screen derivatives are only safe outside the branches
                float2 ms = m + _Seed * 131.7;
                float crinkle = Crinkle(ms);
                float2 crinkleSlope = float2(ddx(crinkle), ddy(crinkle));

                float4 result;

                if (kind > 2.5)
                {
                    // ---------- the tear in the wallpaper: a ragged dark opening, its paper lip catching the lamp,
                    // and a hairline crack running on past both ends
                    float2 q = m;
                    float halfLength = max(i.uv1.y, 1.0);
                    float halfWidth = i.uv1.z;
                    float seed = i.uv1.w;
                    float t = saturate(abs(q.y) / halfLength);
                    float lens = sqrt(saturate(1.0 - t * t));
                    float rag = (Noise(float2(q.y * 0.3, seed * 7.0)) - 0.5) * 2.4 + (Noise(float2(q.y * 1.2, seed * 3.0 + 9.0)) - 0.5) * 1.1;
                    float wobble = (Noise(float2(q.y * 0.06, seed * 5.0 + 2.0)) - 0.5) * 5.0;
                    float x = q.x - wobble * lens;
                    float d = abs(x) - (halfWidth + rag * 0.6) * lens;
                    float hole = (1.0 - smoothstep(-aa, aa, d)) * step(t, 0.999);
                    float lip = (1.0 - smoothstep(0.0, 2.2, d)) * (1.0 - hole) * step(x, 0.0) * lens;
                    float rim = (1.0 - smoothstep(0.0, 10.0, d)) * (1.0 - hole) * lens;
                    float beyond = abs(q.y) - halfLength;
                    float crackX = abs(q.x - wobble * 0.5 - (Noise(float2(q.y * 0.25, seed * 11.0)) - 0.5) * 3.0);
                    float crack = (1.0 - smoothstep(0.35, 0.35 + aa, crackX)) * (1.0 - smoothstep(0.0, halfLength * 0.4, beyond)) * step(0.0, beyond);
                    crack *= saturate(halfWidth * 0.5);

                    float3 paper = float3(0.66, 0.6, 0.45) * (_Ambient.rgb * 1.6 + _LampColor.rgb * lamp * 0.85);
                    float a = max(hole, max(lip * 0.8, max(rim * 0.42, crack * 0.55)));
                    float3 col = lip > hole ? paper : float3(0.0, 0.0, 0.0);
                    col = hole > 0.5 ? float3(0.006, 0.005, 0.004) : col;
                    result = float4(col, a * i.color.a);
                }
                else if (kind > 1.5)
                {
                    // ---------- shadow on the wall: soft past the cloth's outline
                    float outside = max(max(-m.y, m.y - height), -m.x);
                    float blur = max(i.uv1.z, 1.0);
                    float a = 1.0 - smoothstep(-blur * 0.4, blur, outside);
                    result = float4(0, 0, 0, a * _ShadowStrength * outOfSlit * i.color.a);
                }
                else if (kind > 0.5)
                {
                    // ---------- a loose thread: a twisted yarn a pixel or two wide
                    float along = m.x;
                    float across = m.y;
                    float width = i.uv1.y;
                    float tip = i.uv1.z;
                    float seed = i.uv1.w;
                    float aaC = max(aa2.y, 0.001);
                    float halfW = width * 0.5 * (1.0 - tip * 0.35);
                    float d = abs(across);
                    float core = 1.0 - smoothstep(halfW - aaC * 0.5, halfW + aaC * 0.5, d);
                    core *= saturate(halfW * 2.0 / aaC);

                    // two plies wound round each other, the light catches every other turn
                    float twist = 0.5 + 0.5 * sin(along * 1.35 + across / max(halfW, 0.3) * 1.3 + seed * 6.28);
                    // stray fibrils sticking out here and there
                    float fuzz = (1.0 - smoothstep(halfW, halfW + 1.1, d)) * step(0.62, Hash21(float2(floor(along * 0.7), seed * 91.0))) * 0.22;

                    float3 tc = _ThreadColor.rgb * (0.85 + 0.3 * Hash11(seed * 17.0));
                    float3 col = tc * (_Ambient.rgb * 2.2 + _LampColor.rgb * lamp * (0.7 + 0.8 * twist)) * (0.35 + 0.65 * outOfSlit);
                    float a = max(core, fuzz) * (1.0 - tip * tip * 0.5) * i.color.a * saturate(outOfSlit * 2.0);
                    result = float4(col, a);
                }
                else
                {
                    // ---------- the cloth
                    // torn edges: the woven line wanders, fibres stand out past it
                    float fray = _Fray;
                    float ragTop = (Noise(float2(ms.x * 0.11, 1.3)) - 0.5) * fray * 0.6 + (Hash11(floor(ms.x / 2.6)) - 0.5) * 0.8;
                    float ragBottom = (Noise(float2(ms.x * 0.07, 7.9)) - 0.5) * fray * 1.1 + (Hash11(floor(ms.x / 2.4) + 50.0) - 0.5) * 1.0;
                    float ragLead = (Noise(float2(3.3, ms.y * 0.12)) - 0.5) * fray * 0.9 + (Hash11(floor(ms.y / 2.4) + 90.0) - 0.5) * 1.0;
                    float inTop = m.y - (fray * 0.35 + ragTop);
                    float inBottom = (height - m.y) - (fray * 0.6 + ragBottom);
                    float inLead = m.x - (fray * 0.6 + ragLead);
                    float inside = min(min(inTop, inBottom), inLead);
                    float body = saturate(inside / aa + 0.5);

                    float fibres = Fringe(ms.x, -inBottom, 2.3, fray * 1.7 + 1.0, 3.0, aa2.x);
                    fibres = max(fibres, Fringe(ms.x, -inTop, 2.5, fray * 0.8 + 0.5, 7.0, aa2.x));
                    fibres = max(fibres, Fringe(ms.y, -inLead, 2.3, fray * 1.9 + 1.0, 13.0, aa2.y));

                    // the cloth's own look
                    float slubAlong = Noise(float2(ms.x * 0.018, ms.y * 0.5));
                    float slubAcross = Noise(float2(ms.x * 0.5, ms.y * 0.02 + 4.0));
                    float yarn = slubAlong * 0.65 + slubAcross * 0.35;
                    float felt = Fbm(ms * 0.55);
                    float crush = Fbm(ms * 0.012 + 5.0);
                    float stain = smoothstep(0.56, 0.84, Fbm(ms * 0.006 + 11.0)) * _Wear;
                    float weave = Weave(ms, _WeaveSize, aa);

                    float tone = 1.0;
                    tone *= lerp(1.0, 0.7 + 0.6 * yarn, _Slub);
                    tone *= lerp(1.0, 0.78 + 0.44 * felt, _Felt);
                    tone *= lerp(1.0, 0.78 + 0.4 * weave, _Weave);
                    tone *= lerp(1.0, 0.7 + 0.55 * crinkle, _Crinkle);
                    float3 baseCol = _BaseColor.rgb * tone;
                    baseCol = lerp(baseCol, baseCol * 0.5 + dot(baseCol, float3(0.3, 0.3, 0.3)) * 0.2, stain);
                    // loosened weave right at the cut, the yarn shows its own colour
                    baseCol = lerp(_ThreadColor.rgb * 0.8, baseCol, saturate(inside / 3.0) * 0.5 + 0.5);

                    // light: soft wrapped diffuse, a sheen that grows where the cloth turns away, creases in shade
                    float3 n = normalize(i.normal);
                    n = normalize(n + float3(-crinkleSlope * _Crinkle * 5.0, 0.0));
                    float3 l = normalize(_LightDir.xyz);
                    float diff = saturate((dot(n, l) + _Wrap) / (1.0 + _Wrap));
                    float facing = saturate(n.z);
                    float rim = pow(1.0 - facing, _SheenPower);
                    float pile = lerp(1.0, 0.3 + 1.4 * crush, _Crush);
                    float open = saturate(i.uv2.x);

                    float3 lit = baseCol * (_Ambient.rgb + _LampColor.rgb * diff * lamp);
                    float3 deep = _ShadeColor.rgb * (_Ambient.rgb + _LampColor.rgb * lamp * 0.35);
                    lit = lerp(deep, lit, open);
                    lit += _SheenColor.rgb * rim * _SheenAmount * pile * (0.25 + 0.75 * diff) * lamp * open;
                    // it comes out of the dark: black first, then lit
                    lit *= outOfSlit * outOfSlit;

                    float3 fibreCol = _ThreadColor.rgb * (_Ambient.rgb * 1.5 + _LampColor.rgb * lamp * 0.7) * outOfSlit;
                    float3 col = lerp(fibreCol, lit, body);
                    float a = max(body, fibres) * i.color.a * smoothstep(0.04, 0.55, outOfSlit);
                    result = float4(col, a);
                }

                #ifdef UNITY_UI_CLIP_RECT
                result.a *= UnityGet2DClipping(i.local.xy, _ClipRect);
                #endif

                return result;
            }
            ENDCG
        }
    }
}
