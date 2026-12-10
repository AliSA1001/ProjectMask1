#ifndef LAMPBLACK_LIGHT_INCLUDED
#define LAMPBLACK_LIGHT_INCLUDED

// what every look shares: it walks over all the lights on a pixel and sorts them into warm (lamps, candles) and
// cold (moon), by whether the light's colour has more red or more blue in it. The sun is warm too, but it is not a
// lamp, so it gets its own pile

struct LampblackLights
{
    half3 warm;         // lamp light landing on the surface
    half3 sun;          // sunlight
    half3 cold;         // moonlight
    half3 warmShine;    // highlights of the lamps
    half3 coldShine;    // highlights of the sun and the moon
};

// 1 = a flame, 0 = the moon, in between only for a light that is nearly white
half LampblackWarmth(half3 color)
{
    half redOverBlue = (color.r - color.b) / max(max(color.r, color.b), 1e-4);
    return smoothstep(-0.12, 0.12, redOverBlue);
}

// fromSky: 1 for a directional light (sun, moon), 0 for a lamp
void LampblackAddLight(Light light, half fromSky, BRDFData brdf, half3 normalWS, half3 shineNormalWS, half3 viewWS, inout LampblackLights sum)
{
    half warm = LampblackWarmth(light.color);
    half3 radiance = light.color * (light.distanceAttenuation * light.shadowAttenuation);

    half3 diffuse = radiance * saturate(dot(normalWS, light.direction));
    sum.warm += diffuse * (warm * (1.0 - fromSky));
    sum.sun += diffuse * (warm * fromSky);
    sum.cold += diffuse * (1.0 - warm);

#if !defined(_SPECULARHIGHLIGHTS_OFF)
    half3 shine = radiance * saturate(dot(shineNormalWS, light.direction))
        * brdf.specular * DirectBRDFSpecular(brdf, shineNormalWS, light.direction, viewWS);
    sum.warmShine += shine * (warm * (1.0 - fromSky));
    sum.coldShine += shine * (1.0 - warm * (1.0 - fromSky));
#endif
}

// the same loop as UniversalFragmentPBR in URP's Lighting.hlsl (17.3): the main light, then the extra directional
// lights, then the Forward+ cluster. The cluster macros read a variable that has to be called inputData
LampblackLights LampblackGather(InputData inputData, BRDFData brdf, half3 shineNormalWS, AmbientOcclusionFactor ao)
{
    LampblackLights sum = (LampblackLights)0;
    half4 shadowMask = CalculateShadowMask(inputData);
    uint meshRenderingLayers = GetMeshRenderingLayer();

    Light mainLight = GetMainLight(inputData, shadowMask, ao);
#ifdef _LIGHT_LAYERS
    if (IsMatchingLightLayer(mainLight.layerMask, meshRenderingLayers))
#endif
    {
        LampblackAddLight(mainLight, 1.0, brdf, inputData.normalWS, shineNormalWS, inputData.viewDirectionWS, sum);
    }

#if defined(_ADDITIONAL_LIGHTS)
    uint pixelLightCount = GetAdditionalLightsCount();

    #if USE_CLUSTER_LIGHT_LOOP
    [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
    {
        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK

        Light light = GetAdditionalLight(lightIndex, inputData, shadowMask, ao);
        #ifdef _LIGHT_LAYERS
        if (IsMatchingLightLayer(light.layerMask, meshRenderingLayers))
        #endif
        {
            LampblackAddLight(light, 1.0, brdf, inputData.normalWS, shineNormalWS, inputData.viewDirectionWS, sum);
        }
    }
    #endif

    LIGHT_LOOP_BEGIN(pixelLightCount)
        Light light = GetAdditionalLight(lightIndex, inputData, shadowMask, ao);
        #ifdef _LIGHT_LAYERS
        if (IsMatchingLightLayer(light.layerMask, meshRenderingLayers))
        #endif
        {
            LampblackAddLight(light, 0.0, brdf, inputData.normalWS, shineNormalWS, inputData.viewDirectionWS, sum);
        }
    LIGHT_LOOP_END
#endif

    return sum;
}

// how much each of the three flat projections (from x, y and z) counts on a surface facing this way
half3 LampblackTriplanar(half3 normalWS)
{
    half3 w = abs(normalWS);
    w *= w;
    w *= w;
    return w / (w.x + w.y + w.z);
}

#endif
