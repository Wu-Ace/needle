using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
public sealed class RecoveryGiftQueueCheck : MonoBehaviour
{
 const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
 IEnumerator Start()
 {
  string dir=Path.GetFullPath(Path.Combine(Application.dataPath,"../../../../Evidence/GiftQueueFollowup-20261123"));
  Directory.CreateDirectory(dir); string report=Path.Combine(dir,"runtime.txt");
  File.WriteAllText(report,"Save="+RecoveryIsolation.PersistentDataPath+"\n");
  float deadline=Time.realtimeSinceStartup+180;
  while((UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Lobby"||!ShaderWarmupGate.IsReady)&&Time.realtimeSinceStartup<deadline)yield return null;
  var network=FindFirstObjectByType<GameNetworkSession>();
  using(var socket=new System.Net.Sockets.UdpClient(0))typeof(GameNetworkSession).GetField("directPort",Flags).SetValue(network,((System.Net.IPEndPoint)socket.Client.LocalEndPoint).Port);
  var gifts=GetComponent<RecoveryGiftPanel>();var hud=FindFirstObjectByType<ProductionCanvasHud>();
  typeof(ProductionCanvasHud).GetMethod("StartDefaultCampaignConfirmed",Flags).Invoke(hud,null);
  while(!HaystackDirector.ActiveLocalDirector&&Time.realtimeSinceStartup<deadline)yield return null;
  yield return new WaitForSecondsRealtime(10);
  if (!HaystackDirector.ActiveLocalDirector)
  {
   File.AppendAllText(report,"FAIL arena unavailable\n");
   Application.Quit(1);
   yield break;
  }
  var routes=(Dictionary<string,System.Func<string,string>>)typeof(RecoveryGiftPanel).GetField("routes",Flags).GetValue(gifts);
  var dispatch=typeof(RecoveryGiftPanel).GetMethod("StartNextGift",Flags);
  var calls=new HashSet<string>();
  foreach (string gift in new[]{"HotPotato","Yeet"})
  {
   string command=gift;
   routes[gift]=payload=>
   {
    lock(calls) calls.Add(command+":"+Newtonsoft.Json.Linq.JObject.Parse(payload)["event_id"]);
    return "{\"success\":true}";
   };
  }

  string Payload(int index) => "{\"event_id\":\"burst-"+index+"\"}";
  string Command(int index) => index%2==0 ? "HotPotato" : "Yeet";
  bool accepted=true;
  for(int i=0;i<128;i++) accepted &= gifts.Trigger(Command(i),Payload(i));
  bool overflow=gifts.Trigger(Command(128),Payload(128)) && gifts.QueuedGiftCount==129;
  dispatch.Invoke(gifts,null);
  bool budget=gifts.QueuedGiftCount==128;
  bool duplicate=!gifts.Trigger(Command(0),Payload(0));
  bool retry=!gifts.Trigger(Command(128),Payload(128));
  float drainDeadline=Time.realtimeSinceStartup+120;
  bool delivered=false;
  while(Time.realtimeSinceStartup<drainDeadline)
  {
   lock(calls) delivered=calls.Count==129;
   if(delivered && gifts.QueuedGiftCount==0) break;
   yield return null;
  }
  lock(calls)
   for(int i=0;i<129;i++) delivered &= calls.Contains(Command(i)+":burst-"+i);
  bool pass=accepted&&overflow&&budget&&duplicate&&retry&&delivered&&gifts.QueuedGiftCount==0;
  File.AppendAllText(report,$"accepted={accepted}; overflow={overflow}; frame-budget={budget}; duplicate={duplicate}; retry={retry}; delivered={delivered}; pending={gifts.QueuedGiftCount}\n");

  var views=GetComponent<RecoveryViewerGifts>();
  int previousNotices=views.NoticeCount;
  bool rapidA=gifts.Trigger("RapidSweep","{\"viewer_name\":\"Sweep A\",\"event_id\":\"sweep-a\"}");
  bool rapidB=gifts.Trigger("RapidSweep","{\"viewer_name\":\"Sweep B\",\"event_id\":\"sweep-b\"}");
  bool rapidQueued=rapidA && rapidB && gifts.QueuedGiftCount==2 && views.NoticeCount==previousNotices;
  dispatch.Invoke(gifts,null);
  dispatch.Invoke(gifts,null);
  bool rapidSerial=gifts.QueuedGiftCount==1;
  float rapidDeadline=Time.realtimeSinceStartup+25;
  while ((gifts.QueuedGiftCount!=0 || views.SenderFor("RapidSweep")!=null) && Time.realtimeSinceStartup<rapidDeadline)
   yield return null;
  bool rapidDismissed=gifts.QueuedGiftCount==0 && views.SenderFor("RapidSweep")==null;
  File.AppendAllText(report,$"rapid-queued={rapidQueued}; rapid-serial={rapidSerial}; rapid-dismissed={rapidDismissed}\n");

  var oldPile=HaystackDirector.ActiveLocalDirector;
  float readyDeadline=Time.realtimeSinceStartup+30;
  while (oldPile && !oldPile.CanDepositHayRain && Time.realtimeSinceStartup<readyDeadline) yield return null;
  int oldGeneration=oldPile.GiftPileGeneration;
  long baselineHay=oldPile.RemainingPileHay;
  bool rainAccepted=gifts.Trigger("HayRain","{\"event_id\":\"reset-rain\"}");
  bool engravingAccepted=gifts.Trigger("HayEngraving","{\"event_id\":\"reset-carve\",\"viewer_name\":\"Reset proof\"}");
  dispatch.Invoke(gifts,null);
  var rain=oldPile.GetComponent<RecoveryCollectibleHayRain>();
  float growthDeadline=Time.realtimeSinceStartup+8;
  while (rain && rain.SummitPieces==0 && Time.realtimeSinceStartup<growthDeadline) yield return null;
  bool growing=rain && rain.enabled && rain.SummitPieces>0;
  var marks=oldPile.GetComponentsInChildren<RecoveryEngravingMark>();
  bool engravingWaited=marks.Length==0;
  bool engraved=false;
  long grownHay=oldPile.RemainingPileHay;
  var rainVisual=FindFirstObjectByType<RecoveryHayWaterfall>();
  bool resetAccepted=gifts.Trigger("ResetGameNow","{\"event_id\":\"reset-now\"}");
  bool sawReset=false, growthStopped=true;
  int stoppedAt=-1;
  float resetDeadline=Time.realtimeSinceStartup+90;
  while (Time.realtimeSinceStartup<resetDeadline)
  {
   if (!engraved && oldPile) {marks=oldPile.GetComponentsInChildren<RecoveryEngravingMark>(); engraved=marks.Length>0;}
   if (oldPile && oldPile.GiftPileGeneration!=oldGeneration) sawReset=true;
   if (sawReset && rain)
   {
    if (stoppedAt<0) stoppedAt=rain.SummitPieces;
    else growthStopped &= rain.SummitPieces==stoppedAt;
   }
   var current=HaystackDirector.ActiveLocalDirector;
   if (current && sawReset && current.CanDepositHayRain) break;
   yield return null;
  }
  var newPile=HaystackDirector.ActiveLocalDirector;
  bool resetComplete=newPile && sawReset && newPile.CanDepositHayRain;
  bool noMarks=System.Array.TrueForAll(marks,mark=>!mark || !mark.gameObject.activeInHierarchy);
  bool noPendingRain=(!rain || !rain.enabled) && resetComplete && (!rainVisual || !rainVisual.gameObject.activeInHierarchy);
  long resetHay=resetComplete ? newPile.RemainingPileHay : -1;
  yield return new WaitForSecondsRealtime(2);
  bool hayStable=resetComplete && newPile && newPile.RemainingPileHay==resetHay;
  File.AppendAllText(report,$"hay-baseline={baselineHay}; hay-grown={grownHay}; hay-reset={resetHay}; hay-stable={hayStable}\n");
  File.AppendAllText(report,$"rain-accepted={rainAccepted}; engraving-accepted={engravingAccepted}; growing-before-reset={growing}; marks-before-reset={engraved}; reset-accepted={resetAccepted}; reset-observed={sawReset}; growth-stopped={growthStopped}; reset-complete={resetComplete}; marks-cleared={noMarks}; no-pending-rain={noPendingRain}\n");
  pass &= rapidQueued && rapidSerial && rapidDismissed && rainAccepted && engravingAccepted && growing &&
   engravingWaited && engraved && resetAccepted && sawReset && growthStopped && resetComplete && noMarks && noPendingRain && hayStable && grownHay>baselineHay;
  if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-gift-camera-queue-test")>=0)
  {
   var ascension=GetComponent<RecoveryStrawAscension>();
   var order=new List<string>();
   bool cameraAccepted=gifts.Trigger("MeteorLasso","{\"event_id\":\"camera-meteor\"}");
   cameraAccepted &= gifts.Trigger("Airstrike","{\"event_id\":\"camera-airstrike\"}");
   cameraAccepted &= gifts.Trigger("StrawAscension","{\"event_id\":\"camera-spotlight\"}");
   bool sameFrame=gifts.QueuedGiftCount==3;
   bool exclusive=true, cameraDrained=false;
   float cameraDeadline=Time.realtimeSinceStartup+135;
   while (Time.realtimeSinceStartup<cameraDeadline)
   {
    bool meteor=RecoveryMeteorLasso.Active;
    bool airstrike=AirstrikeRemoteFindItem.AnyActive || AirstrikeGiftCamera.HasActiveShot;
    bool spotlight=ascension.Playing;
    exclusive &= (meteor?1:0)+(airstrike?1:0)+(spotlight?1:0)<=1;
    if (meteor && !order.Contains("Meteor")) order.Add("Meteor");
    if (airstrike && !order.Contains("Airstrike")) order.Add("Airstrike");
    if (spotlight && !order.Contains("Spotlight")) order.Add("Spotlight");
    if (order.Count==3 && !meteor && !airstrike && !spotlight && gifts.QueuedGiftCount==0)
    {
     cameraDrained=true;
     break;
    }
    yield return null;
   }
   string cameraOrder=string.Join(",",order);
   File.AppendAllText(report,$"camera-accepted={cameraAccepted}; same-frame={sameFrame}; exclusive={exclusive}; camera-drained={cameraDrained}; order={cameraOrder}\n");
   pass &= cameraAccepted && sameFrame && exclusive && cameraDrained && cameraOrder=="Meteor,Airstrike,Spotlight";
  }
  File.AppendAllText(report,pass?"PASS":"FAIL");
  Application.Quit(pass?0:1);
 }
}
