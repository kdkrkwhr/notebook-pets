Shader "NoteBuddy/Storybook Surface"
{
    Properties
    {
        [MainTexture] _MainTex ("Brushwork", 2D) = "white" {}
        [NoScaleOffset] _BrushLattice ("Pigment variation", 2D) = "gray" {}
        _Cutoff ("Cutout", Float) = -1
        [Enum(Timber,0,Meadow,1,Paving,2,Leaves,3)] _Finish ("Surface", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Culling", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Cull [_Cull]
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "StorybookNoise.hlsl"
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
        CBUFFER_START(UnityPerMaterial)
            float _Finish, _Cutoff, _Cull;
            float4 _RoundPane, _WindowRay, _WindowLight, _ReadingLamp, _WritingLamp;
        CBUFFER_END
        struct Attributes { float3 pos:POSITION; half3 normal:NORMAL; float2 uv:TEXCOORD0; half4 color:COLOR; };
        struct Varyings { float4 pos:SV_POSITION; float3 world:TEXCOORD0; half3 normal:TEXCOORD1;
                          float2 uv:TEXCOORD2; half4 paint:COLOR; };
        float3 Sway(Attributes v)
        {
            // The decorative blades store bend distance in metres and a phase in TEXCOORD0.
            // Their roots have zero bend and receive the same wind in color and depth passes.
            if (_Finish > 2.5)
            {
                float time=_Time.y, gust=sin(v.pos.x*1.23+v.pos.z*.72+time*1.48);
                v.pos.xz += float2(1.,.39)*v.uv.y*(.32+.42*gust+.26*sin(time*2.86+v.uv.x));
            }
            return v.pos;
        }
        Varyings Vertex(Attributes v)
        {
            Varyings o;
            o.world=TransformObjectToWorld(Sway(v));
            o.pos=TransformWorldToHClip(o.world);
            o.normal=TransformObjectToWorldNormal(v.normal);
            o.uv=v.uv;
            o.paint=v.color;
            return o;
        }
        half4 BrushSample(Varyings i)
        {
            if (_Cutoff<0.) return half4(1.,1.,1.,1.);
            half4 tex=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);
            clip(tex.a*i.paint.a-_Cutoff);
            return tex;
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_local_fragment _ WORKSHOP_LIGHT
            #include "WorkshopLight.hlsl"
            half4 Fragment(Varyings i):SV_Target
            {
                half3 tex=BrushSample(i).rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    tex=LinearToSRGB(tex);
                #endif
                half3 brush=tex*i.paint.rgb;
                half3 n=normalize(i.normal);
                float3 p=i.world;
                if (_Finish < .5)
                {
                    // Long fibers along boards, changing direction on posts. Only ochre pigments take the grain.
                    float2 plane=abs(n.y)>.60 ? p.xz : float2(abs(n.z)>.58 ? p.x:p.z,p.y);
                    float2 flow=plane;
                    if(abs(n.y)<.6 && brush.r<.63) flow=plane.yx;
                    float warp=BrushNoise(flow*float2(1.5,3.8));
                    float2 board=flow*float2(1.05,3.6);
                    float2 knot=(frac(board)-float2(.51,.48))*float2(4.3,2.9);
                    float whorl=exp2(-dot(knot,knot)*3.)*smoothstep(.66,.89,PaintHash(floor(board)));
                    float2 grain=float2(flow.x*1.32,flow.y*32.+1.49*warp+2.1*whorl);
                    float fiber=BrushNoise(grain+float2(18,7));
                    float vein=smoothstep(.59,.77,fiber);
                    float timber=smoothstep(.045,.14,brush.r-brush.g)*smoothstep(.055,.16,brush.g-brush.b);
                    timber*=1.-.72*smoothstep(.75,.94,brush.r);
                    brush*=1.+timber*(.071*(warp-.4)-.14*vein-.088*whorl);
                    brush+=timber*.026*smoothstep(.69,.91,BrushNoise(grain*float2(.58,1.96)));
                    // Thin gouache scumbles on painted walls and rounded crowns.
                    brush*=.965+.066*BrushNoise(plane*3.6+.3*warp);
                }
                else if (_Finish < 1.5)
                {
                    float2 q=float2(dot(p.xz,float2(.87,.49)),dot(p.xz,float2(-.49,.87)));
                    float broad=BrushNoise(q*.48+float2(8,19));
                    float pools=BrushNoise(q*1.25+float2(.85,-.51)*broad);
                    float scumble=BrushNoise(q*float2(4.2,8.6)+pools);
                    float field=saturate(.66*broad+.29*pools+.12*scumble);
                    half3 wash=lerp(half3(.36,.50,.40),half3(.66,.72,.49),smoothstep(.09,.95,field));
                    // Keep the grain and local values of the authored lawn under the wash.
                    half luma=dot(brush,half3(.27,.55,.18));
                    wash*=.78h+.36h*luma;
                    half soil=saturate((n.y-.5h)*2.h);
                    brush=lerp(brush,lerp(brush,wash,.83h),soil);
                }
                else if (_Finish < 2.5)
                {
                    float2 q=p.xz+float2(.32,-.24)*p.y;
                    float mineral=BrushNoise(q*5.3);
                    float grit=BrushNoise(q*17.8+mineral);
                    float inclusion=smoothstep(.57,.82,grit)*smoothstep(.38,.67,mineral);
                    brush=brush*(.91+.13*mineral+.045*grit-.10*inclusion)+half3(.015,.011,.008);
                }
                #ifndef UNITY_COLORSPACE_GAMMA
                    brush=SRGBToLinear(brush);
                #endif
                Light sun=GetMainLight(TransformWorldToShadowCoord(p));
                half up=saturate(.5h+.5h*n.y);
                half facing=saturate(dot(n,sun.direction)*.83h+.17h);
                half3 fill=lerp(half3(.44,.42,.44),half3(.65,.69,.68),up);
                half3 light=fill+sun.color*(.53h*facing*sun.shadowAttenuation);
                #if defined(_ADDITIONAL_LIGHTS)
                    uint count=GetAdditionalLightsCount();
                    for(uint j=0;j<count;j++){
                        Light lamp=GetAdditionalLight(j,p);
                        light+=lamp.color*lamp.distanceAttenuation*saturate(dot(n,lamp.direction))*.30h;
                    }
                #endif
                return half4(WorkshopLight(p, n, brush, light, i.uv), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment DepthFragment
            half4 DepthFragment(Varyings i):SV_Target { BrushSample(i); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode"="ShadowCaster" }
            ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "BuddyShadowPosition.hlsl"
            Varyings ShadowVertex(Attributes v)
            {
                Varyings o=Vertex(v);
                o.pos=BuddyShadowPosition(Sway(v),v.normal);
                return o;
            }
            half4 ShadowFragment(Varyings i):SV_Target { BrushSample(i); return 0; }
            ENDHLSL
        }
    }
}
