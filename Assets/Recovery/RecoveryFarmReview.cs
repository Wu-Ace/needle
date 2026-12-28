using System;
using System.Collections;
using System.IO;
using System.Reflection;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public sealed class RecoveryFarmReview : MonoBehaviour
{
    IEnumerator CheckGiftPanel(Keyboard keyboard, Mouse mouse)
    {
        IEnumerator TogglePanel()
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F8));
            yield return new WaitForSecondsRealtime(.20f);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return new WaitForSecondsRealtime(.20f);
        }
        yield return TogglePanel();
        var grid = GameObject.Find("Gift selection");
        int count = 0;
        if (grid)
            foreach (var button in grid.GetComponentsInChildren<UnityEngine.UI.Button>())
                if (button.name.StartsWith("GiftButton_", StringComparison.Ordinal)) count++;
        bool opened = grid && count == 20 && !host.AcceptGameplayInput;
        ScreenCapture.CaptureScreenshot(Path.Combine(output, "f8-open.png"));
        yield return new WaitForEndOfFrame();
        yield return TogglePanel();
        bool closed = grid && !grid.activeInHierarchy && host.AcceptGameplayInput;
        yield return TogglePanel();
        bool reopened = grid && grid.activeInHierarchy && !host.AcceptGameplayInput;
        var target = GameObject.Find("GiftButton_RapidSweep");
        var events = UnityEngine.EventSystems.EventSystem.current;
        string hit = "";
        if (reopened && target && events)
        {
            var rect = target.GetComponent<RectTransform>();
            Vector2 point = RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(rect.rect.center));
            var pointer = new UnityEngine.EventSystems.PointerEventData(events) { position = point };
            var results = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
            events.RaycastAll(pointer, results);
            if (results.Count > 0) hit = results[0].gameObject.name;
            Debug.Log($"[GiftPanelInput] target={hit} at={point} module={events.currentInputModule}");
            var state = new MouseState { position = point };
            InputSystem.QueueStateEvent(mouse, state);
            yield return new WaitForSecondsRealtime(.25f);
            InputSystem.QueueStateEvent(mouse, state.WithButton(MouseButton.Left));
            yield return new WaitForSecondsRealtime(.18f);
            InputSystem.QueueStateEvent(mouse, state.WithButton(MouseButton.Left, false));
        }
        float until = Time.realtimeSinceStartup + 7f;
        while (!RecoveryRapidSweep.Powered && Time.realtimeSinceStartup < until) yield return null;
        bool activated = RecoveryRapidSweep.Powered && grid && grid.activeInHierarchy && !host.AcceptGameplayInput;
        yield return new WaitForSecondsRealtime(.35f);
        ScreenCapture.CaptureScreenshot(Path.Combine(output, "clicked-rapid-sweep.png"));
        yield return new WaitForEndOfFrame();
        File.AppendAllText(Path.Combine(output, "run.txt"), $"F8 opened={opened} closed={closed} reopened={reopened}; buttons={count} mouse hit={hit}; RapidSweep={activated}\r\n");
        Application.Quit(opened && closed && reopened && hit == "GiftButton_RapidSweep" && activated ? 0 : 4);
    }
    IEnumerator CheckSahurComboPanel(Keyboard keyboard, Mouse mouse)
    {
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.F8));
        yield return new WaitForSecondsRealtime(.20f);
        InputSystem.QueueStateEvent(keyboard,new KeyboardState());
        yield return new WaitForSecondsRealtime(.20f);
        var grid = GameObject.Find("Gift selection");
        bool pass = grid && grid.activeInHierarchy && !host.AcceptGameplayInput;
        ScreenCapture.CaptureScreenshot(Path.Combine(output,"sahur-combo-panel.png"));
        yield return new WaitForEndOfFrame();
        var applied = new System.Collections.Generic.HashSet<int>();
        void ObserveGift(string line,string trace,LogType type)
        {
            const string prefix = "[GiftApplied] Sahur x";
            if (!line.StartsWith(prefix,StringComparison.Ordinal)) return;
            int separator = line.IndexOf(' ',prefix.Length);
            if (separator > prefix.Length && int.TryParse(line.Substring(prefix.Length,separator-prefix.Length),out int copies))
                applied.Add(copies);
        }
        Application.logMessageReceived += ObserveGift;
        try
        {
            foreach (int copies in new[] {1,10,50,100})
            {
                string name = copies == 1 ? "GiftButton_StrawSahur" : $"SahurComboButton_{copies}";
                var target = GameObject.Find(name);
                string hit = "";
                var events = UnityEngine.EventSystems.EventSystem.current;
                if (target && events)
                {
                    var rect = target.GetComponent<RectTransform>();
                    Vector2 point = RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(rect.rect.center));
                    var pointer = new UnityEngine.EventSystems.PointerEventData(events) {position=point};
                    var results = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
                    events.RaycastAll(pointer,results);
                    if (results.Count > 0) hit = results[0].gameObject.name;
                    var state = new MouseState {position=point};
                    InputSystem.QueueStateEvent(mouse,state);
                    yield return new WaitForSecondsRealtime(.18f);
                    InputSystem.QueueStateEvent(mouse,state.WithButton(MouseButton.Left));
                    yield return new WaitForSecondsRealtime(.16f);
                    InputSystem.QueueStateEvent(mouse,state.WithButton(MouseButton.Left,false));
                }
                float deadline = Time.realtimeSinceStartup + 12f;
                while (!applied.Contains(copies) && Time.realtimeSinceStartup < deadline) yield return null;
                bool stayedOpen = grid && grid.activeInHierarchy && !host.AcceptGameplayInput;
                pass &= hit == name && applied.Contains(copies) && stayedOpen;
                File.AppendAllText(Path.Combine(output,"run.txt"),
                    $"x{copies} pointer={hit} applied={applied.Contains(copies)} panelOpen={stayedOpen}\n");
            }
        }
        finally { Application.logMessageReceived -= ObserveGift; }
        Application.Quit(pass ? 0 : 4);
    }

    PhysicsPlayerController host;
    Vector3 eye, forward;
    int rendered;
    string output;
    string scenario;
    float nextSample;
    readonly System.Text.StringBuilder telemetry = new System.Text.StringBuilder();
    Transform leftFoot, rightFoot;
    float startAt;
    Vector3 testForward;
    readonly System.Collections.Generic.Dictionary<int,float> roverDepth = new System.Collections.Generic.Dictionary<int,float>();
    void Observe(ScriptableRenderContext context, Camera camera)
    {
        if (!host || camera != host.ViewCamera) return;
        eye = camera.transform.position;
        forward = camera.transform.forward;
        rendered++;
        if (Time.unscaledTime < nextSample || scenario == null) return;
        nextSample = Time.unscaledTime + .09f;
        string detail = "";
        if (scenario == "Walking" && leftFoot && rightFoot)
            detail = $"left={host.transform.InverseTransformPoint(leftFoot.position):F3} right={host.transform.InverseTransformPoint(rightFoot.position):F3}";
        if (scenario == "HaystackDrop" && FindFirstObjectByType<RecoveryHaystackDrop>() is RecoveryHaystackDrop drop)
            detail = $"delta={drop.transform.position-host.transform.position:F3} impact={drop.ImpactAge:F3} deposited={drop.DepositedHay}";
        if (scenario == "RapidSweep" && host.GetComponent<RecoveryRapidSweep>() is RecoveryRapidSweep sweep && sweep.LabelAnchor)
        {
            var glove = sweep.LabelAnchor.GetComponent<Renderer>();
            detail = $"glove={glove.bounds.size:F3} offset={sweep.LabelAnchor.position-host.transform.position:F3} visible={glove.isVisible}";
        }
        if (scenario == "HotPotato" && FindFirstObjectByType<BombFindItem>() is BombFindItem bomb && bomb.IsLit)
        {
            var sphere = bomb.GetComponent<SphereCollider>();
            if (sphere && TerrainSandService.TryGetTerrainHeight(sphere.bounds.center,out float ground))
                detail = $"bombBottom={sphere.bounds.min.y:F3} terrain={ground:F3} velocity={bomb.GetComponent<Rigidbody>().linearVelocity:F3}";
        }
        if (scenario.StartsWith("HayCourier"))
            foreach (var courier in FindObjectsByType<RecoveryHayCourier>(FindObjectsSortMode.None))
                detail += $" courier{courier.GetInstanceID()}={host.transform.InverseTransformPoint(courier.transform.position):F3}";
        if (scenario == "HayRover" && RecoveryViewerGiftActor.DrivenRover is RecoveryViewerGiftActor rover)
        {
            var field = HaystackDirector.ActiveLocalDirector.PhysicsHay;
            var nose = rover.transform.position + rover.transform.forward * 1.15f;
            float depth = field != null ? field.HayDepth(nose) : 0f;
            int cell = Mathf.RoundToInt(nose.x*2f)*65536 + Mathf.RoundToInt(nose.z*2f);
            if (!roverDepth.ContainsKey(cell)) roverDepth[cell] = depth;
            detail = $"chassis={rover.transform.position:F3} yaw={rover.transform.eulerAngles.y:F2} orbit={rover.OrbitYaw:F2},{rover.OrbitPitch:F2} noseDepth={depth:F3} cut={roverDepth[cell]-depth:F3}";
        }
        if (scenario == "BeeSwarm")
        {
            foreach(var skin in host.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
                int a=skin.sharedMesh?skin.sharedMesh.GetBlendShapeIndex("Gift head volume"):-1;
                if(a<0)continue;
                detail=$"swell={skin.GetBlendShapeWeight(a):F1} retract={skin.GetBlendShapeWeight(a+1):F1}";break;
            }
        }
        if (scenario == "HayRain" && FindFirstObjectByType<RecoveryWorldHayRain>() is RecoveryWorldHayRain rain)
            detail = $"near={rain.NearCount} far={rain.FarCount}";
        if (scenario == "HarvestFlamethrower")
        {
            var suit = FindFirstObjectByType<RecoveryHarvestGift>();
            detail = $"mounted={(suit && suit.transform.parent == host.transform)} spraying={(suit && suit.GetComponent<RecoveryEngravingFlames>())}";
        }
        if (scenario == "StreamerClones")
        {
            int count = 0; Vector3 low = Vector3.one * 10f, high = Vector3.zero;
            var manager=host.GetComponent<RecoveryStreamerClones>();
            if(manager && manager.WorkerRoot)foreach (Transform child in manager.WorkerRoot)
                if (child.name == "Streamer clone" && child.gameObject.activeInHierarchy)
                {
                    count++;
                    low = Vector3.Min(low,child.localScale);
                    high = Vector3.Max(high,child.localScale);
                }
            detail = $"actors={count} min={low:F3} max={high:F3}";
        }
        if (scenario == "Airdrop" && RecoveryAirdropTrail.ArrivalTarget is Transform arrival)
            detail = $"arrival={Vector3.Angle(forward,arrival.position-eye):F2}";
        if (scenario == "Airstrike")
            detail = $"close={AirstrikeGiftCamera.FramingPlane} plane={(AirstrikeGiftCamera.EscapeTarget ? Vector3.Angle(forward,AirstrikeGiftCamera.EscapeTarget.position-eye) : -1f):F2}";
        if (scenario == "PigParade" || scenario == "Jail" || scenario == "HayBlower" || scenario == "HayVacuum")
            detail = $"ragdoll={host.IsRagdollActive} jail={RecoveryLicensedCage.Remaining:F2} blower={(bool)RecoveryHayBlower.CameraTarget} vacuum={(bool)RecoveryHayVacuum.CameraTarget}";
        if (scenario == "HayEngraving")
            foreach (var mark in RecoveryEngravingMark.Active)
                if (mark && !mark.Scorched) detail = $"progress={mark.Progress:F3} letterAngle={Vector3.Angle(forward,mark.ViewCenter-eye):F2}";
        if(scenario=="HotPotato" && FindFirstObjectByType<BombFindItem>() is BombFindItem lit && lit.IsLit){
            foreach(var part in lit.GetComponentsInChildren<MeshFilter>(true))if(part.name=="Object_3")detail+=$" fuseZ={part.transform.localScale.z:F5}";
        }
        if(scenario=="Tornado"){
            var flash=FindFirstObjectByType<StormFlash>();
            detail=$"storm={(bool)flash} lightning={(flash && flash.GetComponentInChildren<LineRenderer>() is LineRenderer line && line.enabled)}";
        }
        if(scenario=="StrawSahur")detail=$"strike={(bool)FindFirstObjectByType<SahurStrike>()} input={host.AcceptGameplayInput}";
        if(scenario=="HayRover" && RecoveryViewerGiftActor.DrivenRover is RecoveryViewerGiftActor driver){
            var music=System.Array.Find(driver.GetComponents<AudioSource>(),s=>s.isPlaying && s.clip && s.clip.name=="Twinkle Twinkle Little Star - toy bells");
            detail+=$" boost={RecoveryViewerGiftActor.Boosting} musicPitch={(music ? music.pitch : 0f):F2}";
        }
        if(scenario=="RapidSweep")detail=$"muscleSweep={(bool)RecoveryRapidSweep.Powered}";
        if(scenario=="TralaleroTralala")detail=$"sharks={FindObjectsByType<RecoveryViewerGiftActor>(FindObjectsSortMode.None).Length} ragdoll={host.IsRagdollActive}";
        telemetry.AppendLine($"{Time.unscaledTime-startAt:F3} pos={host.transform.position:F3} eye={eye:F3} distance={Vector3.Distance(eye,host.transform.position):F3} stage={HaystackDirector.ActiveLocalDirector.FarmTaskStage} {detail}");
    }
    void OnDisable() => RenderPipelineManager.beginCameraRendering -= Observe;
    IEnumerator Start()
    {
        string[] args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args,"-farm-review");
        if (!RecoveryIsolation.ReviewRun || index + 1 >= args.Length) yield break;
        string gift = args[index+1];
        if (!System.Text.RegularExpressions.Regex.IsMatch(gift,"^[A-Za-z0-9]+$")) { Application.Quit(2); yield break; }
        string root = Path.Combine(Path.GetDirectoryName(Application.dataPath),"IsolatedReview");
        if (RecoveryIsolation.PersistentDataPath != Path.Combine(root,"Save")) { Application.Quit(2); yield break; }
        output = Path.Combine(root,gift + "-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"));
        Directory.CreateDirectory(output);
        File.WriteAllText(Path.Combine(output,"run.txt"),"MVID=" + GetType().Assembly.ManifestModule.ModuleVersionId + "\r\n");
        float deadline = Time.realtimeSinceStartup + 100f;
        while ((SceneManager.GetActiveScene().name != "Lobby" || !ShaderWarmupGate.IsReady) && Time.realtimeSinceStartup < deadline) yield return null;
        var hud = FindFirstObjectByType<ProductionCanvasHud>();
        if (!hud) { Application.Quit(2); yield break; }
        var network = FindFirstObjectByType<GameNetworkSession>();
        using (var socket = new System.Net.Sockets.UdpClient(0))
            typeof(GameNetworkSession).GetField("directPort",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(network,((System.Net.IPEndPoint)socket.Client.LocalEndPoint).Port);
        int farmFrames = 0, originalFrames = 0;
        NativeMolePlayer firstMole = null;
        void CheckEntryFrame(ScriptableRenderContext context, Camera camera)
        {
            var owner = camera.GetComponentInParent<PhysicsPlayerController>();
            if (!owner || owner.ViewCamera != camera || !owner.IsSpawned || !owner.IsOwner ||
                SceneManager.GetActiveScene().name == "Lobby") return;
            if (!firstMole) firstMole = owner.GetComponentInChildren<NativeMolePlayer>(true);
            farmFrames++;
            if (!firstMole || !RecoveryCharacterArt.HasReplacementBody(firstMole.GetComponent<SkinnedMeshRenderer>()))
                originalFrames++;
        }
        if (gift == "RapidBody") RenderPipelineManager.beginCameraRendering += CheckEntryFrame;
        bool resume = gift == "GiftExitResume" || gift == "FarmResume" || gift == "FarmInvalid" || gift == "FarmNeedle" ||
            gift == "FarmSize" || gift == "FarmBackup" || gift == "FarmTransitions";
        string menuAction = resume ? "ContinueDefaultCampaign" : "StartDefaultCampaignConfirmed";
        if (gift == "FarmTransitions")
        {
            // A free-play slot is opened through Load Game in the shipped menu.
            menuAction = "LoadSelectedSave";
            typeof(ProductionCanvasHud).GetField("loadSelectedSlot", BindingFlags.Instance|BindingFlags.NonPublic).SetValue(hud, 0);
            typeof(ProductionCanvasHud).GetField("loadGameVisibility", BindingFlags.Instance|BindingFlags.NonPublic).SetValue(hud, 3);
        }
        typeof(ProductionCanvasHud).GetMethod(menuAction,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(hud,null);
        if (resume)
        {
            bool rejected = false;
            Application.LogCallback inspect = (message, trace, type) => {
                if (message.Contains("[NeedleSave] Runtime restore/refill stopped")) rejected = true;
            };
            Application.logMessageReceived += inspect;
            HaystackDirector director = null;
            while (!rejected && Time.realtimeSinceStartup < deadline)
            {
                director = HaystackDirector.ActiveServerDirector;
                if (director && director.IsSpawned && director.RemainingPileHay > 0 &&
                    FindFirstObjectByType<PhysicsPlayerController>() && director.PhysicsHay != null) break;
                yield return null;
            }
            yield return new WaitForSecondsRealtime(1);
            Application.logMessageReceived -= inspect;
            long pieces = director && director.IsSpawned ? director.RemainingPileHay : -1;
            bool ok = gift == "FarmInvalid" ? rejected : !rejected && pieces == 5222963;
            if (gift == "GiftExitResume")
            {
                var owner = FindFirstObjectByType<PhysicsPlayerController>();
                ok = !rejected && pieces > 0 && owner && owner.IsSpawned && director.PhysicsHay != null;
            }
            if (gift == "FarmNeedle") ok &= director && director.NeedleLogicalIndex == 12345 && director.NeedleCellIndex == 57;
            if (gift == "FarmSize") ok &= director && director.TargetPlayerCount == 2;
            if (gift == "FarmTransitions" && ok)
            {
                yield return CheckFarmTransitions(director);
                yield break;
            }
            File.AppendAllText(Path.Combine(output,"run.txt"), $"restoreRejected={rejected} remaining={pieces} pass={ok}\r\n");
            Application.Quit(ok ? 0 : 4);
            yield break;
        }
        while ((!HaystackDirector.ActiveLocalDirector || !(host = FindFirstObjectByType<PhysicsPlayerController>())) && Time.realtimeSinceStartup < deadline) yield return null;
        if (!host || !host.ViewCamera) { Application.Quit(2); yield break; }
        var view = FindFirstObjectByType<ProductionCanvasView>();
        while (view && view.LoadingCoverAlpha > .001f && Time.realtimeSinceStartup < deadline) yield return null;
        var pile = HaystackDirector.ActiveLocalDirector;
        if (gift == "PawTrail")
        {
            var edge = pile.DomeCenterWorld + Vector3.back * (pile.DomeRadius * .75f);
            edge.y = pile.ClearingSurface(edge) + .15f;
            host.ServerCommandTeleport(edge, 0);
            yield return new WaitForSecondsRealtime(.4f);
            var mouseDevice = Mouse.current ?? InputSystem.AddDevice<Mouse>();
            long before = pile.RemainingPileHay;
            for (int frame = 0; frame < 50; frame++)
            {
                host.FaceFarmMark(host.transform.position + Vector3.forward * .9f - Vector3.up * .3f);
                InputSystem.QueueStateEvent(mouseDevice, new MouseState().WithButton(MouseButton.Left));
                yield return new WaitForEndOfFrame();
                if (frame < 24) ScreenCapture.CaptureScreenshot(Path.Combine(output, $"paw-{frame:D2}.png"));
                yield return null;
            }
            InputSystem.QueueStateEvent(mouseDevice, new MouseState());
            File.AppendAllText(Path.Combine(output,"run.txt"), $"hay removed={before-pile.RemainingPileHay}");
            Application.Quit(before > pile.RemainingPileHay ? 0 : 4);
            yield break;
        }        if (gift == "OpeningApproach")
        {
            var body = host.GetComponent<Rigidbody>();
            if (!body) { Application.Quit(2); yield break; }
            var report = new System.Text.StringBuilder();
            Vector3 center = pile.DomeCenterWorld;
            Vector3 origin = body.position;
            Vector3 direction = Vector3.ProjectOnPlane(center - origin, Vector3.up).normalized;
            float distance = Vector3.ProjectOnPlane(center - origin, Vector3.up).magnitude;
            Vector3 edge = center - direction * Mathf.Min(pile.DomeRadius - .5f, distance - 2f);
            bool passed = true;
            for (int phase = 0; phase < 4; phase++)
            {
                Vector3 goal = phase == 0 || phase == 2 ? origin : edge;
                double begin = Time.realtimeSinceStartupAsDouble, previous = begin, worst = 0;
                int frames = 0;
                float gap = 0;
                do
                {
                    Vector3 delta = Vector3.ProjectOnPlane(goal - body.position, Vector3.up);
                    gap = delta.magnitude;
                    if (phase != 0 && gap > .25f)
                        body.MovePosition(body.position + Vector3.ClampMagnitude(delta, 4f * Mathf.Min(.05f,Time.unscaledDeltaTime)));
                    yield return null;
                    double now = Time.realtimeSinceStartupAsDouble;
                    worst = Math.Max(worst, now - previous);
                    previous = now;
                    frames++;
                } while (previous - begin < (phase == 0 ? 3 : 30) && (phase == 0 || gap > .25f));
                passed &= phase == 0 || gap <= .25f;
                report.AppendLine($"phase={phase} frames={frames} seconds={previous-begin:F2} worstMs={worst*1000:F1} centerDistance={Vector3.ProjectOnPlane(center-body.position,Vector3.up).magnitude:F2} targetGap={gap:F2}");
            }
            int snakes = 0;
            foreach (var snake in FindObjectsByType<SnakeAgent>(FindObjectsSortMode.None))
                if (snake.IsSpawned && !snake.IsBushAmbush) snakes++;
            report.AppendLine($"nonBushSnakes={snakes} pass={passed}");
            File.AppendAllText(Path.Combine(output,"run.txt"),report.ToString());
            ScreenCapture.CaptureScreenshot(Path.Combine(output,"opening.png"));
            yield return new WaitForSecondsRealtime(.75f);
            Application.Quit(passed ? 0 : 4);
            yield break;
        }
        Vector3 point = pile.DomeCenterWorld + Vector3.back * (pile.DomeRadius + (gift == "HayCourierFar" ? 23.5f : 3.5f));
        if (gift == "SnowValley") point = new Vector3(-26.5f, 6f, 3f);
        if (TerrainSandService.TryGetTerrainHeight(point,out float ground)) point.y = ground + .4f;
        host.ServerCommandTeleport(point, gift == "ForestView" ? 180f : 0f);
        var keyboard = InputSystem.AddDevice<Keyboard>();
        var mouse = InputSystem.AddDevice<Mouse>();
        mouse.MakeCurrent();
        keyboard.MakeCurrent();
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.EnableDevice(keyboard);
        InputSystem.EnableDevice(mouse);
        foreach (var animator in host.GetComponentsInChildren<Animator>(true))
            if (animator.isHuman)
            {
                leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
                break;
            }
        host.SetMenuInputMode(false);
        host.SetTransitionInputMode(false);
        Cursor.lockState = CursorLockMode.Locked;
        RenderPipelineManager.beginCameraRendering += Observe;
        yield return new WaitForSecondsRealtime(1);
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(Path.Combine(output,"baseline.png"));
        if (gift == "SnowValley")
        {
            var valleyCamera = host.ViewCamera;
            var position = RecoverySnowValley.ViewPosition;
            var rotation = Quaternion.LookRotation(new Vector3(0f, .025f, 1f));
            void MatchView(ScriptableRenderContext context, Camera camera)
            {
                if (camera == valleyCamera) camera.transform.SetPositionAndRotation(position, rotation);
            }

            RenderPipelineManager.beginCameraRendering += MatchView;
            yield return new WaitForSecondsRealtime(3f);
            ScreenCapture.CaptureScreenshot(Path.Combine(output, "snow-valley.png"));
            File.AppendAllText(Path.Combine(output, "run.txt"), $"camera={position} rotation={rotation} fov={valleyCamera.fieldOfView} screen={Screen.width}x{Screen.height}\n");
            yield return new WaitForSecondsRealtime(1f);
            RenderPipelineManager.beginCameraRendering -= MatchView;
            Application.Quit();
            yield break;
        }
        if (gift == "ForestView")
        {
            yield return new WaitForSecondsRealtime(5);
            ScreenCapture.CaptureScreenshot(Path.Combine(output, "forest.png"));
            yield return new WaitForSecondsRealtime(1);
            Application.Quit();
            yield break;
        }
        if (gift == "ChestOpeningLayout")
        {
            const BindingFlags access = BindingFlags.Instance | BindingFlags.NonPublic;
            var type = typeof(HaystackDirector);
            var needles = (System.Collections.IList)type.GetField("farmNeedleChests",access).GetValue(pile);
            var ordinary = (System.Collections.IList)type.GetField("buriedChests",access).GetValue(pile);
            float until = Time.realtimeSinceStartup + 20f;
            while ((needles.Count < 15 || ordinary.Count < 1) && Time.realtimeSinceStartup < until) yield return null;
            int Visible(System.Collections.IList list)
            {
                int visible = 0;
                foreach (var item in list)
                    if (((Transform)item.GetType().GetField("model").GetValue(item)).gameObject.activeSelf) visible++;
                return visible;
            }
            int exposedNeedles = Visible(needles), exposedOrdinary = Visible(ordinary);
            File.AppendAllText(Path.Combine(output,"run.txt"), $"needleChests={needles.Count} exposedNeedles={exposedNeedles} exposedOrdinary={exposedOrdinary}\r\n");
            Application.Quit(needles.Count == 15 && exposedNeedles == 0 && exposedOrdinary == 1 ? 0 : 4);
            yield break;
        }
        if (gift == "PigCarryThrow")
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var at = host.transform.position + host.transform.forward * 1.1f;
            at.y = pile.ClearingSurface(at);
            var chest = typeof(HaystackDirector).GetMethod("PlaceBuriedChest", flags).Invoke(pile,
                new object[] { at, 0, true, false, true, false, false, false });
            var chestModel = (Transform)chest.GetType().GetField("model").GetValue(chest);
            host.FaceFarmMark(at);
            yield return new WaitForSecondsRealtime(.25f);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
            yield return new WaitForSecondsRealtime(.12f);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return new WaitForSecondsRealtime(3f);
            PigNpcItem pig = Array.Find(FindObjectsByType<PigNpcItem>(FindObjectsSortMode.None), p => p.IsChestCarryPig);
            if (!pig || chestModel)
            {
                Debug.Log($"[PigCarryThrow] chestOpened={!chestModel} spawned={pig != null} input={host.AcceptGameplayInput}");
                Application.Quit(4);
                yield break;
            }
            host.ServerCommandTeleport(pig.transform.position + Vector3.back * 1.1f, 0);
            yield return new WaitForSecondsRealtime(.5f);
            var pigHolder = host.GetComponent<HandheldItemController>();
            var pigHands = host.GetComponent<TwoHandGrabController>();
            host.FaceFarmMark(pig.transform.position + Vector3.up * .35f);
            yield return new WaitForSecondsRealtime(.25f);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
            yield return new WaitForSecondsRealtime(.12f);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return new WaitForSecondsRealtime(.4f);
            bool held = pig.IsHeld;
            Debug.Log($"[PigCarryThrow] holder={host.transform.position} pig={pig.transform.position} distance={Vector3.Distance(host.transform.position,pig.transform.position):F2} world={pig.IsWorldPickup} handsActive={pigHands.isActiveAndEnabled} handFree={pigHands.IsOwnerHandFree(HandSide.Right)} proximity={PigNpcItem.FindNearbyChestCarryPig(host.transform.position)} hover={pigHolder.HoveredPickupItem} menu={host.AcceptGameplayInput} dead={pig.IsDead} feedback={pigHands.Feedback}");
            if (!held)
            {
                bool handled = pigHands.TryHandleUseOwner();
                Debug.Log($"[PigCarryThrow] diagnostic after missed physical input interactionHandled={handled} heldNow={pig.IsHeld} feedback={pigHands.Feedback}");
            }
            var planes = GeometryUtility.CalculateFrustumPlanes(host.ViewCamera);
            bool inView = false;
            foreach (var renderer in pig.VisualRoot.GetComponentsInChildren<Renderer>())
                inView |= renderer.enabled && !renderer.forceRenderingOff && GeometryUtility.TestPlanesAABB(planes, renderer.bounds);
            ScreenCapture.CaptureScreenshot(Path.Combine(output, "pig-held.png"));
            host.FaceFarmMark(host.transform.position + Vector3.forward * 6f + Vector3.up * 2f);
            yield return new WaitForSecondsRealtime(.25f);
            var throwOrigin = pig.transform.position;
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
            yield return new WaitForSecondsRealtime(1.2f);
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return new WaitForSecondsRealtime(.4f);
            float travel = Vector3.Distance(throwOrigin, pig.transform.position);
            bool thrown = !pig.IsHeld && pig.LastThrowerClientIdServer == host.OwnerClientId && travel > 1f;
            string report = $"[PigCarryThrow] chestOpened=true pickedUp={held} modelInView={inView} thrown={thrown} travel={travel:F2} input={host.AcceptGameplayInput}";
            File.AppendAllText(Path.Combine(output, "run.txt"), report + "\r\n");
            Debug.Log(report);
            Application.Quit(held && inView && thrown ? 0 : 4);
            yield break;
        }
        if (gift == "ChestSideDig")
        {
            var heap = pile.PhysicsHay;
            bool livePile = heap != null;
            if (heap == null) heap = HayHeightfield.Generate(Vector3.zero, 8, 7, 100000, 430);
            int cell = 0;
            for (int i = 1; i < heap.CellCount; i++)
                if (!heap.IsBlocked(i) && heap.UnitsAt(i) > heap.UnitsAt(cell)) cell = i;
            Vector3 lid = heap.CellCenter(cell % heap.Width, cell / heap.Width);
            lid.y = heap.Origin.y + heap.GroundAt(cell) + heap.HeightAt(cell) * .45f;
            var basePoint = lid - Vector3.up * .8f;
            var directorType = typeof(HaystackDirector);
            const BindingFlags access = BindingFlags.Instance | BindingFlags.NonPublic;
            object chest = null;
            Transform model = null;
            if (livePile)
            {
                chest = directorType.GetMethod("PlaceBuriedChest", access).Invoke(pile,
                    new object[] { basePoint, 1, false, false, false, false, false, true });
                model = (Transform)chest.GetType().GetField("model").GetValue(chest);
                directorType.GetMethod("SettleChest", access).Invoke(pile, new object[] { chest });
            }
            bool hidden = heap.InHay(lid) && (!model || !model.gameObject.activeSelf);
            int removed = heap.RemoveCapsule(lid - Vector3.right * 2, lid + Vector3.right * 2, 1.15f,
                500000, 0, 0, null, false, sideCut: true);
            bool opening = heap.openings.TryGetValue(cell, out var gap);
            float floor = heap.Origin.y + heap.GroundAt(cell);
            var roofPoint = new Vector3(lid.x, floor + (gap.floor + gap.gap) * heap.MetresPerUnit + .03f, lid.z);
            bool roof = opening && heap.InHay(roofPoint);
            if (model) directorType.GetMethod("SettleChest", access).Invoke(pile, new object[] { chest });
            bool revealed = !heap.InHay(lid) && (!model || model.gameObject.activeSelf);
            File.AppendAllText(Path.Combine(output, "run.txt"),
                $"livePile={livePile} hiddenBefore={hidden} removed={removed} cavity={opening} roofStillSolid={roof} exposedAfter={revealed}\r\n");
            Application.Quit(hidden && removed > 0 && roof && revealed ? 0 : 4);
            yield break;
        }
        if (gift == "ChestDigBlast")
        {
            var vitals = host.GetComponent<PlayerVitals>();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var directorType = typeof(HaystackDirector);
            var chest = directorType.GetMethod("PlaceBuriedChest", flags).Invoke(pile,
                new object[] { point, 1, false, false, false, false, false, true });
            var model = (Transform)chest.GetType().GetField("model").GetValue(chest);
            bool initiallyHidden = !model.gameObject.activeSelf;
            directorType.GetMethod("SettleChest", flags).Invoke(pile, new object[] { chest });
            bool uncovered = model.gameObject.activeSelf;
            var explode = directorType.GetMethod("ShortChest", flags);
            host.ServerCommandTeleport(point + Vector3.right * 8, 0);
            var safe = StartCoroutine((IEnumerator)explode.Invoke(pile, new object[] { host, point, 1 }));
            yield return null;
            var prop = GameObject.Find("Chest dynamite");
            var part = prop ? prop.GetComponentInChildren<MeshRenderer>() : null;
            var properties = new MaterialPropertyBlock();
            if (part) part.GetPropertyBlock(properties);
            bool textured = part && properties.GetTexture("_BaseMap") == Resources.Load<Texture2D>("BuriedFinds/ChestDynamiteAlbedo");
            int healthBefore = vitals.Health;
            yield return safe;
            bool escaped = !vitals.IsDead && vitals.Health == healthBefore;
            Vector3 close = host.transform.position;
            yield return (IEnumerator)explode.Invoke(pile, new object[] { host, close, 1 });
            bool killed = vitals.IsDead;
            File.AppendAllText(Path.Combine(output, "run.txt"), $"initiallyHidden={initiallyHidden} uncovered={uncovered} redAlbedo={textured} escaped={escaped} killed={killed}\r\n");
            Application.Quit(initiallyHidden && uncovered && textured && escaped && killed ? 0 : 4);
            yield break;
        }
        if (gift == "SnakeBite")
        {
            var vitals = host.GetComponent<PlayerVitals>();
            int startHealth = vitals.Health;
            var existing = new System.Collections.Generic.HashSet<SnakeAgent>(FindObjectsByType<SnakeAgent>(FindObjectsSortMode.None));
            int released = (int)typeof(HaystackDirector).GetMethod("ReleaseStreamerSnakesServer",
                BindingFlags.Instance | BindingFlags.NonPublic).Invoke(pile, null);
            var snakes = Array.FindAll(FindObjectsByType<SnakeAgent>(FindObjectsSortMode.None), snake => !existing.Contains(snake));
            bool textured = snakes.Length == 3;
            foreach (var snake in snakes)
                foreach (var renderer in snake.GetComponentsInChildren<MeshRenderer>())
                    foreach (var material in renderer.sharedMaterials)
                        textured &= material && material.GetTexture("_BaseMap");
            bool bit = false;
            float stop = Time.realtimeSinceStartup + 25f;
            while (Time.realtimeSinceStartup < stop && !bit)
            {
                foreach (var snake in snakes)
                    if (snake && snake.AttackSequence > 0 && vitals.Health < startHealth) bit = true;
                yield return null;
            }
            Debug.Log($"[SnakeBite] released={released} snakes={snakes.Length} textures={textured} bite={bit} health={startHealth}->{vitals.Health}");
            foreach (var snake in snakes)
                if (snake) Debug.Log($"[SnakeBite] snake={snake.transform.position} player={host.transform.position} attacks={snake.AttackSequence}");
            Application.Quit(released == 3 && textured && bit ? 0 : 4);
            yield break;
        }
        if (gift == "MountainSurvey")
        {
            var cam = host.ViewCamera;
            var ridges = FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            var lines = new System.Collections.Generic.List<string>();
            lines.Add($"cam={cam.transform.position} far={cam.farClipPlane} mask={cam.cullingMask}");
            foreach(var r in ridges)
            {
                if(!r.name.StartsWith("Distant Mountain "))continue;
                lines.Add($"{r.name} active={r.gameObject.activeInHierarchy} enabled={r.enabled} off={r.forceRenderingOff} bounds={r.bounds} layer={r.gameObject.layer} shader={r.sharedMaterial?.shader?.name}");
            }
            File.WriteAllLines(Path.Combine(output,"mountains.txt"),lines);
            Application.Quit();yield break;
        }
        var panel = GetComponent<RecoveryGiftPanel>();
        if (gift == "GiftExit")
        {
            foreach (var key in new[] { "HayBlower", "HayCourier", "HayCourier", "HayRain" })
            {
                if (!panel.Trigger(key, "{\"viewer_name\":\"Review\",\"event_id\":\"" + Guid.NewGuid() + "\"}"))
                { Application.Quit(4); yield break; }
                yield return new WaitForSecondsRealtime(3f);
            }
            var end = Time.realtimeSinceStartup + 100f;
            RecoveryCollectibleHayRain growth;
            do {
                yield return null;
                growth = pile.GetComponent<RecoveryCollectibleHayRain>();
            } while ((!growth || growth.SummitPieces == 0) && Time.realtimeSinceStartup < end);
            if (!growth || growth.SummitPieces == 0) { Application.Quit(5); yield break; }
            File.AppendAllText(Path.Combine(output,"run.txt"), $"rainGrowth={growth.SummitPieces} quittingAfterFourGifts remaining={pile.RemainingPileHay}\r\n");
            Application.Quit();
            yield break;
        }
        if (gift == "MixedNative")
        {
            bool Send(string key, string viewer, int count) => panel.QueueCopies(key,
                new Newtonsoft.Json.Linq.JObject { ["viewer_id"] = viewer, ["viewer_name"] = viewer,
                    ["event_id"] = viewer + "-" + key }.ToString(), count);
            bool mixedAccepted = Send("HotPotato", "Alice", 10) && Send("HotPotato", "Bob", 10);
            yield return new WaitForSecondsRealtime(1.2f);
            mixedAccepted &= Send("BeeSwarm", "Alice", 1) && Send("BeeSwarm", "Bob", 3);
            yield return new WaitForSecondsRealtime(1f);
            mixedAccepted &= Send("Jail", "Alice", 1);
            yield return new WaitForSecondsRealtime(65f);
            Debug.Log($"[MixedNative] mixedAccepted={mixedAccepted} queued={panel.QueuedGiftCount}");
            Application.Quit(mixedAccepted && panel.QueuedGiftCount == 0 ? 0 : 4);
            yield break;
        }
        if (gift == "RapidBody")
        {
            var mole = host.GetComponentInChildren<NativeMolePlayer>(true);
            var skin = mole ? mole.GetComponent<SkinnedMeshRenderer>() : null;
            bool ok = skin && skin.sharedMesh;
            if (!ok) { Application.Quit(4); yield break; }
            var normalMesh = skin.sharedMesh;
            var head = mole.BeeHead;
            var paws = Array.FindAll(skin.bones, b => b.name == "Hand_L" || b.name == "Hand_R");
            bool FullPose() => head.localPosition.y > .31f && paws.Length == 2 &&
                Array.TrueForAll(paws, p => p.localPosition.magnitude > .165f);
            ok &= FullPose();
            var costume = host.GetComponent<CrewSuitColor>();
            int samples = 0;
            for (int run = 0; run < 2; run++)
            {
                ok &= panel.Trigger("RapidSweep", "{\"viewer_name\":\"Coconut1\",\"event_id\":\"rapid-body-" + run + "\"}");
                float until = Time.realtimeSinceStartup + 12f;
                while (!RecoveryRapidSweep.Powered && Time.realtimeSinceStartup < until) yield return null;
                bool active = RecoveryRapidSweep.Powered;
                ok &= active;
                int frame = 0;
                while (RecoveryRapidSweep.Powered && Time.realtimeSinceStartup < until)
                {
                    yield return new WaitForEndOfFrame();
                    if (!RecoveryRapidSweep.Powered) break;
                    if (frame == 3 && costume) costume.CycleLocalSuitColor();
                    if (frame >= 4)
                    {
                        var arms = mole.Skeleton.GetComponentsInChildren<SkinnedMeshRenderer>();
                        int solid = Array.FindAll(arms, a => a.name == "Raking arm" && a.enabled && !a.forceRenderingOff && a.sharedMesh && a.sharedMaterials.Length == a.sharedMesh.subMeshCount).Length;
                        ok &= skin.sharedMesh == normalMesh && skin.sharedMaterials.Length == normalMesh.subMeshCount &&
                            skin.enabled && !skin.forceRenderingOff && FullPose() && solid == 4;
                        samples++;
                    }
                    if (frame == 6 || frame == 21 || frame == 40)
                        ScreenCapture.CaptureScreenshot(Path.Combine(output,$"sweep-{run}-{frame}.png"));
                    frame++;
                }
                yield return new WaitForSecondsRealtime(.55f);
                ok &= skin.sharedMesh == normalMesh && !RecoveryRapidSweep.Powered;
            }
            RenderPipelineManager.beginCameraRendering -= CheckEntryFrame;
            ok &= samples >= 4 && farmFrames > 0 && originalFrames == 0;
            ScreenCapture.CaptureScreenshot(Path.Combine(output,"restored.png"));
            yield return new WaitForSecondsRealtime(.3f);
            File.AppendAllText(Path.Combine(output,"run.txt"), $"farmFrames={farmFrames} originalFrames={originalFrames} sweepSamples={samples} sameMoleAndFourArms={ok}\r\n");
            Application.Quit(ok ? 0 : 4);
            yield break;
        }
        if (gift == "SahurHay" || gift == "SahurClear")
        {
            bool inHay = gift == "SahurHay";
            if (inHay)
            {
                Vector3 spot = pile.DomeCenterWorld;
                for (int i = 0; i <= 80; i++)
                {
                    spot = pile.DomeCenterWorld + Vector3.back * (pile.DomeRadius * (1.35f - i / 60f));
                    if (!TerrainSandService.TryGetTerrainHeight(spot, out float terrainY)) continue;
                    spot.y = terrainY + .4f;
                    if (pile.GiftHaySurfaceY(spot) > spot.y + 4f) break;
                }
                host.ServerCommandTeleport(spot, 0);
            }
            Time.captureDeltaTime = 1f / 30f;
            bool sahurAccepted = panel.Trigger("StrawSahur", "{\"viewer_name\":\"Chestnut\",\"event_id\":\"sahur-visibility\"}");
            SahurStrike strike = null;
            for (int i = 0; i < 120 && !strike; i++) { yield return null; strike = FindFirstObjectByType<SahurStrike>(); }
            if (!sahurAccepted || !strike) { Application.Quit(4); yield break; }
            var art = strike.transform.Find("Sahur").gameObject;
            var meshRenderer = art.GetComponent<MeshRenderer>();
            for (int i = 0; i < 6; i++) yield return new WaitForEndOfFrame();
            Time.timeScale = 0;
            strike.enabled = false;
            int layer = art.layer;
            float depth = pile.GiftHaySurfaceY(host.transform.position) - host.transform.position.y;
            bool passed = inHay ? depth > 1f && layer == LayerMask.NameToLayer("OwnerFirstPerson") : layer == 0;
            File.AppendAllText(Path.Combine(output, "run.txt"), $"buried={inHay} playerDepth={depth:F2} modelDepth={pile.GiftHaySurfaceY(art.transform.position)-art.transform.position.y:F2} layer={layer} mask={host.ViewCamera.cullingMask:X8}\r\n");
            void Capture(string label)
            {
                var frame = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(output, label + ".png"), frame.EncodeToPNG());
                Destroy(frame);
            }
            yield return new WaitForEndOfFrame();
            Capture("actual");
            art.layer = 0;
            yield return new WaitForEndOfFrame();
            Capture("normal-depth");
            meshRenderer.enabled = false;
            yield return new WaitForEndOfFrame();
            Capture("without-model");
            meshRenderer.enabled = true;
            art.layer = layer;
            strike.enabled = true;
            Time.timeScale = 1f;
            for (int i = 0; i < 40 && strike; i++)
            {
                yield return new WaitForEndOfFrame();
                if (i == 3 || i == 12) Capture("motion-" + i);
            }
            passed &= !strike;
            File.AppendAllText(Path.Combine(output, "run.txt"), "finished=" + passed + "\r\n");
            Application.Quit(passed ? 0 : 4);
            yield break;
        }
        if (gift == "HeldShovel")
        {
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            typeof(HaystackDirector).GetField("clearingPoints",flags).SetValue(pile,(long)HaystackDirector.Clearing.cumulativeThresholds[1]);
            typeof(HaystackDirector).GetMethod("CreditStrand",flags).Invoke(pile,new object[]{0});
            var pos=pile.DomeCenterWorld+Vector3.back*pile.DomeRadius*.75f;
            pos.y=pile.ClearingSurface(pos)+.15f;
            host.ServerCommandTeleport(pos,0);
            yield return new WaitForSecondsRealtime(2.5f);
            host.FaceFarmMark(host.transform.position+Vector3.forward*.9f-Vector3.up*.3f);
            yield return new WaitForSecondsRealtime(.3f);
            var held=GameObject.Find("Held workshop Shovel");
            bool visible=held && held.transform.Find("Workshop model/Dished spade") && held.transform.Find("Workshop model/Grip");
            long before=pile.RemainingPileHay;
            InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Left));
            yield return new WaitForSecondsRealtime(.35f);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(output,"shovel.png"));
            InputSystem.QueueStateEvent(mouse,new MouseState());
            long removed=before-pile.RemainingPileHay;
            float scale=held?held.transform.localScale.x:0;
            bool pass=visible && Mathf.Approximately(scale,3.15f) && removed>0;
            File.AppendAllText(Path.Combine(output,"run.txt"),$"visible={visible} scale={scale} original=1.05 removed={removed} pass={pass}\r\n");
            yield return new WaitForSecondsRealtime(.5f);
            var flat=pile.DomeCenterWorld+Vector3.back*(pile.DomeRadius+8f);
            if(TerrainSandService.TryGetTerrainHeight(flat,out float floorY))flat.y=floorY+.15f;
            host.ServerCommandTeleport(flat,180);
            yield return new WaitForSecondsRealtime(.5f);
            void SideShot(ScriptableRenderContext context,Camera camera){
                if(camera!=host.ViewCamera || !held)return;
                var focus=Vector3.Lerp(host.transform.position+Vector3.up,held.transform.position,.5f);
                var eye=focus+host.transform.right*5f+host.transform.forward*1.5f+Vector3.up*1.5f;
                camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(focus-eye));
            }
            RenderPipelineManager.beginCameraRendering+=SideShot;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(output,"held-side.png"));
            yield return new WaitForSecondsRealtime(.4f);
            RenderPipelineManager.beginCameraRendering-=SideShot;
            Application.Quit(pass?0:4);yield break;
        }
        if (gift == "GiftBombBalance")
        {
            Vector3 patch = pile.DomeCenterWorld + Vector3.back * pile.DomeRadius * .75f;
            patch.y=pile.ClearingSurface(patch)+.2f;
            host.ServerCommandTeleport(patch,0);
            yield return new WaitForSeconds(.4f);
            bool doubled=false;
            Application.LogCallback record=(line,stack,type)=>{
                var m=System.Text.RegularExpressions.Regex.Match(line,@"^\[GiftBombHay\] base=(\d+) extra=(\d+)");
                if(!m.Success)return;
                doubled=m.Groups[1].Value==m.Groups[2].Value;
                File.AppendAllText(Path.Combine(output,"run.txt"),line+"\r\n");
            };
            Application.logMessageReceived+=record;
            bool bombAccepted=panel.Trigger("HotPotato","{\"viewer_name\":\"Test viewer\"}");
            float until=Time.realtimeSinceStartup+22;
            BombFindItem sample=null;
            while (!sample && Time.realtimeSinceStartup<until)
            {
                foreach (var bomb in FindObjectsByType<BombFindItem>(FindObjectsSortMode.None))
                    if(bomb.IsSpawned && bomb.GiftSender!=null){sample=bomb;break;}
                yield return null;
            }
            if(sample)
            {
                var center=pile.DomeCenterWorld;
                center.y=pile.ClearingSurface(center)-1.5f;
                var rigid=sample.GetComponent<Rigidbody>();
                if(rigid){rigid.isKinematic=true;rigid.position=center;}
                sample.transform.position=center;
                File.AppendAllText(Path.Combine(output,"run.txt"),$"fixed blast position={center}, sender={sample.GiftSender.Name}, radius={sample.EffectiveHayRemovalRadius}\r\n");
                typeof(ExplosiveFindItemBase).GetMethod("DetonateServer",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(sample,null);
            }
            while(!doubled && Time.realtimeSinceStartup<until)yield return null;
            Application.logMessageReceived-=record;
            File.AppendAllText(Path.Combine(output,"run.txt"),$"accepted={bombAccepted} doubled={doubled}\r\n");
            Application.Quit(bombAccepted&&doubled?0:4);yield break;
        }
        if (gift == "GiftArt")
        {
            bool pass=true;
            float timeout=Time.realtimeSinceStartup+15;
            while(!pile.ClearingFarm && Time.realtimeSinceStartup<timeout)yield return null;
            IEnumerator Snap(string name) {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(output,name+".png"));
                yield return null;
            }
            void Note(string key,bool ok,string detail) {
                pass &= ok;
                File.AppendAllText(Path.Combine(output,"run.txt"),$"{key}={ok} {detail}\r\n");
            }
            void Fire(string key) {panel.Trigger(key,"{\"viewer_name\":\"Winter visitor\",\"event_id\":\"art-"+DateTime.UtcNow.Ticks+"\"}");}
            var weather=FindFirstObjectByType<WeatherPresentation>();
            Note("weather present",weather!=null,$"farm={pile.ClearingFarm}");
            if(weather) {
                var field=typeof(WeatherPresentation).GetField("farmWeatherTime",BindingFlags.NonPublic|BindingFlags.Instance);
                foreach(var stage in new[]{(26f,"drizzle"),(50f,"overcast"),(63f,"thunderstorm")}) {
                    field.SetValue(weather,stage.Item1);
                    yield return new WaitForSeconds(2.5f);
                    var rain=GameObject.Find("Independent Rain")?.GetComponent<ParticleSystem>();
                    var grade=weather.GetComponent<WeatherStormPresentation>();
                    float emission=rain ? rain.emission.rateOverTime.constant : -1;
                    Note(stage.Item2,rain && grade && (stage.Item2=="overcast"?grade.CurrentAmount>.3f:emission>100),$"rain={emission} grade={grade?.CurrentAmount}");
                    yield return Snap(stage.Item2);
                }
                field.SetValue(weather,0f);
            }
            IEnumerator Until(Func<bool> condition,float seconds=20) {
                float end=Time.realtimeSinceStartup+seconds;
                while(!condition() && Time.realtimeSinceStartup<end) yield return null;
            }
            Fire("HayCourier");
            yield return new WaitForSeconds(.6f);
            yield return Until(()=>GameObject.Find("Bound hay bale"));
            var bale=GameObject.Find("Bound hay bale");
            Note("bale",bale && bale.transform.childCount==11,$"pieces={bale?.transform.childCount}");
            yield return Snap("courier");
            yield return new WaitForSeconds(8f);
            Vector3 playerPosition = host.transform.position;
            Vector3 facing = Vector3.ProjectOnPlane(host.transform.forward,Vector3.up).normalized;
            Fire("HayBlower");yield return Until(()=>RecoveryHayBlower.CameraTarget);
            var blower=FindFirstObjectByType<RecoveryHayBlower>();
            Vector3 fromMachine=blower?Vector3.ProjectOnPlane(playerPosition-blower.transform.position,Vector3.up).normalized:Vector3.zero;
            Note("blower behind",blower && Vector3.Dot(fromMachine,facing)>.97f,$"alignment={Vector3.Dot(fromMachine,facing)}");
            yield return Until(()=>blower && blower.GetComponentInChildren<ParticleSystem>().particleCount>0);
            yield return new WaitForSeconds(.6f);
            var offset=Vector3.Dot(host.transform.position-playerPosition,facing);
            Note("blower push",offset>.3f,$"forwardDistance={offset}");
            yield return Snap("blower");
            yield return new WaitForSeconds(5);
            var edge=pile.DomeCenterWorld+Vector3.back*(pile.DomeRadius+.8f);
            if(TerrainSandService.TryGetTerrainHeight(edge,out float groundY))edge.y=groundY+.15f;
            host.ServerCommandTeleport(edge,0);
            yield return new WaitForSeconds(.4f);
            var aimPoint = edge + Vector3.forward * 3.5f;
            aimPoint.y = pile.ClearingSurface(aimPoint);
            host.FaceFarmMark(aimPoint);
            Fire("HayVacuum");yield return Until(()=>RecoveryHayVacuum.CameraTarget);
            var vacuum=FindFirstObjectByType<RecoveryHayVacuum>();
            var stream=vacuum?vacuum.GetComponentInChildren<ParticleSystem>():null;
            int peak = 0;
            float vacuumCutoff = Time.time + 4.5f;
            while (stream && Time.time < vacuumCutoff && peak == 0) {
                host.FaceFarmMark(aimPoint);
                yield return new WaitForEndOfFrame();
                peak=Mathf.Max(peak,stream?stream.particleCount:0);
            }
            Note("vacuum",peak>0,$"particles={peak}");
            yield return Snap("vacuum"); yield return new WaitForSeconds(4);
            Fire("TralaleroTralala");yield return Until(()=>FindFirstObjectByType<RecoveryViewerGiftActor>());yield return new WaitForSeconds(.5f);
            Transform model=null;
            foreach(var actor in FindObjectsByType<RecoveryViewerGiftActor>(FindObjectsSortMode.None)){
                model=actor.transform.Find("Supplier model");if(model)break;
            }
            Note("shark",model && Mathf.Abs(model.localScale.x-3*Mathf.Pow(2f,1f/3f))<.01f,$"size={model?.localScale}");
            yield return Snap("shark");yield return new WaitForSeconds(.6f);
            Application.Quit(pass?0:4);yield break;
        }
        if (gift == "StormBalance" || gift == "BurstBalance")
        {
            bool storm = gift == "StormBalance";
            int killed = 0, restored = 0, boosts = 0, bombCount = 0;
            long hayRemoved = 0;
            var ids = new System.Collections.Generic.HashSet<ulong>();
            bool matched = true;
            Application.LogCallback observe = (message, stack, type) => {
                if (message.StartsWith("[GiftAirstrike] player killed")) killed++;
                if (message.StartsWith("[GiftAirstrike] player revived")) restored++;
                if (message.StartsWith("[YEET] Timed boost interval=")) boosts++;
                if (message.StartsWith("[GiftAirstrike] bomb="))
                {
                    bombCount++;
                    var hay = System.Text.RegularExpressions.Regex.Match(message, @"removed=(\d+)");
                    if (hay.Success) hayRemoved += long.Parse(hay.Groups[1].Value);
                }
            };
            Application.logMessageReceived += observe;
            var viewerHud=FindFirstObjectByType<RecoveryViewerGifts>();
            const string avatar="https://example.invalid/qa-avatar";
            var portrait=new Texture2D(8,8);
            for(int y=0;y<8;y++)for(int x=0;x<8;x++)portrait.SetPixel(x,y,x==y || x+y==7?Color.white:Color.magenta);
            portrait.Apply();
            var cache=(System.Collections.Generic.Dictionary<string,Texture2D>)typeof(RecoveryViewerGifts).GetField("portraits",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(viewerHud);
            cache[avatar]=portrait;
            string balancePayload=new Newtonsoft.Json.Linq.JObject {["viewer_name"]="Storm Scout",["event_id"]="balance-run",["avatar_url"]=avatar}.ToString();
            bool sent = panel.QueueCopies(storm ? "Airstrike" : "Yeet",balancePayload,storm?1:3);
            float limit = Time.realtimeSinceStartup + 95f;
            bool snapped = false;
            while (Time.realtimeSinceStartup < limit)
            {
                if (storm)
                {
                    foreach(var bomb in FindObjectsByType<BombFindItem>(FindObjectsSortMode.None))
                        if (bomb.IsHayAirstrike && bomb.IsSpawned && ids.Add(bomb.NetworkObjectId))
                            matched &= bomb.GiftSender?.Name == "Storm Scout" && bomb.GiftSender.Models?.Contains(bomb.transform) == true && viewerHud.Portrait(bomb.GiftSender)==portrait;
                    if (!snapped && ids.Count >= 3 && viewerHud.LastBombBadgeFrame >= Time.frameCount-1) { snapped = true; ScreenCapture.CaptureScreenshot(Path.Combine(output,"bombs.png")); }
                    if (bombCount >= AirstrikePolicy.BombCount && restored >= killed && !AirstrikeGiftCamera.HasActiveShot) break;
                }
                else if (boosts >= 2) { ScreenCapture.CaptureScreenshot(Path.Combine(output,"airborne.png")); break; }
                yield return null;
            }
            Application.logMessageReceived -= observe;
            bool passed = sent && (storm ? bombCount == AirstrikePolicy.BombCount && ids.Count == bombCount &&
                snapped && matched && killed > 1 && killed == restored && hayRemoved > 0 && hayRemoved <= 96L*bombCount : boosts == 2);
            File.AppendAllText(Path.Combine(output,"run.txt"),$"sent={sent} bombCount={bombCount} tagged={ids.Count} namesMatched={matched} killed={killed} restored={restored} hayRemoved={hayRemoved} airborneBoosts={boosts} pass={passed}\r\n");
            yield return new WaitForSecondsRealtime(.5f);
            Application.Quit(passed ? 0 : 4); yield break;
        }
        if (gift == "LikeWheel" || gift == "YWheel")
        {
            var ready = Time.realtimeSinceStartup + 18f;
            while ((!pile.ClearingFarm || !RecoveryMarketFixtures.Lever) && Time.realtimeSinceStartup < ready) yield return null;
            var stand = RecoveryMarketFixtures.DrawStand;
            long initial = pile.DrawCredits;
            float distance = Vector3.Distance(host.transform.position,stand);
            bool pass = pile.ClearingFarm && distance > 6f && pile.LikeRemainder == 0;
            if (gift == "YWheel") {
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Y));
                yield return new WaitForSecondsRealtime(.12f);
                InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                pass &= pile.DrawCredits == initial+1 && pile.RunningToWheel && pile.LikeRemainder == 0;
            } else {
                int beforeDraw = HaystackDirector.Clearing.likesPerDraw - 1;
                if (beforeDraw > 0)
                    pass &= panel.ReceiveAudience("like-wheel","before","AudienceLike",beforeDraw,null,"First viewer",null);
                // ReceiveAudience queues likes for the next game update.
                float beforeDeadline = Time.realtimeSinceStartup + 4f;
                while (pile.LikeRemainder != beforeDraw && Time.realtimeSinceStartup < beforeDeadline) yield return null;
                pass &= pile.DrawCredits == initial && !pile.RunningToWheel && pile.LikeRemainder == beforeDraw;
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(output,"before-draw.png"));
                yield return null;
                pass &= panel.ReceiveAudience("like-wheel","threshold","AudienceLike",1,null,"Chestnut",null);
                float awardDeadline = Time.realtimeSinceStartup + 4f;
                while (pile.DrawCredits == initial && Time.realtimeSinceStartup < awardDeadline) yield return null;
                pass &= pile.DrawCredits == initial+1 && pile.RunningToWheel && Time.unscaledTime < pile.LikeToastUntil && pile.LikeRemainder == 0;
            }
            File.AppendAllText(Path.Combine(output,"run.txt"),$"threshold={pass} initialDistance={distance:F2} stand={stand}\r\n");
            yield return new WaitForSecondsRealtime(.25f);
            ScreenCapture.CaptureScreenshot(Path.Combine(output,"like-toast.png"));
            var cutoff = Time.realtimeSinceStartup + 35f;
            float nextSample = 0;
            while(pile.LatestDraw == 0 && Time.realtimeSinceStartup < cutoff) {
                if(Time.realtimeSinceStartup >= nextSample) {
                    File.AppendAllText(Path.Combine(output,"run.txt"),$"distance={Vector3.Distance(host.transform.position,stand):F2} position={host.transform.position} running={pile.RunningToWheel} local={RecoveryMarketFixtures.Lever.parent.InverseTransformPoint(host.transform.position)}\r\n");
                    nextSample=Time.realtimeSinceStartup+1;
                }
                yield return null;
            }
            pass &= !pile.RunningToWheel && pile.DrawCredits == initial && pile.LatestDraw != 0;
            var drum=GameObject.Find("Prize wheel").transform;
            float previous=drum.localEulerAngles.z, travel=0f;
            float end=Time.time+RecoveryMarketFixtures.SpinSeconds+.15f;
            while(Time.time<end){
                yield return null;
                float current=drum.localEulerAngles.z;
                travel+=Mathf.DeltaAngle(previous,current);
                previous=current;
            }
            pass &= travel >= 710f;
            File.AppendAllText(Path.Combine(output,"run.txt"),$"wheel travel={travel:F1} degrees\r\n");
            pass &= RecoveryMarketFixtures.PointedPrize == pile.LatestDraw;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(output,"wheel-result.png"));
            File.AppendAllText(Path.Combine(output,"run.txt"),$"prize={pile.LatestDraw} credits={pile.DrawCredits} pass={pass}\r\n");
            yield return new WaitForSecondsRealtime(.5f);
            Application.Quit(pass?0:4);yield break;
        }
        if (gift == "PlaneClearance")
        {
            while(!pile.ClearingFarm) yield return null;
            var heap=pile.PhysicsHay;
            var hill=pile.DomeCenterWorld;
            heap.AddPieces(hill,3f,1500000);
            var prize=RecoveryDrawPrize.Begin(pile,host,1);
            float began=Time.time, minimum=float.PositiveInfinity;
            bool grew=false;
            int samples=0;
            while(prize && Time.time-began<9.5f)
            {
                if(!grew && Time.time-began>3f){
                    grew=true;
                    heap.AddPieces(hill+Vector3.right*4f,3f,3000000);
                }
                yield return new WaitForEndOfFrame();
                var plane=prize ? prize.transform.Find("Barnstormer") : null;
                if(!plane || !plane.gameObject.activeInHierarchy) continue;
                float peak=float.NegativeInfinity;
                for(int i=0;i<heap.CellCount;i++)
                    if(heap.UnitsAt(i)>0) peak=Mathf.Max(peak,heap.Origin.y+heap.GroundAt(i)+heap.HeightAt(i));
                minimum=Mathf.Min(minimum,plane.GetComponent<Renderer>().bounds.min.y-peak);
                samples++;
                if(samples==60) ScreenCapture.CaptureScreenshot(Path.Combine(output,"plane.png"));
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.D));
            }
            File.AppendAllText(Path.Combine(output,"run.txt"),$"samples={samples} minimumClearance={minimum:F2} raisedDuringFlight={grew}");
            Application.Quit(samples>1 && grew && minimum>=4.99f ? 0 : 4);yield break;
        }
        if(gift=="PrizeShots"){
            while(!pile.ClearingFarm)yield return null;
            for(int id=1;id<=4;id++){
                if(id==3)continue;
                host.FaceFarmMark(pile.DomeCenterWorld);
                var actor=RecoveryDrawPrize.Begin(pile,host,id);
                if(id==4)InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Left));
                yield return new WaitForSeconds(id==2?8.8f:id==3?7.15f:6.3f);
                ScreenCapture.CaptureScreenshot(Path.Combine(output,"model-"+id+".png"));
                yield return new WaitForEndOfFrame();yield return null;
                if(id==2 || id==3){while(actor)yield return null;}else Destroy(actor.gameObject);
            }
            Application.Quit(0);yield break;
        }        if(gift=="PrizeBlast"){
            float limit=Time.realtimeSinceStartup+20;
            while(!pile.ClearingFarm && Time.realtimeSinceStartup<limit)yield return null;
            foreach(int kind in new[]{1,4}){
                host.FaceFarmMark(pile.DomeCenterWorld);
                var actor=RecoveryDrawPrize.Begin(pile,host,kind);
                InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Left));
                float until=Time.realtimeSinceStartup+20;
                while(!GameObject.Find("Airstrike fire and smoke") && Time.realtimeSinceStartup<until)yield return null;
                if(!GameObject.Find("Airstrike fire and smoke")){Application.Quit(4);yield break;}
                ScreenCapture.CaptureScreenshot(Path.Combine(output,"impact-"+kind+".png"));
                yield return new WaitForSeconds(.55f);
                ScreenCapture.CaptureScreenshot(Path.Combine(output,"smoke-"+kind+".png"));
                InputSystem.QueueStateEvent(mouse,new MouseState());
                yield return new WaitForEndOfFrame();
                Destroy(actor.gameObject);
                yield return new WaitForSeconds(2);
            }
            File.AppendAllText(Path.Combine(output,"run.txt"),"Both bomb impact presentations triggered.");
            Application.Quit(0);yield break;
        }
        if (gift == "DrawPrizes" || gift == "DrawLever")
        {
            float readyBy=Time.realtimeSinceStartup+15;
            while(!pile.ClearingFarm && Time.realtimeSinceStartup<readyBy)yield return null;
            if(!pile.ClearingFarm){Application.Quit(4);yield break;}
            for(int id=1;gift=="DrawPrizes" && id<=4;id++){
                if(id==3)continue;
                host.FaceFarmMark(pile.DomeCenterWorld);
                var actor=RecoveryDrawPrize.Begin(pile,host,id);
                InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Left));
                yield return new WaitForSeconds(4);
                ScreenCapture.CaptureScreenshot(Path.Combine(output,"prize-"+id+".png"));
                yield return new WaitForEndOfFrame();
                float cutoff=Time.realtimeSinceStartup+60;
                while(actor && Time.realtimeSinceStartup<cutoff)yield return null;
                File.AppendAllText(Path.Combine(output,"run.txt"),"prize "+id+" finished="+(!actor)+"\r\n");
                if(actor){Application.Quit(4);yield break;}
                InputSystem.QueueStateEvent(mouse,new MouseState());
                yield return null;
            }
            host.SetMenuInputMode(false);host.SetTransitionInputMode(false);
            Cursor.lockState=CursorLockMode.Locked;
            var lever=RecoveryMarketFixtures.DrawStand;
            var stand=lever;
            if(TerrainSandService.TryGetTerrainHeight(stand,out float leverFloor))stand.y=leverFloor+.15f;
            host.ServerCommandTeleport(stand,0);
            yield return new WaitForSecondsRealtime(.5f);
            long initial=pile.DrawCredits;
            long before=pile.DrawCredits;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());
            yield return null;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Y));
            yield return new WaitForSecondsRealtime(.4f);
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());
            yield return null;
            long granted=pile.DrawCredits;
            bool grantOnly=granted==initial+1 && pile.ActiveRental==0;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.E));
            yield return new WaitForSecondsRealtime(.4f);
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());
            bool drew=grantOnly && pile.ActiveRental!=0 && granted-pile.DrawCredits==1;
            File.AppendAllText(Path.Combine(output,"run.txt"),"Y grant only="+grantOnly+" granted="+granted+"\r\n");
            File.AppendAllText(Path.Combine(output,"run.txt"),"lever draw="+drew+" distance="+Vector3.Distance(host.transform.position,lever)+" host="+host.transform.position+" lever="+lever+" cursor="+Cursor.lockState+" collapsed="+host.IsCollapsed+" creditsBefore="+before+" creditsAfter="+pile.DrawCredits+" prize="+pile.ActiveRental+"\r\n");
            yield return null;
            int first=pile.ActiveRental;
            int[] waiting=new int[2];
            for(int n=0;n<2;n++){
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Y));yield return null;yield return null;
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.E));yield return null;yield return null;
                InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return null;
                waiting[n]=pile.LatestDraw;
                drew &= pile.ActiveRental==first && pile.WaitingPrizes==n+1 && pile.DrawCredits==initial;
            }
            File.AppendAllText(Path.Combine(output,"run.txt"),"three draws="+drew+" queued="+string.Join(",",waiting)+"\r\n");
            yield return new WaitForSeconds(2);
            ScreenCapture.CaptureScreenshot(Path.Combine(output,"winner.png"));
            for(int n=0;n<2;n++){
                float queueDeadline=Time.realtimeSinceStartup+100;
                while(pile.WaitingPrizes==2-n && Time.realtimeSinceStartup<queueDeadline)yield return null;
                drew &= pile.ActiveRental==waiting[n] && pile.WaitingPrizes==1-n;
            }
            File.AppendAllText(Path.Combine(output,"run.txt"),"FIFO="+drew+"\r\n");
            yield return new WaitForSecondsRealtime(.7f);
            Application.Quit(drew?0:4);yield break;
        }
        if (gift == "SahurComboPanel")
        {
            yield return CheckSahurComboPanel(keyboard, mouse);
            yield break;
        }
        if (gift == "GiftPanel")
        {
            yield return CheckGiftPanel(keyboard, mouse);
            yield break;
        }
        if (gift == "LikeDrawLocales")
        {
            // Keep the camera in place so the card and the real threshold toast can be compared across locales.
            float priorScale = Time.timeScale;
            Time.timeScale = 0;
            bool pass = true;
            int goal = HaystackDirector.Clearing.likesPerDraw;
            var wheelPrompt = GameObject.Find("Draw prompt").GetComponent<TMPro.TMP_Text>();
            foreach (string code in GameLocalization.Codes)
            {
                GameLocalization.SetLanguage(code);
                yield return null;
                long before = pile.DrawCredits;
                string viewer = code == "en" ? null : "Chestnut";
                bool triggered = panel.ReceiveAudience("locale-review", code, "AudienceLike", goal, null, viewer, null);
                yield return new WaitForSecondsRealtime(.35f);
                yield return new WaitForEndOfFrame();
                bool visible = triggered && GameLocalization.CurrentCode == code && !ProductionCanvasHud.CoveringFarm &&
                    pile.DrawCredits == before + 1 && Time.unscaledTime < pile.LikeToastUntil && Time.time >= pile.DrawNoticeUntil;
                wheelPrompt.ForceMeshUpdate();
                bool wheelText = wheelPrompt.textInfo.characterCount > 0 && !wheelPrompt.isTextTruncated;
                for (int i = 0; i < wheelPrompt.textInfo.characterCount; i++)
                {
                    char glyph = wheelPrompt.textInfo.characterInfo[i].character;
                    wheelText &= glyph != '\u25a1' && glyph != '\ufffd';
                }
                ScreenCapture.CaptureScreenshot(Path.Combine(output, code + ".png"));
                File.AppendAllText(Path.Combine(output, "run.txt"), code + " threshold-toast=" + visible + "\r\n");
                File.AppendAllText(Path.Combine(output, "run.txt"), code + " wheel-prompt=" + wheelText + "\r\n");
                pass &= visible && wheelText;
                yield return new WaitForSecondsRealtime(.15f);
            }
            Time.timeScale = priorScale;
            Application.Quit(pass ? 0 : 4);
            yield break;
        }
        if (gift == "WorkshopLocales")
        {
            foreach(string code in GameLocalization.Codes) {
                GameLocalization.SetLanguage(code);
                yield return null;
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(output,code+".png"));
                yield return new WaitForSecondsRealtime(.20f);
            }
            Application.Quit(0);yield break;
        }
        bool timedTool = gift == "BlowerBalance" || gift == "ShovelBalance";
        if (gift == "Workshop" || gift == "BucketBalance" || timedTool)
        {
            var settings=HaystackDirector.Clearing;
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var scoreField=typeof(HaystackDirector).GetField("clearingPoints",flags);
            var credit=typeof(HaystackDirector).GetMethod("CreditStrand",flags);
            bool passed=true;
            long handClear = 0;
            int firstTier = timedTool ? (gift == "BlowerBalance" ? 3 : 2) : 0;
            for(int tier=firstTier;tier<=(timedTool ? firstTier : gift=="BucketBalance"?1:4);tier++){
                if(tier>0){scoreField.SetValue(pile,(long)settings.cumulativeThresholds[tier-1]);credit.Invoke(pile,new object[]{0});}
                yield return new WaitForSecondsRealtime(.8f);
                var tool=pile.GetEquippedTool(host.OwnerClientId);
                var expected=new[]{HayTool.Hands,HayTool.Bucket,HayTool.Shovel,HayTool.Blower,HayTool.Laser}[tier];
                var model=host.transform.Find("Held workshop "+expected+"/Workshop model");
                bool visible=model && Array.Exists(model.GetComponentsInChildren<MeshRenderer>(), renderer =>
                    renderer.enabled && !renderer.forceRenderingOff && renderer.isVisible &&
                    renderer.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh);
                bool ok=tool==expected && (timedTool || gift=="BucketBalance" || tier==0 || visible);
                passed &= ok;
                File.AppendAllText(Path.Combine(output,"run.txt"),tier+" "+tool+" score="+pile.ClearingScore+" model="+(bool)model+" pass="+ok+"\r\n");
                var edge=pile.DomeCenterWorld+Vector3.back*(pile.DomeRadius*.75f);
                edge.y=pile.ClearingSurface(edge)+.15f;
                host.ServerCommandTeleport(edge,0);
                yield return new WaitForSecondsRealtime(.3f);
                long pileBefore=pile.RemainingPileHay;
                long before=pile.ClearingScore;
                float until=Time.unscaledTime+3;
                while(Time.unscaledTime<until && (timedTool || pile.ClearingScore==before)){
                    host.FaceFarmMark(host.transform.position+Vector3.forward*.9f-Vector3.up*.3f);
                    InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Left));
                    yield return null;
                }
                InputSystem.QueueStateEvent(mouse,new MouseState());
                File.AppendAllText(Path.Combine(output,"run.txt"),"click gain="+(pile.ClearingScore-before)+"\r\n");
                long cleared = pileBefore - pile.RemainingPileHay;
                if (tier == 0) handClear = cleared;
                if (gift == "BucketBalance" && tier == 1) passed &= handClear > 0 && cleared > handClear;
                File.AppendAllText(Path.Combine(output,"run.txt"),$"tool={tool} actualRemoved={cleared} pass={passed}\r\n");
                passed &= pile.ClearingScore>before;
                ScreenCapture.CaptureScreenshot(Path.Combine(output,"tier-"+tier+".png"));
                yield return new WaitForEndOfFrame();
            }
            yield return new WaitForSecondsRealtime(.5f);
            Application.Quit(passed?0:4);yield break;
        }
        if (gift == "Clearing")
        {
            var config = HaystackDirector.Clearing;
            config.cumulativeThresholds = new[]{3,12,30,60};
            config.likesPerDraw = 5;
            config.rentalMinutes = .15f;
            var edge = pile.DomeCenterWorld + Vector3.back * (pile.DomeRadius*.75f);
            if (TerrainSandService.TryGetTerrainHeight(edge,out float floor)) edge.y=floor+.15f;
            edge.y = pile.ClearingSurface(edge)+.15f;
            host.ServerCommandTeleport(edge,0);
            float until = Time.unscaledTime+10;
            while (Time.unscaledTime<until && pile.ClearingScore<3) {
                host.FaceFarmMark(host.transform.position+Vector3.forward*.9f-Vector3.up*.3f);
                InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Left));
                yield return null;
            }
            InputSystem.QueueStateEvent(mouse,new MouseState());
            long score=pile.ClearingScore;
            panel.ReceiveAudience("review","test-likes","AudienceLike",12,null,null,null);
            var shop=RecoveryMarketFixtures.ReadyShop.position;
            if (TerrainSandService.TryGetTerrainHeight(shop,out floor)) shop.y=floor+.15f;
            host.ServerCommandTeleport(shop,0);
            yield return new WaitForSecondsRealtime(.7f);
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.F));
            yield return new WaitForSecondsRealtime(.4f);
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());
            int prize=pile.ActiveRental;
            ScreenCapture.CaptureScreenshot(Path.Combine(output,"draw.png"));
            yield return new WaitForSecondsRealtime(10);
            bool pass=score>=3 && pile.DrawCredits==1 && pile.LikeRemainder==2 && prize!=0 && pile.ActiveRental==0 && pile.GetEquippedTool(host.OwnerClientId)!=HayTool.Bucket;
            File.AppendAllText(Path.Combine(output,"run.txt"),$"score={score} tickets={pile.DrawCredits} likes={pile.LikeRemainder} prize={prize} finalRental={pile.ActiveRental} tool={pile.GetEquippedTool(host.OwnerClientId)} pass={pass}");
            Application.Quit(pass?0:4); yield break;
        }
        if (gift == "FlameSequence")
        {
            Screen.SetResolution(640,360,false);
            yield return new WaitForSecondsRealtime(1);
            if (!panel.Trigger("HarvestFlamethrower")) { Application.Quit(3); yield break; }
            float zero = Time.unscaledTime;
            int frameNumber = 0;
            while (Time.unscaledTime-zero < RecoveryHarvestGift.Duration+1f)
            {
                yield return new WaitForEndOfFrame();
                var capture = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(output,"fire-"+frameNumber.ToString("D4")+".jpg"),capture.EncodeToJPG(88));
                Destroy(capture);
                File.AppendAllText(Path.Combine(output,"times.txt"),(Time.unscaledTime-zero).ToString("F4")+"\r\n");
                frameNumber++;
            }
            Application.Quit(0); yield break;
        }
        if (gift == "HeightRecords" || gift == "YeetRecord" || gift == "YeetAutomationHud")
        {
            if (gift == "YeetAutomationHud") pile.TryUnlockNextFixedFarmPreview();
            bool landed = false;
            Application.LogCallback capture = (msg, stack, type) => { if(msg.StartsWith("[YEET] Round peak")) landed=true; };
            Application.logMessageReceived += capture;
            if (gift == "HeightRecords")
            {
                panel.Trigger("HayCourier", "{\"viewer_name\":\"Clover\"}");
                yield return new WaitForSeconds(12);
                panel.Trigger("Yeet", "{\"viewer_name\":\"Chestnut\"}");
            }
            else panel.Trigger("Yeet");
            float recordDeadline = Time.realtimeSinceStartup + 55;
            while(!landed && Time.realtimeSinceStartup < recordDeadline) yield return null;
            Application.logMessageReceived -= capture;
            if(!landed){Application.Quit(4);yield break;}
            yield return new WaitForSeconds(.23f);
            ScreenCapture.CaptureScreenshot(Path.Combine(output,"record.png"));
            yield return new WaitForSeconds(2.3f);
            ScreenCapture.CaptureScreenshot(Path.Combine(output,"settled.png"));
            yield return new WaitForSeconds(.3f);
            Application.Quit(0);yield break;
        }
        if (gift == "YeetRainFilm")
        {
            if (!panel.Trigger("Yeet")) { Application.Quit(3); yield break; }
            yield return new WaitForSecondsRealtime(20f);
            gift = "HayRain";
        }
        if (gift == "SpotlightHighPile")
        {
            var summit = pile.DomeCenterWorld;
            float beforeHeight = pile.PhysicsHay.SurfaceHeight(summit);
            pile.PhysicsHay.AddPieces(summit, 7f, 3000000);
            File.AppendAllText(Path.Combine(output,"run.txt"), $"summit before={beforeHeight:F2} after={pile.PhysicsHay.SurfaceHeight(summit):F2}\r\n");
            gift = "StrawAscension";
        }
        if (gift is "SahurCombo" or "SahurVfx" or "SahurFour")
        {
            Time.captureDeltaTime = 1f/30f;
            int frameIndex = 0;
            var cues = new System.Collections.Generic.List<string> { "sahur-knocks", "courier-impact", "bomb-impact", "sahur-charge" };
            cues.AddRange(RecoveryGiftSound.SahurMelodyCues);
            foreach (string cue in cues)
            {
                var clip = RecoveryGiftSound.Clip(cue);
                var samples = new float[clip.samples * clip.channels];
                clip.GetData(samples,0);
                using var sound = new BinaryWriter(File.Create(Path.Combine(output,cue+".pcm")));
                foreach (var sample in samples)
                    sound.Write((short)Mathf.RoundToInt(Mathf.Clamp(sample,-1,1) * 32767));
            }
            var counts = gift == "SahurFour" ? new[] {1,10,50,100} :
                gift == "SahurVfx" ? new[] {50,100} : new[] {10,50,100,40};
            foreach (int count in counts)
            {
                int frames = count == 40 ? 290 : count == 100 ? 282 : count == 50 ? 105 : count == 1 ? 69 : 86;
                for (int i = 0; i < frames; i++)
                {
                    int delta = i == 12 ? count == 100 ? 10 : count :
                        count == 100 && i == 20 ? 40 : count == 100 && i == 28 ? 50 : 0;
                    if (delta > 0)
                    {
                        bool queued = panel.QueueCopies("StrawSahur",
                            $"{{\"sender\":{{\"id\":\"demo-{count}\",\"name\":\"Sahur x{count}\"}},\"event_id\":\"review-sahur-{count}-{i}\"}}",
                            delta, liveGift: count == 100);
                        File.AppendAllText(Path.Combine(output,"run.txt"),$"x{count} delta={delta} queued={queued} frame={frameIndex}\r\n");
                    }
                    yield return new WaitForEndOfFrame();
                    if (frameIndex == 0)
                        File.AppendAllText(Path.Combine(output,"run.txt"),$"frameZero={Time.frameCount}\r\n");
                    var image = ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes(Path.Combine(output,$"strike-{frameIndex++:D4}.jpg"),image.EncodeToJPG(88));
                    Destroy(image);
                }
            }
            Application.Quit();
            yield break;
        }
        bool meteorPause = gift == "MeteorPause";
        if (meteorPause) gift = "MeteorLasso";
        int pauseStep = 0;
        bool flowingEngraving = gift == "FlowingEngraving";
        if (flowingEngraving) { gift = "HayEngraving"; Time.timeScale = 2f; Screen.SetResolution(800,450,false); }
        int inkFrame=0;
        float nextPileChange = 0f;
        scenario = gift;
        startAt = Time.unscaledTime;
        testForward = host.transform.forward;
        string command = gift == "BlowerBadge" ? "HayBlower" : gift.StartsWith("HayCourier") ? "HayCourier" : gift;
        var payload=new Newtonsoft.Json.Linq.JObject {["viewer_name"]="Chestnut",["event_id"]="farm-review-"+DateTime.UtcNow.Ticks};
        if(gift=="StrawAscension" || gift=="StrawSahur" || gift=="BlowerBadge"){
            const string key="https://example.invalid/spotlight-review-avatar.png";
            var views=GetComponent<RecoveryViewerGifts>();
            var cache=(System.Collections.Generic.Dictionary<string,Texture2D>)typeof(RecoveryViewerGifts)
                .GetField("portraits",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(views);
            var portrait=new Texture2D(2,2);
            portrait.LoadImage(File.ReadAllBytes(Path.Combine(RecoveryArt.PayloadPath,"UI","Basketball.png")));
            cache[key]=portrait;payload["avatar_url"]=key;
        }
        if(gift=="StrawSahur") Time.captureDeltaTime=1f/30f;
        bool accepted = gift == "Walking" || gift == "Tutorial" || panel.Trigger(command,payload.ToString());
        File.AppendAllText(Path.Combine(output,"run.txt"),"accepted="+accepted+"\r\n");
        if (!accepted) { Application.Quit(3); yield break; }
        float start = Time.unscaledTime;
        int shot = 0;
        int extraCouriers = 0;
        int previousStage = 0;
        HayToolStationMarker bucketStand = null;
        Vector3 guideFocus = Vector3.zero;
        float[] times = { .18f,.42f,.78f,1.35f,2.3f,3.8f,5.5f,7.8f,10.5f,14f,19f };
        while (shot < (gift=="StrawSahur"?36:times.Length))
        {
            float elapsed = Time.unscaledTime-start;
            if (gift == "BlowerBadge" && RecoveryHayBlower.CameraTarget is Transform machine)
                host.FaceFarmMark(machine.position + Vector3.up * 1.4f);
            if (gift == "Tutorial")
            {
                int stage = pile.FarmTaskStage;
                if (stage != previousStage)
                {
                    previousStage = stage;
                    ScreenCapture.CaptureScreenshot(Path.Combine(output,"lesson-"+stage+".png"));
                    if (stage == 4)
                    {
                        bucketStand = Array.Find(FindObjectsByType<HayToolStationMarker>(FindObjectsSortMode.None), station => station.IsPurchaseDisplay && station.Tool == HayTool.Bucket);
                        if (bucketStand)
                        {
                            guideFocus = bucketStand.transform.position + Vector3.up * .55f;
                            var stand = bucketStand.transform.position - bucketStand.transform.forward * 1.35f;
                            if (TerrainSandService.TryGetTerrainHeight(stand,out float y)) stand.y = y + .1f;
                            host.ServerCommandTeleport(stand,Quaternion.LookRotation(guideFocus-stand).eulerAngles.y);
                        }
                    }
                    else if (stage == 2 || stage == 5)
                    {
                        var edge = pile.DomeCenterWorld + Vector3.back * (pile.DomeRadius+.4f);
                        if (TerrainSandService.TryGetTerrainHeight(edge,out float y)) edge.y = y + .15f;
                        host.ServerCommandTeleport(edge,0f);
                        guideFocus = edge + Vector3.forward * 2.3f + Vector3.up * .25f;
                    }
                }
                if (stage != 1 && guideFocus != Vector3.zero) host.FaceFarmMark(guideFocus);
                bool press = ((int)(elapsed*5f) % 2) == 0;
                var keys = stage == 1 ? new KeyboardState(Key.W,Key.LeftShift) : stage == 4 && press ? new KeyboardState(Key.E) : new KeyboardState();
                if (stage == 5 && pile.GetEquippedTool(host.OwnerClientId) != HayTool.Bucket && press)
                    for (int slot = 0; slot < 7; slot++)
                        if (pile.GetHotbarTool(host.OwnerClientId,slot) == HayTool.Bucket) keys = new KeyboardState((Key)((int)Key.Digit1+slot));
                InputSystem.QueueStateEvent(keyboard,keys);
                InputSystem.QueueStateEvent(mouse,stage == 2 || stage == 5 ? new MouseState().WithButton(MouseButton.Left) : new MouseState());
            }
            if (meteorPause && pauseStep < 4 && elapsed >= (pauseStep < 2 ? 2f : 4f) + (pauseStep % 2)*.2f)
            {
                InputSystem.QueueStateEvent(keyboard,pauseStep%2==0 ? new KeyboardState(Key.Escape) : new KeyboardState());
                pauseStep++;
            }
            if (flowingEngraving && elapsed >= nextPileChange && pile.PhysicsHay != null)
            {
                nextPileChange = elapsed + .25f;
                var mark = RecoveryEngravingMark.Active.Find(m => m && m.Mask && !m.Scorched);
                Vector3 at = mark ? mark.ViewCenter : pile.DomeCenterWorld;
                pile.PhysicsHay.AddPieces(at, 3f, 1500);
            }
            if (gift.StartsWith("HayCourier") && extraCouriers < 2 && elapsed > (extraCouriers+1)*.7f)
            {
                extraCouriers++;
                panel.Trigger("HayCourier","{\"viewer_name\":\"Side lane "+extraCouriers+"\",\"event_id\":\"courier-"+DateTime.UtcNow.Ticks+"\"}");
            }
            if (gift == "Jail" && elapsed > 2f && elapsed < 3f)
                InputSystem.QueueDeltaStateEvent(mouse.delta,new Vector2(12f, -3f));
            if (gift == "HayRover" && elapsed > 1f && elapsed < 1.8f)
                InputSystem.QueueDeltaStateEvent(mouse.delta,new Vector2(3f,0f));
            if (gift == "HayEngraving" || gift == "HarvestFlamethrower")
                InputSystem.QueueStateEvent(keyboard,elapsed > 1f && elapsed < 11f ? new KeyboardState(Key.D) : new KeyboardState());
            if (gift == "Airstrike")
                InputSystem.QueueStateEvent(keyboard,elapsed > 1f && elapsed < 11f ? new KeyboardState(Key.S,Key.LeftShift) : new KeyboardState());
            if (gift == "Walking" || gift == "HayRover" || gift == "BeeSwarm" || gift == "StrawSahur" || gift == "TralaleroTralala" || gift == "PigParade")
                InputSystem.QueueStateEvent(keyboard, elapsed < 3.5f ? new KeyboardState(Key.W) : elapsed < 6f ? (gift == "HayRover" ? new KeyboardState(Key.W,Key.LeftShift) : new KeyboardState(Key.W,Key.D)) : new KeyboardState());
            yield return new WaitForEndOfFrame();
            if (flowingEngraving && RecoveryEngravingMark.Active.Exists(m=>m && m.Mask && m.Progress==1 && Time.unscaledTime<m.RevealUntil)) {
                var inkShot=ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(output,"ink-"+(inkFrame++).ToString("D4")+".jpg"),inkShot.EncodeToJPG(92));
                Destroy(inkShot);
            }
            if(gift=="StrawSahur" && shot<36) {
                var frame=ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(output,"strike-"+shot.ToString("D2")+".jpg"),frame.EncodeToJPG(85));
                Destroy(frame);
                shot++;
                if(shot==36) break;
                continue;
            }
            if (elapsed < times[shot]) continue;
            ScreenCapture.CaptureScreenshot(Path.Combine(output,"frame-"+shot.ToString("D2")+".png"));
            File.AppendAllText(Path.Combine(output,"run.txt"),$"{elapsed:F3}s frames={rendered} host={host.transform.position:F3} eye={eye:F3} forward={forward:F3} input={host.AcceptGameplayInput} hay={pile.RemainingPileHay}\r\n");
            shot++;
        }
        yield return new WaitForSecondsRealtime(.5f);
        File.WriteAllText(Path.Combine(output,"telemetry.txt"),telemetry.ToString());
        Application.Quit(rendered == 0 || gift == "Tutorial" && pile.FarmTaskStage != 7 ? 4 : 0);
    }

    IEnumerator CheckFarmTransitions(HaystackDirector pile)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var progress = CampaignProgressService.Instance;
        var session = CampaignSessionDirector.Instance;
        var transition = typeof(CampaignSessionDirector).GetField("transitionInProgress", flags);
        var resize = typeof(HaystackDirector).GetMethod("ApplyFreePlayResizeServer", flags);
        var refill = typeof(HaystackDirector).GetMethod("ApplyFreePlayRefillServer", flags);
        int size = pile.TargetPlayerCount;
        int generation = pile.FreePlayResetCount;
        long remaining = pile.RemainingPileHay;
        bool refused = false;
        void RefuseResize()
        {
            if (progress.ActiveNeedleTargetPlayerCount == size) return;
            refused = true;
            transition.SetValue(session, true);
        }
        progress.ProgressChanged += RefuseResize;
        bool resized;
        try { resized = (bool)resize.Invoke(pile, new object[] { size == 2 ? 4 : 2 }); }
        finally { progress.ProgressChanged -= RefuseResize; transition.SetValue(session, false); }
        bool resizeOK = refused && !resized && pile.IsSpawned && pile.TargetPlayerCount == size &&
            progress.ActiveNeedleTargetPlayerCount == size && pile.RemainingPileHay == remaining &&
            progress.TryGetNeedleRun(out var previous) && previous.freePlayResetCount == generation;
        var cells = (Unity.Netcode.NetworkList<ushort>)typeof(HaystackDirector).GetField("networkCellRemaining", flags).GetValue(pile);
        bool interrupted = false;
        void InterruptRefill(Unity.Netcode.NetworkListEvent<ushort> change)
        {
            cells.OnListChanged -= InterruptRefill;
            interrupted = true;
            throw new InvalidOperationException("Simulated interrupted refill");
        }
        cells.OnListChanged += InterruptRefill;
        bool refilled = (bool)refill.Invoke(pile, null);
        float until = Time.realtimeSinceStartup + 35f;
        HaystackDirector restored = null;
        while (Time.realtimeSinceStartup < until)
        {
            restored = HaystackDirector.ActiveServerDirector;
            if (restored && restored != pile && restored.IsSpawned && restored.RemainingPileHay == remaining && session.CanHostTransition) break;
            yield return null;
        }
        bool live = interrupted && !refilled && restored && restored != pile && restored.RemainingPileHay == remaining &&
            restored.TargetPlayerCount == size && restored.FreePlayResetCount == generation;
        bool retry = live && (bool)refill.Invoke(restored, null) && restored.FreePlayResetCount == generation + 1;
        int nextSize = size == 2 ? 4 : 2;
        bool resizeStarted = retry && (bool)resize.Invoke(restored, new object[] { nextSize });
        bool resizeRetry = false;
        until = Time.realtimeSinceStartup + 35f;
        while (resizeStarted && Time.realtimeSinceStartup < until)
        {
            var next = HaystackDirector.ActiveServerDirector;
            if (next && next != restored && next.IsSpawned && session.CanHostTransition &&
                next.TargetPlayerCount == nextSize && next.RemainingPileHay > 0 &&
                next.FreePlayResetCount == generation + 2 && progress.ActiveNeedleTargetPlayerCount == nextSize)
            {
                resizeRetry = true;
                break;
            }
            yield return null;
        }
        File.AppendAllText(Path.Combine(output, "run.txt"), $"resizeRefused={refused} resizeRolledBack={resizeOK} refillInterrupted={interrupted} playableCheckpoint={live} refillRetry={retry} resizeRetry={resizeRetry}\r\n");
        Application.Quit(resizeOK && live && retry && resizeRetry ? 0 : 4);
    }
}

