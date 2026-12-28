using UnityEngine;
using System.Collections.Generic;
using UnityEngine.SceneManagement;
using NeedleInAHaystack;

// Independent deterministic landscape recipe; keep the central play surface intact.
public static class RecoveryLandscape
{
 // A null value marks a borrowed level-owned terrain. Destroy only copies made here.
 static readonly Dictionary<int, Dictionary<int,TerrainData>> terrains = new();
 internal const float FarmTreeInnerRadius = .24f;
 internal static Terrain PreparedFarm { get; private set; }

 internal static void ReleaseScene(Scene scene)
 {
  if (!terrains.TryGetValue(scene.handle, out var entries)) return;
  foreach (var copy in entries.Values) if (copy) Object.Destroy(copy);
  terrains.Remove(scene.handle);
  if (!PreparedFarm || PreparedFarm.gameObject.scene == scene) PreparedFarm = null;
 }

 internal static bool RepaintsWinterGround(Terrain terrain) =>
     RecoveryArt.Ready && terrain.name == "Compact Nature Terrain" && RecoveryWinter.Applies(terrain.gameObject.scene);

 // Keep the alphamap buffer bounded even on a large authored terrain. Use power-of-two
 // strip sizes so the same buffer fits the last strip as well.
 internal static int StripRows(int resolution, int layers, bool lowMemory)
 {
  int budget = lowMemory ? 512 * 1024 : 2 * 1024 * 1024;
  int rows = resolution;
  while (rows > 1 && (long)rows * resolution * layers * sizeof(float) > budget)
      rows = (rows & 1) == 0 ? rows / 2 : 1;
  return rows;
 }

 static TerrainData PrepareData(Terrain t, Dictionary<int,TerrainData> entries)
 {
  int id = t.GetInstanceID();
  var level = ProceduralCampaignLevel.FindForScene(t);
  if (level && level.OwnsRuntimeTerrainData(t.terrainData)) return t.terrainData;
  var copy = Object.Instantiate(t.terrainData);
  entries[id] = copy;
  copy.hideFlags |= HideFlags.DontSaveInEditor;
  t.terrainData = copy;
  if (t.TryGetComponent<TerrainCollider>(out var collider)) collider.terrainData = copy;
  return copy;
 }

 public static System.Collections.IEnumerator Refresh(UnityEngine.SceneManagement.Scene lobby = default)
 {
  if (!lobby.IsValid())
  {
   RecoveryPond.Refresh();
   RecoverySceneryRemoval.Refresh();
  }
  Terrain farmTerrain = null;
  bool addValley = false;
  foreach(var t in Terrain.activeTerrains)
  {
   if (!t || !t.terrainData) continue;
   bool menu = t.gameObject.scene.name == NeedleInAHaystack.MenuCameraDrift.MenuSceneName;
   if (menu ? t.gameObject.scene != lobby : lobby.IsValid()) continue;
   int handle = t.gameObject.scene.handle;
   if (!terrains.TryGetValue(handle, out var entries))
       terrains.Add(handle, entries = new Dictionary<int,TerrainData>());
   if (!entries.TryAdd(t.GetInstanceID(), null)) continue;
   if (!menu) yield return null;
   if(!t || !t.terrainData)continue;
   bool main = !menu && t.name == "Compact Nature Terrain" && t.gameObject.scene.name == "NeedleInAHaystack";
   if (main) farmTerrain=t;
   TerrainData d;
   bool winter=RecoveryWinter.Applies(t.gameObject.scene);
   bool lowMemory = LiveStartupPolicy.LowMemory;
   int heightResolution = t.terrainData.heightmapResolution;
   int a, l, rows;
   float[,,] weights = null;
   try
   {
    d = PrepareData(t, entries);
    if(winter)RecoveryWinter.ApplyGround(t);
    a = d.alphamapResolution;
    l = d.alphamapLayers;
    if (l > 1 && (!winter || t.name == "Compact Nature Terrain"))
    {
     if (lowMemory) a = Mathf.Min(a, 512);
     rows = StripRows(a, l, lowMemory);
     weights = new float[rows, a, l];
     // Only change paint resolution on the runtime copy, never the heightmap.
     if (a != d.alphamapResolution) d.alphamapResolution = a;
     if (LiveStartupPolicy.SmokeTest)
      Debug.Log($"[Landscape QA] scene={t.gameObject.scene.name} ownedCopy={entries[t.GetInstanceID()] != null} size={a} layers={l} rows={rows} bytes={weights.LongLength * sizeof(float)}");
    }
   }
   catch (System.OutOfMemoryException)
   {
    Debug.LogWarning("[RecoveryLandscape] Insufficient memory for cosmetic terrain changes. Keeping terrain geometry.");
    continue;
   }
   if (weights != null)
   {
    rows = weights.GetLength(0);
    bool painted = true;
    var slice = System.Diagnostics.Stopwatch.StartNew();
    for (int z = 0; z < a; z++)
    {
     int row = z % rows;
     float v = (float)z / (a - 1);
     float curve = .28f + .12f * Mathf.Sin(v * 5.2f + .6f);
     for (int x = 0; x < a; x++)
     {
      float u = (float)x / (a - 1);
      float distance = Mathf.Abs(u - curve);
      float road = winter
       ? 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.009f, .023f, distance))
       : 1 - Mathf.SmoothStep(.012f, .037f, distance);
      float meadow = .12f * Mathf.PerlinNoise(u * 19 + 31, v * 19 + 67);
      if (winter) meadow *= .25f;
      float weight = Mathf.Clamp01(road + meadow);
      weights[row,x,0] = 1 - weight;
      weights[row,x,1] = weight;
     }
     if (row == rows - 1)
     {
      try { d.SetAlphamaps(0,z-row,weights); }
      catch (System.OutOfMemoryException)
      {
       Debug.LogWarning("[RecoveryLandscape] Skipping remaining cosmetic terrain uploads due to memory pressure.");
       painted = false;
       break;
      }
     }
     if (!menu && slice.ElapsedMilliseconds >= 4)
     {
      yield return null;
      if (!t || !d || t.terrainData != d) break;
      slice.Restart();
     }
    }
    weights = null;
    if (!painted || !t || !d || t.terrainData != d) continue;
   }
   if (LiveStartupPolicy.SmokeTest && main)
   {
    bool matches = t.TryGetComponent<TerrainCollider>(out var collider) && collider.terrainData == d;
    Debug.Log($"[Landscape QA] farm ready heightPreserved={heightResolution == d.heightmapResolution} colliderMatches={matches} levelOwned={entries[t.GetInstanceID()] == null}");
   }
   TreeInstance[] originalTrees;
   try { originalTrees = ArrangeTrees(t, d, menu, winter); }
   catch (System.OutOfMemoryException)
   {
    Debug.LogWarning("[RecoveryLandscape] Keeping existing trees due to memory pressure.");
    continue;
   }
   if (main) addValley = true;
   if (!menu) yield return null;
   if (!t || !d || t.terrainData != d) continue;
   if (originalTrees != null) RecoveryChristmas.ScatterBetweenTrees(t, originalTrees);
   Debug.Log("[RecoveryLandscape] Applied independent meadow, winding path, original heights/collision and tree distribution: "+t.name);
  }
  if (farmTerrain)
  {
   PreparedFarm = farmTerrain;
   if (addValley) RecoverySnowValley.Add(farmTerrain);
  }
 }

 static TreeInstance[] ArrangeTrees(Terrain t, TerrainData d, bool menu, bool winter)
 {
   // Preserve authored height samples: vehicles and adjacent tiles were placed against them.
   // Cosmetic landscape changes must not raise the floor into the van or break tile seams.
   var prototypes=d.treePrototypes;
   var trees=System.Array.FindAll(d.treeInstances, tree =>
       tree.prototypeIndex < 0 || tree.prototypeIndex >= prototypes.Length ||
       !prototypes[tree.prototypeIndex].prefab ||
       !NeedleInAHaystack.FoliageContentPolicy.IsGroundBush(prototypes[tree.prototypeIndex].prefab.name));
   var originalTrees = !t.gameObject.scene.name.Equals("Lobby") && t.name == "Compact Nature Terrain" ? (TreeInstance[])trees.Clone() : null;
   if(menu && trees.Length>0){var expanded=new TreeInstance[trees.Length*2];for(int j=0;j<expanded.Length;j++)expanded[j]=trees[j%trees.Length];trees=expanded;}
   float innerRadius = menu ? .23f : FarmTreeInnerRadius;
   if (winter && t.name == "Compact Nature Terrain" && t.gameObject.scene.name == "NeedleInAHaystack")
    innerRadius += .06f;
   for(int i=0;i<trees.Length;i++){
    float angle=i*2.399963f;float radius=innerRadius+.09f*Mathf.PerlinNoise(i*.71f,17);
    trees[i].position=new Vector3(.5f+Mathf.Cos(angle)*radius,0,.5f+Mathf.Sin(angle)*radius);
    trees[i].rotation=angle;trees[i].widthScale=.85f+.25f*Mathf.PerlinNoise(i,31);trees[i].heightScale=trees[i].widthScale;
   }d.SetTreeInstances(trees,true);t.Flush();
   return originalTrees;
 }

}

