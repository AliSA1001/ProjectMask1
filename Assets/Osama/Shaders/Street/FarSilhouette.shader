// A far-away shape seen only as a dark silhouette (the colossus behind the town).
// Drawn after the volumetric fog so the fog never swallows it: how much of it shows is set here instead.
// On a dry night it stands solid against the sky, in the rain it is only a faint shape in the haze,
// and a lightning flash (_ShopFlash, from Weather) throws it out black against the lit clouds.
// Its foot melts into the low haze, only the upper part stands out sharp. By day it fades into the distance colour.
// Each pixel is drawn once (stencil), so the arms never show darker where they cross the body.
Shader "Osama/Street/Far Silhouette"
{
    Properties
    {
        _Color ("Colour", Color) = (0.015, 0.012, 0.02, 1)
        _Clear ("Seen On A Dry Night", Range(0, 1)) = 1
        _InRain ("Seen In The Rain", Range(0, 1)) = 1
        _FlashReveal ("Lightning Reveal", Range(0, 4)) = 2.5
        _DayVisibility ("Seen By Day", Range(0, 1)) = 0.45
        _HazeBottom ("Haze Hides It Up To (m)", Float) = 0
        _HazeTop ("Fully Seen From (m)", Float) = 40
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+102" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Silhouette"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back
            Stencil
            {
                Ref 64
                ReadMask 64
                WriteMask 64
                Comp NotEqual
                Pass Replace
            }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Clear, _InRain, _FlashReveal, _DayVisibility;
                float _HazeBottom, _HazeTop;
            CBUFFER_END

            // set by Weather (rain 0..1, lightning 0..1) and NightSky (0 day .. 1 night)
            float _ShopRain, _ShopFlash, _NightSkyFade;

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float height : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(world);
                o.height = world.y;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half night = saturate(_NightSkyFade);
                half seen = lerp(_Clear, _InRain, saturate(_ShopRain)) * lerp(_DayVisibility, 1, night);
                seen = saturate(seen + _ShopFlash * _FlashReveal);
                seen *= smoothstep(_HazeBottom, _HazeTop, i.height);
                half3 col = lerp(unity_FogColor.rgb * 0.85, _Color.rgb, max(night, saturate(_ShopFlash * 2)));
                return half4(col, seen);
            }
            ENDHLSL
        }
    }
}
