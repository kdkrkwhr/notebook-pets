Shader "NoteBuddy/Window Sunbeam"
{
    Properties { _BeamTint ("Window light", Color) = (1,.82,.58,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" "RenderType"="Transparent" }
        Pass
        {
            Cull Front ZWrite Off ZTest Always
            Blend One OneMinusSrcAlpha
            ColorMask RGB
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex BeamVertex
            #pragma fragment BeamFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BeamTint;
            CBUFFER_END

            struct Varyings { float4 positionCS : SV_POSITION; float3 backOS : TEXCOORD0; float3 backWS : TEXCOORD1; };
            Varyings BeamVertex(float3 positionOS : POSITION)
            {
                Varyings o;
                o.backOS = positionOS;
                o.backWS = TransformObjectToWorld(positionOS);
                o.positionCS = TransformWorldToHClip(o.backWS);
                return o;
            }

            half4 BeamFragment(Varyings i) : SV_Target
            {
                // Integrate the light between the back and front of this finite box. An opaque
                // object inside the shaft only hides the section of light that lies behind it.
                float3 towardEye = GetWorldSpaceNormalizeViewDir(i.backWS);
                float3 direction = TransformWorldToObjectDir(towardEye, false);
                float3 distanceToFace = (.5 - sign(direction) * i.backOS) / max(abs(direction), 1e-6);
                float exitDistance = min(distanceToFace.x, min(distanceToFace.y, distanceToFace.z));
                float backDepth = -TransformWorldToView(i.backWS).z;
                float raw = SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS));
                float sceneDepth = IsPerspectiveProjection() ? LinearEyeDepth(raw, _ZBufferParams) : LinearDepthToEyeDepth(raw);
                float eyeRate = max(.01, dot(towardEye, -GetViewForwardDir()));
                float start = max(0, (backDepth - sceneDepth) / eyeRate);
                float end = min(exitDistance, (backDepth - _ProjectionParams.y) / eyeRate);
                float stepLength = max(0, end - start) / 8.0;
                float density = 0;
                [unroll] for (int tap = 0; tap < 8; ++tap)
                {
                    float3 p = i.backOS + direction * (start + (tap + .5) * stepLength);
                    float axial = saturate(p.z + .5);
                    float radial = length(p.xy * 2.0);
                    float aperture = 1.0 - smoothstep(.46, .98, radial);
                    float paneGlow = .43 + .57 * smoothstep(.018, .20, abs(p.x + p.y * .24));
                    density += aperture * paneGlow * (1.0 - smoothstep(.08, 1.0, axial) * .86);
                }
                half opacity = 1.0 - exp2(-density * stepLength * .24);
                opacity *= _BeamTint.a;
                return half4(_BeamTint.rgb * 1.12h * opacity, opacity);
            }
            ENDHLSL
        }
    }
}
