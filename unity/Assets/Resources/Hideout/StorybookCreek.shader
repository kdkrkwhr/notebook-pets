Shader "NoteBuddy/Storybook Creek"
{
    Properties
    {
        [NoScaleOffset] _BrushLattice ("Current variation", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "StorybookNoise.hlsl"
        struct VertexData { float3 pos:POSITION; float2 bank:TEXCOORD0; };
        struct Surface { float4 pos:SV_POSITION; float3 world:TEXCOORD0; float2 bank:TEXCOORD1; };
        Surface Vertex(VertexData v)
        {
            Surface o;
            o.world=TransformObjectToWorld(v.pos);
            o.pos=TransformWorldToHClip(o.world);
            o.bank=v.bank;
            return o;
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
            half4 Fragment(Surface i):SV_Target
            {
                // x follows each bend from bank to bank. y runs downstream in metres.
                float t=_Time.y;
                float2 uv=float2(i.bank.x*1.9,i.bank.y);
                float2 current=uv+float2(0,-t*.30);
                float drift=BrushNoise(current*float2(1.6,.94));
                float phaseA=dot(current,float2(3.4,9.1)) + drift*2.7;
                float phaseB=dot(uv,float2(-6.3,13.4))-t*2.37+drift*1.5;
                float crest=sin(phaseA)*.63+sin(phaseB)*.37;
                // Slopes of the two travelling wave fields tilt the actual lighting/reflection normal.
                float2 slope=.023*cos(phaseA)*float2(3.4,9.1)+.012*cos(phaseB)*float2(-6.3,13.4);
                half3 n=normalize(float3(-slope.x,1.,slope.y));
                float edge=min(i.bank.x,1.-i.bank.x);
                float deep=smoothstep(.02,.37,edge+.043*(drift-.5));
                float lap=.48+.52*sin(uv.y*3.5-t*.85+drift*2.4);
                float lace=edge-(.015+.022*lap+.011*(drift-.5));
                float foam=(1.-smoothstep(.002,.014,abs(lace)))*smoothstep(.18,.67,lap);
                float shoal=(1.-smoothstep(.03,.24,edge))*.28;
                half3 color=lerp(half3(.44,.66,.59),half3(.23,.53,.54),deep);
                float eddy=BrushNoise(current*float2(3.1,1.65)+float2(2.9,-3.1)*drift);
                float curl=sin(current.y*24.+uv.x*8.+drift*8.+eddy*2.);
                float rill=smoothstep(.83,.98,curl)*smoothstep(.45,.73,eddy);
                color+=.044*(drift-.5)+.028*(eddy-.5)+half3(.08,.09,.064)*shoal*(.25+.75*crest);
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
                half3 view=GetWorldSpaceNormalizeViewDir(i.world);
                half shimmer=pow(saturate(dot(n,SafeNormalize(sun.direction+view))),40.);
                float broken=smoothstep(.45,.74,BrushNoise(current*float2(3.7,1.7)+4.2));
                float brush=smoothstep(.76,.94,crest)*broken;
                color=lerp(color,half3(.79,.86,.74),saturate(foam*.64+brush*.38+shimmer*.19+rill*.22));
                #ifndef UNITY_COLORSPACE_GAMMA
                    color=SRGBToLinear(color);
                #endif
                half3 daylight=half3(.65,.72,.75)+sun.color*(.37h*sun.shadowAttenuation);
                return half4(color*daylight,1.);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Depth
            half4 Depth(Surface i):SV_Target { return 0; }
            ENDHLSL
        }
    }
}
