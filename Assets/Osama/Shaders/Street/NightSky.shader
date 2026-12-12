// The night sky over the street: a dark gradient, a big low moon with a glowing halo, and a layer of clouds that drift
// across it and catch its light on their edges. Drawn on a sphere around the camera, over the day sky, faded in by
// NightSky (_NightSkyFade) as it gets dark. Rain thickens the clouds (_ShopRain), lightning lights them (_ShopFlash).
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
        _MoonSize ("Moon Radius (deg)", Float) = 4.5
        _HaloSize ("Halo Width (deg)", Float) = 7
        _HaloStrength ("Halo Strength", Float) = 0.9
        _MoonBrightness ("Moon Brightness", Float) = 3
        _CloudCover ("Cloud Cover", Range(0, 1)) = 0.5
        _CloudScale ("Cloud Scale", Float) = 0.35
        _CloudSpeed ("Cloud Speed", Vector) = (0.012, 0.004, 0, 0)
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
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor, _HorizonColor, _MoonColor, _MoonShade, _HaloColor, _CloudColor, _CloudLitColor;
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
                float edge = saturate(1 - abs(dens - 0.45) * 2.2);
                half3 cloud = _CloudColor.rgb + _CloudLitColor.rgb * halo * (0.25 + edge * 1.6) + _ShopFlash * half3(0.55, 0.6, 0.75) * (0.4 + dens);

                col += _HaloColor.rgb * halo;
                col = lerp(col, moon, disc * (1 - dens * 0.55));
                col = lerp(col, cloud, dens);
                col += _ShopFlash * half3(0.12, 0.14, 0.2);

                // the bottom of the sphere is hidden by the ground anyway, keep it dark
                col *= smoothstep(-0.25, 0.0, d.y) * 0.85 + 0.15;
                return half4(col, saturate(_NightSkyFade));
            }
            ENDHLSL
        }
    }
}
