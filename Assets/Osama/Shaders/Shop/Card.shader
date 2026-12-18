// a playing card: paper that takes the light of the room, can glow a little when the player points at it, and can
// burn away from its edges with an ember line (a fake that got caught). _Burn 0 = whole, 1 = gone
Shader "Osama/Shop/Card"
{
    Properties
    {
        [MainTexture] _BaseMap ("Picture", 2D) = "white" {}
        [MainColor] _BaseColor ("Colour", Color) = (1, 1, 1, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.22
        _Lift ("Seen In The Dark (how much of the picture shows without light)", Range(0, 0.5)) = 0.07
        _Calm ("Calm Under The Lamp (higher = bright light bleaches it less)", Range(0, 1)) = 0.55
        [HDR] _Glow ("Glow", Color) = (0, 0, 0, 0)
        _Burn ("Burnt Away", Range(0, 1)) = 0
        [HDR] _Ember ("Ember", Color) = (6, 1.3, 0.15, 1)
        _Grain ("Burn Pattern (higher = finer)", Float) = 60
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Smoothness;
            half _Lift;
            half _Calm;
            half4 _Glow;
            half _Burn;
            half4 _Ember;
            float _Grain;
        CBUFFER_END

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        float Hash(float2 p)
        {
            p = frac(p * float2(123.34, 456.21));
            p += dot(p, p + 45.32);
            return frac(p.x * p.y);
        }

        float Noise(float2 p)
        {
            float2 i = floor(p);
            float2 f = p - i;
            f = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
        }

        // what is left of the paper here: below 0 it is burnt. The fire starts at a corner and eats across
        float Paper(float3 objectPos)
        {
            float2 p = objectPos.xy;
            float n = Noise(p * _Grain) * 0.65 + Noise(p * _Grain * 2.7) * 0.35;
            float corner = saturate(length(p - float2(0.05, -0.08)) / 0.19);
            return corner * 0.75 + n * 0.35 - _Burn * 1.2 + 0.05;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 positionOS : TEXCOORD3;
                float fog : TEXCOORD4;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.positionOS = v.positionOS.xyz;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half burn = 0;
                half char_ = 0;
                if (_Burn > 0.001)
                {
                    float left = Paper(i.positionOS);
                    clip(left);
                    burn = 1.0 - smoothstep(0.0, 0.035, left);
                    char_ = 1.0 - smoothstep(0.02, 0.16, left);
                }

                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                clip(tex.a - 0.5);
                half3 albedo = lerp(tex.rgb, half3(0.02, 0.015, 0.012), char_);

                InputData data = (InputData)0;
                data.positionWS = i.positionWS;
                data.normalWS = normalize(i.normalWS);
                data.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                data.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                data.bakedGI = SampleSH(data.normalWS);
                data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                data.shadowMask = half4(1, 1, 1, 1);

                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo;
                s.smoothness = _Smoothness;
                s.occlusion = 1;
                s.alpha = 1;
                s.normalTS = half3(0, 0, 1);
                s.emission = albedo * _Lift;

                // right under a lamp paper would bleach out and nobody could read it. So the light alone is pressed
                // down and loses some of its colour, the ink keeps its full contrast
                half4 color = UniversalFragmentPBR(data, s);
                half3 light = color.rgb / max(albedo, 0.02);
                half most = max(light.r, max(light.g, light.b));
                color.rgb = albedo * lerp(light, most * 0.8, 0.3) / (1.0 + most * _Calm);
                color.rgb += albedo * _Glow.rgb + _Ember.rgb * burn;
                color.rgb = MixFog(color.rgb, InitializeInputDataFog(float4(i.positionWS, 1), i.fog));
                return half4(color.rgb, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Varyings { float4 positionCS : SV_POSITION; float3 positionOS : TEXCOORD0; };

            Varyings vert(float4 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(positionOS.xyz);
                float3 n = TransformObjectToWorldNormal(normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 l = normalize(_LightPosition - ws);
                #else
                float3 l = _LightDirection;
                #endif
                o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, n, l)));
                o.positionOS = positionOS.xyz;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                if (_Burn > 0.001) clip(Paper(i.positionOS));
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Varyings { float4 positionCS : SV_POSITION; float3 positionOS : TEXCOORD0; float2 uv : TEXCOORD1; };

            Varyings vert(float4 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.uv = TRANSFORM_TEX(uv, _BaseMap);
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.positionOS = positionOS.xyz;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - 0.5);
                if (_Burn > 0.001) clip(Paper(i.positionOS));
                return i.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Varyings { float4 positionCS : SV_POSITION; float3 positionOS : TEXCOORD0; float3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; };

            Varyings vert(float4 positionOS : POSITION, float3 normalOS : NORMAL, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.uv = TRANSFORM_TEX(uv, _BaseMap);
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.positionOS = positionOS.xyz;
                o.normalWS = TransformObjectToWorldNormal(normalOS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - 0.5);
                if (_Burn > 0.001) clip(Paper(i.positionOS));
                return half4(normalize(i.normalWS), 0);
            }
            ENDHLSL
        }
    }
}
