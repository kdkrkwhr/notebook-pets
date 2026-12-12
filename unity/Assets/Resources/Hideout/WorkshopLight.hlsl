// Both the solid timber and the painted textiles are baked in room coordinates.
// Keep the ordinary variant for the yard, figures, encounters and player drawings.
half3 WorkshopLight(float3 world, half3 n, half3 pigment, half3 light, half2 lamp)
{
#ifndef WORKSHOP_LIGHT
    return pigment * light;
#else
    float3 p = TransformWorldToObject(world);
    float3 window = p - _RoundPane.xyz;
    half lantern = _WindowRay.z, night = _WindowRay.w;

    // Trace the incoming sun back to the round window. The muntins soften
    // with distance and the pattern follows raised quilts and the woven rug.
    float2 pane = (window.yz - window.x * _WindowRay.xy) / _RoundPane.w;
    float penumbra = .045 + .034 * max(0, window.x);
    half aperture = 1 - smoothstep(.92 - penumbra, .92 + penumbra, length(pane));
    float2 bar = smoothstep(.014, .065 + penumbra, abs(pane));
    half glazing = aperture * (.16h + .84h * bar.x * bar.y);
    float3 incoming = normalize(float3(-1, -_WindowRay.xy));
    half facing = saturate(dot(n, incoming));
    half3 sky = _WindowLight.rgb * _WindowLight.a;
    half3 fill = lerp(half3(.85, .88, .94), half3(.24, .39, .79), night);
    half3 color = pigment * (light * fill + sky * (glazing * (2.8h * facing + .08h)));
    // The glass transmits the sky, while its frame remains opaque.
    half glass = (1 - smoothstep(.001, .009, abs(window.x))) * aperture;
    color += glass * (sky * (.62h + .53h * pigment) + night * half3(.02, .08, .19));

    // Diffuse bounce from the existing lights. Broad warm pools carry the
    // point lights past the paper and bookcase without bleaching the ink.
    float3 reading = p - _ReadingLamp.xyz;
    float3 writing = p - _WritingLamp.xyz;
    float3 a = reading * float3(.62, .54, .57);
    float3 b = writing * float3(.68, .69, .72);
    half glow = .82h * exp2(-dot(a, a)) + .58h * exp2(-dot(b, b));
    // The enamel shade directs a pool of light down onto the open book.
    float2 pool = writing.xz - float2(.26, -.12);
    half table = smoothstep(-.92, -.66, writing.y) * saturate(-writing.y * 2);
    glow += 1.3h * saturate(n.y) * table * exp2(-2.8 * dot(pool, pool));
    color += pigment * half3(1.0, .46, .13) * (glow * lantern);

    // The linen shade glows through its sides. The green enamel shade is
    // opaque, with just a curl of light escaping below the brass rim.
    half linen = smoothstep(-.021, -.006, reading.y);
    half rim = 1 - smoothstep(.005, .053, abs(writing.y));
    color += half3(1.0, .37, .075) * (lantern * lamp.x * linen * 2.18h);
    color += half3(1.0, .58, .17) * (lantern * lamp.y * rim * 2.5h);
    return color;
#endif
}
