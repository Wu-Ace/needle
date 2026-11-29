using UnityEngine;
using System.Collections.Generic;

// Independent deterministic landscape recipe; keep the central play surface intact.
public static class RecoveryLandscape
{
 static readonly HashSet<int> terrains=new HashSet<int>();
 static readonly HashSet<int> objects=new HashSet<int>();
 internal static Terrain PreparedFarm { get; private set; }
 public static System.Collections.IEnumerator Refresh()
 {
  RecoveryPond.Refresh();
  RecoverySceneryRemoval.Refresh();
  Terrain farmTerrain = null;
  foreach(var t in Terrain.activeTerrains)
  {
   if(!t || !t.terrainData || !terrains.Add(t.GetInstanceID())) continue;
   yield return null;
   if(!t || !t.terrainData)continue;
   var d=Object.Instantiate(t.terrainData);t.terrainData=d;
   var collider=t.GetComponent<TerrainCollider>();if(collider)collider.terrainData=d;
   int a=d.alphamapResolution,l=d.alphamapLayers;
   bool winter=RecoveryWinter.Applies(t.gameObject.scene);
   if(winter)RecoveryWinter.ApplyGround(t);
   if(l>1 && (!winter || t.name=="Compact Nature Terrain")){var weights=new float[a,a,l];for(int z=0;z<a;z++)for(int x=0;x<a;x++){
    float u=(float)x/(a-1),v=(float)z/(a-1);
    float curve=.28f+.12f*Mathf.Sin(v*5.2f+.6f);
    float road=1-Mathf.SmoothStep(.012f,.037f,Mathf.Abs(u-curve));
    float meadow=.12f*Mathf.PerlinNoise(u*19+31,v*19+67);
    if(winter){
     road=t.name=="Compact Nature Terrain" ? 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.009f,.023f,Mathf.Abs(u-curve))) : 0;
     meadow*=.25f;
    }
    weights[z,x,0]=1-Mathf.Clamp01(road+meadow);weights[z,x,1]=Mathf.Clamp01(road+meadow);
   }d.SetAlphamaps(0,0,weights);}
   // Preserve authored height samples: vehicles and adjacent tiles were placed against them.
   // Cosmetic landscape changes must not raise the floor into the van or break tile seams.
   var trees=d.treeInstances;
   var originalTrees = !t.gameObject.scene.name.Equals("Lobby") && t.name == "Compact Nature Terrain" ? (TreeInstance[])trees.Clone() : null;
   bool menu=t.gameObject.scene.name=="Lobby";
   if(menu && trees.Length>0){var expanded=new TreeInstance[trees.Length*2];for(int j=0;j<expanded.Length;j++)expanded[j]=trees[j%trees.Length];trees=expanded;}
   for(int i=0;i<trees.Length;i++){
    float angle=i*2.399963f;float radius=(menu?.23f:.24f)+.09f*Mathf.PerlinNoise(i*.71f,17);
    trees[i].position=new Vector3(.5f+Mathf.Cos(angle)*radius,0,.5f+Mathf.Sin(angle)*radius);
    trees[i].rotation=angle;trees[i].widthScale=.85f+.25f*Mathf.PerlinNoise(i,31);trees[i].heightScale=trees[i].widthScale;
   }d.SetTreeInstances(trees,true);t.Flush();
   yield return null;
   if (!t) continue;
   if (originalTrees != null) RecoveryChristmas.ScatterBetweenTrees(t, originalTrees);
   if(t.name=="Compact Nature Terrain" && t.gameObject.scene.name=="NeedleInAHaystack") farmTerrain=t;
   Debug.Log("[RecoveryLandscape] Applied independent meadow, winding path, original heights/collision and tree distribution: "+t.name);
  }
  if (farmTerrain) PreparedFarm = farmTerrain;
 }

}

