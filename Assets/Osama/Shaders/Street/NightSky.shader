// The night sky over the street: a dark gradient, a big low moon with a glowing halo, and a layer of clouds that drift
// across it and catch its light on their edges. Drawn on a sphere around the camera, over the day sky, faded in by
// NightSky (_NightSkyFade) as it gets dark. Rain thickens the clouds (_ShopRain), lightning lights them (_ShopFlash)
// in the moon's red, and for that moment the moon shows through the clouds. The clouds part round the moon.
// NightSky also draws this shader a second time after the volumetric fog (_GlowOnly), with only the moon and its
// glow, so the moon still shines through the fog instead of being swallowed by it.
Shader "Osama/Street/Night Sky"
{
    Properties
    {
        _ZenithColor ("Zenith", Color) = (0.016, 0.014, 0.035, 1)
        _HorizonColor ("Horizon", Color) = (0.11, 0.06, 0.12, 1)
        _MoonColor ("Moon", Color) = (1.0, 0.32, 0.16, 1)
        _MoonShade ("Moon Shade", Color) = (0.45, 0.06, 0.05, 1)
        _HaloColor ("Halo", Color) = (0.75, 0.12, 0.08, 1)
        _CloudColor ("Clouds", Color) = (0.05, 0.04, 0.07, 1)
        _CloudLitColor ("Clouds Lit By The Moon", Color) = (0.9, 0.3, 0.16, 1)
        _FlashColor ("Clouds Lit By Lightning", Color) = (0.95, 0.3, 0.2, 1)
        _FlashShowsMoon ("Lightning Shows The Moon", Range(0, 1)) = 0.85
        _MoonSize ("Moon Radius (deg)", Float) = 4.5
        _HaloSize ("Halo Width (deg)", Float) = 7
        _HaloStrength ("Halo Strength", Float) = 0.9
        _MoonBrightness ("Moon Brightness", Float) = 3
        _CloudCover ("Cloud Cover", Range(0, 1)) = 0.5
        _CloudScale ("Cloud Scale", Float) = 0.35
        _CloudSpeed ("Cloud Speed", Vector) = (0.012, 0.004, 0, 0)
        _MoonClearing ("Clouds Part Round The Moon", Range(0, 1)) = 0.7
        [HideInInspector] _GlowOnly ("Glow Only", Float) = 0
        [HideInInspector] _ThroughFog ("Through Fog", Float) = 0.85
        [HideInInspector] _SrcBlend ("Src Blend", Float) = 5
        [HideInInspector] _DstBlend ("Dst Blend", Float) = 10
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-400" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "NightSky"
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend [_SrcBlend] [_DstBlend]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor, _HorizonColor, _MoonColor, _MoonShade, _HaloColor, _CloudColor, _CloudLitColor, _FlashColor;
                half _FlashShowsMoon, _MoonClearing, _GlowOnly, _ThroughFog;
                float _MoonSize, _HaloSize, _HaloStrength, _MoonBrightness, _CloudCover, _CloudScale;
                float4 _CloudSpeed;
            CBUFFER_END
            float3 _NightSkyMoonDir;
            float _NightSkyFade, _NightSkyRadius, _ShopRain, _ShopFlash;

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 dir = normalize(v.positionOS.xyz);
                float3 ws = _WorldSpaceCameraPos + dir * _NightSkyRadius;
                o.positionCS = TransformWorldToHClip(ws);
                o.dir = dir;
                return o;
            }

            float Hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
            }
            float Fbm(float2 p)
            {
                float v = 0, a = 0.5;
                float2x2 r = float2x2(0.8, -0.6, 0.6, 0.8);
                for (int k = 0; k < 6; k++) { v += a * Noise(p); p = mul(r, p) * 2.03 + 17.1; a *= 0.5; }
                return v;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float3 m = normalize(_NightSkyMoonDir);
                float up = saturate(d.y);

                // gradient: a little warmer and redder toward the moon along the horizon
                float towardMoon = saturate(dot(normalize(float3(d.x, 0, d.z) + 1e-4), normalize(float3(m.x, 0, m.z) + 1e-4)) * 0.5 + 0.5);
                half3 col = lerp(_HorizonColor.rgb * lerp(0.7, 1.4, towardMoon * towardMoon), _ZenithColor.rgb, pow(up, 0.45));

                // moon disc with a darker, mottled face and a soft rim
                float ang = degrees(acos(clamp(dot(d, m), -1, 1)));
                float disc = 1 - smoothstep(_MoonSize - 0.08, _MoonSize + 0.08, ang);
                float3 side = normalize(cross(m, float3(0, 1, 0)) + 1e-4);
                float3 vert = cross(side, m);
                float2 q = float2(dot(d - m, side), dot(d - m, vert)) / max(radians(_MoonSize), 1e-4);
                float limb = sqrt(saturate(1 - dot(q, q)));
                float maria = smoothstep(0.42, 0.7, Fbm(q * 2.2 + 3.7)) * 0.75 + smoothstep(0.55, 0.8, Fbm(q * 6.0 + 9.1)) * 0.25;
                half3 moon = lerp(_MoonColor.rgb, _MoonShade.rgb, maria) * lerp(0.55, 1.15, limb) * _MoonBrightness;

                // halo: a tight glow plus a wide faint one
                float halo = exp(-max(ang - _MoonSize, 0) / max(_HaloSize, 0.01)) * _HaloStrength
                           + exp(-max(ang - _MoonSize, 0) / max(_HaloSize * 6, 0.01)) * 0.12 * _HaloStrength;

                // clouds on a flat layer above the town
                float2 cuv = d.xz / max(d.y + 0.12, 0.02) * _CloudScale + _Time.y * _CloudSpeed.xy;
                float cover = saturate(_CloudCover + 0.2 * _ShopRain);
                float n = Fbm(cuv);
                float dens = smoothstep(1 - cover - 0.12, 1 - cover + 0.28, n);
                dens *= smoothstep(0.0, 0.18, d.y + 0.03);
                // a clearing round the moon: only thin wisps drift across it, even in the rain
                dens *= 1 - _MoonClearing * (1 - smoothstep(_MoonSize * 0.9, _MoonSize * 2.6, ang));
                float edge = saturate(1 - abs(dens - 0.45) * 2.2);
                half3 cloud = _CloudColor.rgb + _CloudLitColor.rgb * halo * (0.25 + edge * 1.6) + _ShopFlash * _FlashColor.rgb * (0.4 + dens) * (0.6 + halo);

                // a flash lights the clouds from behind: for that moment they thin out over the moon and it glows through
                float through = saturate(_ShopFlash * 1.5) * _FlashShowsMoon;
                if (_GlowOnly > 0.5)
                {
                    // second pass, after the fog: the moon disc over the fog, its glow added round it
                    float fade = saturate(_NightSkyFade) * _ThroughFog * smoothstep(-0.02, 0.05, d.y);
                    float a = disc * (1 - dens * 0.55 * (1 - through)) * fade;
                    half3 glow = _HaloColor.rgb * halo * (1 - dens * 0.4) * 0.5 * (1 + _ShopFlash) * fade;
                    return half4(moon * (1 + _ShopFlash * 0.6) * a + glow, a);
                }
                col += _HaloColor.rgb * halo * (1 + _ShopFlash);
                col = lerp(col, moon * (1 + _ShopFlash * 0.6), disc * (1 - dens * 0.55 * (1 - through)));
                col = lerp(col, cloud, dens * (1 - disc * through));
                col += _ShopFlash * _FlashColor.rgb * 0.12;

                // the bottom of the sphere is hidden by the ground anyway, keep it dark
                col *= smoothstep(-0.25, 0.0, d.y) * 0.85 + 0.15;
                return half4(col, saturate(_NightSkyFade));
            }
            ENDHLSL
        }
    }
}
