// the full screen part of the looks. LampblackPostPass runs it on the picture before the post processing:
// first the pass of the look, then pass 0 puts the face masks back untouched
Shader "Hidden/Osama/Lampblack/Post"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off
        Blend Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

        float3 Picture(float2 uv)
        {
            return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb;
        }
        ENDHLSL

        // 0: the masks. The whole world is painted, only the faces people hide behind are real. The Lampblack shader
        // marks them in the stencil (1), so this pass only touches those pixels
        Pass
        {
            Name "Masks"
            Stencil
            {
                Ref 1
                ReadMask 1
                Comp Equal
            }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Masks

            float4 Masks(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, input.texcoord, 0);
            }
            ENDHLSL
        }

        // 1: look A. The picture is pulled into flat dabs of colour that run along the edges of things (an anisotropic
        // Kuwahara filter), then canvas shows through it
        Pass
        {
            Name "Oil"

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Oil

            float4 _LB_OilPost;     // x radius of the dabs in pixels (at 1080p), y how hard their edges are, z canvas strength, w how long they get
            TEXTURE2D(_LB_OilCanvas);

            // bright things would swallow their neighbours and the dark would turn to mush, so all of this happens on
            // squashed colours: white can't get far away, and the dark gets as much room as the light
            float3 Squash(float3 c) { return sqrt(max(c, 0.0) / (1.0 + max(c.r, max(c.g, c.b)))); }
            float3 Unsquash(float3 c) { c *= c; return c / max(1.0 - max(c.r, max(c.g, c.b)), 1e-3); }

            // which way a brush would go here: along the edge, where the picture changes the least.
            // xy that direction, z how clear it is (0 = no edge at all, 1 = a straight line)
            float3 BrushDirection(float2 uv, float2 texel)
            {
                float light[25];
                int i;
                [unroll] for (i = 0; i < 25; i++)
                    light[i] = Luminance(Squash(Picture(uv + float2(i % 5 - 2, i / 5 - 2) * texel)));

                // the slope between every four neighbours, multiplied with itself so opposite slopes don't cancel out
                float xx = 0.0, xy = 0.0, yy = 0.0;
                [unroll] for (i = 0; i < 20; i++)
                {
                    if (i % 5 == 4) continue;
                    float a = light[i], b = light[i + 1], c = light[i + 5], d = light[i + 6];
                    float2 slope = float2(b + d - a - c, c + d - a - b);
                    xx += slope.x * slope.x;
                    xy += slope.x * slope.y;
                    yy += slope.y * slope.y;
                }

                float most = 0.5 * (xx + yy + sqrt((xx - yy) * (xx - yy) + 4.0 * xy * xy));
                float least = xx + yy - most;
                float2 along = float2(most - xx, -xy);
                float size = length(along);
                if (size < 1e-9) along = xx > yy ? float2(0.0, 1.0) : float2(1.0, 0.0);
                else along /= size;
                return float3(along, (most - least) / max(most + least, 1e-6));
            }

            // the area around the pixel is cut into 8 slices like a pie. The calmest slices (least change of colour)
            // win, so a pixel near an edge takes its colour from its own side: flat dabs, crisp edges.
            // The pie is stretched along the brush, so the dabs get long
            float3 Dabs(float2 uv, float2 texel, float radius)
            {
                float3 brush = BrushDirection(uv, texel);
                float longer = 1.0 + brush.z * _LB_OilPost.w;
                float2 along = brush.xy / (radius * longer);
                float2 across = float2(-brush.y, brush.x) / (radius / longer);

                float4 sum[8];
                float3 square[8];
                int k;
                [unroll] for (k = 0; k < 8; k++) { sum[k] = 0.0; square[k] = 0.0; }

                float zeta = 2.0 / radius;
                float2 sc;
                sincos(0.58, sc.x, sc.y);
                float eta = (zeta + sc.y) / (sc.x * sc.x);

                int2 box = (int2)ceil(radius * float2(
                    length(float2(brush.x * longer, brush.y / longer)),
                    length(float2(brush.y * longer, brush.x / longer))));
                [loop] for (int y = -box.y; y <= box.y; y++)
                {
                    [loop] for (int x = -box.x; x <= box.x; x++)
                    {
                        float2 v = float2(dot(float2(x, y), along), dot(float2(x, y), across));
                        float d = dot(v, v);
                        if (d > 1.0) continue;
                        float3 c = Squash(Picture(uv + float2(x, y) * texel));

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
                    float calm = 1.0 / (1.0 + pow(abs(_LB_OilPost.y * 100.0 * dot(variance, 1.0)), 4.0));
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
                float radius = _LB_OilPost.x * scale;
                if (radius > 1.0)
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
