Shader "NoteBuddy/Photo Aperture"
{
    Properties { _FocusDepth ("Subject distance in view space", Float) = 6 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment PhotoFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _FocusDepth;
            CBUFFER_END

            // Fixed samples inside a six-blade aperture. A deterministic disc keeps small
            // highlights stable when the photo camera moves or an off-screen image is saved.
            static const float2 ApertureDisc[22] = {
                float2(0.1651, 0.0000), float2(-0.1764, 0.1616), float2(0.0261, -0.2977),
                float2(0.2308, 0.3010), float2(-0.4149, -0.0734), float2(0.3690, -0.2347),
                float2(-0.1275, 0.4743), float2(-0.2644, -0.5090), float2(0.5164, 0.1886),
                float2(-0.5334, 0.2202), float2(0.2813, -0.6011), float2(0.1972, 0.6289),
                float2(-0.5671, -0.3286), float2(0.6977, -0.1534), float2(-0.4473, 0.6362),
                float2(-0.0945, -0.7293), float2(0.5843, 0.4925), float2(-0.8736, 0.0361),
                float2(0.5840, -0.5811), float2(-0.0378, 0.8174), float2(-0.5720, -0.6854),
                float2(0.9194, 0.1237)
            };

            float EyeDistance(float2 uv)
            {
                float raw = SampleSceneDepth(uv);
                return IsPerspectiveProjection() ? LinearEyeDepth(raw, _ZBufferParams) : LinearDepthToEyeDepth(raw);
            }

            half4 PhotoFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 original = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                float depth = EyeDistance(uv);
                float separation = max(0, abs(depth - _FocusDepth) - .48);
                if (IsPerspectiveProjection()) separation *= clamp(_FocusDepth / max(.1, depth), .55, 2.5);
                float blur = smoothstep(0, 3.4, separation);
                if (blur < .015) return original;
                float2 radius = blur * (9.0 / 720.0) * float2(_ScaledScreenParams.y / _ScaledScreenParams.x, 1.0);
                half3 sum = original.rgb;
                float total = 1;
                [unroll] for (int tap = 0; tap < 22; ++tap)
                {
                    float2 sampleUV = saturate(uv + radius * ApertureDisc[tap]);
                    float tapDepth = EyeDistance(sampleUV);
                    half3 light = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, sampleUV).rgb;
                    // Reject foreground and in-focus pigment along the silhouette. Brighter
                    // points contribute a little more, revealing the aperture on highlights.
                    float edge = smoothstep(-1.2, -.12, tapDepth - depth);
                    float focusedEdge = smoothstep(.55, 1.25, abs(tapDepth - depth)) *
                        (1.0 - smoothstep(.35, 1.05, abs(tapDepth - _FocusDepth)));
                    float weight = edge * (1.0 - focusedEdge) * (1.0 + .65 * saturate(Luminance(light) - .4));
                    sum += light * weight;
                    total += weight;
                }
                return half4(sum / total, original.a);
            }
            ENDHLSL
        }
    }
}
