// rain on a window pane, on a thin sheet laid over the glass. Beads sit on the glass and are replaced now and
// then by new ones, bigger drops run down in jerks and leave a wet trail of tiny beads. Every drop is a small
// lens: it bends what is behind the window (read from the opaque picture of the scene), its rim goes dark, and
// the lamps of the room glint on it. When the lightning goes they all light up cold from outside.
// How wet the glass is comes from the weather (_ShopRain), the lightning from _ShopFlash. RainOnGlass makes the
// sheets and tells each one its size in metres (_PaneSize), so the drops keep the same size on every pane
Shader "Osama/Shop/Rain On Glass"
{
    Properties
    {
        [Header(Drops)]
        _Beads ("Beads", Range(0, 1)) = 0.55
        _BeadSize ("Bead Size (cm)", Range(0.3, 3)) = 1.3
        _Runners ("Running Drops", Range(0, 1)) = 0.6
        _RunSpeed ("Run Speed", Range(0, 3)) = 1

        [Header(Look)]
        _Bend ("Bend Through A Drop", Range(0, 0.08)) = 0.035
        _RimDark ("Dark Rim", Range(0, 1)) = 0.35
        _Glint ("Glint Of The Lamps", Range(0, 4)) = 1.6
        _Film ("Wet Film", Range(0, 0.3)) = 0.06
        _FlashColor ("Lightning", Color) = (0.72, 0.83, 1, 1)
        _Wet ("Wet Without Weather (preview)", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Beads, _BeadSize, _Runners, _RunSpeed;
                float _Bend, _RimDark, _Glint, _Film, _Wet;
                float4 _FlashColor;
                float4 _PaneSize;
            CBUFFER_END

            // from Weather: 0 dry .. 1 pouring, and how bright the lightning is right now
            float _ShopRain, _ShopFlash;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 tangentWS : TEXCOORD3;
                float3 bitangentWS : TEXCOORD4;
                float fog : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(v.normalOS, v.tangentOS);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = n.normalWS;
                o.tangentWS = n.tangentWS;
                o.bitangentWS = n.bitangentWS;
                o.uv = v.uv;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            float Hash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float2 Hash22(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            // one round drop at "centre" of radius "r": how much of it covers p (0..1), and the slope of its
            // surface (points away from the middle, strongest at the rim)
            void Drop(float2 p, float2 centre, float r, float stretch, inout float cover, inout float2 slope)
            {
                float2 d = (p - centre) / float2(r, r * stretch);
                float dd = dot(d, d);
                if (dd >= 1.0) return;
                float c = smoothstep(1.0, 0.72, dd);
                if (c > cover)
                {
                    cover = c;
                    slope = d * rsqrt(max(1.0 - dd, 0.04)) * 0.5;
                }
            }

            // beads stuck on the glass: one at most in every cell, each lives a while and then a new one lands
            void Beads(float2 p, float cell, float amount, float seed, inout float cover, inout float2 slope)
            {
                float2 g = p / cell;
                float2 id = floor(g);
                for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                {
                    float2 c = id + float2(x, y);
                    float life = _Time.y * (0.05 + 0.1 * Hash12(c + seed)) + Hash12(c * 1.7 + seed);
                    float2 k = c + floor(life) * 13.1;
                    if (Hash12(k + seed * 3.1) > amount) continue;
                    float2 at = (c + 0.15 + 0.7 * Hash22(k + seed)) * cell;
                    float r = cell * (0.12 + 0.28 * Hash12(k * 2.3 + seed));
                    // lands fast, then slowly shrinks away as it dries or runs off
                    float t = frac(life);
                    r *= smoothstep(0.0, 0.04, t) * (1.0 - 0.45 * t);
                    if (r <= 0.0) continue;
                    Drop(p, at, r, 1.15, cover, slope);
                }
            }

            // drops that run: a column every few centimetres, the head slides down in jerks and wiggles a little,
            // behind it a trail of small beads that fades over a hand's length
            void Runners(float2 p, float width, float amount, float seed, inout float cover, inout float2 slope, inout float trail)
            {
                float column = floor(p.x / width);
                float rnd = Hash12(float2(column, seed));
                if (rnd > amount) return;

                float height = _PaneSize.y + 0.3;
                float speed = (0.03 + 0.09 * Hash12(float2(column, seed + 1.0))) * _RunSpeed;
                // stop and go: the head waits until enough water gathers, then jumps
                float t = _Time.y * speed + rnd * 7.0;
                float jerk = floor(t) + smoothstep(0.55, 1.0, frac(t));
                float headY = height - frac(jerk * 0.22 + rnd) * height;
                float wiggle = sin(p.y * 31.0 + column) * 0.12 + sin(p.y * 77.0 + rnd * 9.0) * 0.05;
                float x = (column + 0.5 + (Hash12(float2(column, seed + 2.0)) - 0.5) * 0.4 + wiggle * 0.4) * width;

                float r = width * (0.22 + 0.1 * rnd);
                Drop(p, float2(x, headY), r, 1.35, cover, slope);

                // the trail above the head
                float above = p.y - headY;
                float reach = 0.12 + 0.12 * rnd;
                if (above > 0.0 && above < reach)
                {
                    float fade = 1.0 - above / reach;
                    float line_ = 1.0 - smoothstep(r * 0.25, r * 0.55, abs(p.x - x));
                    trail = max(trail, line_ * fade);
                    // the tiny beads it leaves behind
                    float step_ = r * 1.6;
                    float k = floor(above / step_);
                    float keep = step(Hash12(float2(column, k + seed)), 0.55 * fade);
                    float2 bead = float2(x + (Hash12(float2(k, column)) - 0.5) * r, headY + (k + 0.5) * step_);
                    if (keep > 0.0) Drop(p, bead, r * (0.25 + 0.25 * Hash12(float2(k, seed))), 1.0, cover, slope);
                }
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float wet = saturate(max(_ShopRain, _Wet));
                if (wet <= 0.001) return 0;

                float2 p = i.uv * _PaneSize.xy;   // metres on the pane, 0,0 at its lower corner
                float cell = _BeadSize * 0.01;

                float cover = 0.0;
                float2 slope = 0.0;
                float trail = 0.0;
                Beads(p, cell * 2.0, _Beads * wet, 1.0, cover, slope);
                Beads(p + 0.37, cell * 3.6, _Beads * 0.6 * wet, 2.0, cover, slope);
                Runners(p, cell * 3.2, _Runners * wet, 3.0, cover, slope, trail);
                Runners(p + float2(0.011, 0.0), cell * 5.1, _Runners * 0.7 * wet, 4.0, cover, slope, trail);

                float film = _Film * wet;
                if (cover <= 0.001 && trail <= 0.001 && film <= 0.001) return 0;

                // the drop as a lens: a normal tipped by its slope, in the pane's own directions
                float3 n = normalize(i.normalWS);
                float3 viewDir = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float facing = dot(n, viewDir) < 0.0 ? -1.0 : 1.0;
                n *= facing;
                float3 bent = normalize(n + (i.tangentWS * slope.x + i.bitangentWS * slope.y) * facing * 1.2);

                float2 screen = GetNormalizedScreenSpaceUV(i.positionCS);
                float2 shift = slope * _Bend * cover;
                shift.x *= facing;
                // through a drop the world behind is squeezed and turned over, a bit brighter
                float3 behind = SampleSceneColor(screen - shift);
                float3 straight = SampleSceneColor(screen + float2(0.0, trail * _Bend * 0.15));

                float rim = saturate(dot(slope, slope) * 1.4);
                // a drop gathers light from a wider patch than its own size: a touch brighter than the glass
                float3 col = lerp(straight, behind * 1.2, cover);
                col *= 1.0 - _RimDark * rim * cover;
                // the other side of the drop from a lamp: the light goes through and gathers there in a soft crescent
                float3 through = normalize(n - (i.tangentWS * slope.x + i.bitangentWS * slope.y) * facing * 1.2);

                // the lamps of the room glint on the drops
                float3 glint = 0.0;
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = screen;
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light light = GetAdditionalLight(lightIndex, i.positionWS);
                    float3 h = normalize(light.direction + viewDir);
                    float s = pow(saturate(dot(bent, h)), 90.0) * 6.0 + pow(saturate(dot(bent, h)), 18.0) * 0.25;
                    s += pow(saturate(dot(through, h)), 14.0) * 0.35 * rim;
                    glint += light.color * light.distanceAttenuation * s;
                LIGHT_LOOP_END
                Light sun = GetMainLight();
                glint += sun.color * pow(saturate(dot(bent, normalize(sun.direction + viewDir))), 90.0) * 2.0;
                col += glint * _Glint * (cover + trail * 0.4);

                // lightning: the sky behind is lit, so the drops already show it bent. On top only the rims
                // catch the cold light, and the wet film glows faintly
                col += _FlashColor.rgb * _ShopFlash * (cover * rim * 0.45 + trail * 0.06 + film * 0.25);

                float alpha = saturate(max(cover * 0.96, max(trail * 0.5, film)));
                col = MixFog(col, i.fog);
                return half4(col, alpha * wet);
            }
            ENDHLSL
        }
    }
}
