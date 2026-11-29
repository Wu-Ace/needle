using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using Object = UnityEngine.Object;

public static class RecoveryEquipmentEight
{
    static readonly string Folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../../../Evidence/MarketByHay-20261119"));
    static void Log(string text) { File.AppendAllText(Path.Combine(Folder,"runtime.txt"),text+"\n"); }
    static T Field<T>(HaystackDirector d,string name) => (T)typeof(HaystackDirector).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(d);
    static T[] All<T>() where T:Component => Object.FindObjectsByType<T>(FindObjectsSortMode.None);
    static bool Visible(Component c) => c && c.GetComponentsInChildren<MeshRenderer>().Any(r=>r.enabled&&!r.forceRenderingOff&&r.bounds.size.sqrMagnitude>.0001f && r.sharedMaterial);
    static bool Capture(Component model,string name)
    {
        if(!Visible(model))return false;
        var renderers=model.GetComponentsInChildren<MeshRenderer>().Where(r=>r.enabled&&!r.forceRenderingOff && r.shadowCastingMode!=UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly&&r.GetComponent<MeshFilter>()&&r.GetComponent<MeshFilter>().sharedMesh).ToArray();
        if(renderers.Length==0)return false;
        var player=All<PhysicsPlayerController>().First(x=>x.IsOwner);
        var camera=player.ViewCamera;
        Vector3 oldPosition=camera.transform.position;Quaternion oldRotation=camera.transform.rotation;
        float oldFov=camera.fieldOfView;
        var old=RenderTexture.active;
        var rt=RenderTexture.GetTemporary(1120,630,24);
        var texture=new Texture2D(1120,630,TextureFormat.RGB24,false);
        try{
            var bounds=renderers[0].bounds;foreach(var renderer in renderers)bounds.Encapsulate(renderer.bounds);
            if(name.EndsWith("-world")){
                float radius=Mathf.Max(.2f,bounds.extents.magnitude);
                var direction=Vector3.ProjectOnPlane(oldPosition-bounds.center,Vector3.up).normalized;
                if(direction.sqrMagnitude<.01f)direction=Vector3.back;
                camera.transform.position=bounds.center+(direction+Vector3.up*.65f).normalized*(radius*2.8f+.4f);
                camera.transform.LookAt(bounds.center);camera.fieldOfView=46;
            }else if(name.EndsWith("-pushing")){
                camera.transform.LookAt(bounds.center+Vector3.up*.12f);
            }
            UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera,new UnityEngine.Rendering.RenderPipeline.StandardRequest{destination=rt});
            RenderTexture.active=rt;texture.ReadPixels(new Rect(0,0,1120,630),0,0);texture.Apply();
            File.WriteAllBytes(Path.Combine(Folder,name+".png"),texture.EncodeToPNG());
        }finally{camera.transform.SetPositionAndRotation(oldPosition,oldRotation);camera.fieldOfView=oldFov;RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);Object.Destroy(texture);}
        return true;
    }
    static void BakeIcon(Transform sample,HayTool tool)
    {
        var renderers=sample.GetComponentsInChildren<MeshRenderer>().Where(x=>x.enabled).ToArray();
        if(renderers.Length==0)return;
        var bounds=renderers[0].bounds;
        foreach(var renderer in renderers)bounds.Encapsulate(renderer.bounds);
        var root=new GameObject("Inventory portrait studio");
        root.transform.position=new Vector3(3000,900,3000);
        foreach(var materialPart in renderers){
            var part=new GameObject("Portrait mesh");part.transform.SetParent(root.transform,false);
            part.transform.localPosition=materialPart.transform.position-bounds.center;
            part.transform.rotation=materialPart.transform.rotation;part.transform.localScale=materialPart.transform.lossyScale;
            part.AddComponent<MeshFilter>().sharedMesh=materialPart.GetComponent<MeshFilter>().sharedMesh;
            part.AddComponent<MeshRenderer>().sharedMaterials=materialPart.sharedMaterials;
        }
        var camera=new GameObject("Inventory portrait camera").AddComponent<Camera>();
        camera.enabled=false;camera.orthographic=true;camera.orthographicSize=bounds.extents.magnitude*1.08f;
        camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(1,0,1);
        var rt=RenderTexture.GetTemporary(384,384,24);var previous=RenderTexture.active;
        var texture=new Texture2D(384,384,TextureFormat.RGB24,false);
        try{
            int view=0;
            foreach(var dir in new[]{new Vector3(.7f,.52f,-1),new Vector3(-1,.55f,-.35f),new Vector3(.28f,1,-.42f)}){
                camera.transform.position=root.transform.position+dir.normalized*4;camera.transform.LookAt(root.transform.position);
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera,new UnityEngine.Rendering.RenderPipeline.StandardRequest{destination=rt});
                RenderTexture.active=rt;texture.ReadPixels(new Rect(0,0,384,384),0,0);texture.Apply();
                File.WriteAllBytes(Path.Combine(Folder,tool+"-portrait"+view++ +".png"),texture.EncodeToPNG());
            }
        }finally{RenderTexture.active=previous;RenderTexture.ReleaseTemporary(rt);Object.Destroy(root);Object.Destroy(camera.gameObject);Object.Destroy(texture);}
    }
    static void Mouse(bool down) => InputSystem.QueueStateEvent(UnityEngine.InputSystem.Mouse.current,down?new MouseState().WithButton(MouseButton.Left):new MouseState());
    public static IEnumerator Run()
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(Path.Combine(Folder,"runtime.txt"),"Save="+RecoveryIsolation.PersistentDataPath+"\n");
        var d=HaystackDirector.ActiveLocalDirector;
        var p=All<PhysicsPlayerController>().First(x=>x.IsOwner);
        var holder=p.GetComponent<HandheldItemController>();
        var market=GameObject.Find("Tool Market").transform;
        var sign=market.Find(RecoveryMarketFixtures.SignName);
        if(sign && PlayerSpawnPoint.TryGetPose(0,market.gameObject.scene,out var spawn)){
            var arrow=sign.Find("Market arrow");
            Log("Sign spawn distance="+Vector3.Distance(sign.position,spawn.position)+" market direction dot="+Vector3.Dot(arrow.forward,Vector3.ProjectOnPlane(market.position-sign.position,Vector3.up).normalized));
            p.ServerCommandTeleport(spawn.position,spawn.rotation.eulerAngles.y);
            yield return new WaitForSecondsRealtime(.6f);
            Capture(sign,"spawn-view");
            var van=All<CampaignVanHub>().FirstOrDefault();
            if(van && van.TryGetMarketExit(out var door,out var outward)){
                var cam=p.ViewCamera;var loc=cam.transform.position;var rotation=cam.transform.rotation;
                cam.transform.position=door+outward*.8f+Vector3.up*1.45f;
                cam.transform.LookAt(sign.position+Vector3.up*2.1f);
                Capture(sign,"van-exit");cam.transform.SetPositionAndRotation(loc,rotation);
            }
            var camera=p.ViewCamera;var old=camera.transform.rotation;camera.transform.LookAt(sign.position+Vector3.up*1.75f);Capture(sign,"sign-view");camera.transform.rotation=old;
        }
        var near=market.GetComponentsInChildren<HayToolStationMarker>().Where(x=>x.IsPurchaseDisplay && x.InteractionCollider && x.DisplayVisual && x.DisplayVisual.Find("Market counter/Merchandise")).ToArray();
        if(near.Length>0){
            var center=near.Aggregate(Vector3.zero,(v,x)=>v+x.InteractionCollider.bounds.center)/near.Length;
            var cam=p.ViewCamera;var loc=cam.transform.position;var rot=cam.transform.rotation;
            var line=(near.Last().transform.position-near.First().transform.position).normalized;
            var side=Vector3.Cross(Vector3.up,line).normalized;
            cam.transform.position=center+side*6+Vector3.up*3;cam.transform.LookAt(center);
            Capture(near[0],"market-overview");
            if(PlayerSpawnPoint.TryGetPose(0,market.gameObject.scene,out var entry)){
                var focus=(center+d.DomeCenterWorld)*.5f;
                var towards=Vector3.ProjectOnPlane(focus-entry.position,Vector3.up).normalized;
                cam.transform.position=entry.position+towards*14f+Vector3.up*1.6f;
                cam.transform.LookAt(focus+Vector3.up*1.1f);Capture(near[0],"road-view");
            }
            cam.transform.SetPositionAndRotation(loc,rot);
        }
        if(near.Length>0 && PlayerSpawnPoint.TryGetPose(0,market.gameObject.scene,out var roadSpawn)){
            var fieldCenter=near.Aggregate(Vector3.zero,(v,x)=>v+x.InteractionCollider.bounds.center)/near.Length;
            var direction=Vector3.ProjectOnPlane((fieldCenter+d.DomeCenterWorld)*.5f-roadSpawn.position,Vector3.up).normalized;
            var viewpoint=roadSpawn.position+direction*25;
            foreach(var hit in Physics.RaycastAll(viewpoint+Vector3.up*55,Vector3.down,110,-1,QueryTriggerInteraction.Ignore))
                if(hit.collider is TerrainCollider){viewpoint.y=hit.point.y+1;break;}
            p.ServerCommandTeleport(viewpoint,Quaternion.LookRotation(direction).eulerAngles.y);
            yield return new WaitForSecondsRealtime(1);
            yield return new WaitForEndOfFrame();
            var screen=ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(Folder,"field-screen.png"),screen.EncodeToPNG());Object.Destroy(screen);
        }
        d.SetDevUnlockAllServer(true);
        var states=Field<NetworkList<HayPlayerToolState>>(d,"networkPlayerTools");
        var visuals=Field<Dictionary<ulong,GameObject>>(d,"localEquippedToolVisuals");
        var hitTest=typeof(HaystackDirector).GetMethod("TryGetRelevantHit",BindingFlags.Instance|BindingFlags.NonPublic,null,new[]{typeof(Ray),typeof(RaycastHit).MakeByRefType(),typeof(ulong)},null);
        var tools = new[] { HayTool.Shovel, HayTool.Pitchfork, HayTool.Vacuum, HayTool.Bucket,
            HayTool.Wheelbarrow, HayTool.Dynamite, HayTool.Bomb };
        bool filtered = !market.GetComponentsInChildren<HayToolStationMarker>()
            .Any(station => station.IsPurchaseDisplay && !RecoveryMarketFixtures.Sells(station.Tool));
        Log("Hay-clearing stock only=" + filtered);
        int passed=0;
        foreach(var tool in tools) {
            var station=All<HayToolStationMarker>().FirstOrDefault(x=>x.Tool==tool && x.IsPurchaseDisplay && x.transform.IsChildOf(GameObject.Find("Tool Market").transform));
            if(!station){Log(tool+" FAIL no station");continue;}
            var merchandise=station.DisplayVisual.Find("Market counter/Merchandise");
            if(merchandise && Environment.GetCommandLineArgs().Contains("-bake-market-icons"))BakeIcon(merchandise,tool);
            Log(tool+" display="+(merchandise && Visible(merchandise))+" displayColliders="+(merchandise?merchandise.GetComponentsInChildren<Collider>().Length:-1));
            int price=HaystackBalance.GetToolPrice(tool,d.TargetPlayerCount);
            d.DevAddCrewCashServer(price);
            long before=d.CrewCash;
            var oldIds=new HashSet<int>(All<NetworkBehaviour>().Select(x=>x.GetInstanceID()));
            var target=station.InteractionCollider.bounds.center;
            for(int angle=0;angle<360 && before==d.CrewCash;angle+=30) {
                var pos=target+Quaternion.Euler(0,angle,0)*new Vector3(0,.15f,-1.6f);
                p.ServerCommandTeleport(pos,angle);
                yield return new WaitForSecondsRealtime(.5f);
                var eye=p.ViewCamera.transform;eye.LookAt(target); Physics.SyncTransforms();
                object[] args={new Ray(eye.position,eye.forward),default(RaycastHit),ulong.MaxValue};
                if(!(bool)hitTest.Invoke(d,args)||((RaycastHit)args[1]).collider.GetComponentInParent<HayToolStationMarker>()!=station)continue;
                if(merchandise)Capture(merchandise,tool+"-stall");
                HaystackDirector.TryHandleAimedInteractionOwner(p,p.GetComponent<TwoHandGrabController>());
                yield return new WaitForSecondsRealtime(.5f);
            }
            bool bought=before-d.CrewCash==price && price>0;
            Log(tool+" paid="+(before-d.CrewCash)+" price="+price);
            if(!bought)continue;
            bool held=false,ground=false,used=false;
            if(tool==HayTool.Wheelbarrow) {
                var cart=All<HayWheelbarrowVehicle>().FirstOrDefault(x=>!oldIds.Contains(x.GetInstanceID()));
                if(cart) {
                    ground=Capture(cart,tool+"-world");
                    p.ServerCommandTeleport(cart.PushInteractionPoint(p.transform.position),0);
                    yield return new WaitForSecondsRealtime(.5f);
                    var oldHay=new HashSet<int>(All<HayPiecePickup>().Select(x=>x.GetInstanceID()));
                    d.DevSpawnHayPieceServer(HayRarity.Gold,p.OwnerClientId,out _);
                    var cargo=All<HayPiecePickup>().FirstOrDefault(x=>!oldHay.Contains(x.GetInstanceID()));
                    bool loaded=cargo && cart.SecureLooseCargoServer(cargo);
                    cart.BeginPushServer(p);held=cart.IsBeingPushed&&cart.HasCompletePushRig;
                    held=held && Capture(cart,tool+"-pushing");
                    var start=cart.transform.position;
                    InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState(Key.W));
                    for(int j=0;j<30;j++){cart.ApplyStablePushServer(p);yield return new WaitForFixedUpdate();}
                    InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState());
                    float shift=Vector3.Distance(start,cart.transform.position);cart.EndPushServer(p);used=shift>.1f&&!cart.IsBeingPushed&&loaded&&cart.SecuredCargoCount>0;Log("cart travel="+shift+" cargo="+cart.SecuredCargoCount);
                }
            } else {
                int slot=Enumerable.Range(0,d.UnlockedHotbarSlots).Where(i=>d.GetHotbarTool(p.OwnerClientId,i)==tool).DefaultIfEmpty(-1).First();
                if(slot<0){Log("FAIL no purchased slot");continue;}
                HaystackDirector.TrySelectLocalHotbarOwner(p,slot);
                float heading=tool==HayTool.Bomb?225:tool==HayTool.Shovel?135:tool==HayTool.Bucket?90:tool==HayTool.Vacuum?45:0;
                p.ServerCommandTeleport(d.DomeCenterWorld+Quaternion.Euler(0,heading,0)*new Vector3(0,1,-d.DomeRadius-.5f),heading);
                yield return new WaitForSecondsRealtime(1.5f);
                var bar=HayToolHotbarView.Ensure();
                var beforeSnapshot=typeof(HayToolHotbarView).GetField("tools",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(bar) as HayTool[];
                Log("Presented before refresh="+beforeSnapshot[slot]+" actual="+d.GetHotbarTool(p.OwnerClientId,slot));

                yield return new WaitForSecondsRealtime(.5f);
                var images=bar?(UnityEngine.UI.Image[])typeof(HayToolHotbarView).GetField("slotIcons",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(bar):null;
                var assigned=images!=null&&slot<images.Length&&images[slot]?images[slot].sprite:null;
                bool iconMatches=assigned&&assigned.name=="Original replacement/Farm market/"+tool;
                Log(tool+" hotbarSlot="+slot+" sprite="+(assigned?assigned.name:"missing")+" matches="+iconMatches);
                var explosive=All<ExplosiveFindItemBase>().FirstOrDefault(x=>!oldIds.Contains(x.GetInstanceID()));
                held=d.GetEquippedTool(p.OwnerClientId)==tool && ((visuals.TryGetValue(p.OwnerClientId,out var visual)&&visual&&Capture(visual.transform,tool+"-held"))||Capture(explosive,tool+"-held"));
                if(tool==HayTool.Bomb||tool==HayTool.Dynamite) {
                    if(explosive) {
                        bool released=HaystackDirector.TryDropEquippedToolOwner(p);
                        float settleDeadline=Time.realtimeSinceStartup+12;
                        float quiet=0;
                        Vector3 last=explosive.transform.position;
                        while(quiet<.65f && Time.realtimeSinceStartup<settleDeadline){
                            yield return new WaitForSecondsRealtime(.15f);
                            var position=explosive.transform.position;
                            quiet=Vector3.Distance(last,position)<.012f?quiet+.15f:0;
                            last=position;
                        }
                        var bodyColliders=explosive.GetComponentsInChildren<Collider>().Where(c=>c.enabled&&!c.isTrigger).ToArray();
                        bool touching=false;
                        foreach(var c in bodyColliders){
                            var bb=c.bounds;
                            touching|=Physics.RaycastAll(bb.center,Vector3.down,bb.extents.y+.15f,~0,QueryTriggerInteraction.Ignore)
                                .Any(h=>!h.collider.transform.IsChildOf(explosive.transform));
                        }
                        ground=released && (quiet>=.65f || touching) && !explosive.InventoryStowed && Capture(explosive,tool+"-world");
                        Log("Ground surface below collider="+touching);
                        Log("Released before ignition; stationary seconds="+quiet);
                        bool lit=explosive.TryLightFuseServer(p.OwnerClientId)&&explosive.IsLit;
                        float until=Time.realtimeSinceStartup+explosive.FuseSeconds+8;
                        p.ServerCommandTeleport(d.DomeCenterWorld+new Vector3(0,3,-d.DomeRadius-35),180);
                        while(explosive&&explosive.IsSpawned&&Time.realtimeSinceStartup<until)yield return null;
                        used=lit&&(!explosive||!explosive.IsSpawned);Log("lit="+lit+" consumed="+used);
                    }
                } else {
                    bool scanning=tool==HayTool.Magnet||tool==HayTool.MetalDetector;
                    HayPiecePickup metal=null;
                    if(scanning){
                        p.ServerCommandTeleport(d.DomeCenterWorld+new Vector3(0,1,-d.DomeRadius-6),180);
                        yield return new WaitForSecondsRealtime(1);
                        var oldMetal=new HashSet<int>(All<HayPiecePickup>().Select(x=>x.GetInstanceID()));
                        d.DevSpawnHayPieceServer(HayRarity.Gold,p.OwnerClientId,out _);
                        metal=All<HayPiecePickup>().FirstOrDefault(x=>!oldMetal.Contains(x.GetInstanceID()));
                    }
                    int stored=states[0].GetStoredHay(slot),charge=states[0].GetBatteryCharge(slot);
                    for(int attempt=0;attempt<4&&!used;attempt++){
                        if(metal){
                            var rb=metal.GetComponent<Rigidbody>();rb.position=p.ServerEyePosition+p.ServerViewRotation*Vector3.forward*2.8f-Vector3.up*.35f;
                            rb.linearVelocity=Vector3.zero;Physics.SyncTransforms();
                        }
                        Mouse(true); float until=Time.realtimeSinceStartup+1.25f;
                        bool responded=false;
                        while(Time.realtimeSinceStartup<until){
                            if(tool==HayTool.Magnet && Field<Dictionary<ulong,MagnetPresentationSignal>>(d,"localMagnetSignals").TryGetValue(p.OwnerClientId,out var mag) && mag.Accelerating)responded=true;
                            if(tool==HayTool.MetalDetector && Field<Dictionary<ulong,MetalDetectorPresentationSignal>>(d,"localMetalDetectorSignals").TryGetValue(p.OwnerClientId,out var det) && det.Kind!=MetalDetectorSignalKind.None)responded=true;
                            yield return null;
                        }
                        if(tool==HayTool.Magnet)used=responded;
                        else if(tool==HayTool.MetalDetector)used=responded && states[0].GetBatteryCharge(slot)<charge;
                        else used=states[0].GetStoredHay(slot)>stored;
                        Mouse(false);yield return new WaitForSecondsRealtime(.45f);
                    }
                    Log("hay="+stored+"->"+states[0].GetStoredHay(slot)+" charge="+charge+"->"+states[0].GetBatteryCharge(slot));
                    p.ServerCommandTeleport(p.transform.position,180);
                    yield return new WaitForSecondsRealtime(.5f);
                    bool drop=HaystackDirector.TryDropEquippedToolOwner(p);
                    yield return new WaitForSecondsRealtime(1.25f);
                    ground=drop&&(tool==HayTool.Bucket?All<HayBucket>().Any(x=>!oldIds.Contains(x.GetInstanceID())&&Capture(x,tool+"-world")):All<HayInventoryWorldItem>().Any(x=>!oldIds.Contains(x.GetInstanceID())&&x.Tool==tool&&Capture(x.transform.Find("Tool Variant "+tool),tool+"-world")));
                }
            }
            Log(tool+" held="+held+" used="+used+" world="+ground);
            if(held&&used&&ground)passed++;
        }
        Log("Passed="+passed+"/"+tools.Length);Application.Quit(filtered && passed==tools.Length?0:1);
    }
}
