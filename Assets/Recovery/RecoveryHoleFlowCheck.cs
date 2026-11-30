using System.Collections;
using System.IO;
using System.Reflection;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

public sealed class RecoveryHoleFlowCheck : MonoBehaviour
{
    string output,report;bool passed=true;
    void Check(string name,bool ok,string detail=""){passed&=ok;File.AppendAllText(report,(ok?"PASS ":"FAIL ")+name+" "+detail+"\n");}
    void Capture(Camera cam,string path)
    {
        // Capture after the engine's end-of-frame procedural hay draws, not an early manual Camera.Render.
        ScreenCapture.CaptureScreenshot(path);
    }
    IEnumerator Start()
    {
        output=Path.GetFullPath(Path.Combine(Application.dataPath, System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-hay-count-hud-check") >= 0 ? "../../../../Evidence/HayCountHud-20261120" : "../../../../Evidence/HoleFlow-20261119/V14"));Directory.CreateDirectory(output);
        report=Path.Combine(output,"runtime.txt");File.WriteAllText(report,"AssemblyMVID="+typeof(RecoveryHoleSphere).Assembly.ManifestModule.ModuleVersionId+"\nSave="+RecoveryIsolation.PersistentDataPath+"\n");
        if(!RecoveryIsolation.PersistentDataPath.EndsWith("HoleFlowTest")){Check("isolation",false);Application.Quit(1);yield break;}
        float deadline=Time.realtimeSinceStartup+180;
        while((UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Lobby"||!ShaderWarmupGate.IsReady)&&Time.realtimeSinceStartup<deadline)yield return null;
        var network=FindFirstObjectByType<GameNetworkSession>();
        using(var socket=new System.Net.Sockets.UdpClient(0))typeof(GameNetworkSession).GetField("directPort",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(network,((System.Net.IPEndPoint)socket.Client.LocalEndPoint).Port);
        var panel=GetComponent<RecoveryGiftPanel>();panel.StartCoroutine("StartRun");
        while(!HaystackDirector.ActiveLocalDirector&&Time.realtimeSinceStartup<deadline)yield return null;
        yield return new WaitForSecondsRealtime(18);
        var pile=HaystackDirector.ActiveLocalDirector;
        if(!pile){Check("campaign",false);Application.Quit(1);yield break;}
        // This isolated recording does not accept desktop input intended for other apps.
        foreach(var device in UnityEngine.InputSystem.InputSystem.devices)
            if(device is UnityEngine.InputSystem.Keyboard || device is UnityEngine.InputSystem.Mouse || device is UnityEngine.InputSystem.Gamepad)UnityEngine.InputSystem.InputSystem.DisableDevice(device);
        LocalPauseSettingsService.Instance?.SetPauseMenuOpen(false);
        var dome=FindFirstObjectByType<HayDomeRenderer>();var grass=dome.GetComponent<RecoveryGrass>();
        Check("full-pile-gpu-poses",grass&&grass.DrawnCount==dome.StrandCount&&grass.DrawnCount>5000000,
            "logical="+dome.StrandCount+" uploaded="+(grass?grass.DrawnCount:0)+" chunks="+(grass?grass.ChunkCount:0));
        dome.SetSourceBudget(1);
        Check("no-source-budget-ceiling",dome.RenderedStrandCount==dome.StrandCount,"rendered="+dome.RenderedStrandCount);
        long capacities=0;bool identity=true;
        for(int cell=0;cell<dome.CellCount;cell++)
        {
            int capacity=dome.GetRenderedCellStrandCapacity(cell);capacities+=capacity;
            if(capacity>0)identity &= dome.ResolveRenderedLogicalStrandIndex(cell,0)==cell && dome.ResolveRenderedLogicalStrandIndex(cell,capacity-1)==(capacity-1)*dome.CellCount+cell;
        }
        Check("no-cell-sampling-ceiling",capacities==dome.StrandCount&&identity,"cellSum="+capacities);
        dome.SetSourceBudget(0);
        var cam=new GameObject("Hole transfer inspection camera").AddComponent<Camera>();cam.CopyFrom(Camera.main);cam.depth=100;cam.fieldOfView=65;
        Vector3 blackAnchor=Vector3.zero;
        foreach(bool white in new[]{false,true})
        {
            string mode=white?"white":"black",dir=Path.Combine(output,mode);Directory.CreateDirectory(dir);
            long before=pile.RemainingPileHay;
            Check(mode+"-trigger",panel.Trigger(white?"WhiteHole":"BlackHole","{\"amount\":\"20000\",\"viewer_name\":\"HoleFlowTest\"}"));
            RecoveryHoleSphere effect=null;float limit=Time.realtimeSinceStartup+50;
            while(!effect&&Time.realtimeSinceStartup<limit)
            {
                foreach(var candidate in FindObjectsByType<RecoveryHoleSphere>(FindObjectsSortMode.None))if(candidate.White==white)effect=candidate;
                yield return null;
            }
            if(!effect){Check(mode+"-original-hook",false);continue;}
            var native=effect.OriginalCore;Check(mode+"-original-hook",native&&effect.VisibleCore);
            Check(mode+"-visible-flight-pass",effect.FlyingMaterial&&effect.FlyingMaterial.shader.name=="Workspace/Visible Flying Pile Straw"&&effect.FlyingMaterial.renderQueue==3990);
            Check(mode+"-same-pile-appearance-source",effect.StrawMaterial==RecoveryShaderMigration.ProceduralStrawMaterial,effect.StrawMaterial.shader.name);
            if(!white)blackAnchor=native.position;
            else Check("white-uses-original-black-anchor",Vector3.Distance(native.position,blackAnchor)<.01f,"black="+blackAnchor+" white="+native.position);
            var toward=(pile.DomeCenterWorld-native.position).normalized;
            cam.transform.position=native.position-toward*13+Vector3.up*6+Vector3.Cross(toward,Vector3.up)*6;
            cam.transform.LookAt(Vector3.Lerp(native.position,pile.DomeCenterWorld,.2f));
            bool visibilitySampled=false;
            float exposed=0;int pulses=0;
            int frames=0,peak=0,events=0,emitted=0;float gap=0,begin=Time.unscaledTime,maxSize=0,lastSize=0;bool shrinking=false;float closeMin=100;
            limit=Time.realtimeSinceStartup+100;
            while(effect&&Time.realtimeSinceStartup<limit)
            {
                exposed=Mathf.Max(exposed,effect.MaximumExposedArc);pulses=effect.Pulses;
                peak=Mathf.Max(peak,effect.LiveParticles);events=effect.SurfaceEvents;emitted=effect.Emitted;
                if(effect.Emitted>0&&effect.AppearanceSamples!=effect.Emitted)Check(mode+"-pile-appearance-sampling",false);
                if(effect.OriginalCore)gap=Mathf.Max(gap,Vector3.Distance(effect.VisibleCore.position,effect.OriginalCore.position));
                LocalPauseSettingsService.Instance?.SetPauseMenuOpen(false);
                float size=effect.VisibleCore.localScale.x;
                if(white&&!visibilitySampled&&size>2.5f)
                {
                    Check("white-overlay-material",effect.AlwaysVisibleWhite);
                    yield return new WaitForEndOfFrame();
                    var tex=ScreenCapture.CaptureScreenshotAsTexture();
                    var pixel=cam.WorldToScreenPoint(effect.VisibleCore.position);
                    var edge=cam.WorldToScreenPoint(effect.VisibleCore.position+cam.transform.right*(size*.2f));
                    float span=Mathf.Abs(edge.x-pixel.x);int clear=0,total=0;
                    for(int x=-3;x<=3;x++)for(int y=-3;y<=3;y++)
                    {
                        int px=Mathf.RoundToInt(pixel.x+x*span/3),py=Mathf.RoundToInt(pixel.y+y*span/3);
                        if(px<0||py<0||px>=tex.width||py>=tex.height)continue;
                        var color=tex.GetPixel(px,py);total++;
                        if(color.r>.97f&&color.g>.97f&&color.b>.97f)clear++;
                    }
                    Check("white-unoccluded-core",total==49&&clear==total,"whitePixels="+clear+"/"+total);
                    File.WriteAllBytes(Path.Combine(output,"white-visibility.png"),tex.EncodeToPNG());Destroy(tex);visibilitySampled=true;
                }
                maxSize=Mathf.Max(maxSize,size);if(maxSize>1&&size<lastSize-.01f)shrinking=true;if(shrinking)closeMin=Mathf.Min(closeMin,size);lastSize=size;
                if(effect.SurfaceEvents>0)
                {
                    Vector3 surface=effect.LastSurface,hole=effect.transform.position;
                    var start=RecoveryHoleSphere.FlightPoint(surface,hole,white,0);var end=RecoveryHoleSphere.FlightPoint(surface,hole,white,1);
                    if(Vector3.Distance(start,white?hole:surface)>.001f||Vector3.Distance(end,white?surface:hole)>.001f)Check(mode+"-endpoint",false);
                }
                File.AppendAllText(Path.Combine(dir,"frames.txt"),frames+","+(Time.unscaledTime-begin).ToString("F4",System.Globalization.CultureInfo.InvariantCulture)+","+size.ToString("F4",System.Globalization.CultureInfo.InvariantCulture)+"\n");
                Capture(cam,Path.Combine(dir,frames.ToString("D3")+".png"));frames++;
                yield return new WaitForSecondsRealtime(.15f);
            }
            if(white)Check("white-visibility-tested",visibilitySampled);
            Check(mode+"-native-position-match",gap<.001f,"maximumGap="+gap+" native="+(native?native.position.ToString():"retired"));
            Check(mode+"-exposed-moving-packets",exposed>6&&pulses>=5,"airArc="+exposed+" pulses="+pulses);
            Check(mode+"-actual-slot-transfers",events>0&&emitted>100&&peak>20,"events="+events+" emitted="+emitted+" peak="+peak);
            Check(mode+"-shrink",shrinking&&closeMin<.1f,"maxDiameter="+maxSize+" final="+closeMin);
            Check(mode+"-cleanup",!effect);
            Check(mode+"-gameplay",white?pile.RemainingPileHay>before:pile.RemainingPileHay<before,"before="+before+" after="+pile.RemainingPileHay);
            Capture(cam,Path.Combine(output,mode+"-finished.png"));
        }
        var seen=new System.Collections.Generic.HashSet<int>();int coexistPeak=0;float minimumGap=float.PositiveInfinity;
        Vector3 firstAnchor=Vector3.zero;
        for(int request=0;request<4;request++)
        {
            Check("repeat-trigger-"+request,panel.Trigger(request%2==0?"BlackHole":"WhiteHole","{\"amount\":\"20000\",\"viewer_name\":\"SpacingTest\"}"));
            RecoveryHoleSphere fresh=null;float timeout=Time.realtimeSinceStartup+25;
            while(!fresh&&Time.realtimeSinceStartup<timeout)
            {
                var all=FindObjectsByType<RecoveryHoleSphere>(FindObjectsSortMode.None);coexistPeak=Mathf.Max(coexistPeak,all.Length);
                for(int i=0;i<all.Length;i++)
                {
                    if(!seen.Contains(all[i].GetInstanceID()))fresh=all[i];
                    for(int j=0;j<i;j++)minimumGap=Mathf.Min(minimumGap,Vector3.Distance(all[i].transform.position,all[j].transform.position));
                }
                yield return null;
            }
            Check("repeat-native-created-"+request,fresh);
            if(fresh){seen.Add(fresh.GetInstanceID());if(request==0)firstAnchor=fresh.PreferredAnchor;}
        }
        Check("repeated-and-mixed-cores-spaced",coexistPeak>=3&&minimumGap>=RecoveryHoleSphere.MinimumCoreSpacing-.001f,"peak="+coexistPeak+" minimumCentreDistance="+minimumGap);
        var active=FindObjectsByType<RecoveryHoleSphere>(FindObjectsSortMode.None);
        if(active.Length>0)
        {
            Vector3 centre=Vector3.zero;foreach(var effect in active)centre+=effect.transform.position;centre/=active.Length;
            var outwards=Vector3.ProjectOnPlane(centre-pile.DomeCenterWorld,Vector3.up).normalized;
            cam.transform.position=centre+outwards*20+Vector3.up*9;cam.transform.LookAt(centre);
            yield return new WaitForSecondsRealtime(.8f);Capture(cam,Path.Combine(output,"repeated-cores.png"));
        }
        float expiry=Time.realtimeSinceStartup+60;
        while(FindObjectsByType<RecoveryHoleSphere>(FindObjectsSortMode.None).Length>0&&Time.realtimeSinceStartup<expiry)yield return null;
        Check("repeat-cleanup",FindObjectsByType<RecoveryHoleSphere>(FindObjectsSortMode.None).Length==0);
        panel.Trigger("BlackHole","{\"amount\":\"1000\"}");
        RecoveryHoleSphere reused=null;float reuseDeadline=Time.realtimeSinceStartup+20;
        while(!reused&&Time.realtimeSinceStartup<reuseDeadline){reused=FindFirstObjectByType<RecoveryHoleSphere>();yield return null;}
        Check("released-slot-reused",reused&&Vector3.Distance(reused.transform.position,reused.PreferredAnchor)<.001f);
        File.AppendAllText(report,"PASS="+passed+"\n");yield return new WaitForSecondsRealtime(1);Application.Quit(passed?0:1);
    }
}


