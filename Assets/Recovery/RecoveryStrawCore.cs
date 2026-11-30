using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

// An independently constructed opaque interior, derived only from functional
// cell occupancy. It prevents seeing buried props through the sampled blades.
public sealed class RecoveryStrawCore
{
 Mesh mesh;Material material;uint revision=uint.MaxValue;float updatedAt=-100;HayDomeLayout cached;
 public bool Operational=>mesh&&material&&material.shader.isSupported;
 public int TriangleCount=>mesh?mesh.triangles.Length/3:0;
 public void Draw(HayDomeRenderer dome)
 {
  if(!material)material=RecoveryArt.Bundle.LoadAsset<Material>("assets/built/originalstrawcore.mat");
  if(!material||!material.shader.isSupported)return;
  if(mesh==null||dome.Layout.center!=cached.center||((revision!=dome.MeshPileStateVersion)&&Time.unscaledTime-updatedAt>.12f))Build(dome);
  if(mesh)Graphics.DrawMesh(mesh,Matrix4x4.identity,material,dome.gameObject.layer,null,0,null,ShadowCastingMode.Off,false);
 }
 void Build(HayDomeRenderer dome)
 {
  var layout=dome.Layout;int count=dome.CellCount,angles=layout.cellGrid.x,rings=layout.cellGrid.y;
  var masks=new uint[count];var tops=new float[count];
  for(int cell=0;cell<count;cell++){masks[cell]=dome.GetCellVerticalOccupancy(cell);tops[cell]=Mathf.Pow(Mathf.Clamp01(dome.GetCellRemaining01(cell)),layout.DepthExponent);}
  var vertices=new List<Vector3>();var normals=new List<Vector3>();var triangles=new List<int>();
  bool Filled(int cell,int slice)=>cell>=0&&cell<count&&slice>=0&&slice<16&&(masks[cell]&(1u<<slice))!=0&&tops[cell]>slice/16f+.00001f;
  Vector3 Point(int cell,int ring,float radial,int angular,float level)
  {
   float unit=layout.SampleRadius(ring,radial);float radius=unit*layout.radius;
   float angle=angular/(float)layout.AnglesPerPile*Mathf.PI*2;
   float height=layout.height*Mathf.Sqrt(Mathf.Max(0,1-unit*unit));
   return layout.CenterForCell(cell)+new Vector3(Mathf.Cos(angle)*radius,Mathf.Max(0,level*height-.075f),Mathf.Sin(angle)*radius);
  }
  void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,bool surface,Vector3 center)
  {
   int start=vertices.Count;vertices.Add(a);vertices.Add(b);vertices.Add(c);vertices.Add(d);
   var normal=Vector3.Cross(b-a,c-a).normalized;
   foreach(var p in new[]{a,b,c,d}){var q=p-center;normals.Add(surface?new Vector3(q.x/(layout.radius*layout.radius),Mathf.Max(.001f,q.y)/(layout.height*layout.height),q.z/(layout.radius*layout.radius)).normalized:normal);}
   triangles.Add(start);triangles.Add(start+1);triangles.Add(start+2);triangles.Add(start);triangles.Add(start+2);triangles.Add(start+3);
  }
  for(int cell=0;cell<count;cell++)
  {
   int ring=cell/angles;int global=cell%angles;int angular=layout.LocalAngular(cell);var center=layout.CenterForCell(cell);
   if(ring>=rings)continue;
   for(int slice=0;slice<16;slice++)
   {
    if(!Filled(cell,slice))continue;float bottom=slice/16f,top=Mathf.Min((slice+1)/16f,tops[cell]);
    var a=Point(cell,ring,0,angular,bottom);var b=Point(cell,ring,1,angular,bottom);var c=Point(cell,ring,1,angular+1,bottom);var d=Point(cell,ring,0,angular+1,bottom);
    var aa=Point(cell,ring,0,angular,top);var bb=Point(cell,ring,1,angular,top);var cc=Point(cell,ring,1,angular+1,top);var dd=Point(cell,ring,0,angular+1,top);
    if(!Filled(cell,slice+1))Quad(aa,bb,cc,dd,true,center);
    if(slice>0&&!Filled(cell,slice-1))Quad(d,c,b,a,false,center);
    if(!Filled(ring*angles+layout.AdjacentAngular(global,-1),slice))Quad(a,b,bb,aa,false,center);
    if(!Filled(ring*angles+layout.AdjacentAngular(global,1),slice))Quad(c,d,dd,cc,false,center);
    if(ring+1>=rings||!Filled(cell+angles,slice))Quad(b,c,cc,bb,false,center);
    if(ring>0&&!Filled(cell-angles,slice))Quad(d,a,aa,dd,false,center);
   }
  }
  if(mesh)Object.Destroy(mesh);mesh=new Mesh{name="Original occupancy-based straw interior",indexFormat=IndexFormat.UInt32};mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();cached=layout;revision=dome.MeshPileStateVersion;updatedAt=Time.unscaledTime;
 }
 public void Dispose(){if(mesh)Object.Destroy(mesh);}
}
