#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using System.IO;
using System.Reflection;
using System.Collections;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
public class HaySourceEntry : MonoBehaviour {
 static string Root => Path.GetFullPath(Path.Combine(Application.dataPath,"../../../HayFootprintVerification/SourceEditor"));
 [InitializeOnLoadMethod] static void Load(){ EditorApplication.update+=Check; }
 static void Check(){
  if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)return;
  if(SessionState.GetBool("NeedleFootprintTest",false)){
   SessionState.EraseBool("NeedleFootprintTest");
   var previousPath=Path.Combine(Root,"previous");
   if(File.Exists(previousPath)){
    var path=File.ReadAllText(previousPath);
    EditorSceneManager.playModeStartScene=string.IsNullOrEmpty(path)?null:AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
   }
  }
  if(!Application.isBatchMode || !File.Exists(Path.Combine(Root,"arm")))return;
  File.Delete(Path.Combine(Root,"arm"));
  StartVerification();
 }
 [MenuItem("Tests/Run Hay Footprint Verification")]
 static void StartVerification(){
  if(EditorApplication.isPlayingOrWillChangePlaymode)return;
  Directory.CreateDirectory(Root);
  SessionState.SetBool("NeedleFootprintTest",true);
  var previous=EditorSceneManager.playModeStartScene;
  File.WriteAllText(Path.Combine(Root,"previous"),previous?AssetDatabase.GetAssetPath(previous):"");
  EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/NeedleInAHaystack/Scenes/Bootstrap.unity");
  EditorApplication.isPlaying=true;
 }
 [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
 static void Install(){
  if(!SessionState.GetBool("NeedleFootprintTest",false))return;
  var go=new GameObject("Source landing verification");DontDestroyOnLoad(go);go.AddComponent<HaySourceEntry>();
 }
 IEnumerator Start(){
  var log=Path.Combine(Root,"run.txt");
  File.AppendAllText(log,$"project={Application.dataPath} editor={Application.isEditor} save={RecoveryIsolation.PersistentDataPath}\n");
  if(Path.GetFullPath(RecoveryIsolation.PersistentDataPath)!=Path.Combine(Root,"Save")) yield break;
  ProductionCanvasHud hud;
  while(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Lobby" || !(hud=FindFirstObjectByType<ProductionCanvasHud>()) || !ShaderWarmupGate.IsReady) yield return null;
  typeof(ProductionCanvasHud).GetMethod("ContinueDefaultCampaign",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(hud,null);
  HaystackDirector pile; PhysicsPlayerController player;
  while(!(pile=HaystackDirector.ActiveLocalDirector)||pile.PhysicsHay==null || !(player=FindFirstObjectByType<PhysicsPlayerController>()) || !player.IsOwner)yield return null;
  yield return new WaitForSecondsRealtime(3);
  yield return HayLandingProbe.Run(player,pile,Root);
 }
}
#endif
