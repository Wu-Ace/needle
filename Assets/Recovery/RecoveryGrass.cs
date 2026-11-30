using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

// Only presentation is replaced. The recovered game owns the logical IDs,
// excavation masks, pickup rays, rewards, network state and gift commands.
public sealed class RecoveryGrass : MonoBehaviour
{
 [Serializable] class MeshLibrary {public MeshRecord[] meshes;}
 [Serializable] class MeshRecord {public string name;public int lod,variant;public Vector3[] vertices;public int[] triangles;public Vector2[] uv;}
 [StructLayout(LayoutKind.Sequential)] struct Straw {public Vector4 rootLength,directionWidth,color;public uint cell,logical;public float height,ordinal;}
 static readonly Dictionary<HayDomeRenderer,RecoveryGrass> instances=new Dictionary<HayDomeRenderer,RecoveryGrass>();
 static Mesh pickupMesh;
 public static Mesh PickupMesh
 {
  get
  {
   if(pickupMesh)return pickupMesh;if(!RecoveryArt.Ready)return null;
   var json=RecoveryArt.Bundle.LoadAsset<TextAsset>("assets/art/straw-meshes.json");var record=Array.Find(JsonUtility.FromJson<MeshLibrary>(json.text).meshes,r=>r.variant==0&&r.lod==0);
   int vertexCount=record.vertices.Length;var vertices=new Vector3[vertexCount*2];var uv=new Vector2[vertexCount*2];for(int i=0;i<vertexCount;i++){var p=record.vertices[i];p.z-=.5f;vertices[i]=vertices[i+vertexCount]=p;uv[i]=uv[i+vertexCount]=record.uv[i];}
   var triangles=new int[record.triangles.Length*2];Array.Copy(record.triangles,triangles,record.triangles.Length);
   for(int i=0;i<record.triangles.Length;i+=3){int j=i+record.triangles.Length;triangles[j]=record.triangles[i+2]+vertexCount;triangles[j+1]=record.triangles[i+1]+vertexCount;triangles[j+2]=record.triangles[i]+vertexCount;}
   pickupMesh=new Mesh{name="Original Blender pickup straw"};pickupMesh.vertices=vertices;pickupMesh.triangles=triangles;pickupMesh.uv=uv;pickupMesh.RecalculateNormals();pickupMesh.RecalculateBounds();return pickupMesh;
  }
 }
 const int ChunkSize = 8192;
 readonly Straw[] batch = new Straw[ChunkSize];
 readonly HashSet<int> rare = new HashSet<int>();
 int cursor, sampleCount, layers, filled;
 bool building, lobby, winter, layeredFarm;
 double buildCpuMs;
 readonly Color snow = new Color(.87f,.91f,.94f);
 readonly List<ComputeBuffer> chunks=new List<ComputeBuffer>();
 readonly List<int> chunkCounts=new List<int>();
 HayDomeRenderer dome;Mesh mesh;Material material;HayDomeLayout cached;
 public int ChunkCount=>chunks.Count;
 int count;float lastBuild=-100;int rareCount=-1;uint lastVersion;double buildMs;
 public int DrawnCount=>count;
 public double BuildMilliseconds=>buildMs;
 public bool Operational=>material&&material.shader.isSupported&&chunks.Count>0&&count>0;
 public int CoreTriangleCount=>0;
 public static bool TryRender(HayDomeRenderer owner,MaterialPropertyBlock properties)
 {
  if(!RecoveryArt.Ready||SearchPileModes.UsesMeshPile(owner.PileMode))return false;
  if(!instances.TryGetValue(owner,out var component)||component==null)
  {component=owner.gameObject.AddComponent<RecoveryGrass>();component.dome=owner;instances[owner]=component;}
  return component.Draw(properties);
 }
 bool Draw(MaterialPropertyBlock properties)
 {
  if(!material)
  {
   material=RecoveryShaderMigration.ProceduralStrawMaterial;
   if(!material)throw new InvalidOperationException("Independent procedural straw shader is missing");
  }
  if(!material.shader.isSupported)return false;
  var layout=dome.Layout;
  bool changed = layout.seed!=cached.seed || layout.strandCount!=cached.strandCount || layout.radius!=cached.radius ||
      layout.height!=cached.height || layout.center!=cached.center || layout.cellGrid!=cached.cellGrid || rareCount!=dome.RareLogicalIndices.Count;
  if (changed || (!building && count==0 && layout.strandCount>0) ||
      (!building && HayDomeRenderer.ColumnSettling && lastVersion!=dome.MeshPileStateVersion && Time.unscaledTime-lastBuild>1f))
      BeginBuild(layout);
  if (building) BuildSlice(layout);
  if(count==0)return true;
  properties.SetVector("_ResetPileGrowth", new Vector4(layout.center.y, RecoveryPileResetCue.PileDrawdown, 0f, 0f));
  var draw=new RenderParams(material){worldBounds=dome.WorldBounds,matProps=properties,layer=gameObject.layer,shadowCastingMode=ShadowCastingMode.Off,receiveShadows=false};
  for(int i=0;i<chunks.Count;i++)
  {
   properties.SetBuffer("_OriginalStraws",chunks[i]);
   Graphics.RenderPrimitives(draw,MeshTopology.Triangles,6,chunkCounts[i]);
  }
  return true;
 }
 void ReleaseChunks(){foreach(var buffer in chunks)buffer.Release();chunks.Clear();chunkCounts.Clear();}
 void BeginBuild(HayDomeLayout layout)
 {
  ReleaseChunks();
  count=filled=cursor=0;
  buildCpuMs=0;
  cached=layout;
  rare.Clear();
  foreach (int id in dome.RareLogicalIndices) rare.Add(id);
  rareCount=dome.RareLogicalIndices.Count;
  lastVersion=dome.MeshPileStateVersion;
  lobby=gameObject.scene.name=="Lobby";
  winter=RecoveryWinter.Applies(gameObject.scene);
  layeredFarm=gameObject.scene.name=="NeedleInAHaystack" &&
      dome.PileMode==SearchPileMode.NeedleInHay &&
      HaystackDirector.ActiveLocalDirector is { UsesPhysicsPile: false, FarmTasksActive: true };
  bool lowMemory=SystemInfo.graphicsMemorySize>0 && SystemInfo.graphicsMemorySize<3072;
  int budget=lobby ? 160000 : lowMemory ? 130000 : 240000;
  if(layeredFarm) budget=lowMemory ? 520000 : 1200000;
  int cells=Mathf.Max(1,dome.CellCount);
  layers=Mathf.Max(1,budget/cells);
  sampleCount=Mathf.Min(layout.strandCount,layers*cells);
  building=true;
 }
 void BuildSlice(HayDomeLayout layout)
 {
  var timer=System.Diagnostics.Stopwatch.StartNew();
  int cells=Mathf.Max(1,dome.CellCount);
  int limit=sampleCount+rareCount;
  while(cursor<limit)
  {
   int i=cursor++, logical;
   if(i>=sampleCount) logical=dome.RareLogicalIndices[i-sampleCount];
   else
   {
    if(lobby || sampleCount==layout.strandCount) logical=layout.strandCount-1-i;
    else
    {
     int cell=i%cells, layer=i/cells;
     int capacity=HayDomeRenderer.GetCellStrandCapacity(cell,cells,layout.strandCount);
     // Visit each cell across its whole depth so excavated areas still expose straw.
     int ordinal=capacity-1-(int)((long)layer*capacity/layers);
     logical=ordinal*cells+cell;
    }
    if(rare.Contains(logical))continue;
   }
   if(!dome.TryGetStrandGeometry(logical,out var geometry))continue;
   var pose=dome.PoseFromGeometry(in geometry);
   int cap=HayDomeRenderer.GetCellStrandCapacity(pose.CellIndex,cells,layout.strandCount);
   Color color=StrandColor(dome,in geometry);
   if(layeredFarm && dome.ResolveFiniteRarity(logical)==HayRarity.Common)
     color=Color.Lerp(new Color(.37f,.16f,.035f),new Color(.97f,.59f,.13f),((geometry.HashState >> 8) & 255u)/255f);
   if(winter && !layeredFarm && geometry.LocalHeight>layout.height*.55f && (geometry.HashState&7u)<6u)
     color=Color.Lerp(color,snow,Mathf.InverseLerp(layout.height*.55f,layout.height*.95f,geometry.LocalHeight)*.88f);
   float sampleWidth = layeredFarm ? 1.35f : 2.8f;
   float width=sampleCount<layout.strandCount ? pose.Width*sampleWidth : pose.Width;
   batch[filled++]=new Straw{rootLength=new Vector4(pose.Root.x,pose.Root.y,pose.Root.z,layeredFarm ? pose.Length*1.4f : pose.Length),
      directionWidth=new Vector4(pose.Direction.x,pose.Direction.y,pose.Direction.z,width),color=color,cell=(uint)pose.CellIndex,
      logical=(uint)logical,height=geometry.LocalHeight/Mathf.Max(.0001f,geometry.DomeSurface),ordinal=(logical/cells+.5f)/Mathf.Max(1,cap)};
   if(filled==ChunkSize){Upload(batch,filled);filled=0;}
   if((cursor & 511)==0 && timer.Elapsed.TotalMilliseconds>=3 && (count>0 || filled>=2048))break;
  }
  if((cursor>=limit || count==0) && filled>0){Upload(batch,filled);filled=0;}
  buildCpuMs+=timer.Elapsed.TotalMilliseconds;
  if(cursor>=limit)
  {
   building=false;lastBuild=Time.unscaledTime;buildMs=buildCpuMs;
   Debug.Log("[IndependentStraw] fullLogicalCount="+layout.strandCount+"; poses="+count+"; chunks="+chunks.Count+"; triangles="+(2L*count)+"; generationMs="+buildMs.ToString("F1")+"; progressive=True");
  }
 }
 void Upload(Straw[] data,int size)
 {
  var buffer=new ComputeBuffer(size,64);buffer.SetData(data,0,0,size);chunks.Add(buffer);chunkCounts.Add(size);count+=size;
 }
 internal static Color StrandColor(HayDomeRenderer dome,in HayStrandGeometry geometry)
 {
  int logical=geometry.LogicalIndex;
  Color color=Color.Lerp(new Color(.43f,.25f,.065f),new Color(.82f,.61f,.24f),Mathf.Clamp01(.28f+geometry.LocalHeight/Mathf.Max(.01f,dome.Layout.height)*.65f+(logical%23)/90f));
  switch(dome.ResolveFiniteRarity(logical)){case HayRarity.Gold:color=dome.GoldRarityColor;break;case HayRarity.Lapis:color=dome.LapisRarityColor;break;case HayRarity.Diamond:color=dome.DiamondRarityColor;break;}
  return color;
 }
 public int VisibleSampleCount()
 {
  int shown=0;var layout=dome.Layout;int cells=dome.CellCount;
  for(int cell=0;cell<cells;cell++){int cap=HayDomeRenderer.GetCellStrandCapacity(cell,cells,layout.strandCount),samples=dome.GetRenderedCellStrandCapacity(cell);for(int i=0;i<samples;i++){int id=dome.ResolveRenderedLogicalStrandIndex(cell,i);int ordinal=id/cells;if((ordinal+.5f)/Mathf.Max(1,cap)<=dome.GetCellRemaining01(cell)&&dome.IsStrandVisible(id)&&dome.TryGetStrandPose(id,out var p)&&dome.IsStrandInOccupiedSlice(p))shown++;}}
  return shown;
 }
 void OnDestroy(){ReleaseChunks();if(mesh)Destroy(mesh);if(dome)instances.Remove(dome);}
}

