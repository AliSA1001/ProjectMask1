#ifndef LAMPBLACK_OIL_INCLUDED
#define LAMPBLACK_OIL_INCLUDED

// look A, oil and soot: shadows are a blue paint instead of darkness, lamp light comes down in painted steps from
// tallow to ember, and everything is laid on with brush strokes that stick to the thing they are painted on

// all of these come from the LampblackOilSO of the scene
float4 _LB_OilShadowBlue;   // rgb the blue, a how far the shadow leans to it
float4 _LB_OilShadowTint;   // rgb what the shadow is multiplied by, a how much the AO digs in
float4 _LB_OilEmber;        // rgb at the rim of a pool of light, a the stop it sits at
float4 _LB_OilTallow;       // rgb in its heart, a the stop it sits at
float4 _LB_OilSteps;        // x steps per stop, y softness of their edges, z moonlight strength, w shine strength
float4 _LB_OilStroke;       // x strokes per metre, y how far they bend the normal, z stops of exposure, w how much more they bend the shine
float4 _LB_OilPaint;        // x how much the colour changes from stroke to stroke, y how much of the strokes is left in the shadow, z daylight
float4 _LB_OilMask;         // x how much of the strokes is left on a face mask, y how fast lamp light paints over the blue, z the brightest paint, in stops

TEXTURE2D(_LB_OilStrokeMap);
SAMPLER(sampler_LB_OilStrokeMap);

struct LampblackStroke
{
    half3 lean;     // where the paint leans, in world space
    half tone;      // -1 a darker stroke, 1 a lighter one
    half hue;       // -1 a cooler stroke, 1 a warmer one
};

// the three ways the thing itself points, as rows, with the one that points up in the middle. Strokes measured along
// these move and turn with it, so a customer can walk and a door can swing without the paint sliding over them
float3x3 StrokeAxes()
{
    float3x3 m = (float3x3)GetObjectToWorldMatrix();
    float3 a = normalize(m._m00_m10_m20);
    float3 b = normalize(m._m01_m11_m21);
    float3 c = normalize(m._m02_m12_m22);
    float3 up = abs(float3(a.y, b.y, c.y));
    if (up.z > up.x && up.z > up.y) return float3x3(a, c, b);
    if (up.x > up.y) return float3x3(b, a, c);
    return float3x3(a, b, c);
}

// the stroke picture thrown on from three sides (triplanar). On upright sides the strokes run up and down
void StrokeLayer(float3 p, half3 w, out half4 x, out half4 y, out half4 z)
{
    x = SAMPLE_TEXTURE2D(_LB_OilStrokeMap, sampler_LB_OilStrokeMap, p.yz) * w.x;
    y = SAMPLE_TEXTURE2D(_LB_OilStrokeMap, sampler_LB_OilStrokeMap, p.xz + 0.37) * w.y;
    z = SAMPLE_TEXTURE2D(_LB_OilStrokeMap, sampler_LB_OilStrokeMap, p.yx + 0.71) * w.z;
}

LampblackStroke SampleStroke(float3 positionWS, half3 meshNormalWS)
{
    float3x3 axes = StrokeAxes();
    float3 p = mul(axes, positionWS - GetObjectToWorldMatrix()._m03_m13_m23) * _LB_OilStroke.x;
    half3 w = LampblackTriplanar(mul(axes, meshNormalWS));

    // a painter has one brush: far away things get bigger strokes, near ones smaller. There are fixed sizes, each twice
    // the one before, and on the way from one to the next they fade into each other
    float far = clamp(log2(distance(positionWS, _WorldSpaceCameraPos) / 3.0) * 0.75, -1.0, 4.0);
    float size = exp2(-floor(far));
    half4 x, y, z, x2, y2, z2;
    StrokeLayer(p * size, w, x, y, z);
    StrokeLayer(p * size * 0.5, w, x2, y2, z2);
    half bigger = smoothstep(0.2, 0.8, frac(far));
    x = lerp(x, x2, bigger) * 2.0 - w.x;
    y = lerp(y, y2, bigger) * 2.0 - w.y;
    z = lerp(z, z2, bigger) * 2.0 - w.z;

    LampblackStroke s;
    s.lean = mul(half3(0.0, x.r, x.g) + half3(y.r, 0.0, y.g) + half3(z.g, z.r, 0.0), (half3x3)axes);
    s.tone = x.b + y.b + z.b;
    s.hue = x.a + y.a + z.a;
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

// the same for the light on a spot. A third of the stroke counts before the steps, that frays their edges. All of it
// there would break the steps up completely
half OilStops(half3 light, half stopShift)
{
    return OilSteps(log2(max(Luminance(light), 1e-4)) + stopShift * 0.35) + stopShift * 0.65;
}

half4 LampblackOil(InputData inputData, SurfaceData surfaceData, half3 meshNormalWS)
{
    half alpha = surfaceData.alpha;
    BRDFData brdf;
    InitializeBRDFData(surfaceData, brdf);

    // the strokes: they lean the normal, lighten or darken, make the colour warmer or cooler, and tear the highlights
    half amount = 1.0;
#if defined(_LAMPBLACK_MASK)
    amount = _LB_OilMask.x;
#endif
#if defined(_SURFACE_TYPE_TRANSPARENT)
    amount = 0.0;
#endif
    LampblackStroke stroke = SampleStroke(inputData.positionWS, meshNormalWS);
    half3 lean = stroke.lean * amount;
    half3 shineNormal = normalize(inputData.normalWS + lean * (_LB_OilStroke.y + _LB_OilStroke.w));
    inputData.normalWS = normalize(inputData.normalWS + lean * _LB_OilStroke.y);
    half stopShift = stroke.tone * _LB_OilStroke.z * amount;
    half hue = stroke.hue * _LB_OilPaint.x * amount;

    AmbientOcclusionFactor ao = CreateAmbientOcclusionFactor(inputData, surfaceData);
    LampblackLights lights = LampblackGather(inputData, brdf, shineNormal, ao);

    // paint has no metal in it: a metal keeps some of its colour away from the highlight
    half3 albedo = surfaceData.albedo * lerp(1.0, 0.45, surfaceData.metallic);
    albedo *= 1.0 + hue * half3(0.8, 0.05, -1.0);
#if defined(_ALPHAPREMULTIPLY_ON)
    albedo *= alpha;
#endif

    // the shadow is its own colour. Painters keep the dark thin and calm and the light thick, so most of the stroke is gone here
    half occlusion = lerp(1.0, ao.indirectAmbientOcclusion, _LB_OilShadowTint.a) * exp2(stopShift * _LB_OilPaint.y);
    half3 blue = _LB_OilShadowBlue.rgb;
#if defined(_ALPHAPREMULTIPLY_ON)
    blue *= alpha;
#endif
    half3 color = lerp(albedo, blue, _LB_OilShadowBlue.a) * _LB_OilShadowTint.rgb * occlusion;

    // lamp light: how strong it is picks the step, the step picks the colour
    half stops = OilStops(lights.warm, stopShift);
    // the lightest white on the palette, right next to a flame there is no more: past the heart it gets there slower
    // and slower. Only the glass around a flame may glow, as amber as it likes
    half room = max(_LB_OilMask.z - _LB_OilTallow.a, 0.01);
#if defined(_SURFACE_TYPE_TRANSPARENT)
    room += 5.0;
#endif
    half past = max(stops - _LB_OilTallow.a, 0.0);
    stops = min(stops, _LB_OilTallow.a) + room * (1.0 - exp(-past / room));
    half lit = exp2(stops);
    half heart = saturate((stops - _LB_OilEmber.a) / max(_LB_OilTallow.a - _LB_OilEmber.a, 0.01));
#if defined(_SURFACE_TYPE_TRANSPARENT)
    heart = min(heart, 0.35);
#endif
    half3 flame = lerp(_LB_OilEmber.rgb, _LB_OilTallow.rgb, heart);
    half3 warmPaint = albedo * flame;
    // ember added to blue would mix to grey, so where the lamp reaches, the shadow itself turns to the warm colour.
    // It keeps its brightness: a lit wall must never end up darker than the shadow next to it
    half3 warmShadow = warmPaint * (Luminance(color) / max(Luminance(warmPaint), 1e-4));
    color = lerp(warmShadow, color, rcp(1.0 + lit * _LB_OilMask.y)) + warmPaint * lit;

    // the day: light from the whole sky in the shadows, and the sun in steps. Both keep the colour they have
    color += albedo * inputData.bakedGI * (_LB_OilPaint.z * occlusion);
    color += albedo * lights.sun * (exp2(OilStops(lights.sun, stopShift)) / max(Luminance(lights.sun), 1e-4));

    // moonlight stays smooth
    color += albedo * lights.cold * (_LB_OilSteps.z * exp2(stopShift));

    // wet paint
    half3 shine = Luminance(lights.warmShine) * _LB_OilTallow.rgb + lights.coldShine;
    color += min(shine * _LB_OilSteps.w, exp2(_LB_OilMask.z));

    half3 reflected = reflect(-inputData.viewDirectionWS, inputData.normalWS);
    half fresnel = Pow4(1.0 - saturate(dot(inputData.normalWS, inputData.viewDirectionWS)));
    color += EnvironmentBRDFSpecular(brdf, fresnel)
        * GlossyEnvironmentReflection(reflected, inputData.positionWS, brdf.perceptualRoughness, ao.indirectAmbientOcclusion, inputData.normalizedScreenSpaceUV);

    color += surfaceData.emission;
    return half4(color, surfaceData.alpha);
}

#endif
