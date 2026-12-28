Shader "Recovery/SlingBoreWall" {
SubShader { Tags {"RenderPipeline"="UniversalPipeline"} Pass { Cull Off
HLSLPROGRAM
#pragma target 4.5
#pragma vertex vert
#pragma fragment frag
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
float4 _SlingBoreA,_SlingBoreD,_SlingTurn;
float _SlingRoofFall;
#include "HaySurfaceColour.hlsl"
float _TunnelColourHeight,_FaceGround;
float4 _TunnelStraw;
float4 _TunnelBase,_TunnelTip,_TunnelDark;
StructuredBuffer<float2> _BoreHeights;
StructuredBuffer<float> _BoreGround;
float4 _BoreOrigin,_BoreGrid;
float2 columnAt(int2 c){
 c=clamp(c,0,(int)_BoreGrid.x-1);
 uint index=((c.y/32)*(uint)_BoreGrid.y+c.x/32)*1024+(c.y%32)*32+c.x%32;
 return float2(_BoreHeights[index].x,_BoreGround[index]+_BoreOrigin.y);
}
float2 pileAt(float2 xz){
 float2 g=(xz-_BoreOrigin.xz)/_BoreOrigin.w-.5;
 int2 c=(int2)floor(g);
 float2 f=frac(g);
 return lerp(lerp(columnAt(c),columnAt(c+int2(1,0)),f.x),
             lerp(columnAt(c+int2(0,1)),columnAt(c+1),f.x),f.y);
}
struct A {float4 shade:COLOR;float3 p:POSITION;float2 uv:TEXCOORD0;float2 cover:TEXCOORD1;};
struct V {float4 shade:COLOR;float4 p:SV_POSITION;float2 uv:TEXCOORD0;float2 cover:TEXCOORD1;float2 grain:TEXCOORD2;float3 world:TEXCOORD3;};
V vert(A a){
 V o;o.shade=a.shade;
 float3 world=TransformObjectToWorld(a.p);
 bool face=length(TransformObjectToWorldDir(float3(1,0,0),false))>2;
 if(face)o.shade=0;
 float delay=clamp((_SlingBoreD.w-floor(a.uv.x/2)*2)*.022,0,.65);
 float start=min(delay,.60)+.022*(1-a.shade.g);float fall=saturate((_SlingRoofFall-start)/.32);fall*=fall;
 float3 mid=_SlingBoreA.xyz+min(a.uv.x,_SlingTurn.w)*_SlingBoreD.xyz+max(0,a.uv.x-_SlingTurn.w)*_SlingTurn.xyz;
 float originalY=world.y;
 // Unwrap continuously along the tunnel instead of switching projection per triangle.
 o.grain=face?a.p.xy*5.8:a.uv;
 if(!face)world.y-=fall*max(0,world.y-mid.y+2.45);
 o.world=world; o.p=TransformWorldToHClip(world);
 o.uv=float2(face?world.y-_FaceGround:a.cover.y+world.y-originalY,0);
 o.cover=face?float2(1,1):float2(min(a.cover.x,a.cover.y),_SlingBoreD.w+1.9-a.uv.x);
 return o;
}
half4 frag(V i):SV_Target{
 clip(min(i.cover.x,i.cover.y));
 clip(_SlingBoreA.w-.01);
 float2 column=pileAt(i.world.xz);
 float h=i.world.y-column.y;
 clip(min(column.x-.03,min(h,column.x-h+.09)));
 float tipMix=i.shade.r;
 [branch] if(i.shade.b<=.5)tipMix=CutStraw(i.grain,_TunnelStraw.xyz);
 return half4(HaySurfaceColour(_TunnelDark.rgb,_TunnelBase.rgb,_TunnelTip.rgb,
                              tipMix,h,_TunnelColourHeight),1);
}
ENDHLSL
} } }
