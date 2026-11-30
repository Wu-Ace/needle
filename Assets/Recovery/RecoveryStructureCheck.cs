using System;
using System.IO;
using System.Collections;
using System.Reflection;
using UnityEngine;
using NeedleInAHaystack.Gameplay;
using NeedleInAHaystack;
public sealed class RecoveryStructureCheck : MonoBehaviour
{
 IEnumerator Start()
 {
  string output=Path.GetFullPath(Path.Combine(Application.dataPath,"../../../../Evidence/StructureScale-20261119"));Directory.CreateDirectory(output);
  float deadline=Time.realtimeSinceStartup+240; while((UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Lobby"||!ShaderWarmupGate.IsReady)&&Time.realtimeSinceStartup<deadline)yield return null; yield return new WaitForSecondsRealtime(3);
    var network=FindFirstObjectByType<GameNetworkSession>();if(network){int port;using(var socket=new System.Net.Sockets.UdpClient(0))port=((System.Net.IPEndPoint)socket.Client.LocalEndPoint).Port;typeof(GameNetworkSession).GetField("directPort",BindingFlags.Instance|BindingFlags.NonPublic)?.SetValue(network,port);}
  yield return (IEnumerator)typeof(RecoveryGiftPanel).GetMethod("StartRun",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(GetComponent<RecoveryGiftPanel>(),null);
  while(!HaystackDirector.ActiveLocalDirector&&Time.realtimeSinceStartup<deadline)yield return null; yield return new WaitForSecondsRealtime(25); var view=FindFirstObjectByType<ProductionCanvasView>(); while(view&&view.LoadingCoverAlpha>.01f&&Time.realtimeSinceStartup<deadline)yield return null; File.WriteAllText(Path.Combine(output,"bounds-final.txt"),"Save="+RecoveryIsolation.PersistentDataPath+"\n");
  Camera cam=null;foreach(var c in FindObjectsByType<Camera>(FindObjectsSortMode.None))if(c.enabled&&c.cameraType==CameraType.Game){Debug.Log("[StructureCamera] "+c.name);if(!cam||c.depth>cam.depth)cam=c;} if(cam){var testCam=new GameObject("Structure inspection camera").AddComponent<Camera>();testCam.CopyFrom(cam);testCam.transform.SetPositionAndRotation(cam.transform.position,cam.transform.rotation);cam.enabled=false;cam=testCam;}var director=HaystackDirector.ActiveLocalDirector;
  if(cam&&director){cam.transform.position=director.DomeCenterWorld+new Vector3(0,4,-15);cam.transform.LookAt(director.DomeCenterWorld+Vector3.up*3);}
  yield return new WaitForSecondsRealtime(2);ScreenCapture.CaptureScreenshot(Path.Combine(output,"overview.png"));yield return new WaitForSecondsRealtime(1);
  foreach(var t in FindObjectsByType<Transform>(FindObjectsSortMode.None))if(t.name.StartsWith("Independent replacement ")&&!t.name.Contains("Fence")&&!t.name.Contains("Mountain")){
   for(var a=t.parent;a!=null;a=a.parent){Debug.Log("[StructureParent] "+t.name+"/"+a.name+" position="+a.position);foreach(var col in a.GetComponents<Collider>())Debug.Log("[StructureCollider] "+t.name+"/"+a.name+" "+col.bounds);} var rs=t.GetComponentsInChildren<Renderer>();var b=new Bounds(t.position,Vector3.zero);foreach(var r in rs)b.Encapsulate(r.bounds);
   File.AppendAllText(Path.Combine(output,"bounds-final.txt"),t.name+" "+b+"\n");
   if(cam){cam.transform.position=b.center+new Vector3(1,.45f,-1)*Mathf.Max(b.size.x,b.size.z)*1.1f;cam.transform.LookAt(b.center);yield return new WaitForSecondsRealtime(1);ScreenCapture.CaptureScreenshot(Path.Combine(output,t.name.Replace(" ","-")+"-"+t.GetInstanceID()+".png"));yield return new WaitForSecondsRealtime(1);}
  }
  yield return new WaitForSecondsRealtime(2);Application.Quit();
 }
}




