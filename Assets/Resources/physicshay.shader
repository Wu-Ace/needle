Shader "Needle in a Haystack/Physics Hay" {
SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
 Pass {
  Name "Forward"
  Cull Off
  HLSLPROGRAM
  #pragma target 4.5
  #pragma vertex Vert
  #pragma fragment Frag
  #pragma multi_compile_local _ _PHYS_HAY_STRAWS
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  StructuredBuffer<float2> _PhysHayHeights;
  StructuredBuffer<float> _PhysHayGround;
  StructuredBuffer<uint> _PhysHayChunks;
  float4 _PhysHayOrigin, _PhysHayGrid, _PhysHayStraw, _HayBaseColor, _HayTipColor, _HayDarkColor;
  struct Varyings { float4 pos : SV_POSITION; float3 color : COLOR0; };
  uint HayHash(uint v) { v ^= 0xA3C59AC3u; v *= 2654435769u; v ^= v >> 16; v *= 2654435769u; v ^= v >> 16; return v * 2654435769u; }
  float HayRandom(uint v) { return HayHash(v) / 4294967296.0; }
  float2 SampleCell(int2 cell) {
   cell = clamp(cell, 0, (int)_PhysHayGrid.x - 1);
   uint index = ((cell.y / 32) * (uint)_PhysHayGrid.y + cell.x / 32) * 1024 + (cell.y % 32) * 32 + cell.x % 32;
   return float2(_PhysHayHeights[index].x, _PhysHayGround[index]);
  }
  float2 Surface(float2 grid, out float3 normal) {
   grid -= 0.5; int2 cell = (int2)floor(grid); float2 t = frac(grid);
   float2 a=SampleCell(cell), b=SampleCell(cell+int2(1,0)), c=SampleCell(cell+int2(0,1)), d=SampleCell(cell+1);
   normal=normalize(float3(-lerp(b.x-a.x,d.x-c.x,t.y),_PhysHayOrigin.w,-lerp(c.x-a.x,d.x-b.x,t.x)));
   return lerp(lerp(a,b,t.x),lerp(c,d,t.x),t.y);
  }
  Varyings Vert(uint vertex:SV_VertexID, uint instance:SV_InstanceID) {
   uint chunk=_PhysHayChunks[instance], slots=max(1u,(uint)_PhysHayGrid.z), blade=vertex/6, local=blade/slots;
   uint2 cell=uint2(chunk%(uint)_PhysHayGrid.y,chunk/(uint)_PhysHayGrid.y)*32+uint2(local%32,local/32);
   uint corner=vertex%6; float2 uv=float2(corner==1||corner==2||corner==4,corner==2||corner==4||corner==5);
   uint seed=HayHash(((cell.y*(uint)_PhysHayGrid.x+cell.x)*32+blade%slots)^(uint)_PhysHayStraw.w);
   float height=SampleCell(cell).x; float2 grid=cell+uv; float3 normal;
   #if defined(_PHYS_HAY_STRAWS)
    float generation=height*16.666668+HayRandom(seed+11); seed=HayHash(seed+(uint)floor(generation)*2654435761u);
    grid=cell+float2(HayRandom(seed+1),HayRandom(seed+2));
   #endif
   float2 surface=Surface(grid,normal); float3 pos=_PhysHayOrigin.xyz+float3(grid.x*_PhysHayOrigin.w,surface.x+surface.y,grid.y*_PhysHayOrigin.w);
   float3 color=_HayBaseColor.rgb;
   #if defined(_PHYS_HAY_STRAWS)
    float3 tangent=normalize(cross(normal,abs(normal.z)<0.95?float3(0,0,1):float3(1,0,0))); float angle=HayRandom(seed+3)*6.2831853;
    float3 dir=normalize(tangent*cos(angle)+cross(normal,tangent)*sin(angle)+normal*lerp(-0.05,0.6,HayRandom(seed+4)));
    pos.y-=lerp(-0.01,0.04,HayRandom(seed+6)); pos+=dir*uv.y*lerp(_PhysHayStraw.x,_PhysHayStraw.y,HayRandom(seed+5));
    pos+=normalize(cross(dir,normal))*(uv.x-0.5)*_PhysHayStraw.z*lerp(0.72,1.28,HayRandom(seed+7));
    color=lerp(color,_HayTipColor.rgb,HayRandom(seed+8));
   #endif
   Varyings o; o.pos=TransformWorldToHClip(pos); if(height<0.03) o.pos=float4(0,0,-2,-1); o.color=lerp(_HayDarkColor.rgb,color,saturate(0.34+surface.x/max(1,_PhysHayGrid.w))); return o;
  }
  half4 Frag(Varyings i):SV_Target {return half4(i.color,1);}
  ENDHLSL
 }
}
}