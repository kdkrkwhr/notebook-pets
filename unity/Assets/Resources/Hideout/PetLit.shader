Shader "NoteBuddy/Buddy Toon"
{
    Properties
    {
        [MainColor] _BaseColor ("Recipe color", Color) = (1,1,1,1)
        _CoatAccent ("Coat marking color", Color) = (1,1,1,1)
        _VertexPigment ("Mesh pigment", Float) = 0
        _Satin ("Satin finish", Range(0,1)) = 0
        _HitFlash ("Impact flash", Range(0,1)) = 0
        _CoatPattern ("Coat marking", Float) = 0
        _ReferenceField ("Pigment field", 2D) = "white" {}
        _ReferenceFit ("Reference anchors", Vector) = (0,0,0,0)
        _ReferenceCoat ("Reference markings", Float) = 0
        _CoiledCoat ("Coiled body markings", Float) = 0
        _MuzzleHeight ("Muzzle center", Float) = 0
        _OutlineColor ("Silhouette ink", Color) = (.26,.17,.15,1)
        _OutlinePixels ("Silhouette width (pixels)", Range(0,3)) = 1.2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _OutlineColor;
            float _OutlinePixels;
            half4 _CoatAccent;
            float _CoatPattern;
            float4 _ReferenceFit;
            float _VertexPigment;
            float _Satin;
            float _HitFlash;
            float _ReferenceCoat;
            float _CoiledCoat;
            float _MuzzleHeight;
        CBUFFER_END
        TEXTURE2D(_ReferenceField);
        SAMPLER(sampler_ReferenceField);
        struct Attributes { float3 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 paint : COLOR; };
        struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; half3 pigment : TEXCOORD3; };
        Varyings Vertex(Attributes input)
        {
            Varyings output;
            output.positionWS = TransformObjectToWorld(input.positionOS);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.uv = input.uv;
            output.pigment=input.paint.rgb;
            #ifndef UNITY_COLORSPACE_GAMMA
                output.pigment=SRGBToLinear(output.pigment);
            #endif
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            return output;
        }
        ENDHLSL
        Pass
        {
            Name "Buddy color"
            Tags { "LightMode"="UniversalForward" }
            Stencil { Ref 1 WriteMask 1 Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment ColorFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            half4 ColorFragment(Varyings input) : SV_Target
            {
                half3 n = normalize(input.normalWS);
                Light key = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half facing = dot(n, key.direction);
                half band = smoothstep(-.12h, .26h, facing) * key.shadowAttenuation;
                half3 shade = half3(.67h, .61h, .68h);
                half3 light = lerp(shade, half3(.72h,.74h,.76h) + key.color * .28h, band);
                #if defined(_ADDITIONAL_LIGHTS)
                    uint count = GetAdditionalLightsCount();
                    for (uint i = 0; i < count; ++i)
                    {
                        Light lamp = GetAdditionalLight(i, input.positionWS);
                        light += lamp.color * lamp.distanceAttenuation * saturate(dot(n, lamp.direction)) * .18h;
                    }
                #endif
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half rim = pow(1.h - saturate(dot(view, n)), 3.h) * saturate(.4h + facing);
                // A little warm paper lifts saturated pigment while preserving ink and white catchlights.
                half3 pigment = _BaseColor.rgb * lerp(half3(1,1,1),input.pigment,_VertexPigment);
                // Front-facing UVs follow the curved skin, with the source and model eyes aligned.
                // Fade to the coat at the flanks instead of repeating a face on the back.
                if (_ReferenceFit.x > 0.)
                {
                    float a = (input.uv.x-.5)*6.283185;
                    float h = input.uv.y;
                    float d = h-_ReferenceFit.z;
                    float ratio = d > 0 ? _ReferenceFit.y / max(.1,1.-_ReferenceFit.z) :
                        (1.-_ReferenceFit.y) / max(.1,_ReferenceFit.z);
                    float2 source = float2(.5+.36*sin(a),_ReferenceFit.y-d*ratio);
                    float weight = smoothstep(.02,.56,cos(a));
                    if (_ReferenceFit.w > 1.5)
                    {
                        source = float2(.5+.62*sin(a),.5+(.405-h)*4.3);
                        weight *= 1.-smoothstep(.45,.5,max(abs(source.x-.5),abs(source.y-.5)));
                    }
                    else
                    {
                        // Suppress residual eyes and mouth while keeping independent cheek pigments.
                        weight *= .25+.75*smoothstep(.037,.14,abs(d)+.16*abs(a));
                        if (_ReferenceFit.w > .5) weight *= smoothstep(.35,.65,h);
                    }
                    half3 dye = SAMPLE_TEXTURE2D(_ReferenceField,sampler_ReferenceField,saturate(source)).rgb;
                    pigment = lerp(pigment,dye,weight*_ReferenceFit.x);
                }
                if (_CoatPattern > .5)
                {
                    float2 p = float2(abs(input.uv.x-.5)*2., input.uv.y);
                    float dist;
                    if (_CoatPattern < 1.5) dist = length((p-float2(0,.34))/float2(.35,.28))-1.;
                    else if (_CoatPattern < 2.5) dist = length((p-float2(0,.83))/float2(.095,.27))-1.;
                    else if (_CoatPattern < 3.5)
                    {
                        float taper = smoothstep(.17,.48,p.x);
                        float stripe = abs(frac(p.y*5.+.29*cos(p.x*4.))-.5);
                        dist = max(.15-p.x,stripe-.125*taper);
                    }
                    else if (_CoatPattern < 4.5)
                    {
                        float2 cell = float2(input.uv.x*14.,p.y*5.);
                        cell.x += .5*fmod(floor(cell.y),2.);
                        dist = max(.24-p.x,length(frac(cell)-.5)-.24);
                    }
                    else dist = length((p-float2(.16,.72))/float2(.26,.115))-1.;
                    if (_CoiledCoat > .5 && _CoatPattern < 1.5)
                        dist = max(p.x-.30+.038*sin(p.y*13.), p.y-.73);
                    if (_ReferenceCoat > .5 && _CoatPattern > 2.5 && _CoatPattern < 3.5)
                    {
                        // Short tapered strokes run from the spine onto the flanks.
                        float wave = abs(frac(input.uv.y*4.4 + .88*p.x + .09*sin(13.*p.x))-.5);
                        float sideInk = max(.27-p.x, wave-.105*smoothstep(.27,.58,p.x));
                        float t = saturate((p.y-.74)/.27);
                        float forehead = abs(p.x - (.024+.11*t+.016*sin(t*6.)));
                        forehead -= .021*smoothstep(0.,.30,t)*(1.-.55*t);
                        float brow = abs(p.x - (.13+.20*t)) - .022*smoothstep(0.,.37,t);
                        dist = min(sideInk, max(.74-p.y,min(forehead,brow)));
                    }
                    float edge = max(fwidth(dist),.004);
                    pigment = lerp(pigment,_CoatAccent.rgb,1.-smoothstep(-edge,edge,dist));
                }
                if (_CoiledCoat > .5 && _CoatPattern > .5 && _CoatPattern < 1.5)
                {
                    float2 p = float2(abs(input.uv.x-.5)*2.,input.uv.y);
                    float band = abs(frac(p.y*19.+.24*cos(p.x*6.))-.5);
                    float belly = (1.-smoothstep(.22,.29,p.x))*(1.-smoothstep(.69,.74,p.y));
                    pigment *= 1.-.26*belly*(1.-smoothstep(.035,.09,band));
                }
                if (_MuzzleHeight > 0.)
                {
                    float2 delta = float2(abs(input.uv.x-.5)-.034,input.uv.y-_MuzzleHeight);
                    float d = length(delta/float2(.068,.058));
                    pigment = lerp(pigment,lerp(_BaseColor.rgb,half3(1.,.9,.77),.43),1.-smoothstep(.88,1.,d));
                }
                half value = max(pigment.r, max(pigment.g, pigment.b));
                half chroma = value - min(pigment.r, min(pigment.g, pigment.b));
                half softness = lerp(.14h,.035h,saturate(_ReferenceCoat)) * smoothstep(.12h, .52h, value) * saturate(chroma * 3.h);
                half3 color = lerp(pigment, half3(1.h, .92h, .84h), softness) * light;
                color += rim * (.025h + .06h * _BaseColor.rgb);
                // Broad reflections describe the curved cheeks and leaf folds within a single toon band.
                if (_Satin > 0.h)
                {
                    half3 halfDir = SafeNormalize(view + key.direction);
                    half sheen = pow(saturate(dot(n,halfDir)), 16.h);
                    half wrap = saturate(.55h*facing + .25h*n.y + .45h);
                    half3 finish = color * lerp(half3(.68h,.74h,.80h),half3(1.08h,1.07h,1.04h),wrap);
                    finish += (.115h * sheen * key.shadowAttenuation + .035h * rim) * light * smoothstep(.03h,.20h,value);
                    color = lerp(color,finish,_Satin);
                }
                return half4(lerp(color,half3(1,1,1),saturate(_HitFlash)), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Buddy silhouette"
            Tags { "LightMode"="BuddySilhouette" }
            Cull Front ZWrite Off
            // Only the outside contour gets ink, even where rounded parts and eyes overlap.
            Stencil { Ref 1 ReadMask 1 Comp NotEqual }
            HLSLPROGRAM
            #pragma vertex OutlineVertex
            #pragma fragment OutlineFragment
            float4 OutlineVertex(Attributes input) : SV_POSITION
            {
                Varyings v = Vertex(input);
                float2 normalVS = TransformWorldToViewDir(v.normalWS).xy;
                float2 offset = normalVS * rsqrt(max(dot(normalVS,normalVS), .0001));
                offset.y *= _ProjectionParams.x;
                v.positionCS.xy += offset * (2.0 * _OutlinePixels / _ScaledScreenParams.xy) * v.positionCS.w;
                return v.positionCS;
            }
            half4 OutlineFragment() : SV_Target { return _OutlineColor; }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0 ZWrite On
            HLSLPROGRAM
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "BuddyShadowPosition.hlsl"
            float4 ShadowVertex(Attributes input) : SV_POSITION { return BuddyShadowPosition(input.positionOS, input.normalOS); }
            half4 ShadowFragment() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
