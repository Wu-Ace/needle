using System;
using System.Collections;
using System.IO;
using System.Reflection;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
public sealed class RecoveryWorkerCheck:MonoBehaviour
{
 [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
 static void Install(){if(Array.IndexOf(Environment.GetCommandLineArgs(),"-worker-ground-test")>=0){var go=new GameObject("Worker grounding acceptance");DontDestroyOnLoad(go);go.AddComponent<RecoveryWorkerCheck>();}}
 IEnumerator Start(){
 string dir=Path.GetFullPath(Path.Combine(Application.dataPath,"../../../../Evidence/WorkerGrounding-20261119"));Directory.CreateDirectory(dir);
 string report=Path.Combine(dir,"runtime.txt");File.WriteAllText(report,"Save="+RecoveryIsolation.PersistentDataPath+"\n");
 float deadline=Time.realtimeSinceStartup+180;
 while((UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Lobby"||!ShaderWarmupGate.IsReady)&&Time.realtimeSinceStartup<deadline)yield return null;
 var network=FindFirstObjectByType<GameNetworkSession>();
 using(var socket=new System.Net.Sockets.UdpClient(0))typeof(GameNetworkSession).GetField("directPort",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(network,((System.Net.IPEndPoint)socket.Client.LocalEndPoint).Port);
 var gifts=FindFirstObjectByType<RecoveryGiftPanel>();gifts.StartCoroutine("StartRun");
 while(!HaystackDirector.ActiveLocalDirector&&Time.realtimeSinceStartup<deadline)yield return null;
 yield return new WaitForSecondsRealtime(15);
 gifts.Trigger("Helpers","{\"viewer_name\":\"Ground test\",\"type\":\"worker\"}");
 yield return new WaitForSecondsRealtime(3);
 var feet=FindObjectsByType<RecoveryWorkerFeet>(FindObjectsSortMode.None);File.AppendAllText(report,"workers="+feet.Length+"\n");
 if(feet.Length>0){var f=feet[0];File.AppendAllText(report,"correction="+f.Correction+"\n");
 var camera=new GameObject("Worker inspection camera").AddComponent<Camera>();camera.CopyFrom(Camera.main);camera.depth=100;camera.transform.position=f.transform.position+new Vector3(3,1.5f,3);camera.transform.LookAt(f.transform.position+Vector3.up*.9f);
 yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(Path.Combine(dir,"worker.png"));yield return new WaitForSecondsRealtime(1);Destroy(camera.gameObject);
 float worst=0;for(int i=0;i<60;i++){var mesh=new Mesh();float bottom=float.PositiveInfinity;foreach(var s in f.GetComponentsInChildren<SkinnedMeshRenderer>()){if(!s.enabled||s.forceRenderingOff)continue;s.BakeMesh(mesh);foreach(var v in mesh.vertices)bottom=Mathf.Min(bottom,s.transform.TransformPoint(v).y);}Destroy(mesh);worst=Mathf.Max(worst,Mathf.Abs(bottom-f.transform.position.y-.015f));yield return new WaitForSecondsRealtime(.1f);}File.AppendAllText(report,"maxSoleError="+worst+"\n"+(worst<.08f?"PASS":"FAIL"));
 }else File.AppendAllText(report,"FAIL no worker");Application.Quit();
 }
}
