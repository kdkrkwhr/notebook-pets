#ifndef NOTEBUDDY_STORYBOOK_NOISE
#define NOTEBUDDY_STORYBOOK_NOISE
TEXTURE2D(_BrushLattice); SAMPLER(sampler_BrushLattice);
float PaintHash(float2 p)
{
    float3 q = frac(float3(p.xyx) * float3(.1031,.11369,.13787));
    q += dot(q,q.yzx+19.19);
    return frac((q.x+q.y)*q.z);
}

float BrushNoise(float2 p)
{
    // Periodic 32x32 PaintHash lattice baked with cubic interpolation at eight samples per cell.
    // The texture handles both minification and filtering on integrated GPUs.
    return SAMPLE_TEXTURE2D(_BrushLattice,sampler_BrushLattice,p*(1./32.)).r;
}
#endif
