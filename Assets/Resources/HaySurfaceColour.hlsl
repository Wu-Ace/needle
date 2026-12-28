// Both exposed pile surfaces and tunnel cuts use height above local ground.
float3 HaySurfaceColour(float3 dark, float3 baseTint, float3 tipTint,
                       float tipMix, float height, float pileHeight)
{
    return lerp(dark, lerp(baseTint, tipTint, tipMix),
                saturate(0.34 + height / max(1.0, pileHeight)));
}

float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
float CutStraw(float2 p,float3 straw){

 float size=max(.01,straw.y);
 p/=size;
 float tipMix=0;
 for(int k=0;k<13;k++){
   float2 q=p+float2(k*13.27,k*8.51);
   float2 cell=floor(q);
   float angle=hash(cell)*6.283;
   float2 v=frac(q)-.5;
   float2 d=float2(cos(angle),sin(angle));
   float width=.5*straw.z/size*lerp(.72,1.28,hash(cell+19));
   float len=.49*lerp(straw.x/size,1,hash(cell+33));
   float edge=max(abs(dot(v,d))-width,abs(dot(v,float2(-d.y,d.x)))-len);
   float aa=max(.002,.55*fwidth(edge));
   tipMix=lerp(tipMix,hash(cell+41),1-smoothstep(-aa,aa,edge));
 }
 return tipMix;
}
