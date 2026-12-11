#ifndef NOTE_BUDDY_SHADOW_POSITION_INCLUDED
#define NOTE_BUDDY_SHADOW_POSITION_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
float3 _LightDirection;
float3 _LightPosition;

float4 BuddyShadowPosition(float3 positionOS, float3 normalOS)
{
    float3 world = TransformObjectToWorld(positionOS);
    float3 normal = TransformObjectToWorldNormal(normalOS);
    #if _CASTING_PUNCTUAL_LIGHT_SHADOW
        float3 direction = normalize(_LightPosition - world);
    #else
        float3 direction = _LightDirection;
    #endif
    return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(world, normal, direction)));
}
#endif
