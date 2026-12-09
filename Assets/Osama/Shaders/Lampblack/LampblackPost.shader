// the full screen part of the looks, one pass each. LampblackPostPass runs it on the picture before the post processing
Shader "Hidden/Osama/Lampblack/Post"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off
        Blend Off

        // 0: look A. The picture is pulled into flat dabs of colour (a Kuwahara filter), then canvas shows through it
        Pass
        {
            Name "Oil"

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Oil

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _LB_OilPost;     // x radius of the dabs in pixels (at 1080p), y how hard their edges are, z canvas strength
            TEXTURE2D(_LB_OilCanvas);

            // bright things would swallow their neighbours, so the averaging happens on squashed colours
            float3 Squash(float3 c) { return c / (1.0 + max(c.r, max(c.g, c.b))); }
            float3 Unsquash(float3 c) { return c / max(1.0 - max(c.r, max(c.g, c.b)), 1e-3); }

            // the area around the pixel is cut into 8 slices like a pie. The calmest slices (least change of colour)
            // win, so a pixel near an edge takes its colour from its own side: flat dabs, crisp edges
            float3 Dabs(float2 uv, float2 texel, int radius)
            {
                float4 sum[8];
                float3 square[8];
                int k;
                [unroll] for (k = 0; k < 8; k++) { sum[k] = 0.0; square[k] = 0.0; }

                float zeta = 2.0 / radius;
                float2 sc;
                sincos(0.58, sc.x, sc.y);
                float eta = (zeta + sc.y) / (sc.x * sc.x);

                [loop] for (int y = -radius; y <= radius; y++)
                {
                    [loop] for (int x = -radius; x <= radius; x++)
                    {
                        float2 v = float2(x, y) / radius;
                        float d = dot(v, v);
                        if (d > 1.0) continue;
                        float3 c = Squash(SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv + float2(x, y) * texel, 0).rgb);

                        float w[8];
                        float4 a = max(0.0, float4(v.y, -v.x, -v.y, v.x) + (zeta - eta * v.xyxy * v.xyxy));
                        float2 r = 0.70710678 * float2(v.x - v.y, v.x + v.y);
                        float4 b = max(0.0, float4(r.y, -r.x, -r.y, r.x) + (zeta - eta * r.xyxy * r.xyxy));
                        a *= a;
                        b *= b;
                        w[0] = a.x; w[2] = a.y; w[4] = a.z; w[6] = a.w;
                        w[1] = b.x; w[3] = b.y; w[5] = b.z; w[7] = b.w;
                        float g = exp(-3.125 * d) / max(dot(a, 1.0) + dot(b, 1.0), 1e-5);

                        [unroll] for (k = 0; k < 8; k++)
                        {
                            float wk = w[k] * g;
                            sum[k] += float4(c * wk, wk);
                            square[k] += c * c * wk;
                        }
                    }
                }

                float4 result = 0.0;
                [unroll] for (k = 0; k < 8; k++)
                {
                    float n = max(sum[k].w, 1e-5);
                    float3 mean = sum[k].rgb / n;
                    float3 variance = abs(square[k] / n - mean * mean);
                    float calm = 1.0 / (1.0 + pow(abs(_LB_OilPost.y * 1000.0 * dot(variance, 1.0)), 4.0));
                    result += float4(mean, 1.0) * calm;
                }
                return Unsquash(result.rgb / max(result.w, 1e-30)); // on a busy spot every slice loses, all of them tiny
            }

            float4 Oil(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float4 color = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0);

                float scale = max(1.0, _ScreenParams.y / 1080.0);
                int radius = (int)round(_LB_OilPost.x * scale);
                if (radius > 1)
                {
                    // a flame is only a few pixels, averaged with the dark around it it would go out. So it stays as it is
                    float flame = saturate(Luminance(color.rgb) - 1.0);
                    color.rgb = lerp(Dabs(uv, _BlitTexture_TexelSize.xy, radius), color.rgb, flame);
                }

                // canvas is pinned to the screen like the picture's own cloth, it never moves. Thick bright paint hides it
                float weave = SAMPLE_TEXTURE2D_LOD(_LB_OilCanvas, sampler_LinearRepeat, input.positionCS.xy / (256.0 * scale), 0).r - 0.5;
                float thin = 1.0 - 0.6 * saturate(Luminance(color.rgb) * 2.0);
                color.rgb *= max(0.0, 1.0 + weave * 2.0 * _LB_OilPost.z * thin);
                return color;
            }
            ENDHLSL
        }
    }
}
