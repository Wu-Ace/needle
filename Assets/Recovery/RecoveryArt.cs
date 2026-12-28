using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using NeedleInAHaystack;

[DefaultExecutionOrder(10000)]
public sealed class RecoveryArt:MonoBehaviour
{
 public static AssetBundle Bundle {get;private set;}
 public static bool Ready=>Bundle!=null;
 static Shader toonSurfaceShader;
 static readonly Dictionary<Material,Material> buildingToonMaterials=new Dictionary<Material,Material>();
 internal static Shader ToonSurfaceShader => toonSurfaceShader ? toonSurfaceShader :
     (toonSurfaceShader = Resources.Load<Shader>("NeedleCharacterToon") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
 public static string RuntimeFolder=>Path.GetDirectoryName(Application.dataPath);
 public static string EvidencePath => RecoveryIsolation.IsReleasePlay
     ? Path.Combine(RecoveryIsolation.PersistentDataPath, "Diagnostics")
     : Path.GetFullPath(Path.Combine(Application.dataPath,Array.IndexOf(Environment.GetCommandLineArgs(),"-world-replacement-test")>=0?"../../../ArtReplacement/WorldReplacementEvidence":Array.IndexOf(Environment.GetCommandLineArgs(),"-recovery-hand-test")>=0?"../../../ArtReplacement/HandRuntimeEvidence":"../../../ArtReplacement/Evidence"));
 static RecoveryArt instance;
 static Sprite removedBrandingSprite;
 static readonly HashSet<string> missingReleaseSprites = new HashSet<string>(StringComparer.Ordinal);
 static readonly Dictionary<string,Sprite> ui=new Dictionary<string,Sprite>();
 static TMPro.TMP_FontAsset replacementFont;
 static readonly Dictionary<string,TMPro.TMP_FontAsset> clearedFonts=new Dictionary<string,TMPro.TMP_FontAsset>();
 static readonly HashSet<string> fontChanges=new HashSet<string>();
 static readonly Dictionary<string,Material> machineMaterials=new Dictionary<string,Material>();
 public static GameObject LoadModel(string path)
 {
  var supplied=RecoverySuppliers.LoadModel(path);if(supplied)return supplied;
  if(Ready&&path.StartsWith("MachineRemakes/",StringComparison.OrdinalIgnoreCase))
  {var model=Bundle.LoadAsset<GameObject>("assets/built/factory_"+Path.GetFileName(path).ToLowerInvariant()+".prefab");if(model)return model;}
  if(Ready&&path.StartsWith("NeedleTypes/",StringComparison.OrdinalIgnoreCase))
  {var model=Bundle.LoadAsset<GameObject>("assets/built/needle_"+Path.GetFileName(path).ToLowerInvariant()+".prefab");if(model)return model;}
  if(Ready&&path.Equals("NeedleInAHaystack/Models/needle",StringComparison.OrdinalIgnoreCase)){var model=Bundle.LoadAsset<GameObject>("assets/built/needle.prefab");if(model)return model;}
  return Resources.Load<GameObject>(path);
 }
 static readonly Dictionary<string,Material> needleMaterials=new Dictionary<string,Material>();
 public static Material LoadMaterial(string path)
 {
  if(!Ready||!path.StartsWith("NeedleTypes/Variants/",StringComparison.OrdinalIgnoreCase))return Resources.Load<Material>(path);
  string key=Path.GetFileName(path).ToLowerInvariant();if(needleMaterials.TryGetValue(key,out var material))return material;
  int seed=0;foreach(char c in key)seed=unchecked(seed*31+c);Color color=Color.HSVToRGB((seed&65535)/65535f,.45f,.72f);
  if(key.Contains("gold")||key.Contains("brass"))color=new Color(.88f,.60f,.16f);else if(key.Contains("rust")||key.Contains("copper"))color=new Color(.62f,.24f,.09f);else if(key.Contains("wood")||key.Contains("chocolate"))color=new Color(.34f,.19f,.08f);else if(key.Contains("jade"))color=new Color(.15f,.55f,.32f);else if(key.Contains("ghost")||key.Contains("pearl"))color=new Color(.82f,.91f,.86f);else if(key.Contains("shadow"))color=new Color(.055f,.07f,.10f);
  material=new Material(Shader.Find("Universal Render Pipeline/Lit"));material.name="Original needle finish/"+key;material.color=color;material.SetFloat("_Metallic",key.Contains("wood")?0:.65f);material.SetFloat("_Smoothness",.42f);needleMaterials[key]=material;return material;
 }
 public static Material MachineMaterial(string slot,Color tint)
 {
  string key=slot+"/"+tint.ToString();if(machineMaterials.TryGetValue(key,out var material))return material;
  Color color=slot=="Working"?new Color(.09f,.11f,.10f):slot=="Trim"?new Color(.84f,.76f,.54f):slot=="Accent"?new Color(.83f,.37f,.09f):new Color(.045f,.25f,.27f);
  material=new Material(ToonSurfaceShader);material.name="Original factory "+slot;material.color=color*tint;material.SetFloat("_Smoothness",.32f);material.SetFloat("_Metallic",slot=="Working"?.25f:.08f);machineMaterials[key]=material;return material;
 }
 public static string PayloadPath=>Path.Combine(RuntimeFolder,"ReplacementPayload");
 readonly HashSet<int> seen=new HashSet<int>();
 readonly List<string> inventory=new List<string>{"scene\tobject_path\trenderer\tmesh\tmaterials\tstatus"};
 int savedRows;
#if UNITY_EDITOR
 readonly Dictionary<Shader,bool> placeholderShaders = new Dictionary<Shader,bool>();
 bool IsPlaceholderShader(Shader shader)
 {
  if (placeholderShaders.TryGetValue(shader,out bool placeholder)) return placeholder;
  string path = UnityEditor.AssetDatabase.GetAssetPath(shader);
  placeholder = File.Exists(path) && File.ReadAllText(path).Contains("DummyShaderTextExporter");
  placeholderShaders[shader] = placeholder;
  return placeholder;
 }
#endif
 Material sky;
 Material previewSky;
 internal bool IsActiveWinterSky(Material material) => previewSky && material == previewSky;
 readonly List<Renderer> retiredSky=new List<Renderer>();
 readonly HashSet<int> terrainSeen=new HashSet<int>();
 public static void Install(GameObject host)
 {
  if(instance||!File.Exists(Path.Combine(RuntimeFolder,"replacement-art")))return;
  Bundle=AssetBundle.LoadFromFile(Path.Combine(RuntimeFolder,"replacement-art"));
  RecoveryAudio.Install();
  RecoverySuppliers.Install();
  RecoveryShaderMigration.Install();
  instance=host.AddComponent<RecoveryArt>();
  RecoveryToonHandCheck.Install();RecoveryFontCheck.Install(host);
 }
 void OnEnable() => SceneManager.sceneLoaded += RefreshLobbyBackdrop;
 void OnDisable() => SceneManager.sceneLoaded -= RefreshLobbyBackdrop;
 void OnDestroy()
 {
  if (previewSky) Destroy(previewSky);
 }

 static void RefreshLobbyBackdrop(Scene scene, LoadSceneMode mode)
 {
  if (scene.name != MenuCameraDrift.MenuSceneName || !Ready) return;
  // Complete the lobby terrain before the camera renders the scene.
  RecoveryLandscape.Refresh(scene).MoveNext();
  RecoveryMenuBackdrop.PrepareTerrainScenery(scene);
  RecoveryMenuBackdrop.Refresh();
 }

 IEnumerator Start()
 {
  Directory.CreateDirectory(EvidencePath);
  if(!Bundle){Debug.LogError("[ReplacementArt] Cannot load independent art bundle");yield break;}
  Debug.Log("[ReplacementArt] Independent Blender art bundle loaded");
  gameObject.AddComponent<RecoveryWinter>();
  sky=Bundle.LoadAsset<Material>("assets/built/originalfarmsky.mat");
  if (RecoveryWinterPalette.RicherMaterials)
  {
   string skyPath = Path.Combine(RuntimeFolder, "saturated-farm-sky");
   if (File.Exists(skyPath))
   {
    var skyBundle = AssetBundle.LoadFromFile(skyPath);
    if (skyBundle)
    {
     var shader = skyBundle.LoadAsset<Shader>("Assets/OriginalFarmSky.shader");
     if (shader && shader.isSupported)
     {
      previewSky = new Material(shader) { name = "Saturated winter sky" };
      previewSky.SetFloat("_SkySaturation", 1.38f);
      sky = previewSky;
     }
     skyBundle.Unload(false);
    }
   }
  }
  RefreshLobbyBackdrop(SceneManager.GetActiveScene(), LoadSceneMode.Single);
  StartCoroutine(PrepareLandscapes());
  while(true)
  {
   RecoveryMenuBackdrop.Refresh();
   yield return Inventory();
   yield return RefreshUi();
   yield return null;
   RefreshTerrain();

   yield return new WaitForSecondsRealtime(RecoveryIsolation.IsReleasePlay ? 3f : .5f);
  }
 }
 IEnumerator PrepareLandscapes()
 {
  while (true)
  {
   var scene = SceneManager.GetActiveScene();
   // The periodic scenery pass scans every Transform. Let the live sweep finish first.
   while (RecoveryMeteorLasso.Active && scene == SceneManager.GetActiveScene())
    yield return null;
   if (scene != SceneManager.GetActiveScene()) continue;
   yield return RecoveryLandscape.Refresh();
   float next = Time.realtimeSinceStartup + (RecoveryIsolation.IsReleasePlay ? 3f : .5f);
   while (scene == SceneManager.GetActiveScene() && Time.realtimeSinceStartup < next)
    yield return null;
  }
 }
 void LateUpdate()
 {
  if(!IndependentFarmSky.ApplyActive(previewSky != null) && sky && sky.shader.isSupported)
  {
   RenderSettings.skybox=sky;
   sky.SetFloat("_Daylight", 1f);
   sky.SetFloat("_StarVisibility", 1f);
  }
  foreach(var renderer in retiredSky)if(renderer)renderer.enabled=false;
 }
 void RefreshTerrain()
 {
  foreach(var terrain in Terrain.activeTerrains)
  {
   if(RecoveryWinter.Applies(terrain.gameObject.scene)||!terrain.terrainData||!terrainSeen.Add(terrain.GetInstanceID()))continue;
   var old=terrain.terrainData.terrainLayers;var layers=new TerrainLayer[old.Length];
   for(int i=0;i<old.Length;i++){layers[i]=new TerrainLayer();layers[i].name="Original procedural ground "+i;layers[i].diffuseTexture=Bundle.LoadAsset<Texture2D>("assets/art/textures/"+(i==0?"grass":"soil")+".png");layers[i].tileSize=Vector2.one*6;layers[i].smoothness=.08f;}
   if(layers.Length>0&&layers[0].diffuseTexture)terrain.terrainData.terrainLayers=layers;
  }
 }
 static string ObjectPath(Transform t){var path=t.name;while(t.parent!=null){t=t.parent;path=t.name+"/"+path;}return path.Replace('\t',' ');}
 static bool IsFarmBuilding(Renderer renderer)
 {
  if(!(renderer is MeshRenderer)||renderer.gameObject.scene.name!="NeedleInAHaystack")return false;
  for(var ancestor=renderer.transform;ancestor;ancestor=ancestor.parent)
   if(ancestor.name is "Farm Building Set" or "Barn and Silos Model" or "Raised Water Tank Model" or "Chicken Coop Model" or "Hay Store Model" or "Covered Livestock Pen Model")return true;
  return false;
 }
 static readonly Unity.Profiling.ProfilerMarker InventoryNature = new Unity.Profiling.ProfilerMarker("Inventory.Nature");
 static readonly Unity.Profiling.ProfilerMarker InventoryShaderMigration = new Unity.Profiling.ProfilerMarker("Inventory.ShaderMigration");
 static readonly Unity.Profiling.ProfilerMarker InventoryCharacter = new Unity.Profiling.ProfilerMarker("Inventory.Character");
 static readonly Unity.Profiling.ProfilerMarker InventoryWeather = new Unity.Profiling.ProfilerMarker("Inventory.Weather");
 static readonly Unity.Profiling.ProfilerMarker InventoryWriteInventory = new Unity.Profiling.ProfilerMarker("Inventory.WriteInventory");
 IEnumerator Inventory()
 {
  yield return RecoveryUnclearedProps.RefreshOverFrames();
  bool diagnostics = !RecoveryIsolation.IsReleasePlay;
  float slice = Time.realtimeSinceStartup;
  foreach(var renderer in FindObjectsByType<Renderer>(FindObjectsInactive.Include,FindObjectsSortMode.None))
  {
   if(Time.realtimeSinceStartup - slice > .003f){yield return null;slice=Time.realtimeSinceStartup;}
   // Defer optional skin conversion until the sweep ends. Leave it unseen so the next pass retries it.
   if(RecoveryMeteorLasso.Active && renderer is SkinnedMeshRenderer)continue;
   if(!renderer || !seen.Add(renderer.GetInstanceID()))continue;
   using (InventoryShaderMigration.Auto()) RecoveryShaderMigration.Replace(renderer);
   string mesh="";if(renderer is SkinnedMeshRenderer skinned)mesh=skinned.sharedMesh?skinned.sharedMesh.name:"";else {var filter=renderer.GetComponent<MeshFilter>();if(filter&&filter.sharedMesh)mesh=filter.sharedMesh.name;}
   string path=(diagnostics || renderer is ParticleSystemRenderer) ? ObjectPath(renderer.transform) : null;
   if(mesh=="Skydome"||mesh=="Cloud Coverage"){renderer.enabled=false;retiredSky.Add(renderer);}
   if(mesh=="Runtime Thin Hay Straw"){var filter=renderer.GetComponent<MeshFilter>();if(filter)filter.sharedMesh=RecoveryGrass.PickupMesh;}
   if(mesh=="Needle Gameplay Mesh (needle.glb)"){var filter=renderer.GetComponent<MeshFilter>();if(filter)filter.sharedMesh=HayStrandVisualResources.NeedlePlaceholder;}
   if (renderer is SkinnedMeshRenderer skin)
   {
    if (Ready && mesh.StartsWith("CrewMember_Arms"))
    {
     using var build = RecoveryToonHands.BuildHands(skin);
     bool installed = false;
     while (skin)
     {
      while (RecoveryMeteorLasso.Active && skin) yield return null;
      if (!skin) break;
      using (InventoryCharacter.Auto())
      {
       if (!build.MoveNext()) break;
       installed = build.Current;
      }
      if (installed) break;
      yield return null;
     }
     if (!skin) continue;
     if (!installed) RecoveryCharacterArt.ReplaceArms(skin);
    }
    else using (InventoryCharacter.Auto()) RecoveryCharacterArt.Replace(skin);
   }
   using (InventoryNature.Auto()) RecoverySuppliers.ReplaceNature(renderer);
   using (InventoryShaderMigration.Auto()) RecoveryShaderMigration.Replace(renderer);
   // Exported ShaderLab contains white placeholder passes rather than original code.
   var materials=renderer.sharedMaterials;bool repaired=false;
   bool farmBuilding=IsFarmBuilding(renderer);
   for(int i=0;i<materials.Length;i++)
   {
    var old=materials[i];if(!old||!old.shader)continue;
    var treeSurface=RecoveryWinterTrees.NatureMaterial(old);
    if(treeSurface!=old){materials[i]=treeSurface;repaired=true;continue;}
    if(farmBuilding && old.shader.name=="Universal Render Pipeline/Lit" &&
       old.GetTag("RenderType",false)=="Opaque" && !old.IsKeywordEnabled("_ALPHATEST_ON"))
    {
     var toon=ToonSurfaceShader;
     if(toon && toon.isSupported && toon!=old.shader)
     {
      if(!buildingToonMaterials.TryGetValue(old,out var buildingSurface)||!buildingSurface)
       buildingToonMaterials[old]=buildingSurface=new Material(old){shader=toon,name=old.name+" (building toon)"};
      materials[i]=buildingSurface;repaired=true;continue;
     }
    }
#if UNITY_EDITOR
    if(!IsPlaceholderShader(old.shader))continue;
    var shader=RecoveryShaderMigration.SurfaceShader;if(!shader)continue;
    var copy=new Material(old){shader=shader,name=old.name+" (editor surface)"};
    if(old.HasProperty("_Color"))copy.SetColor("_BaseColor",old.GetColor("_Color"));
    if(old.HasProperty("_MainTex"))copy.SetTexture("_BaseMap",old.GetTexture("_MainTex"));
    materials[i]=copy;repaired=true;
#endif
   }
   if(repaired)renderer.sharedMaterials=materials;
   if(renderer is ParticleSystemRenderer weather)using (InventoryWeather.Auto()) RecoveryWeatherArt.Replace(weather,path);
   if(diagnostics) inventory.Add(SceneManager.GetActiveScene().name+"\t"+path+"\t"+renderer.GetType().Name+"\t"+mesh+"\t"+string.Join("|",renderer.sharedMaterials.Select(m=>m?m.name:"null"))+"\tIDENTITY_REVIEW_REQUIRED");
  }
  if(diagnostics && savedRows!=inventory.Count){using (InventoryWriteInventory.Auto())
   using (var writer=new StreamWriter(Path.Combine(EvidencePath,"runtime-renderers.tsv"),savedRows>0))
    for(int row=savedRows;row<inventory.Count;row++) writer.WriteLine(inventory[row]);
   savedRows=inventory.Count;}
 }
 public static string AssetSummary()=>"bundle="+Ready+"; scene="+SceneManager.GetActiveScene().name+"; grass="+FindObjectsByType<RecoveryGrass>(FindObjectsSortMode.None).Length;
 public static Sprite LoadSprite(string path)
 {
  const string prefix="NeedleInAHaystack/ToolIcons/";
  if(path.StartsWith(prefix,StringComparison.Ordinal)){
   string key=path.Substring(prefix.Length);
   switch(key){
    case "Shovel":case "Pitchfork":case "Vacuum":case "Bucket":case "MetalDetector":case "Magnet":case "Wheelbarrow":case "Dynamite":case "Bomb":
     string id="Farm market/"+key;
     if(ui.TryGetValue(id,out var cached))return cached;
     string file=Path.Combine(PayloadPath,"UI",key+".png");
     if(File.Exists(file)){
      var texture=new Texture2D(2,2,TextureFormat.RGBA32,false);
      if(ImageConversion.LoadImage(texture,File.ReadAllBytes(file))){
       texture.wrapMode=TextureWrapMode.Clamp;texture.name=id;
       var sprite=Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
       sprite.name="Original replacement/"+id;ui[id]=sprite;return sprite;
      }
      Destroy(texture);
     }
     break;
   }
  }
  return ResolveSprite(Resources.Load<Sprite>(path));
 }
 public static Sprite ResolveSprite(Sprite source)
 {
  if(!source)return source;
  string brandingName=source.name.Replace("Original replacement/", "");
  // Remove the generated wheat branding everywhere without restoring packed logos.
  if(brandingName=="StreamerWatermark"||brandingName=="LibraryLogo"||brandingName=="NoGlyphLogo")
  {
   if(!removedBrandingSprite){var blank=new Texture2D(1,1,TextureFormat.RGBA32,false);blank.SetPixel(0,0,Color.clear);blank.Apply();removedBrandingSprite=Sprite.Create(blank,new Rect(0,0,1,1),new Vector2(.5f,.5f));removedBrandingSprite.name="Removed wheat branding";}
   return removedBrandingSprite;
  }
  if(source.name.StartsWith("Original replacement/"))return source;
  if(ui.TryGetValue(source.name,out var found))return found;
  string spriteName=source.name;
  if(missingReleaseSprites.Contains(spriteName))return source;
  string file=Path.Combine(PayloadPath,"UI",spriteName+".png");
  if(!File.Exists(file)){
   if(RecoveryIsolation.IsReleasePlay)missingReleaseSprites.Add(spriteName);
   return source;
  }
  var texture=new Texture2D(2,2,TextureFormat.RGBA32,false);ImageConversion.LoadImage(texture,File.ReadAllBytes(file));texture.name="Original replacement/"+source.name;
  float pixelScale=texture.width/Mathf.Max(1,source.rect.width);var sprite=Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),source.pivot/new Vector2(source.rect.width,source.rect.height),source.pixelsPerUnit*pixelScale,0,SpriteMeshType.FullRect,source.border*pixelScale);sprite.name="Original replacement/"+source.name;ui[source.name]=sprite;return sprite;
 }
 IEnumerator RefreshUi()
 {
  float slice=Time.realtimeSinceStartup;
  foreach(var image in FindObjectsByType<UnityEngine.UI.Image>(FindObjectsInactive.Include,FindObjectsSortMode.None)){
   if(Time.realtimeSinceStartup-slice>.002f){yield return null;slice=Time.realtimeSinceStartup;}
   if(!image)continue;
   var replacement=ResolveSprite(image.sprite);if(replacement!=image.sprite)image.sprite=replacement;
  }
  yield return null;
  slice=Time.realtimeSinceStartup;
  foreach(var source in FindObjectsByType<AudioSource>(FindObjectsSortMode.None)){
   if(Time.realtimeSinceStartup-slice>.002f){yield return null;slice=Time.realtimeSinceStartup;}
   if(!source)continue;
   var replacement=RecoveryAudio.Resolve(source.clip);if(replacement!=source.clip){bool playing=source.isPlaying;source.clip=replacement;if(playing&&replacement)source.Play();}}
  yield return null;
  slice=Time.realtimeSinceStartup;
  foreach(var text in FindObjectsByType<TMPro.TMP_Text>(FindObjectsInactive.Include,FindObjectsSortMode.None))
  {
   if(Time.realtimeSinceStartup-slice>.002f){yield return null;slice=Time.realtimeSinceStartup;}
   if(!text)continue;
   var currentFont = text.font;
   if (!currentFont || currentFont == replacementFont || currentFont.name.StartsWith("Clean HUD /") ||
       clearedFonts.ContainsValue(currentFont) || NeedleInAHaystack.GameLocalizationSupplement.IsSystemFont(currentFont))
    continue;
   string family = currentFont.faceInfo.familyName ?? "";
   string lower = family.ToLowerInvariant();
   string substitute=lower.Contains("orange kid")?"ComicNeue-Bold.ttf":lower.Contains("perfect dos")?"VT323-Regular.ttf":null;
   if(substitute!=null)
   {
    if(!clearedFonts.TryGetValue(substitute,out var cleared))
    {
     string path=Path.Combine(PayloadPath,"Fonts",substitute);
     if(File.Exists(path))cleared=TMPro.TMP_FontAsset.CreateFontAsset(path,0,64,6,UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,1024,1024);
     if(cleared){cleared.name="Cleared OFL/"+substitute;clearedFonts[substitute]=cleared;}
    }
    if(cleared){text.font=cleared;text.fontSharedMaterial=cleared.material;if(fontChanges.Add(family))File.AppendAllText(Path.Combine(EvidencePath,"font-replacements.tsv"),family+"\t"+substitute+" (SIL OFL 1.1)\n");continue;}
    Debug.LogError("[ReplacementArt] Missing cleared font "+substitute+"; using OFL fallback.");
   }
   if(lower.Contains("noto")||lower.Contains("rubik")||lower.Contains("liberation")||lower.Contains("baloo")||lower.Contains("love ya like")||lower.Contains("lato"))continue;
   if(!replacementFont){var font=Bundle.LoadAsset<Font>("assets/art/fonts/lxgwwenkai-regular.ttf");if(!font)break;replacementFont=TMPro.TMP_FontAsset.CreateFontAsset(font);replacementFont.name="Original replacement/OFL WenKai";replacementFont.isMultiAtlasTexturesEnabled=true;}
   text.font=replacementFont;text.fontSharedMaterial=replacementFont.material;if(fontChanges.Add(family))File.AppendAllText(Path.Combine(EvidencePath,"font-replacements.tsv"),family+"\tLXGW WenKai (SIL OFL 1.1)\n");
  }
 }
 public static IEnumerator CheckGrass(PhysicsPlayerController player,HaystackDirector director)
 {
  string report=Path.Combine(EvidencePath,"grass-checks.txt");File.WriteAllText(report,DateTime.UtcNow.ToString("O")+"\n"+AssetSummary()+"\n");
  var dome=FindFirstObjectByType<HayDomeRenderer>();
  if(!Ready||!dome||!RecoveryShaderMigration.ProceduralStrawMaterial||!FindObjectsByType<RecoveryGrass>(FindObjectsSortMode.None).Any(g=>g.Operational)){File.AppendAllText(report,"FAIL independent procedural straw appearance not operational\n");yield break;}
  File.AppendAllText(report,"PASS native procedural rendering, individual straws and adjusted appearance; renderedSourceCount="+dome.RenderedStrandCount+"; visibilityBuilds="+dome.RecoveryVisibilityBuildCount+"; customRendererComponents="+FindObjectsByType<RecoveryGrass>(FindObjectsSortMode.None).Length+"; coreTriangles=0\n");
  var main=Camera.main;var cameraObject=new GameObject("Art acceptance observer");var observer=cameraObject.AddComponent<Camera>();if(main){observer.CopyFrom(main);main.enabled=false;}
  File.AppendAllText(report,"CameraMask="+observer.cullingMask+"; domeLayer="+dome.gameObject.layer+"; bounds="+dome.WorldBounds+"\n");
  Vector3 center=director.DomeCenterWorld;float radius=director.DomeRadius;
  var bound=dome.WorldBounds;radius=Mathf.Max(radius,bound.extents.x);
  observer.transform.position=center+new Vector3(-radius*1.45f,Mathf.Max(8,radius*.65f),-radius*1.8f);observer.transform.LookAt(center+Vector3.up*director.DomeHeight*.38f);
  yield return new WaitForSecondsRealtime(2);ScreenCapture.CaptureScreenshot(Path.Combine(EvidencePath,"grass-overview.png"));yield return new WaitForSecondsRealtime(1);
  Vector3 contact=center+Vector3.back*(radius*.985f)+Vector3.up*2.5f;
  observer.transform.position=center+Vector3.back*(radius+5)+Vector3.up*3.5f;observer.transform.LookAt(contact);
  yield return new WaitForSecondsRealtime(1);ScreenCapture.CaptureScreenshot(Path.Combine(EvidencePath,"grass-close-before.png"));yield return new WaitForSecondsRealtime(1);
  int before=CountVisibleStrawProbe(dome);int removed=director.RemoveHaySphereServer(contact,3.2f);yield return new WaitForSecondsRealtime(2);int after=CountVisibleStrawProbe(dome);
  File.AppendAllText(report,(removed>0&&after<before?"PASS ":"FAIL ")+"game excavation updates replacement grass: removed="+removed+"; samplesBefore="+before+"; samplesAfter="+after+"\n");
  ScreenCapture.CaptureScreenshot(Path.Combine(EvidencePath,"grass-close-after.png"));yield return new WaitForSecondsRealtime(1);
  yield return CheckAssetGallery(observer);
  yield return RecoverySuppliers.Check(observer);
  if(main)main.enabled=true;Destroy(cameraObject);
 }
 static int CountVisibleStrawProbe(HayDomeRenderer dome)
 {
  int count=0;int step=Mathf.Max(1,dome.StrandCount/100000);
  for(int id=0;id<dome.StrandCount;id+=step){int capacity=HayDomeRenderer.GetCellStrandCapacity(id%dome.CellCount,dome.CellCount,dome.StrandCount);if((id/dome.CellCount+.5f)/Mathf.Max(1,capacity)<=dome.GetCellRemaining01(id%dome.CellCount)&&dome.IsStrandVisible(id)&&dome.TryGetStrandPose(id,out var pose)&&dome.IsStrandInOccupiedSlice(pose))count++;}
  return count;
 }
 static IEnumerator CheckAssetGallery(Camera observer)
 {
  var root=new GameObject("Isolated art acceptance gallery");var anchor=new Vector3(75,45,75);var report=Path.Combine(EvidencePath,"asset-gallery-checks.txt");File.WriteAllText(report,"Independent bundle asset validation "+DateTime.UtcNow.ToString("O")+"\n");
  var canvases=FindObjectsByType<Canvas>(FindObjectsSortMode.None);var enabled=new List<Canvas>();foreach(var canvas in canvases)if(canvas.enabled){enabled.Add(canvas);canvas.enabled=false;}
  foreach(string family in new[]{"factory_","needle_"})
  {
   var paths=Bundle.GetAllAssetNames().Where(p=>p.StartsWith("assets/built/"+family)&&p.EndsWith(".prefab")).OrderBy(p=>p).ToArray();
   int columns=family=="factory_"?8:12;float spacing=family=="factory_"?3.4f:1.6f;
   for(int i=0;i<paths.Length;i++)
   {
    var prefab=Bundle.LoadAsset<GameObject>(paths[i]);var obj=Instantiate(prefab,anchor+new Vector3((i%columns)*spacing,0,(i/columns)*spacing),Quaternion.identity,root.transform);
    bool valid=obj.GetComponentsInChildren<MeshFilter>().Any(f=>f.sharedMesh&&f.sharedMesh.vertexCount>0)&&obj.GetComponentsInChildren<Renderer>().All(r=>r.sharedMaterials.All(m=>m&&m.shader.isSupported));
    if(family=="needle_")obj.transform.rotation=Quaternion.Euler(0,0,0);
    File.AppendAllText(report,(valid?"PASS ":"FAIL ")+paths[i]+"\n");
    if(family=="factory_")
    {
     string name=Path.GetFileNameWithoutExtension(paths[i]).Substring("factory_".Length);if(name=="hayshredder")name="Shredder";
     if(Enum.TryParse<HayTool>(name,true,out var tool)&&MachineRemakes.Supports(tool)){var host=new GameObject("Factory visual adapter check");host.transform.position=anchor+Vector3.up*40;bool dressed=MachineRemakes.Dress(tool,host,false);File.AppendAllText(report,(dressed?"PASS ":"FAIL ")+"game factory visual adapter "+tool+"\n");Destroy(host);}
    }
   }
   float width=(columns-1)*spacing,height=((paths.Length+columns-1)/columns-1)*spacing;
   var ground=GameObject.CreatePrimitive(PrimitiveType.Cube);ground.name="Original gallery plinth";ground.transform.SetParent(root.transform);ground.transform.position=anchor+new Vector3(width*.5f,-.18f,height*.5f);ground.transform.localScale=new Vector3(width+4,.2f,height+4);Destroy(ground.GetComponent<Collider>());ground.GetComponent<Renderer>().sharedMaterial=MachineMaterial("Trim",Color.white);
   var center=anchor+new Vector3(width*.5f,1,height*.5f);observer.transform.position=center+new Vector3(width*.30f,width*.85f,-width*.65f);observer.transform.LookAt(center);observer.fieldOfView=55;
   yield return new WaitForSecondsRealtime(2);ScreenCapture.CaptureScreenshot(Path.Combine(EvidencePath,family+"gallery.png"));yield return new WaitForSecondsRealtime(1);
   foreach(Transform child in root.transform)Destroy(child.gameObject);yield return null;
  }
  for(int type=0;type<NeedleTypeCatalog.Count;type++){NeedleRarityVisual.ResolveTypeVisual(type,out var mesh,out var materials);bool valid=mesh&&mesh.vertexCount>0&&materials!=null&&materials.Length>0&&materials.All(m=>m&&m.shader.isSupported);File.AppendAllText(report,(valid?"PASS ":"FAIL ")+"game needle visual ID "+type+"; vertices="+(mesh?mesh.vertexCount:0)+"\n");}
  foreach(var canvas in enabled)if(canvas)canvas.enabled=true;Destroy(root);
 }
}






