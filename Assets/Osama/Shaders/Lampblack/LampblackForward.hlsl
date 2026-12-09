#ifndef LAMPBLACK_FORWARD_INCLUDED
#define LAMPBLACK_FORWARD_INCLUDED

// the vertex shader and all the inputs are URP's, only the last step (how the light turns into a colour) is ours
#include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
#include "LampblackLight.hlsl"

#if defined(LAMPBLACK_OIL)
#include "LampblackOil.hlsl"
#endif

half4 LampblackShade(InputData inputData, SurfaceData surfaceData, half3 meshNormalWS)
{
#if defined(LAMPBLACK_OIL)
    return LampblackOil(inputData, surfaceData, meshNormalWS);
#else
    return UniversalFragmentPBR(inputData, surfaceData);
#endif
}

// the same steps as LitPassFragment in URP's LitForwardPass.hlsl, with LampblackShade in place of UniversalFragmentPBR
void LampblackFragment(
    Varyings input
    , out half4 outColor : SV_Target0
#ifdef _WRITE_RENDERING_LAYERS
    , out uint outRenderingLayers : SV_Target1
#endif
)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

#if defined(_PARALLAXMAP)
    ApplyPerPixelDisplacement(input.viewDirTS, input.uv);
#endif

    SurfaceData surfaceData;
    InitializeStandardLitSurfaceData(input.uv, surfaceData);

#ifdef LOD_FADE_CROSSFADE
    LODFadeCrossFade(input.positionCS);
#endif

    InputData inputData;
    InitializeInputData(input, surfaceData.normalTS, inputData);
    SETUP_DEBUG_TEXTURE_DATA(inputData, UNDO_TRANSFORM_TEX(input.uv, _BaseMap));

#if defined(_DBUFFER)
    ApplyDecalToSurfaceData(input.positionCS, surfaceData, inputData);
#endif

    InitializeBakedGIData(input, inputData);

    half4 color = LampblackShade(inputData, surfaceData, normalize(input.normalWS));
    color.rgb = MixFog(color.rgb, inputData.fogCoord);
    color.a = OutputAlpha(color.a, IsSurfaceTypeTransparent(_Surface));

    outColor = color;

#ifdef _WRITE_RENDERING_LAYERS
    outRenderingLayers = EncodeMeshRenderingLayer();
#endif
}

#endif
