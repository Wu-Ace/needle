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
  #include "HaySurfaceColour.hlsl"
  TEXTURE2D(_SlingRoofMask);
  SAMPLER(sampler_SlingRoofMask);
  StructuredBuffer<float2> _PhysHayHeights;
  StructuredBuffer<float> _PhysHayGround;
  StructuredBuffer<uint> _PhysHayChunks;
  float4 _PhysHayOrigin, _PhysHayGrid, _PhysHayStraw, _HayBaseColor, _HayTipColor, _HayDarkColor;
  float4 _SlingBoreA,_SlingBoreD,_SlingTurn; float _SlingBoreCollapse,_SlingRoofFall; float4 _SlingGatePoint,_SlingGateAxis; struct Varyings { float3 world:TEXCOORD0; float3 root:TEXCOORD1; float4 pos : SV_POSITION; float3 color : COLOR0; float depth:TEXCOORD2; };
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
   float2 grid=cell+uv; float3 normal;
   #if defined(_PHYS_HAY_STRAWS)
    float generation=HayRandom(seed+11); seed=HayHash(seed+(uint)floor(generation)*2654435761u);
    grid=cell+float2(HayRandom(seed+1),HayRandom(seed+2));
   #endif
   float2 surface=Surface(grid,normal); float3 pos=_PhysHayOrigin.xyz+float3(grid.x*_PhysHayOrigin.w,surface.x+surface.y,grid.y*_PhysHayOrigin.w);
   float3 root=pos; float tipMix=0;
   #if defined(_PHYS_HAY_STRAWS)
    float3 tangent=normalize(cross(normal,abs(normal.z)<0.95?float3(0,0,1):float3(1,0,0))); float angle=HayRandom(seed+3)*6.2831853;
    float3 dir=normalize(tangent*cos(angle)+cross(normal,tangent)*sin(angle)+normal*lerp(-0.05,0.6,HayRandom(seed+4)));
    pos.y-=lerp(-0.01,0.04,HayRandom(seed+6)); pos+=dir*uv.y*lerp(_PhysHayStraw.x,_PhysHayStraw.y,HayRandom(seed+5));
    pos+=normalize(cross(dir,normal))*(uv.x-0.5)*_PhysHayStraw.z*lerp(0.72,1.28,HayRandom(seed+7));
    tipMix=HayRandom(seed+8);
   #endif
   Varyings o; o.world=pos; o.root=root; o.pos=TransformWorldToHClip(pos); o.depth=surface.x;
   #if defined(_PHYS_HAY_STRAWS)
   if(surface.x<.03)o.pos=float4(0,0,-2,-1);
   #endif
   o.color=HaySurfaceColour(_HayDarkColor.rgb,_HayBaseColor.rgb,_HayTipColor.rgb,tipMix,surface.x,_PhysHayGrid.w); return o;
  }
  half4 Frag(Varyings i):SV_Target {// Cut whole stems by their roots so their ends overlap the opening.
  // Clip the interpolated surface, so neighboring cells share the same edge.
  clip(i.depth-.03);
  float3 v=i.root-_SlingBoreA.xyz;if(_SlingBoreA.w>0){
    // Leave exposed groove floors to the ordinary pile renderer. Only cut the
    // vertical transition into a suspended span, including interpolated edges.
    for(int leg=0;leg<2;leg++){
      float offset=leg==0?0:_SlingTurn.w;
      float end=leg==0?min(_SlingTurn.w,_SlingBoreD.w):_SlingBoreD.w;
      if(end<=offset)continue;
      float3 dir=leg==0?_SlingBoreD.xyz:_SlingTurn.xyz;
      float3 local=v-offset*_SlingBoreD.xyz;
      float t=clamp(dot(local,dir),0,end-offset);
      float delay=clamp((_SlingBoreD.w-floor((offset+t)/2)*2)*.022,0,.60);
      float fall=saturate((_SlingRoofFall-delay-.022)/.32);fall*=fall;
      
      float rim=_SlingBoreA.w+.022*sin(dot(i.root,float3(8,13,6)))+.014*sin(dot(i.root,float3(-17,7,15)));
      #if defined(_PHYS_HAY_STRAWS)
       rim-=.065;
      #endif
      // Undo the wall compression before cutting the opening.
      float3 delta=local-t*dir;
      delta.y=(delta.y+2.45*fall)/max(.01,1-fall);
      // Only fragments inside the opening need the five roof samples.
      [branch] if(dot(delta,delta)<rim*rim && fall<.97){
        float2 roofUV=(i.root.xz-_PhysHayOrigin.xz)/(_PhysHayOrigin.w*_PhysHayGrid.x);
        float roof=SAMPLE_TEXTURE2D_LOD(_SlingRoofMask,sampler_SlingRoofMask,roofUV,0).r;
        // A steep transition can span neighboring cells outside the suspended column.
        // Include its footprint. The radial test still preserves the groove floor.
        float2 stepUV=1.25/_PhysHayGrid.x;
        roof=max(roof,SAMPLE_TEXTURE2D_LOD(_SlingRoofMask,sampler_SlingRoofMask,roofUV+stepUV,0).r);
        roof=max(roof,SAMPLE_TEXTURE2D_LOD(_SlingRoofMask,sampler_SlingRoofMask,roofUV-stepUV,0).r);
        stepUV.y=-stepUV.y;
        roof=max(roof,SAMPLE_TEXTURE2D_LOD(_SlingRoofMask,sampler_SlingRoofMask,roofUV+stepUV,0).r);
        roof=max(roof,SAMPLE_TEXTURE2D_LOD(_SlingRoofMask,sampler_SlingRoofMask,roofUV-stepUV,0).r);
        if(roof>.01)discard;
      }
    }
  }float3 color=i.color;
    #if !defined(_PHYS_HAY_STRAWS)
    float3 n=cross(ddx(i.world),ddy(i.world));
    float steep=1-abs(n.y)/max(length(n),1e-9);
    if(steep>.55){
      float2 uv=float2(abs(n.x)>abs(n.z)?i.world.z:i.world.x,i.world.y);
      float straw=CutStraw(uv,_PhysHayStraw.xyz);
      color=lerp(color,HaySurfaceColour(_HayDarkColor.rgb,_HayBaseColor.rgb,_HayTipColor.rgb,straw,i.depth,_PhysHayGrid.w),smoothstep(.55,.85,steep));
    }
    #endif
    if(_SlingGatePoint.w>0){
      float3 fromGate=i.world-_SlingGatePoint.xyz;
      float depth=dot(fromGate,_SlingGateAxis.xyz);
      float r=length(fromGate-depth*_SlingGateAxis.xyz);
      float feather=max(fwidth(r),.015);
      float disk=1-smoothstep(2.1-feather,2.1+feather,r);
      float edge=smoothstep(1.94,2.02,r);
      float depthFade=1-smoothstep(5,8,abs(depth));
      color=lerp(color,float3(.48,.92,1),disk*depthFade*lerp(.37,.78,edge));
    }
    return half4(color,1);}
  ENDHLSL
 }
}
}