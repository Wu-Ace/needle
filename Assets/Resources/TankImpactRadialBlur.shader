Shader "Tank/ImpactRadialBlur" {
Properties { _Strength("Strength",Float)=1 }
SubShader { Tags { "Queue"="Transparent-30" "RenderPipeline"="UniversalPipeline" }
Pass { Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
float _Strength;
struct V { float4 pos:SV_POSITION;float2 uv:TEXCOORD0; };
V vert(float3 p:POSITION,float2 uv:TEXCOORD0){V o;float3 c=TransformWorldToView(TransformObjectToWorld(float3(0,0,0)));c.xy+=p.xy*length(mul((float3x3)unity_ObjectToWorld,float3(1,0,0)));o.pos=mul(UNITY_MATRIX_P,float4(c,1));o.uv=uv;return o;}
half4 frag(V i):SV_Target {float2 d=i.uv*2-1;float w=saturate(1-dot(d,d));clip(w-.03);float2 uv=GetNormalizedScreenSpaceUV(i.pos);float2 stepUV=d*8*_Strength/_ScaledScreenParams.xy;
half3 col=(SampleSceneColor(uv)+SampleSceneColor(saturate(uv-stepUV))+SampleSceneColor(saturate(uv-2*stepUV)))/3;
return half4(col,w*_Strength*.85);}
ENDHLSL
} } }
