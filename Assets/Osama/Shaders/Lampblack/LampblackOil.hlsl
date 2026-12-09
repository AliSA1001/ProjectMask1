#ifndef LAMPBLACK_OIL_INCLUDED
#define LAMPBLACK_OIL_INCLUDED

// look A, oil and soot: shadows are a blue paint instead of darkness, lamp light comes down in painted steps from
// tallow to ember, and everything is laid on with brush strokes that stick to the walls

// all of these come from the LampblackOilSO of the scene
float4 _LB_OilShadowBlue;   // rgb the blue, a how far the shadow leans to it
float4 _LB_OilShadowTint;   // rgb what the shadow is multiplied by, a how much the AO digs in
float4 _LB_OilEmber;        // rgb at the rim of a pool of light, a the stop it sits at
float4 _LB_OilTallow;       // rgb in its heart, a the stop it sits at
float4 _LB_OilSteps;        // x steps per stop, y softness of their edges, z moonlight strength, w shine strength
float4 _LB_OilStroke;       // x strokes per metre, y how far they bend the normal, z stops of exposure, w how much they break the shine
float4 _LB_OilMask;         // x how much of the strokes is left on a face mask, y how fast lamp light paints over the blue, z the brightest paint, in stops

TEXTURE2D(_LB_OilStrokeMap);
SAMPLER(sampler_LB_OilStrokeMap);

struct LampblackStroke
{
    half3 lean;     // where the paint leans, in world space
    half tone;      // -1 a darker stroke, 1 a lighter one
    half bristle;   // the streaks in it
};

// projected from the three world axes, so a stroke stays where it was painted when the camera moves
LampblackStroke SampleStroke(float3 positionWS, half3 meshNormalWS)
{
    half3 w = LampblackTriplanar(meshNormalWS);
    float3 p = positionWS * _LB_OilStroke.x;
    half4 x = SAMPLE_TEXTURE2D(_LB_OilStrokeMap, sampler_LB_OilStrokeMap, p.zy);
    half4 y = SAMPLE_TEXTURE2D(_LB_OilStrokeMap, sampler_LB_OilStrokeMap, p.xz + 0.37);
    half4 z = SAMPLE_TEXTURE2D(_LB_OilStrokeMap, sampler_LB_OilStrokeMap, p.xy + 0.71);
    x.rgb = x.rgb * 2.0 - 1.0;
    y.rgb = y.rgb * 2.0 - 1.0;
    z.rgb = z.rgb * 2.0 - 1.0;

    LampblackStroke s;
    s.lean = half3(0.0, x.g, x.r) * w.x + half3(y.r, 0.0, y.g) * w.y + half3(z.r, z.g, 0.0) * w.z;
    s.tone = dot(half3(x.b, y.b, z.b), w);
    s.bristle = dot(half3(x.a, y.a, z.a), w);
    return s;
}

// light in painted steps. Counted in stops (doublings), so the steps look even from the flame out to the dark.
// Returns the stop the paint was mixed for
half OilSteps(half stops)
{
    half s = stops * _LB_OilSteps.x;
    half whole = floor(s);
    half edge = smoothstep(0.5 - _LB_OilSteps.y, 0.5 + _LB_OilSteps.y, s - whole);
    return (whole + edge) / _LB_OilSteps.x;
}

half4 LampblackOil(InputData inputData, SurfaceData surfaceData, half3 meshNormalWS)
{
    half alpha = surfaceData.alpha;
    BRDFData brdf;
    InitializeBRDFData(surfaceData, brdf);

    // the strokes: they lean the normal, lighten or darken, and tear the highlights along the bristles
    half amount = 1.0;
#if defined(_LAMPBLACK_MASK)
    amount = _LB_OilMask.x;
#endif
#if defined(_SURFACE_TYPE_TRANSPARENT)
    amount = 0.0;
#endif
    LampblackStroke stroke = SampleStroke(inputData.positionWS, meshNormalWS);
    half3 shineNormal = normalize(inputData.normalWS + stroke.lean * (_LB_OilStroke.y * 1.6 * amount));
    inputData.normalWS = normalize(inputData.normalWS + stroke.lean * (_LB_OilStroke.y * amount));
    half stopShift = stroke.tone * _LB_OilStroke.z * amount;
    half shineMask = lerp(1.0, smoothstep(0.35, 0.75, stroke.bristle) * 1.8, _LB_OilStroke.w * amount);

    AmbientOcclusionFactor ao = CreateAmbientOcclusionFactor(inputData, surfaceData);
    LampblackLights lights = LampblackGather(inputData, brdf, shineNormal, ao);

    // paint has no metal in it: a metal keeps some of its colour away from the highlight
    half3 albedo = surfaceData.albedo * lerp(1.0, 0.45, surfaceData.metallic);
#if defined(_ALPHAPREMULTIPLY_ON)
    albedo *= alpha;
#endif

    // the shadow is its own colour
    half occlusion = lerp(1.0, ao.indirectAmbientOcclusion, _LB_OilShadowTint.a);
    half3 blue = _LB_OilShadowBlue.rgb;
#if defined(_ALPHAPREMULTIPLY_ON)
    blue *= alpha;
#endif
    half3 color = lerp(albedo, blue, _LB_OilShadowBlue.a) * _LB_OilShadowTint.rgb * (occlusion * exp2(stopShift));

    // lamp light: how strong it is picks the step, the step picks the colour. A third of the stroke counts before the
    // steps, that frays their edges. All of it there would break the steps up completely
    half stops = OilSteps(log2(max(Luminance(lights.warm), 1e-4)) + stopShift * 0.35) + stopShift * 0.65;
    // the lightest white on the palette, right next to a flame there is no more. Only the glass around it may glow
    half brightest = _LB_OilMask.z;
#if defined(_SURFACE_TYPE_TRANSPARENT)
    brightest += 3.0;
#endif
    stops = min(stops, brightest);
    half lit = exp2(stops);
    half heart = saturate((stops - _LB_OilEmber.a) / max(_LB_OilTallow.a - _LB_OilEmber.a, 0.01));
    half3 flame = lerp(_LB_OilEmber.rgb, _LB_OilTallow.rgb, heart);
    half3 warmPaint = albedo * flame;
    // ember added to blue would mix to grey, so where the lamp reaches, the shadow itself turns to the warm colour.
    // It keeps its brightness: a lit wall must never end up darker than the shadow next to it
    half3 warmShadow = warmPaint * (Luminance(color) / max(Luminance(warmPaint), 1e-4));
    color = lerp(warmShadow, color, rcp(1.0 + lit * _LB_OilMask.y)) + warmPaint * lit;

    // moonlight stays smooth
    color += albedo * lights.cold * (_LB_OilSteps.z * exp2(stopShift));

    // wet paint
    half3 shine = Luminance(lights.warmShine) * _LB_OilTallow.rgb + lights.coldShine;
    color += min(shine * (shineMask * _LB_OilSteps.w), exp2(_LB_OilMask.z));

    half3 reflected = reflect(-inputData.viewDirectionWS, inputData.normalWS);
    half fresnel = Pow4(1.0 - saturate(dot(inputData.normalWS, inputData.viewDirectionWS)));
    color += EnvironmentBRDFSpecular(brdf, fresnel)
        * GlossyEnvironmentReflection(reflected, inputData.positionWS, brdf.perceptualRoughness, ao.indirectAmbientOcclusion, inputData.normalizedScreenSpaceUV);

    color += surfaceData.emission;
    return half4(color, surfaceData.alpha);
}

#endif
