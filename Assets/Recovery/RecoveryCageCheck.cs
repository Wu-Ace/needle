using System;
using System.IO;
using System.Collections;
using System.Reflection;
using UnityEngine;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
public sealed class RecoveryCageCheck:MonoBehaviour {
 IEnumerator Start(){
 var dir=Path.GetFullPath(Path.Combine(Application.dataPath,"../../../../Evidence/JailAdPlayback"));Directory.CreateDirectory(dir);
 float until=Time.realtimeSinceStartup+180;while((UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Lobby"||!ShaderWarmupGate.IsReady)&&Time.realtimeSinceStartup<until)yield return null;
 var network=FindFirstObjectByType<GameNetworkSession>();using(var socket=new System.Net.Sockets.UdpClient(0))typeof(GameNetworkSession).GetField("directPort",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(network,((System.Net.IPEndPoint)socket.Client.LocalEndPoint).Port);
 var panel=GetComponent<RecoveryGiftPanel>();panel.StartCoroutine("StartRun");while(!HaystackDirector.ActiveLocalDirector&&Time.realtimeSinceStartup<until)yield return null;while (!FindFirstObjectByType<PhysicsPlayerController>() && Time.realtimeSinceStartup < until) yield return null; yield return new WaitForSecondsRealtime(12);
 var queue=typeof(RecoveryGiftPanel).GetMethod("QueueGift",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public);queue.Invoke(panel,new object[]{"Jail"});float started = Time.realtimeSinceStartup;
 float timeout = started + 5;
 while (RecoveryLicensedCage.Remaining <= 0 && Time.realtimeSinceStartup < timeout) yield return null;
 float initial = RecoveryLicensedCage.Remaining;
 if (RecoveryLicensedCage.AdAvailable ? initial < 290 : initial < 9.5f || initial > 10.05f) {
     File.WriteAllText(Path.Combine(dir,"runtime.txt"),"Unexpected initial timer: "+initial);
     Application.Quit(1);
     yield break;
 }
 var visuals=FindObjectsByType<RecoveryCageVisual>(FindObjectsSortMode.None);File.WriteAllText(Path.Combine(dir,"runtime.txt"),"Save="+RecoveryIsolation.PersistentDataPath+"\nVisuals="+visuals.Length+"\nRemaining="+RecoveryLicensedCage.Remaining+"\n");
 ScreenCapture.CaptureScreenshot(Path.Combine(dir,"inside.png"));yield return new WaitForSecondsRealtime(1);
 var camera=Camera.main;
 if(visuals.Length>0&&camera){var center=visuals[0].transform.position;var shot=new GameObject("Cage verification camera").AddComponent<Camera>();shot.CopyFrom(camera);shot.depth=100;shot.transform.position=center+visuals[0].transform.rotation*new Vector3(1,1.7f,-3.8f);shot.transform.LookAt(center+Vector3.up*1.4f);}
 yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(Path.Combine(dir,"outside.png"));yield return new WaitForSecondsRealtime(1);
  if (visuals.Length != 1 || !visuals[0].DoorHinge) {
     Application.Quit(1);
     yield break;
 }
 var hinge=visuals[0].DoorHinge;
 var closed=hinge.localRotation;
 var rear = visuals[0].transform.Find("Rear cage bars");
 bool rearVisible = rear && rear.GetComponent<MeshRenderer>().enabled && rear.localRotation * Vector3.forward == Vector3.back;
 File.AppendAllText(Path.Combine(dir,"runtime.txt"),"InitialSeconds="+initial+"\nRearBars="+rearVisible+"\n");
 while (RecoveryLicensedCage.Remaining > 0 && Time.realtimeSinceStartup < started + 30) yield return null;
 float elapsed = Time.realtimeSinceStartup - started;
 File.AppendAllText(Path.Combine(dir,"runtime.txt"),"AutomaticReleaseSeconds="+elapsed+"\n");
 float stop=Time.realtimeSinceStartup+4;
 while(hinge && Quaternion.Angle(closed,hinge.localRotation)<95 && Time.realtimeSinceStartup<stop)yield return null;
 if(hinge){
 File.AppendAllText(Path.Combine(dir,"runtime.txt"),"DoorSwingDegrees="+Quaternion.Angle(closed,hinge.localRotation)+"\nVisibleDoorBars="+hinge.Find("CC0 cage door bars").GetComponent<MeshRenderer>().enabled+"\n");
 ScreenCapture.CaptureScreenshot(Path.Combine(dir,"open.png"));}
 yield return new WaitForSecondsRealtime(7);
 File.AppendAllText(Path.Combine(dir,"runtime.txt"),"RemainingAfterRelease="+RecoveryLicensedCage.Remaining+"\nVisualsAfterRelease="+FindObjectsByType<RecoveryCageVisual>(FindObjectsSortMode.None).Length+"\n");Application.Quit(rearVisible && elapsed >= 9.8f && elapsed <= 20f && RecoveryLicensedCage.Remaining == 0 && FindObjectsByType<RecoveryCageVisual>(FindObjectsSortMode.None).Length == 0 ? 0 : 1);
 }
}



