using System.Collections;
using System.IO;
using System.Reflection;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

public sealed class RecoveryHayWaterfallCheck : MonoBehaviour
{
    string output,report;
    bool failed;
    void Check(string name,bool pass,string detail="") {failed|=!pass;File.AppendAllText(report,(pass?"PASS ":"FAIL ")+name+" "+detail+"\n");}
    IEnumerator Start()
    {
        bool airdrop=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-check-airdrop")>=0;
        bool physics=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-check-airdrop-physics")>=0;
        bool tall = System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-check-airdrop-tall")>=0;
        bool recording = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-check-airdrop-recording") >= 0;
        output=Path.GetFullPath(Path.Combine(Application.dataPath,airdrop?(physics?(recording?"../../../Evidence/AirdropRepeatCheck-20261122":tall?"../../../Evidence/AirdropClearance-20261121/Tall":"../../../Evidence/AirdropClearance-20261121/Standard"):"../../../Evidence/AirdropLandingScale-20261121"):"../../../Evidence/HayRainPerformance"));Directory.CreateDirectory(output);report=Path.Combine(output,System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-check-airdrop-reload")>=0?"reload.txt":"runtime.txt");
        File.WriteAllText(report,"Save="+RecoveryIsolation.PersistentDataPath+"\nMVID="+typeof(RecoveryHayWaterfall).Assembly.ManifestModule.ModuleVersionId+"\n");
        Check("isolated-save",RecoveryIsolation.PersistentDataPath.EndsWith(physics?(recording?"AirdropRepeatCheck":tall?"AirdropClearanceTallTest":"AirdropClearanceTest"):"HayWaterfallTest"));if(failed){Application.Quit(1);yield break;}
        float deadline=Time.realtimeSinceStartup+180;
        while((UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Lobby"||!ShaderWarmupGate.IsReady)&&Time.realtimeSinceStartup<deadline)yield return null;
        var network=FindFirstObjectByType<GameNetworkSession>();if(!network){Check("lobby",false);Application.Quit(1);yield break;}
        using(var socket=new System.Net.Sockets.UdpClient(0))typeof(GameNetworkSession).GetField("directPort",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(network,((System.Net.IPEndPoint)socket.Client.LocalEndPoint).Port);
        var gifts=GetComponent<RecoveryGiftPanel>();
        if (!airdrop || physics)
        {
            var hud = FindFirstObjectByType<ProductionCanvasHud>();
            bool copiedSave = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-check-airdrop-copy") >= 0;
            bool reload = copiedSave || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-check-airdrop-reload") >= 0;
            typeof(ProductionCanvasHud).GetMethod(reload ? "ContinueDefaultCampaign" : "StartDefaultCampaignConfirmed",
                BindingFlags.Instance | BindingFlags.NonPublic).Invoke(hud, null);
        }
        else gifts.StartCoroutine("StartRun");
        while(!HaystackDirector.ActiveLocalDirector&&Time.realtimeSinceStartup<deadline)yield return null;
        yield return new WaitForSecondsRealtime(18);
        if (airdrop && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-check-airdrop-late") >= 0)
            while (Time.time <= 91f) yield return null;
        if(airdrop)
        {
            bool resume = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-check-airdrop-reload") >= 0;
            var director = HaystackDirector.ActiveLocalDirector;
            var heap = director ? director.PhysicsHay : null;
            if (resume)
            {
                var saved = File.ReadAllLines(Path.Combine(output, "checkpoint.txt"));
                var point = new Vector3(float.Parse(saved[0], System.Globalization.CultureInfo.InvariantCulture), 0f,
                    float.Parse(saved[1], System.Globalization.CultureInfo.InvariantCulture));
                float expected = float.Parse(saved[2], System.Globalization.CultureInfo.InvariantCulture);
                float depth = heap?.HayDepth(point) ?? 0f;
                Check("campaign-reload-restores-ridge", depth > 1.9f && Mathf.Abs(depth - expected) < .15f,
                    $"saved={expected:F3} reloaded={depth:F3}");
                Application.Quit(failed ? 1 : 0); yield break;
            }
            if (physics)
                Check("physical-pile", HaystackDirector.ActiveLocalDirector && HaystackDirector.ActiveLocalDirector.PhysicsHay != null);
            Vector3 peak = director.DomeCenterWorld;
            if (tall && heap != null && heap.TryCellAt(peak, out int peakX, out int peakZ))
            {
                int height = Mathf.RoundToInt(28f / heap.MetresPerUnit);
                var fixture = new System.Collections.Generic.List<(int, int)>();
                for (int z = peakZ - 10; z <= peakZ + 10; z++)
                for (int x = peakX - 10; x <= peakX + 10; x++)
                    fixture.Add((z * heap.Width + x, height));
                heap.AddPackedRidge(fixture, (long)height * fixture.Count, height * fixture.Count / 64);
                Check("pile-above-old-route", heap.SurfaceHeight(peak) > peak.y + director.DomeHeight + 12f,
                    $"peak={heap.SurfaceHeight(peak):F2} old-plane={peak.y + director.DomeHeight + 12f:F2}");
            }
            float originHeight = heap?.SurfaceHeight(peak) ?? peak.y;
            var initialUnits = heap == null ? null : new int[heap.CellCount];
            if (initialUnits != null)
                for (int i = 0; i < initialUnits.Length; i++) initialUnits[i] = heap.UnitsAt(i);
            Camera comparison = null;
            if (physics && !tall && Camera.main)
            {
                comparison = new GameObject("Airdrop height comparison").AddComponent<Camera>();
                comparison.CopyFrom(Camera.main);
                var right = Vector3.ProjectOnPlane(Camera.main.transform.right, Vector3.up).normalized;
                comparison.transform.position = peak + right * 49f + Vector3.up * 13f;
                comparison.transform.LookAt(peak + Vector3.up * 10f);
                yield return new WaitForEndOfFrame();
                Capture(comparison, "before-drop.png");
            }
            long hayBefore = heap?.TotalUnits ?? 0;
            var hayHud = GetComponent<RecoveryHayCountHud>();
            long hudBefore = hayHud.DisplayedCount;
            if (recording)
            {
                ScreenCapture.CaptureScreenshot(Path.Combine(output, "hud-before-airdrop.png"));
                yield return new WaitForSecondsRealtime(.35f);
            }
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-check-airdrop-external") >= 0)
            {
                var response = gifts.TestExternalAirdrop("{\"amount\":\"5000\"}");
                while (!response.IsCompleted) yield return null;
                Check("external-gift-route", response.Status == System.Threading.Tasks.TaskStatus.RanToCompletion &&
                    response.Result.Contains("Queued: Airdrop"));
            }
            else Check("gift",gifts.Trigger("Airdrop","{\"amount\":\"5000\"}"));
            float untilTrail=Time.realtimeSinceStartup+35;
            int samples=0;
            Vector3 first=Vector3.zero;
            float travel=0;
            bool sawAirborneBeforeDeposit = false;
            bool checkedFirstDeposit = false;
            float nearestGroundGap = float.PositiveInfinity;
            bool sawApproach = false, capturedFlyby = false, pauseChecked = false;
            bool checkPause = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-check-airdrop-pause") >= 0;
            float peakClearance = float.PositiveInfinity;
            var falling = new ParticleSystem.Particle[36000];
            while(Time.realtimeSinceStartup<untilTrail)
            {
                yield return null;
                var trail=FindFirstObjectByType<RecoveryAirdropTrail>();
                if(!trail && samples>0)break;
                if(!trail || !trail.enabled)continue;
                var system=trail.GetComponentInChildren<ParticleSystem>();
                var plane = GameObject.Find("Airdrop aircraft");
                sawApproach |= plane && system && system.particleCount == 0;
                if (plane && Vector3.ProjectOnPlane(plane.transform.position - peak, Vector3.up).magnitude < 4f)
                {
                    foreach (var part in plane.GetComponentsInChildren<MeshRenderer>())
                        if (part.enabled) peakClearance = Mathf.Min(peakClearance, part.bounds.min.y - originHeight);
                    if (!capturedFlyby && system && system.particleCount > 10 && Camera.main)
                    {
                        var shot = new GameObject("Airdrop flyby inspection").AddComponent<Camera>();
                        shot.CopyFrom(Camera.main);
                        var right = plane.transform.right;
                        shot.transform.position = peak + right * 38f + Vector3.up * (originHeight - peak.y + 1f);
                        shot.transform.LookAt(new Vector3(peak.x, (plane.transform.position.y + originHeight) * .5f, peak.z));
                        yield return new WaitForEndOfFrame();
                        Capture(shot, "plane-and-falling-hay.png");
                        Destroy(shot.gameObject);
                        capturedFlyby = true;
                    }
                }
                if(!system || system.particleCount<10)continue;
                if (checkPause && !pauseChecked && plane && heap != null)
                {
                    Vector3 beforePause = plane.transform.position;
                    long unitsBeforePause = heap.TotalUnits;
                    float previousScale = Time.timeScale;
                    Time.timeScale = 0f;
                    yield return new WaitForSecondsRealtime(1.25f);
                    Time.timeScale = previousScale;
                    Check("pause-holds-flight-and-deposit", plane &&
                        Vector3.Distance(beforePause, plane.transform.position) < .01f &&
                        unitsBeforePause == heap.TotalUnits);
                    pauseChecked = true;
                }
                if(samples++==0)first=trail.transform.position;
                travel=Mathf.Max(travel,Vector3.Distance(first,trail.transform.position));
                var ground = director.GetComponent<RecoveryAirdropGround>();
                if (!ground || checkedFirstDeposit) continue;
                int landedPieces = physics ? ground.DepositedPieces : ground.StrandCount;
                int particleCount = system.GetParticles(falling);
                float gap = float.PositiveInfinity;
                for (int i = 0; i < particleCount; i++)
                {
                    var position = falling[i].position;
                    var offset = Vector3.ProjectOnPlane(position - ground.FirstEmission, Vector3.up);
                    if (offset.sqrMagnitude > 4f ||
                        !TerrainSandService.TryGetTerrainHeight(position, out float groundHeight)) continue;
                    gap = Mathf.Min(gap, position.y - groundHeight);
                }
                nearestGroundGap = Mathf.Min(nearestGroundGap, gap);
                sawAirborneBeforeDeposit |= landedPieces == 0 && gap > 2f && !float.IsInfinity(gap);
                if (landedPieces == 0) continue;
                checkedFirstDeposit = true;
                Check("airdrop-deposits-after-visible-contact", sawAirborneBeforeDeposit && nearestGroundGap <= 2f && nearestGroundGap >= -1f,
                    $"airborne-without-ridge={sawAirborneBeforeDeposit} lowest-gap={nearestGroundGap:F2}m");
            }
            if (comparison)
            {
                yield return new WaitForEndOfFrame();
                Capture(comparison, "after-drop.png");
                Destroy(comparison.gameObject);
            }
            if (checkPause) Check("pause-was-exercised", pauseChecked);
            Check("plane-visible-before-release", sawApproach);
            Check("plane-clears-peak", peakClearance >= 4f && !float.IsInfinity(peakClearance), $"clearance={peakClearance:F2}m");
            Check("flyby-capture", capturedFlyby);
            if (!checkedFirstDeposit) Check("observed-first-deposit", false);
            Check("moving-emission",samples>=3 && travel>5,"frames="+samples+" travel="+travel);
            yield return new WaitForSecondsRealtime(.35f);
            Check("rendered-hud-hay-increase", hayHud.DisplayedCount > hudBefore &&
                hayHud.DisplayedCount == (heap?.TotalPieces ?? director.RemainingPileHay),
                $"before={hudBefore} text={hayHud.DisplayedText} actual={heap?.TotalPieces ?? director.RemainingPileHay}");
            ScreenCapture.CaptureScreenshot(Path.Combine(output, "hud-after-airdrop.png"));
            yield return new WaitForSecondsRealtime(.35f);
            Check("actual-hay-increase", heap == null || heap.TotalUnits > hayBefore, $"before={hayBefore / 64} after={(heap?.TotalUnits ?? 0) / 64}");
            Check("cleanup",!FindFirstObjectByType<RecoveryAirdropTrail>());
            var deposit = FindFirstObjectByType<RecoveryAirdropGround>();
            int settledCount = deposit ? (physics ? deposit.DepositedPieces : deposit.StrandCount) : 0;
            Check("ground-trail-after-flyby", deposit && settledCount > 25000 &&
                Mathf.Max(deposit.TrailBounds.size.x, deposit.TrailBounds.size.z) > 10,
                deposit ? $"settled-count={settledCount} bounds={deposit.TrailBounds}" : "missing");
            if (deposit && settledCount > 0 && Camera.main)
            {
                if (!physics)
                    Check("raised-ridge", deposit.CrestHeight > RecoveryAirdropGround.RidgeHeight - .3f, $"meters={deposit.CrestHeight:F3}");
                Check("first-emission-lands", Vector3.Distance(deposit.FirstEmission, deposit.FirstDeposit) < .01f,
                    $"emission={deposit.FirstEmission} deposit={deposit.FirstDeposit}");
                var pileCenter = physics ? deposit.RouteCenter : HaystackDirector.ActiveLocalDirector.DomeCenterWorld;
                if (physics)
                    Check("surface-specific-arrivals", deposit.LandedBands > 100 && deposit.LargestLandingTimeSpread > .05f,
                        $"landed={deposit.LandedBands} largest-slice-spread={deposit.LargestLandingTimeSpread:F3}s");
                float offset = Vector3.ProjectOnPlane((deposit.FirstDeposit + deposit.LastDeposit) * .5f - pileCenter, Vector3.up).magnitude;
                Check("symmetric-ground-endpoints", offset < .5f,
                    $"midpoint-offset={offset:F3} entry={deposit.FirstDeposit} exit={deposit.LastDeposit}");
                var inspectionCamera = new GameObject("AirDrop inspection inspectionCamera").AddComponent<Camera>();
                inspectionCamera.CopyFrom(Camera.main);
                var trailCenter = deposit.TrailBounds.center;
                inspectionCamera.transform.position = trailCenter + Vector3.up * Mathf.Max(38f, deposit.TrailBounds.size.magnitude * .65f);
                inspectionCamera.transform.LookAt(trailCenter);
                yield return new WaitForEndOfFrame();
                Capture(inspectionCamera, "settled-trail.png");
                var near = physics ? deposit.LastDeposit : deposit.FirstDeposit;
                var along = Vector3.ProjectOnPlane(trailCenter - near, Vector3.up).normalized;
                if (physics) near += along * Mathf.Max(0, Vector3.Distance(near, trailCenter) - HaystackDirector.ActiveLocalDirector.DomeRadius - 4f);
                if (TerrainSandService.TryGetTerrainHeight(near, out float groundY))
                {
                    near.y = groundY;
                    inspectionCamera.transform.position = near - along * 9f +
                        Vector3.Cross(Vector3.up, along) * (RecoveryAirdropGround.HalfWidth + 5f) + Vector3.up * 3f;
                    inspectionCamera.transform.LookAt(near + along * 4f + Vector3.up * 2f);
                    yield return new WaitForEndOfFrame();
                    Capture(inspectionCamera, "ridge-start.png");
                }
                Destroy(inspectionCamera.gameObject);
                if (physics && heap != null)
                {
                    var segment = Vector3.ProjectOnPlane(deposit.LastDeposit - deposit.FirstDeposit, Vector3.up);
                    int offRoute = 0;
                    float largestOutsideRise = 0f;
                    int lowSections = 0;
                    float firstLowSection = -1f;
                    float lastLowSection = -1f;
                    for (int i = 0; i < initialUnits.Length; i++)
                    {
                        var cell = heap.CellCenter(i % heap.Width, i / heap.Width);
                        var delta = Vector3.ProjectOnPlane(cell - deposit.FirstDeposit, Vector3.up);
                        float t = Mathf.Clamp01(Vector3.Dot(delta, segment) / segment.sqrMagnitude);
                        if ((delta - segment * t).magnitude <= RecoveryAirdropGround.HalfWidth + .15f) continue;
                        float riseOutside = (heap.UnitsAt(i) - initialUnits[i]) * heap.MetresPerUnit;
                        if (riseOutside <= 0f) continue;
                        offRoute++;
                        largestOutsideRise = Mathf.Max(largestOutsideRise, riseOutside);
                    }
                    for (float d = RecoveryAirdropGround.EndTaper; d < segment.magnitude - RecoveryAirdropGround.EndTaper; d += .2f)
                    {
                        var centerline = deposit.FirstDeposit + segment.normalized * d;
                        if (!heap.TryCellAt(centerline, out int x, out int z)) { lowSections++; continue; }
                        int cell = z * heap.Width + x;
                        if ((heap.UnitsAt(cell) - initialUnits[cell]) * heap.MetresPerUnit >= RecoveryAirdropGround.RidgeHeight * .65f) continue;
                        if (firstLowSection < 0f) firstLowSection = d;
                        lastLowSection = d;
                        lowSections++;
                    }
                    Check("only-flight-path-grows", offRoute == 0, $"off-route-columns={offRoute} max-rise={largestOutsideRise:F3}m");
                    Check("continuous-crest", lowSections == 0, $"low-sections={lowSections} first={firstLowSection:F1}m last={lastLowSection:F1}m from entry");
                    Vector3 sample = deposit.LastDeposit + along * (RecoveryAirdropGround.EndTaper + .5f);
                    Vector3 across = Vector3.Cross(Vector3.up, along);
                    float AddedDepth(Vector3 point)
                    {
                        if (!heap.TryCellAt(point, out int x, out int z)) return 0f;
                        int cell = z * heap.Width + x;
                        return (heap.UnitsAt(cell) - initialUnits[cell]) * heap.MetresPerUnit;
                    }

                    float height = AddedDepth(sample);
                    float edge = AddedDepth(sample + across * (RecoveryAirdropGround.HalfWidth * .84f));
                    float outside = AddedDepth(sample + across * (RecoveryAirdropGround.HalfWidth + .3f));
                    float tip = AddedDepth(deposit.LastDeposit + along * .25f);
                    Check("rounded-end", tip > .015f && tip < 1.8f, $"end-depth={tip:F3}");
                    Check("physical-width-and-height", Mathf.Abs(height - RecoveryAirdropGround.RidgeHeight) < .4f && edge > .025f && outside < .075f,
                        $"crest={height:F3} edge={edge:F3} outside={outside:F3}");
                    Vector3 contact = sample;
                    contact.y = heap.SurfaceHeight(sample);
                    var ids = new System.Collections.Generic.List<int>();
                    typeof(HaystackDirector).GetMethod("DigPhysicsHandGrabServer", BindingFlags.Instance | BindingFlags.NonPublic)
                        .Invoke(director, new object[] {new Ray(contact + Vector3.up * .9f, Vector3.down), 2f, contact, 12, ids});
                    Check("native-hand-grab-from-ridge", ids.Count > 0, $"pieces={ids.Count}");
                    Vector3 savedPoint = sample + along * 2f;
                    var savedHeight = heap.HayDepth(savedPoint);
                    var saved = System.Globalization.CultureInfo.InvariantCulture;
                    File.WriteAllLines(Path.Combine(output, "checkpoint.txt"), new[] {
                        savedPoint.x.ToString("R", saved), savedPoint.z.ToString("R", saved), savedHeight.ToString("R", saved)});
                    bool didSave = (bool)typeof(HaystackDirector).GetMethod("SaveRunServer", BindingFlags.Instance | BindingFlags.NonPublic)
                        .Invoke(director, new object[] {true});
                    Check("campaign-checkpoint", didSave, $"ridge-height={savedHeight:F3}");
                }
            }
            Application.Quit(failed?1:0);yield break;
        }
        HaystackDirector rainPile;
        while ((!(rainPile = HaystackDirector.ActiveLocalDirector) || !rainPile.CanDepositHayRain) &&
               Time.realtimeSinceStartup < deadline)
            yield return null;
        if (!rainPile || !rainPile.CanDepositHayRain)
        {
            Check("physics-pile", false);
            Application.Quit(1);
            yield break;
        }
        float baselineUntil=Time.realtimeSinceStartup+3,baselineTotal=0;int baselineFrames=0;
        while(Time.realtimeSinceStartup<baselineUntil){yield return null;baselineTotal+=Time.unscaledDeltaTime;baselineFrames++;}
        File.AppendAllText(report,"BaselineMeanFrameMs="+(baselineTotal/baselineFrames*1000)+"\n");
        var rainCenter = rainPile.DomeCenterWorld;
        var shoulderOffsets = new[] { Vector3.left, Vector3.right, Vector3.forward, Vector3.back };
        for (int i = 0; i < shoulderOffsets.Length; i++) shoulderOffsets[i] *= rainPile.DomeRadius * .4f;
        var shoulderBefore = System.Array.ConvertAll(shoulderOffsets, offset => rainPile.PhysicsHay.SurfaceHeight(rainCenter + offset));
        float startHeight = rainPile.PhysicsHay.SurfaceHeight(rainCenter);
        Check("trigger",gifts.Trigger("HayRain","{\"amount\":\"50000\",\"viewer\":\"Waterfall test\"}"));
        yield return new WaitForSecondsRealtime(1);
        var rain=FindFirstObjectByType<RecoveryHayWaterfall>();Check("rain-started",rain);if(!rain){Application.Quit(1);yield break;}
        Check("dense-particles",rain.LiveParticles>6000,"live="+rain.LiveParticles);
        int maxCap=0;foreach(var ps in rain.GetComponentsInChildren<ParticleSystem>())maxCap+=ps.main.maxParticles;
        Check("bounded-render-count",maxCap==15500,"cap="+maxCap);
        var mesh = rain.GetComponent<ParticleSystemRenderer>().mesh;
        Check("single-strand-rain-mesh", mesh.vertexCount == 8);
        if(Camera.main)Capture(Camera.main,"player-view.png");
        var camera=new GameObject("Waterfall inspection camera").AddComponent<Camera>();camera.CopyFrom(Camera.main);camera.depth=-100;
        camera.transform.position=rain.Focus+new Vector3(32,12,-38);camera.transform.LookAt(rain.Focus+Vector3.up*16);camera.fieldOfView=65;
        Capture(camera,"waterfall-wide.png");
        camera.transform.position=rain.Focus+new Vector3(7,2,-18);camera.transform.LookAt(rain.Focus+Vector3.up*17);Capture(camera,"waterfall-ground.png");
        var weather=rain.GetComponentInChildren<RecoveryWorldHayRain>();
        Check("world-weather-present",weather);
        if(weather)
        {
            Check("terrain-span",weather.WorldBounds.size.x>100&&weather.WorldBounds.size.z>100,"bounds="+weather.WorldBounds);
            camera.transform.position=rain.Focus+new Vector3(140,3,100);
            foreach(var terrain in Terrain.activeTerrains){var pos=camera.transform.position;var tp=terrain.transform.position;var size=terrain.terrainData.size;if(pos.x>=tp.x&&pos.x<=tp.x+size.x&&pos.z>=tp.z&&pos.z<=tp.z+size.z){pos.y=terrain.SampleHeight(pos)+tp.y+2;camera.transform.position=pos;break;}}
            camera.transform.rotation=Quaternion.Euler(-12,30,0);weather.ViewAnchorOverride=camera.transform;weather.Refresh();
            Check("rain-away-from-pile",Vector3.Distance(camera.transform.position,rain.Focus)>100&&weather.NearCount>6500&&weather.FarCount==2000,"near="+weather.NearCount+" far="+weather.FarCount);
            Capture(camera,"world-rain-away.png");
            camera.transform.position+=new Vector3(-220,0,-80);weather.Refresh();
            Check("rain-follows-view",Vector3.Distance(weather.NearCenter,camera.transform.position)<.01f&&weather.NearCount>6500);
            Capture(camera,"world-rain-second-position.png");
            weather.ViewAnchorOverride=null;weather.Refresh();
        }
        Destroy(camera.gameObject);
        yield return null;yield return null;
        float until=Time.realtimeSinceStartup+3,total=0,max=0;int frames=0;
        while(Time.realtimeSinceStartup<until){yield return null;total+=Time.unscaledDeltaTime;max=Mathf.Max(max,Time.unscaledDeltaTime);frames++;}
        File.AppendAllText(report,"SampleMeanFrameMs="+(total/frames*1000)+" MaxFrameMs="+(max*1000)+" Frames="+frames+"\n");
        var earlyBed = rainPile.GetComponent<RecoverySettledHayRain>();
        int earlyGround = earlyBed ? earlyBed.Count : 0;
        Check("strands-landed-while-raining", rain && rain.LiveParticles > 0 && earlyGround > 0 &&
            earlyBed.GroundSample != default, $"landed={earlyGround}");
        var growth = rainPile.GetComponent<RecoveryCollectibleHayRain>();
        int growthMidway = growth ? growth.SummitPieces : 0;
        yield return new WaitForSecondsRealtime(4);Check("sustained-stream",rain&&rain.LiveParticles>6000,"live="+(rain?rain.LiveParticles:0));
        yield return new WaitForSecondsRealtime(12);Check("effect-cleanup",!FindFirstObjectByType<RecoveryHayWaterfall>());
        var groundBed = rainPile.GetComponent<RecoverySettledHayRain>();
        Check("batched-strands-remain", groundBed && groundBed.Count >= 50000 && groundBed.Count <= 100000,
            $"count={(groundBed ? groundBed.Count : 0)}");
        var settled = rainPile.GetComponent<RecoveryCollectibleHayRain>();
        float rise = rainPile.PhysicsHay.SurfaceHeight(rainCenter) - startHeight;
        var shoulderRises = new float[shoulderOffsets.Length];
        float minimumShoulderRise = float.PositiveInfinity;
        for (int i = 0; i < shoulderRises.Length; i++)
        {
            shoulderRises[i] = rainPile.PhysicsHay.SurfaceHeight(rainCenter + shoulderOffsets[i]) - shoulderBefore[i];
            minimumShoulderRise = Mathf.Min(minimumShoulderRise, shoulderRises[i]);
        }
        Check("whole-crown-rises", minimumShoulderRise >= .5f,
            $"left={shoulderRises[0]:F2} right={shoulderRises[1]:F2} front={shoulderRises[2]:F2} back={shoulderRises[3]:F2}");
        Check("main-pile-grew", settled && settled.SummitPieces == settled.SummitTarget && settled.SummitTarget >= 1600000 && rise >= 1f,
            $"rise={rise:F2}m pieces={(settled ? settled.SummitPieces : 0)} target={(settled ? settled.SummitTarget : 0)}");
        Check("growth-continues-for-ten-seconds", settled && settled.SummitPieces == settled.SummitTarget &&
            settled.GrowthElapsed >= 10f && settled.GrowthElapsed <= 10.8f, $"elapsed={(settled ? settled.GrowthElapsed : 0):F2}s");
        Check("kept-growing-after-midpoint", settled && growthMidway > 0 &&
            growthMidway < settled.SummitPieces, $"midway={growthMidway}");
        Check("progressive-deposition", groundBed &&
            earlyGround > 0 && earlyGround < groundBed.Count, $"earlyGround={earlyGround}");
        if (groundBed && groundBed.GroundSample != default)
        {
            var player = FindFirstObjectByType<PhysicsPlayerController>();
            var sample = groundBed.GroundSample;
            var settledCamera = new GameObject("Settled hay inspection").AddComponent<Camera>();
            settledCamera.CopyFrom(Camera.main);
            settledCamera.transform.position = sample + new Vector3(.4f, 1.5f, -1.8f);
            settledCamera.transform.LookAt(sample);
            settledCamera.depth = Camera.main.depth + 10;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(output, "settled-hay.png"));
            yield return new WaitForSecondsRealtime(1f);
            Destroy(settledCamera.gameObject);
            if (player)
            {
                player.ServerCommandTeleport(sample + Vector3.back * .7f, 0f);
                yield return null;
            }
            int before = groundBed.Count;
            bool activated = player && groundBed.TryGrab(player, HandSide.Left,
                new Ray(sample + Vector3.up * .8f, Vector3.down), 1.5f);
            var holder = player ? player.GetComponent<HandheldItemController>() : null;
            Check("batched-strand-native-grab", activated && groundBed.Count == before - 1 &&
                holder && holder.GetHeldItem(HandSide.Left) is HayPiecePickup,
                $"activated={activated} before={before} after={groundBed.Count} held={holder && holder.GetHeldItem(HandSide.Left) is HayPiecePickup}");
        }
        else Check("batched-strand-native-grab", false, "no sample");
        File.AppendAllText(report,"Finished=true\n");Application.Quit(failed?1:0);
    }
    void Capture(Camera camera,string name)
    {
        var previous=camera.targetTexture;var active=RenderTexture.active;var rt=new RenderTexture(1600,900,24);camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;
        var tex=new Texture2D(1600,900,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1600,900),0,0);tex.Apply();File.WriteAllBytes(Path.Combine(output,name),tex.EncodeToPNG());
        camera.targetTexture=previous;RenderTexture.active=active;Destroy(rt);Destroy(tex);
    }
}
