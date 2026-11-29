using System;
using System.IO;
using System.Collections;
using System.Reflection;
using System.Text;
using UnityEngine;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;

public sealed class RecoverySceneryRemovalCheck : MonoBehaviour
{
    IEnumerator Start()
    {
        bool marketTest = Array.IndexOf(Environment.GetCommandLineArgs(), "-equipment-market-test") >= 0;
        var output = Path.GetFullPath(Path.Combine(Application.dataPath, marketTest ? "../../../../Evidence/EquipmentUse-20261119" : "../../../../Evidence/SceneryRemoval-20261119/V3"));
        Directory.CreateDirectory(output);
        float deadline = Time.realtimeSinceStartup + 240;
        while ((!ShaderWarmupGate.IsReady || UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Lobby") && Time.realtimeSinceStartup < deadline) yield return null;
        var network = FindFirstObjectByType<GameNetworkSession>();
        if (network) {
            int port;
            using (var socket = new System.Net.Sockets.UdpClient(0)) port = ((System.Net.IPEndPoint)socket.Client.LocalEndPoint).Port;
            typeof(GameNetworkSession).GetField("directPort",BindingFlags.Instance|BindingFlags.NonPublic)?.SetValue(network,port);
        }
        yield return (IEnumerator)typeof(RecoveryGiftPanel).GetMethod("StartRun",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(GetComponent<RecoveryGiftPanel>(),null);
        while (!HaystackDirector.ActiveLocalDirector && Time.realtimeSinceStartup < deadline) yield return null;
        yield return new WaitForSecondsRealtime(25);
        var view = FindFirstObjectByType<ProductionCanvasView>();
        while (view && view.LoadingCoverAlpha > .01f && Time.realtimeSinceStartup < deadline) yield return null;
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-equipment-eight") >= 0) { yield return RecoveryEquipmentEight.Run(); yield break; }
        var report = new StringBuilder("Save=" + RecoveryIsolation.PersistentDataPath + "\n");
        int roots = 0, activeRenderers = 0, activeColliders = 0;
        foreach(var t in FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None)) {
            if(!RecoverySceneryRemoval.IsRetired(t.name)) continue;
            roots++;
            report.AppendLine(t.name + " active=" + t.gameObject.activeInHierarchy);
            foreach(var r in t.GetComponentsInChildren<Renderer>(true)) if(r.enabled && r.gameObject.activeInHierarchy) activeRenderers++;
            foreach(var c in t.GetComponentsInChildren<Collider>(true)) if(c.enabled && c.gameObject.activeInHierarchy) activeColliders++;
        }
        var van = GameObject.Find("Stationary Crew Van");
        var director = HaystackDirector.ActiveLocalDirector;
        var market = GameObject.Find("Tool Market");
        int available = 0;
        if (market) foreach (var station in market.GetComponentsInChildren<HayToolStationMarker>()) {
            if (station.IsPurchaseDisplay && station.InteractionCollider && station.InteractionCollider.enabled &&
                station.DisplayVisual && station.DisplayVisual.Find("Market counter")) {
                available++;
                report.AppendLine("Purchase display: " + station.Tool);
            }
        }
        report.AppendLine("Available market counters=" + available);
        bool bought = false;
        var player = FindFirstObjectByType<PhysicsPlayerController>();
        if (marketTest && market && director && player) foreach (var station in market.GetComponentsInChildren<HayToolStationMarker>()) {
            if (station.Tool != HayTool.Shovel || !station.IsPurchaseDisplay || !director.AllowsTool(station.Tool) || !director.FactoryItemUnlocked(station.Tool)) continue;
            var price = HaystackBalance.GetToolPrice(station.Tool, director.TargetPlayerCount);
            if (price <= 0) continue;
            director.DevAddCrewCashServer(price);
            long before = director.CrewCash;
            var target = station.InteractionCollider.bounds.center;
            for(int angle=0; angle<360 && director.CrewCash==before; angle+=45) {
                Vector3 offset=Quaternion.Euler(0,angle,0)*new Vector3(0,0,-1.6f);
                player.ServerCommandTeleport(target+offset+Vector3.up*.15f,angle);
                yield return new WaitForSecondsRealtime(.55f);
                player.ViewCamera.transform.LookAt(target);
                Physics.SyncTransforms();
                var eye=player.ViewCamera.transform;
                var ray=new Ray(eye.position,eye.forward);
                object[] args={ray,default(RaycastHit),ulong.MaxValue};
                bool found=(bool)typeof(HaystackDirector).GetMethod("TryGetRelevantHit",BindingFlags.NonPublic|BindingFlags.Instance,null,new[]{typeof(Ray),typeof(RaycastHit).MakeByRefType(),typeof(ulong)},null).Invoke(director,args);
                var actual=(RaycastHit)args[1];
                report.AppendLine("Angle="+angle+" target="+(found?actual.collider.name:"none"));
                if (!found || actual.collider.GetComponentInParent<HayToolStationMarker>()!=station) continue;
                HaystackDirector.TryHandleAimedInteractionOwner(player,player.GetComponent<TwoHandGrabController>());
                yield return new WaitForSecondsRealtime(.5f);
            }
            bought = price > 0 && before - director.CrewCash == price;
            report.AppendLine(station.Tool + " price=" + price + " cash before=" + before + " after=" + director.CrewCash);
            if (!bought) break;
            int slot = -1;
            for (int i = 0; i < director.UnlockedHotbarSlots; i++)
                if (director.GetHotbarTool(player.OwnerClientId,i)==HayTool.Shovel) { slot=i; break; }
            if (slot < 0) { report.AppendLine("Missing shovel in hotbar"); bought=false; break; }
            HaystackDirector.TrySelectLocalHotbarOwner(player,slot);
            player.ServerCommandTeleport(director.DomeCenterWorld+new Vector3(0,1,-director.DomeRadius-.5f),0);
            yield return new WaitForSecondsRealtime(1.5f);
            var states=(Unity.Netcode.NetworkList<HayPlayerToolState>)typeof(HaystackDirector)
                .GetField("networkPlayerTools",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(director);
            int stored=states[0].GetStoredHay(slot);
            var mouse=UnityEngine.InputSystem.Mouse.current;
            for (int attempt=0; mouse!=null && attempt<5 && states[0].GetStoredHay(slot)==stored; attempt++) {
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse,new UnityEngine.InputSystem.LowLevel.MouseState().WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left));
                yield return new WaitForSecondsRealtime(.65f);
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse,new UnityEngine.InputSystem.LowLevel.MouseState());
                yield return new WaitForSecondsRealtime(.4f);
            }
            report.AppendLine("Equipped="+director.GetEquippedTool(player.OwnerClientId)+" stored hay="+stored+" -> "+states[0].GetStoredHay(slot));
            bought = director.GetEquippedTool(player.OwnerClientId)==HayTool.Shovel && states[0].GetStoredHay(slot)>stored;
            if (bought) {
                var existing=new System.Collections.Generic.HashSet<int>();
                foreach(var item in FindObjectsByType<HayInventoryWorldItem>(FindObjectsSortMode.None)) existing.Add(item.GetInstanceID());
                player.ServerCommandTeleport(player.transform.position,180);
                yield return new WaitForSecondsRealtime(.6f);
                bool dropped=HaystackDirector.TryDropEquippedToolOwner(player);
                yield return new WaitForSecondsRealtime(1.2f);
                bool visible=false;
                foreach(var item in FindObjectsByType<HayInventoryWorldItem>(FindObjectsSortMode.None)) {
                    if(existing.Contains(item.GetInstanceID()) || item.Tool!=HayTool.Shovel || !item.IsSpawned) continue;
                    var variant=item.transform.Find("Tool Variant Shovel");
                    if(variant) foreach(var renderer in variant.GetComponentsInChildren<MeshRenderer>())
                        if(renderer.enabled && !renderer.forceRenderingOff && renderer.bounds.size.sqrMagnitude>.0001f) visible=true;
                }
                report.AppendLine("Drop accepted="+dropped+" new visible world shovel="+visible);
                bought=dropped && visible;
            }
            break;
        }
        var retiredModel = market ? market.transform.Find("Low Poly Market Model") : null;
        bool passed = available >= 9 && bought && retiredModel && !retiredModel.gameObject.activeInHierarchy && van && director;
        if (!marketTest) passed = (roots >= 15 && activeRenderers == 0 && activeColliders == 0 && van && director);
        report.AppendLine("activeRetiredRenderers="+activeRenderers+" activeRetiredColliders="+activeColliders+" van="+(bool)van+" hayDirector="+(bool)director);
        report.AppendLine(passed ? "PASS" : "FAIL");
        File.WriteAllText(Path.Combine(output,"runtime.txt"),report.ToString());
        Debug.Log("[SceneryRemovalCheck] " + report);
        Camera source = null;
        foreach(var c in FindObjectsByType<Camera>(FindObjectsSortMode.None)) if(c.enabled && c.cameraType==CameraType.Game && (!source || c.depth>source.depth)) source=c;
        if(source && director) {
            var cam = new GameObject("Scenery audit camera").AddComponent<Camera>();
            cam.CopyFrom(source); source.enabled=false;
            cam.cullingMask = -1; cam.farClipPlane = 2000;
            cam.layerCullDistances = new float[32]; cam.useOcclusionCulling = false;
            for(int i=0;i<4;i++) {
                var offset = Quaternion.Euler(0,i*90,0)*new Vector3(0,0,-60);
                var pos=director.DomeCenterWorld+offset;
                foreach(var terrain in Terrain.activeTerrains) {
                    var origin=terrain.transform.position; var size=terrain.terrainData.size;
                    if(pos.x>=origin.x && pos.x<=origin.x+size.x && pos.z>=origin.z && pos.z<=origin.z+size.z)
                        pos.y=terrain.SampleHeight(pos)+origin.y+1.8f;
                }
                cam.transform.position=pos;
                cam.transform.LookAt(director.DomeCenterWorld+Vector3.up*3);
                yield return new WaitForSecondsRealtime(2);
                ScreenCapture.CaptureScreenshot(Path.Combine(output,"overview-"+i+".png"));
                yield return new WaitForSecondsRealtime(1);
            }
        }
        Application.Quit(passed ? 0 : 1);
    }
}
