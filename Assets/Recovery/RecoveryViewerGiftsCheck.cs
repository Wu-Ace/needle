using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// Explicit opt-in, transient campaign and dedicated persistent-data directory.
public sealed class RecoveryViewerGiftsCheck : MonoBehaviour
{
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
    string report,output;
    bool passed=true;
    bool recordReset;
    void Check(string name,bool ok,string details="")
    {passed &= ok;File.AppendAllText(report,(ok?"PASS ":"FAIL ")+name+" "+details+"\n");Debug.Log("[ViewerGiftCheck] "+name+"="+ok+" "+details);}
    IEnumerator CapturePigConcepts(RecoveryGiftPanel gifts, PhysicsPlayerController player)
    {
        var director = HaystackDirector.ActiveLocalDirector;
        Vector3 spot = director.DomeCenterWorld + Vector3.right * (director.DomeRadius + 11f);
        if (!player.TryFindClearStandingPositionServer(spot, out var standing))
        {
            Check("pig-lineup-position", false);
            yield break;
        }
        player.ServerCommandTeleport(standing, 0);
        yield return new WaitForSecondsRealtime(.8f);
        Check("trigger-pig-lineup", gifts.Trigger("PigParade", "{}"));
        yield return null;
        var actors = FindObjectsByType<RecoveryViewerGiftActor>(FindObjectsSortMode.None);
        Check("three-concepts", actors.Length == 3 &&
            Array.TrueForAll(actors, actor => actor.GetComponentsInChildren<MeshCollider>().Length >= 4));
        if (actors.Length != 3) yield break;

        // Stage the actual gift actors for a frontal comparison in the live level.
        foreach (var actor in actors)
        {
            actor.enabled = false;
            Vector3 position = standing + Vector3.forward * (actor.Index - 1) * 2.3f;
            if (player.TryFindClearStandingPositionServer(position, out var clear)) position.y = clear.y;
            if (TerrainSandService.TryGetTerrainHeight(position, out float height)) position.y = height + .03f;
            actor.transform.SetPositionAndRotation(position, Quaternion.LookRotation(Vector3.right));
        }
        yield return new WaitForSecondsRealtime(1f);

        var cam = new GameObject("Pig lineup inspection camera").AddComponent<Camera>();
        cam.CopyFrom(player.ViewCamera);
        cam.enabled = false;
        cam.ResetWorldToCameraMatrix();
        cam.ResetProjectionMatrix();
        cam.ResetCullingMatrix();
        cam.fieldOfView = 36;
        Vector3 aim = standing + Vector3.up * .9f;
        cam.transform.SetPositionAndRotation(aim + new Vector3(10.5f, 2.2f, -.55f),
            Quaternion.LookRotation(new Vector3(-10.5f, -2.2f, .55f)));
        var rt = new RenderTexture(1600, 900, 24);
        var previous = RenderTexture.active;
        var frame = new Texture2D(1600, 900, TextureFormat.RGB24, false);
        cam.targetTexture = rt;
        var playerRenderers = player.GetComponentsInChildren<Renderer>();
        foreach (var renderer in playerRenderers) renderer.enabled = false;
        cam.Render();
        RenderTexture.active = rt;
        frame.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
        frame.Apply();
        File.WriteAllBytes(Path.Combine(output, "pig-lineup.png"), frame.EncodeToPNG());
        RenderTexture.active = previous;
        cam.targetTexture = null;
        Destroy(rt);
        Destroy(frame);
        Destroy(cam.gameObject);
        Check("pig-lineup-captured", true);
    }
    IEnumerator CheckPigSight(RecoveryGiftPanel gifts,PhysicsPlayerController player)
    {
        if (!Application.isBatchMode && Array.IndexOf(Environment.GetCommandLineArgs(), "-pig-impact-capture") >= 0)
        {
            var view = FindFirstObjectByType<ProductionCanvasView>();
            float readyBy = Time.realtimeSinceStartup + 45f;
            while (view && view.LoadingCoverAlpha > .001f && Time.realtimeSinceStartup < readyBy) yield return null;
            if (view && view.LoadingCoverAlpha > .001f)
            {
                Check("impact-capture-loading-cover-cleared", false);
                yield break;
            }
        }
        var director = HaystackDirector.ActiveLocalDirector;
        Vector3 spot = director.DomeCenterWorld + Vector3.right * (director.DomeRadius + 16f);
        if (!player.TryFindClearStandingPositionServer(spot, out var standing))
        {
            Check("clear test position", false);
            yield break;
        }
        bool onHeap = Array.IndexOf(Environment.GetCommandLineArgs(), "-pig-on-heap") >= 0;
        var heap = director.PhysicsHay;
        if (onHeap)
        {
            spot = director.DomeCenterWorld;
            Check("physical-heap-present", heap != null && heap.HayDepth(spot) > 3f);
            if (heap == null || heap.HayDepth(spot) <= 3f) yield break;
            spot.y = heap.SurfaceHeight(spot) + .12f;
            standing = spot;
        }
        foreach (bool dodge in onHeap ? new[] { false } : new[] { false, true })
        {
            player.ServerCommandTeleport(standing, player.ReplicatedViewYaw);
            yield return new WaitForSecondsRealtime(.7f);
            if (onHeap)
                Check("host-standing-on-heap", player.transform.position.y > director.DomeCenterWorld.y + 3f);
            gifts.Trigger("PigParade", "{}");
            float deadline = Time.realtimeSinceStartup + 3f;
            RecoveryViewerGiftActor[] actors;
            do
            {
                yield return null;
                actors = FindObjectsByType<RecoveryViewerGiftActor>(FindObjectsSortMode.None);
            } while (actors.Length == 0 && Time.realtimeSinceStartup < deadline);
            Check("three-pigs", actors.Length == 3);
            if (actors.Length != 3) yield break;
            foreach (var actor in actors)
            {
                float gap = Vector3.ProjectOnPlane(actor.transform.position - player.transform.position, Vector3.up).magnitude;
                Check("pig-spawn-distance-" + actor.Index, Mathf.Abs(gap - RecoveryViewerGiftActor.PigSpawnDistance) < .25f,
                    "meters=" + gap.ToString("F2"));
                var hull = actor.GetComponentInChildren<MeshCollider>();
                var model = actor.transform.Find("Supplier model");
                Check("pig-double-volume-" + actor.Index, model && hull && hull.convex && !hull.enabled &&
                    Mathf.Abs(model.localScale.x * model.localScale.y * model.localScale.z - 2f) < .001f);
                var smoke = actor.GetComponentInChildren<ParticleSystem>();
                var models = actor.GetComponentsInChildren<MeshRenderer>();
                Check("pre-spawn-smoke-" + actor.Index, smoke && smoke.particleCount == 12 &&
                    models.Length > 0 && Array.TrueForAll(models, model => model.forceRenderingOff));
            }
            var group = actors[0].Group;
            var previousBackground = InputSystem.settings.backgroundBehavior;
            Keyboard dodgeKeyboard = dodge ? Keyboard.current : null;
            if (dodge && dodgeKeyboard == null) dodgeKeyboard = InputSystem.AddDevice<Keyboard>();
            if (dodgeKeyboard != null)
            {
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                InputSystem.EnableDevice(dodgeKeyboard);
                LocalPauseSettingsService.Instance?.SetPauseMenuOpen(false);
                player.SetTransitionInputMode(false);
                player.SetMenuInputMode(false);
                player.SetFilmCharacterControlLocal(true);
                Cursor.lockState = CursorLockMode.Locked;
                Check("keyboard-dodge-input-ready", player.AcceptGameplayInput,
                    "focused=" + Application.isFocused + " cursor=" + Cursor.lockState);
            }
            Vector3 dodgeStart = player.transform.position;

            var departureIds = new HashSet<int>();
            var first = Array.Find(actors, actor => actor.Index == 0);
            var body = first.transform.Find("Supplier model");
            var frontLeg = body.Find("Leg Front Left hinge");
            var rearLeg = body.Find("Leg Rear Left hinge");
            Check("four-rigged-legs", Array.TrueForAll(actors, actor =>
                Array.FindAll(actor.transform.Find("Supplier model").GetComponentsInChildren<Transform>(),
                    bone => bone.name.EndsWith(" hinge")).Length == 4));
            float braceDepth = 0f, strideAngle = 0f;
            float until = Time.unscaledTime + 25f;
            bool captureImpact = Array.IndexOf(Environment.GetCommandLineArgs(), "-pig-impact-capture") >= 0;
            bool impactRecorded = false;
            bool firstPersonUntilHit = true;
            bool sawPreImpactCamera = false;
            bool sawPhysicalRagdoll = false;
            float fastestSpin = 0f;
            var ragdoll = player.GetComponent<CrewRagdoll>();
            bool capturedTumble = false;
            var lead = Array.Find(actors, actor => actor.Index == 0);
            if (dodge)
            {
                Vector3 escape = Vector3.Cross(Vector3.up, lead.transform.forward).normalized;
                if (Vector3.Dot(escape, standing - director.DomeCenterWorld) < 0f) escape = -escape;
                // Set the initial look direction only. The keyboard drives all displacement.
                player.ServerCommandTeleport(player.transform.position, Quaternion.LookRotation(-escape).eulerAngles.y);
            }
            Texture2D sequence = !captureImpact && !dodge && !Application.isBatchMode
                ? new Texture2D(1560, 320, TextureFormat.RGB24, false) : null;
            float[] beats = { .89f, 1.15f, 1.28f };
            int beat = 0;
            bool capturedLatePose = false;
            var paletteBody = Array.Find(player.GetComponentsInChildren<SkinnedMeshRenderer>(true),
                renderer => RecoveryCharacterArt.HasReplacementBody(renderer));
            var palette = ReadBodyPalette(paletteBody);
            bool paletteStable = paletteBody && palette.Length > 1;
            while (Time.unscaledTime < until)
            {
                if (!dodge && paletteStable && group.PigHitLanded)
                    paletteStable = System.Linq.Enumerable.SequenceEqual(palette, ReadBodyPalette(paletteBody));
                RememberDepartures(departureIds);
                if (group.PigHitLanded && ragdoll.IsRagdolling && ragdoll.HipsBody && !ragdoll.HipsBody.isKinematic)
                {
                    sawPhysicalRagdoll = true;
                    fastestSpin = Mathf.Max(fastestSpin, ragdoll.HipsBody.angularVelocity.magnitude);
                    if (captureImpact && !Application.isBatchMode && !capturedTumble && group.PigElapsed - group.PigHitAt > .30f)
                    {
                        capturedTumble = true;
                        yield return new WaitForEndOfFrame();
                        var frame = ScreenCapture.CaptureScreenshotAsTexture();
                        File.WriteAllBytes(Path.Combine(output, "pig-ragdoll.png"), frame.EncodeToPNG());
                        Destroy(frame);
                    }
                    if (captureImpact && !Application.isBatchMode && !capturedLatePose &&
                        group.PigElapsed - group.PigHitAt > 1.1f)
                    {
                        capturedLatePose = true;
                        yield return new WaitForEndOfFrame();
                        var frame = ScreenCapture.CaptureScreenshotAsTexture();
                        File.WriteAllBytes(Path.Combine(output, "pig-late-ragdoll.png"), frame.EncodeToPNG());
                        Destroy(frame);
                    }
                }
                if (group.Remaining == 0 && departureIds.Count == 3) break;
                if (!group.PigHitLanded)
                {
                    firstPersonUntilHit &= !RecoveryPigSightlines.Active && !player.UseThirdPersonTornadoRagdollView;
                    sawPreImpactCamera |= RecoveryPigSightlines.Active != null;
                }
                if (dodgeKeyboard != null)
                {
                    float age = group.PigElapsed;
                    InputSystem.QueueStateEvent(dodgeKeyboard, age >= .55f && age < 2.05f
                        ? new KeyboardState(Key.S) : new KeyboardState());
                }
                if (!dodge && group.PigHitLanded && !impactRecorded)
                {
                    impactRecorded = true;
                    var striker = Array.Find(actors, actor => actor && actor.Bumps > 0);
                    Vector3 hostPoint = player.ViewCamera.WorldToViewportPoint(player.transform.position + Vector3.up * .65f);
                    Vector3 pigPoint = striker
                        ? player.ViewCamera.WorldToViewportPoint(striker.transform.position + Vector3.up * .55f)
                        : Vector3.zero;
                    Check("host-and-striker-framed-at-impact", RecoveryPigSightlines.Active &&
                        InFrame(hostPoint) && InFrame(pigPoint), $"host={hostPoint} pig={pigPoint}");
                    if (captureImpact && !Application.isBatchMode)
                    {
                        yield return new WaitForEndOfFrame();
                        var frame = ScreenCapture.CaptureScreenshotAsTexture();
                        File.WriteAllBytes(Path.Combine(output, "pig-impact.png"), frame.EncodeToPNG());
                        Destroy(frame);
                    }
                }
                if (first)
                {
                    float age = group.PigElapsed;
                    if (age < 1f) braceDepth = Mathf.Max(braceDepth, -body.localPosition.y);
                    if (age > 1.15f && frontLeg && rearLeg)
                        strideAngle = Mathf.Max(strideAngle, Quaternion.Angle(frontLeg.localRotation, rearLeg.localRotation));
                    if (sequence && beat < beats.Length && age >= beats[beat])
                    {
                        CaptureChargePose(sequence, beat, first, player);
                        beat++;
                    }
                }
                yield return null;
            }
            if (dodgeKeyboard != null)
            {
                InputSystem.QueueStateEvent(dodgeKeyboard, new KeyboardState());
                InputSystem.settings.backgroundBehavior = previousBackground;
                float moved = Vector3.ProjectOnPlane(player.transform.position - dodgeStart, Vector3.up).magnitude;
                Check("keyboard-dodge-moved", moved > 1.2f, "meters=" + moved.ToString("F2"));
            }
            Check(dodge ? "first-person-while-evading" : "third-person-before-contact", dodge ? firstPersonUntilHit : sawPreImpactCamera);
            if (!dodge)
            {
                Check("hit-camera-observed", impactRecorded);
                Check("physical-ragdoll-tumble", sawPhysicalRagdoll && fastestSpin > 2.5f, "rad/s=" + fastestSpin.ToString("F2"));
            }
            Check("brace-and-driving-stride", braceDepth > .04f && strideAngle > 25f,
                "brace=" + braceDepth.ToString("F3") + " stride=" + strideAngle.ToString("F1"));
            if (sequence)
            {
                sequence.Apply();
                File.WriteAllBytes(Path.Combine(output, "pig-charge-sequence.png"), sequence.EncodeToPNG());
                Destroy(sequence);
                Check("charge-sequence-frames", beat == beats.Length);
            }
            Check("pig-departure-smoke-per-entity", departureIds.Count == 3, "count=" + departureIds.Count);
            int hits = 0;
            foreach (var actor in actors) hits += actor.Bumps;
            Check(dodge ? "dodge-zero-hits" : "stationary-one-hit",
                hits == (dodge ? 0 : 1) && group.PigHitLanded == !dodge, "hits=" + hits);
            Check("charge-cleanup", group.Remaining == 0);
            yield return new WaitForSecondsRealtime(4f);
            Check("restore", !player.IsCollapsed && !player.GetComponent<CrewRagdoll>().FramePigCharges);
            if (!dodge && paletteBody)
                Check("body-palette-through-recovery", paletteStable &&
                    System.Linq.Enumerable.SequenceEqual(palette, ReadBodyPalette(paletteBody)));
        }
    }
    static Color[] ReadBodyPalette(SkinnedMeshRenderer body)
    {
        if (!body) return Array.Empty<Color>();
        var materials = body.sharedMaterials;
        var colors = new Color[materials.Length];
        var block = new MaterialPropertyBlock();
        int baseColor = Shader.PropertyToID("_BaseColor");
        for (int i = 0; i < materials.Length; i++)
        {
            body.GetPropertyBlock(block, i);
            colors[i] = block.HasColor(baseColor) ? block.GetColor(baseColor) : materials[i].color;
        }
        return colors;
    }

    static bool InFrame(Vector3 point) =>
        point.z > 0f && point.x > .05f && point.x < .95f && point.y > .05f && point.y < .95f;
    void CaptureChargePose(Texture2D sequence, int column, RecoveryViewerGiftActor actor, PhysicsPlayerController player)
    {
        var cam = new GameObject("Pig charge inspection camera").AddComponent<Camera>();
        cam.CopyFrom(player.ViewCamera);
        cam.enabled = false;
        cam.ResetWorldToCameraMatrix();
        cam.ResetCullingMatrix();
        cam.ResetProjectionMatrix();
        cam.fieldOfView = 36f;
        var target = actor.transform.position + Vector3.up * .96f;
        cam.transform.position = target + actor.transform.right * 4.75f + actor.transform.forward * 1.65f + Vector3.up * .65f;
        cam.transform.LookAt(target);
        var rt = new RenderTexture(520, 320, 24);
        var previous = RenderTexture.active;
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        sequence.ReadPixels(new Rect(0, 0, 520, 320), column * 520, 0, false);
        RenderTexture.active = previous;
        cam.targetTexture = null;
        Destroy(rt);
        Destroy(cam.gameObject);
    }
    static int RememberDepartures(HashSet<int> ids)
    {
        int active = 0;
        foreach (var smoke in FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
        {
            if (smoke.name != "Gift departure white smoke") continue;
            active++;
            if (smoke.particleCount > 0 && !smoke.transform.parent)
                ids.Add(smoke.GetInstanceID());
        }
        return active;
    }
    IEnumerator CheckOtherEntitySmoke(RecoveryGiftPanel gifts)
    {
        string[] names = { "HayRover", "HayDrone", RecoveryHayCourier.GiftName, RecoveryStreamerClones.GiftName };
        foreach (string name in names) Check("trigger-" + name, gifts.Trigger(name, "{}"));

        float deadline = Time.unscaledTime + 3f;
        RecoveryGiftSpawnSmoke[] reveals;
        do
        {
            yield return null;
            reveals = FindObjectsByType<RecoveryGiftSpawnSmoke>(FindObjectsSortMode.None);
        } while (reveals.Length == 0 && Time.unscaledTime < deadline);

        int rover = 0, drone = 0, courier = 0, clones = 0;
        foreach (var reveal in reveals)
        {
            var smokeRoot = reveal.transform.Find("Gift spawn white smoke");
            var smoke = smokeRoot ? smokeRoot.GetComponent<ParticleSystem>() : null;
            if (!smoke || smoke.particleCount == 0) continue;
            var actor = reveal.GetComponent<RecoveryViewerGiftActor>();
            if (actor && actor.Group.Key == "HayRover") rover++;
            if (actor && actor.Group.Key == "HayDrone") drone++;
            if (reveal.GetComponent<RecoveryHayCourier>()) courier++;
            if (reveal.name == "Streamer clone") clones++;
        }
        Check("rover-smoke", rover == 1);
        Check("drone-smoke", drone == 1);
        Check("courier-smoke", courier == 1);
        Check("clone-smoke-per-entity", clones == 50, "count=" + clones);

        yield return new WaitForSecondsRealtime(2f);
        Check("reveal-cleanup", Array.TrueForAll(reveals, reveal => !reveal));
        Check("smoke-cleanup", Array.Find(FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None),
            system => system.gameObject.name == "Gift spawn white smoke") == null);

        var departures = new HashSet<int>();
        float end = Time.unscaledTime + 35f;
        while (Time.unscaledTime < end)
        {
            RememberDepartures(departures);
            yield return null;
        }
        Check("other-departure-smoke-per-entity", departures.Count == 53, "count=" + departures.Count);
        Check("departure-smoke-cleanup", RememberDepartures(departures) == 0);
    }

    IEnumerator Start()
    {
        output=Path.GetFullPath(Path.Combine(Application.dataPath,"../../../../Evidence/ViewerGifts-20261119",RecoveryViewerGiftAcceptancePaths.RunId));Directory.CreateDirectory(output);
        report=Path.Combine(output,"runtime.txt");File.WriteAllText(report,"Save="+RecoveryIsolation.PersistentDataPath+"\n");
        File.AppendAllText(report,"AssemblyMVID="+typeof(RecoveryViewerGiftsCheck).Assembly.ManifestModule.ModuleVersionId+"\n");
        if(!RecoveryViewerGiftAcceptancePaths.IsIsolated(RecoveryIsolation.PersistentDataPath)){Check("save-isolation",false);Application.Quit(1);yield break;}
        float deadline=Time.realtimeSinceStartup+180;
        while((UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Lobby"||!ShaderWarmupGate.IsReady)&&Time.realtimeSinceStartup<deadline)yield return null;
        bool checkReset = Array.IndexOf(Environment.GetCommandLineArgs(), "-pile-reset-cue-test") >= 0;
        if (checkReset && !Application.isBatchMode)
        {
            while (!ProductionCanvasView.MainMenuShownThisLaunch && Time.realtimeSinceStartup < deadline) yield return null;
            if (!ProductionCanvasView.MainMenuShownThisLaunch) { Check("main menu presented", false); Application.Quit(1); yield break; }
        }
        var network=FindFirstObjectByType<GameNetworkSession>();
        if(!network){Check("lobby-ready",false);Application.Quit(1);yield break;}
        using(var socket=new System.Net.Sockets.UdpClient(0))typeof(GameNetworkSession).GetField("directPort",Flags).SetValue(network,((System.Net.IPEndPoint)socket.Client.LocalEndPoint).Port);
        var gifts=GetComponent<RecoveryGiftPanel>();gifts.StartCoroutine("StartRun");
        while(!HaystackDirector.ActiveLocalDirector&&Time.realtimeSinceStartup<deadline)yield return null;
        yield return new WaitForSecondsRealtime(15);
        var d=HaystackDirector.ActiveLocalDirector;var player=FindFirstObjectByType<PhysicsPlayerController>();
        if(!d||!player){Check("run-ready",false);Application.Quit(1);yield break;}
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-gift-label-check")>=0)
        {
            var labels=GetComponent<RecoveryViewerGifts>();
            Check("accept-rover",gifts.Trigger("HayRover","{\"sender\":{\"name\":\"Rover Fan\"}}"));
            float readyBy=Time.realtimeSinceStartup+35;
            while((labels.SenderFor("HayRover")?.Removed??0)<=0 && Time.realtimeSinceStartup<readyBy)yield return null;
            Check("accept-rain",gifts.Trigger("HayRain","{\"nickname\":\"雨天\",\"amount\":100}"));
            readyBy=Time.realtimeSinceStartup+15;
            while((labels.SenderFor("HayRain")?.Added??0)<=0 && Time.realtimeSinceStartup<readyBy)yield return null;
            var rain=labels.SenderFor("HayRain");
            var roverSender=labels.SenderFor("HayRover");
            Check("independent-add",rain!=null && rain.Name=="雨天" && rain.Added>0 && rain.Removed==0,$"{rain?.Added}");
            Check("independent-remove",roverSender!=null && roverSender.Name=="Rover Fan" && roverSender.Removed>0 && roverSender.Added==0,$"{roverSender?.Removed}");
            Check("both-model-anchors",labels.HasAnchor("HayRain") && labels.HasAnchor("HayRover"));
            if(!Application.isBatchMode)
            {
                var actor=Array.Find(FindObjectsByType<RecoveryViewerGiftActor>(FindObjectsSortMode.None),item=>item.Group.Key=="HayRover");
                if(actor)
                {
                    var camera=new GameObject("Gift label verification camera").AddComponent<Camera>();
                    camera.CopyFrom(player.ViewCamera);
                    camera.depth=100;
                    camera.transform.position=actor.transform.position+(actor.transform.position-d.DomeCenterWorld).normalized*8+Vector3.up*4;
                    camera.transform.LookAt(actor.transform.position+Vector3.up*1.2f);
                    yield return new WaitForEndOfFrame();
                    var frame=ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes(Path.Combine(output,"gift-labels.png"),frame.EncodeToPNG());
                    Destroy(frame);Destroy(camera.gameObject);
                }
            }
            File.AppendAllText(report,passed?"PASS\n":"FAIL\n");
            Application.Quit(passed?0:1);
            yield break;
        }
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-pig-concept-capture") >= 0)
        {
            yield return CapturePigConcepts(gifts, player);
            File.AppendAllText(report, passed ? "PASS\n" : "FAIL\n");
            Application.Quit(passed ? 0 : 1);
            yield break;
        }
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-pig-sight-test")>=0)
        {
            yield return CheckPigSight(gifts,player);
            yield return CheckOtherEntitySmoke(gifts);
            File.AppendAllText(report,passed?"PASS\n":"FAIL\n");
            Application.Quit(passed?0:1);
            yield break;
        }
        if (checkReset)
        {
            var view = FindFirstObjectByType<ProductionCanvasView>();
            while (view && view.LoadingCoverAlpha > .001f && Time.realtimeSinceStartup < deadline) yield return null;
            if (!view || view.LoadingCoverAlpha > .001f) { Check("unobstructed game view", false); Application.Quit(1); yield break; }
            foreach (string locale in new[] { "en", "zh-Hans" })
                yield return CheckPileReset(gifts, player, locale);
            yield return CheckReturnFromCabin(gifts, player);
            File.AppendAllText(report, passed ? "PASS\n" : "FAIL\n");
            Application.Quit(passed ? 0 : 1);
            yield break;
        }
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-drone-suction-test") >= 0)
        {
            yield return CheckDroneSuction(gifts, d);
            File.AppendAllText(report, passed ? "PASS\n" : "FAIL\n");
            Application.Quit(passed ? 0 : 1);
            yield break;
        }
        var views=GetComponent<RecoveryViewerGifts>();
        var names=(string[])typeof(RecoveryGiftPanel).GetField("Names",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null);
        Check("catalog-20",names.Length==20&&names[17]=="ResetGameNow"&&names[19]=="Tornado");
        foreach(string retired in new[]{"Drill","CaveIn","SkyLaser","HayDeluge","HayCyclone"})Check("retired-"+retired,!gifts.Trigger(retired,"{}"));
        var sender=RecoveryViewerGifts.Sender.Parse(JObject.Parse("{\"sender\":{\"id\":\"A\",\"name\":\"小明 <b>\",\"avatar_url\":\"bad url\"},\"event_id\":\"unique-a\"}"));
        Check("identity-unicode-sanitized",sender.Id=="A"&&sender.Name=="小明 b"&&sender.Event=="unique-a");
        Check("fallback-avatar",views.Portrait(sender)!=null);
        var avatarSender=RecoveryViewerGifts.Sender.Parse(JObject.Parse("{\"viewer_name\":\"Avatar download fixture\",\"avatar_url\":\"https://avatars.githubusercontent.com/u/9919?s=64\"}"));
        views.Present("HayDrone",avatarSender,20,null);
        // Exercise every legacy attribution path without resetting/killing the test run.
        var routes=(Dictionary<string,Func<string,string>>)typeof(RecoveryGiftPanel).GetField("routes",Flags).GetValue(gifts);
        var original=new Dictionary<string,Func<string,string>>(routes);
        int calls=0;
        foreach(string name in names)if(!RecoveryViewerGifts.IsEntity(name))
        {routes[name]=payload=>{System.Threading.Interlocked.Increment(ref calls);return "{\"success\":true}";};gifts.Trigger(name,"{\"viewer_id\":\"matrix\",\"viewer_name\":\"Attribution test\"}");}
        yield return new WaitForSecondsRealtime(2);
        Check("all-17-legacy-attribution",calls==17&&views.NoticeCount>=17,"calls="+calls+" notices="+views.NoticeCount);
        routes.Clear();foreach(var pair in original)routes[pair.Key]=pair.Value;
        long before=d.RemainingPileHay;long collectedBefore=d.SessionHayCollected;long cashBefore=d.CrewCash;
        File.AppendAllText(report,"Director: physics="+d.UsesPhysicsPile+" server="+d.IsServer+" spawned="+d.IsSpawned+" victory="+d.IsVictory+" rescue="+d.RescueActive+" resetting="+d.IsPileResetting+" competitive="+d.IsCompetitive+" allowed="+d.CompetitiveCanExcavate(d.CompetitiveOwner)+" center="+d.DomeCenterWorld+" radius="+d.DomeRadius+" height="+d.DomeHeight+" hay="+before+"\n");
        foreach(string field in new[]{"restoringRun","saveRecoveryRequired","runInitializationComplete"})File.AppendAllText(report,field+"="+typeof(HaystackDirector).GetField(field,Flags)?.GetValue(d)+"\n");
        string Payload(string who,string id)=>new JObject { ["viewer_id"]=who,["viewer_name"]=who,["event_id"]=id,
            ["avatar_url"]=who=="Maya"?avatarSender.Avatar:""}.ToString();
        Check("spawn-rover",gifts.Trigger("HayRover",Payload("Maya","rover-a")));
        Check("dedup-event",!gifts.Trigger("HayRover",Payload("Maya","rover-a")));
        Check("spawn-drone",gifts.Trigger("HayDrone",Payload("Leo","drone-a")));
        Check("spawn-pigs",gifts.Trigger("PigParade",Payload("Nina","pigs-a")));
        yield return new WaitForSecondsRealtime(1);
        Check("exact-entity-count",views.ActiveActors==5,"actual="+views.ActiveActors);
        var actors=FindObjectsByType<RecoveryViewerGiftActor>(FindObjectsSortMode.None);
        RecoveryViewerGiftActor rover=null,drone=null,pig=null;
        foreach(var actor in actors){if(actor.Group.Key=="HayRover")rover=actor;if(actor.Group.Key=="HayDrone")drone=actor;if(actor.Group.Key=="PigParade"&&actor.Index==0)pig=actor;}
        Check("independent-senders",rover&&drone&&pig&&rover.Group.Sender.Name=="Maya"&&drone.Group.Sender.Name=="Leo"&&pig.Group.Sender.Name=="Nina");
        Check("trigger-time-budgets",rover&&drone&&rover.Group.Quota<=Math.Min(3000,(long)(before*.05))&&drone.Group.Quota<=Math.Min(10000,(long)(before*.1)));
        var roverGroup=rover.Group;var droneGroup=drone.Group;var pigGroup=pig.Group;
        foreach(var actor in actors)if(actor.Group==pigGroup)
            Check("pig-spawn-near-"+actor.Index,Vector3.ProjectOnPlane(actor.transform.position-player.transform.position,Vector3.up).magnitude < RecoveryViewerGiftActor.PigSpawnDistance+.5f);
        Check("no-obstruction-colliders",rover.GetComponentsInChildren<Collider>().Length==0&&Array.TrueForAll(pig.GetComponentsInChildren<Collider>(), collider => !collider.enabled));
        Vector3 start=rover.transform.position;
        yield return new WaitForSecondsRealtime(5);
        foreach(var facing in new[]{rover})
        {
            var model=facing.transform.Find("Supplier model");
            Vector3 travel=Vector3.ProjectOnPlane(facing.transform.position-start,Vector3.up).normalized;
            float alignment=model?Vector3.Dot(model.TransformDirection(Vector3.back),travel):-1;
            Check("head-follows-travel-"+facing.Group.Key,alignment>.85f,"dot="+alignment);
        }
        Check("vehicles-move",rover&&Vector3.Distance(start,rover.transform.position)>.2f);
        var roverStraw = rover.GetComponentInChildren<RecoveryDroneSuction>();
        Check("rover-suction", roverStraw && roverStraw.GetComponent<ParticleSystem>().particleCount > 0);
        Check("collection-real",roverGroup.Collected>0&&droneGroup.Collected>0,"rover="+roverGroup.Collected+" drone="+droneGroup.Collected);
        Check("collection-ledger",d.SessionHayCollected-collectedBefore>=roverGroup.Collected+droneGroup.Collected&&d.CrewCash>=cashBefore);
        bool avatarLoaded=views.Portrait(avatarSender)!=views.Portrait(sender);
        File.AppendAllText(report,(avatarLoaded?"PASS":"NOTE")+" HTTPS avatar download "+(avatarLoaded?"decoded texture bound to sender":"external fixture unavailable; fallback retained")+"\n");

        // Native camera render, plus the actual game frame including attribution UI.
        var originalCamera=Camera.main;
        var cam=new GameObject("Viewer gift inspection camera").AddComponent<Camera>();cam.CopyFrom(originalCamera);cam.depth=100;
        originalCamera.tag="Untagged";cam.tag="MainCamera";
        cam.transform.position=rover.transform.position+(rover.transform.position-d.DomeCenterWorld).normalized*12+Vector3.up*5;
        cam.transform.LookAt(rover.transform.position+Vector3.up*1.5f);
        var rt=new RenderTexture(1600,900,24);cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
        var tex=new Texture2D(1600,900,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1600,900),0,0);tex.Apply();
        File.WriteAllBytes(Path.Combine(output,"entities.png"),tex.EncodeToPNG());cam.targetTexture=null;RenderTexture.active=null;Destroy(tex);Destroy(rt);
        yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(Path.Combine(output,"sender-ui.png"));
        yield return new WaitForSecondsRealtime(2);cam.tag="Untagged";originalCamera.tag="MainCamera";Destroy(cam.gameObject);
        // A separate view frames the actual flying drone, rather than only its tag.
        if(drone)
        {
            cam=new GameObject("Drone inspection camera").AddComponent<Camera>();cam.CopyFrom(Camera.main);cam.depth=100;
            originalCamera.tag="Untagged";cam.tag="MainCamera";
            cam.transform.position=drone.transform.position+new Vector3(6,2,-7);cam.transform.LookAt(drone.transform.position+Vector3.down*.5f);
            yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(Path.Combine(output,"drone-ui.png"));
            yield return new WaitForSecondsRealtime(1);cam.tag="Untagged";originalCamera.tag="MainCamera";Destroy(cam.gameObject);
        }
        while(Time.unscaledTime<pigGroup.Until-1)yield return null;
        Check("parade-cleanup", pigGroup.Remaining == 0);
        while(Time.unscaledTime<pigGroup.Until+4)yield return null;
        Check("recovered-after-parade",!player.IsCollapsed);
        Check("expiry-30s-work-after-arrival",views.ActiveActors==0&&views.FinishedEntities==3,"active="+views.ActiveActors+" finished="+views.FinishedEntities);
        Check("work-budget-limits",roverGroup.Collected<=roverGroup.Quota&&droneGroup.Collected<=droneGroup.Quota);
        Check("paid-for-actual-hay",views.TotalCollected==roverGroup.Collected+droneGroup.Collected&&views.TotalPaid>0,
            "hay="+views.TotalCollected+" paid="+views.TotalPaid+" pileDelta="+(before-d.RemainingPileHay));
        for(int i=0;i<6;i++)gifts.Trigger("PigParade",Payload("Same Viewer","burst-"+i));
        yield return new WaitForSecondsRealtime(1);
        Check("burst-cap-and-queue",views.ActiveActors==12&&views.PendingEntities==2,"active="+views.ActiveActors+" pending="+views.PendingEntities);
        var burst=FindObjectsByType<RecoveryViewerGiftActor>(FindObjectsSortMode.None);
        var first=burst[0].Group;first.Until=Time.unscaledTime;
        yield return new WaitForSecondsRealtime(.5f);
        Check("queued-send-starts-after-space",views.ActiveActors==12&&views.PendingEntities==1);
        views.ClearEntities();yield return null;
        Check("cleanup",views.ActiveActors==0&&views.PendingEntities==0&&FindObjectsByType<RecoveryViewerGiftActor>(FindObjectsSortMode.None).Length==0);
        File.AppendAllText(report,passed?"PASS\n":"FAIL\n");Application.Quit(passed?0:1);
    }

    IEnumerator CheckDroneSuction(RecoveryGiftPanel gifts, HaystackDirector director)
    {
        long pileBefore = director.RemainingPileHay;
        long sessionBefore = director.SessionHayCollected;
        Check("trigger-drone", gifts.Trigger("HayDrone", "{\"viewer_name\":\"Leo\",\"event_id\":\"suction\"}"));
        RecoveryDroneSuction suction = null;
        float deadline = Time.unscaledTime + 10;
        while (!suction && Time.unscaledTime < deadline)
        {
            yield return null;
            suction = FindFirstObjectByType<RecoveryDroneSuction>();
        }
        if (!suction) { Check("spawn-drone", false); yield break; }
        var drone = suction.GetComponentInParent<RecoveryViewerGiftActor>();
        var group = drone.Group;
        var straw = suction.GetComponent<ParticleSystem>();
        Check("quiet-before-harvest", group.Collected == 0 && straw.particleCount == 0,
            "collected=" + group.Collected + " particles=" + straw.particleCount);
        while (Time.unscaledTime < group.Started + 6) yield return null;
        var initialStraw = new ParticleSystem.Particle[straw.main.maxParticles];
        var second = new ParticleSystem.Particle[initialStraw.Length];
        int startCount = straw.GetParticles(initialStraw);
        var distance = new Dictionary<uint, float>();
        for (int i = 0; i < startCount; i++)
            distance[initialStraw[i].randomSeed] = Vector3.Distance(initialStraw[i].position, suction.transform.position);
        yield return new WaitForSecondsRealtime(.14f);
        int endCount = straw.GetParticles(second), closer = 0, tracked = 0, nearIntake = 0, below = 0;
        for (int i = 0; i < endCount; i++)
        {
            float gap = Vector3.Distance(second[i].position, suction.transform.position);
            if (gap < 1.2f) nearIntake++;
            if (second[i].position.y < suction.transform.position.y - 3) below++;
            if (!distance.TryGetValue(second[i].randomSeed, out float previous)) continue;
            tracked++;
            if (gap < previous) closer++;
        }
        Check("dense-suction-from-pile-to-intake", endCount >= 200 && below > 20 && nearIntake > 4,
            "live=" + endCount + " below=" + below + " atIntake=" + nearIntake);
        Check("straw-travels-inwards", tracked > 80 && closer >= tracked * .9f, closer + "/" + tracked);

        var original = Camera.main;
        var cam = new GameObject("Drone suction inspection camera").AddComponent<Camera>();
        cam.CopyFrom(original);
        original.tag = "Untagged";
        cam.tag = "MainCamera";
        cam.depth = 100;
        cam.fieldOfView = 50;
        float bottom = suction.transform.position.y;
        for (int i = 0; i < endCount; i++) bottom = Mathf.Min(bottom, second[i].position.y);
        float streamHeight = Mathf.Max(5, suction.transform.position.y - bottom);
        float framingDistance = Mathf.Max(14, streamHeight * 1.85f);
        for (int i = 0; i < 20; i++)
        {
            Vector3 outward = Vector3.ProjectOnPlane(drone.transform.position - director.DomeCenterWorld, Vector3.up).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, outward);
            Vector3 focus = suction.transform.position + Vector3.down * (streamHeight * .47f);
            cam.transform.position = focus + (outward * .8f + side * .6f) * framingDistance + Vector3.up * 2;
            cam.transform.LookAt(focus);
            yield return new WaitForEndOfFrame();
            var frame = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(output, "suction-" + i.ToString("D2") + ".jpg"), frame.EncodeToJPG(90));
            Destroy(frame);
            yield return new WaitForSecondsRealtime(.065f);
        }
        cam.tag = "Untagged";
        original.tag = "MainCamera";
        Destroy(cam.gameObject);
        while (drone && Time.unscaledTime < group.Until + 2) yield return null;
        Check("drone-collected-and-paid", group.Collected > 0 && group.Collected <= group.Quota &&
            group.Paid > 0 && director.SessionHayCollected - sessionBefore == group.Collected &&
            pileBefore - director.RemainingPileHay >= group.Collected,
            "hay=" + group.Collected + " paid=" + group.Paid + " quota=" + group.Quota);
        Check("suction-cleaned-up", !drone && !suction);
    }

    IEnumerator CheckPileReset(RecoveryGiftPanel gifts, PhysicsPlayerController player, string locale)
    {
        GameLocalization.SetLanguage(locale);
        yield return null;
        var director = HaystackDirector.ActiveLocalDirector;
        var campaign = CampaignProgressService.Instance;
        int seed = campaign.ActiveRunSeed;
        if (!player.TryResolveSafeRespawnPose(out var spawn)) { Check("spawn pose", false); yield break; }
        Vector3 towardSpawn = Vector3.ProjectOnPlane(spawn.position - director.DomeCenterWorld, Vector3.up).normalized;
        Vector3 spot = director.DomeCenterWorld + Vector3.Cross(Vector3.up, towardSpawn) * (director.DomeRadius + 13f);
        if (!player.TryFindClearStandingPositionServer(spot, out var standing)) { Check("test viewpoint", false); yield break; }
        player.ServerCommandTeleport(standing, Quaternion.LookRotation(director.DomeCenterWorld - standing).eulerAngles.y);
        yield return new WaitForSecondsRealtime(.7f);
        Vector3 before = player.transform.position;
        ScreenCapture.CaptureScreenshot(Path.Combine(output, locale + "-weather-before.png"));
        yield return null;
        var sky = RenderSettings.skybox;
        var sun = RenderSettings.sun;
        float clearDaylight = sky ? sky.GetFloat("_Daylight") : 0f;
        float clearSun = sun ? sun.intensity : 0f;
        float darkDaylight = clearDaylight, darkSun = clearSun;
        bool darkThroughReturn = true, capturedOvercast = false;
        string payload = new JObject { ["viewer_name"] = "Maya", ["event_id"] = "reset-" + locale }.ToString();
        Check("real gift accepted " + locale, gifts.Trigger("ResetGameNow", payload) && !gifts.Trigger("ResetGameNow", payload));
        float start = Time.unscaledTime;
        var saw = new HashSet<string>();
        bool stayed = true, controls = true, sawTransition = false, sawComplete = false;
        float changedAfter = -1;
        float revealAt = -1;
        float routeLength = Vector3.Distance(before, spawn.position);
        float peak = before.y, maxBodyStep = 0f, maxEyeStep = 0f, doorOpening = 0f;
        int airborneFrames = 0;
        int ragdollFrames = 0;
        float hipTurn = 0f;
        Quaternion firstHipRotation = Quaternion.identity;
        var ragdoll = player.GetComponent<CrewRagdoll>();
        float firstOrbitYaw = float.NaN, orbitSweep = 0f;
        Vector3 lastBody = before, lastEye = player.ViewCamera.transform.position;
        var trace = new System.Text.StringBuilder("seconds,bodyX,bodyY,bodyZ,eyeX,eyeY,eyeZ\n");
        bool capturedFlight = false;
        bool sustained = true, sawClosing = false, clearedOnFinish = false;
        recordReset = locale == "zh-Hans";
        Coroutine recording = recordReset ? StartCoroutine(RecordResetClip()) : null;
        while (Time.unscaledTime - start < 45f)
        {
            Vector3 bodyPosition = player.transform.position, eye = player.ViewCamera.transform.position;
            trace.AppendLine(FormattableString.Invariant($"{Time.unscaledTime-start:F3},{bodyPosition.x:F3},{bodyPosition.y:F3},{bodyPosition.z:F3},{eye.x:F3},{eye.y:F3},{eye.z:F3}"));
            maxBodyStep = Mathf.Max(maxBodyStep, Vector3.Distance(lastBody, bodyPosition));
            maxEyeStep = Mathf.Max(maxEyeStep, Vector3.Distance(lastEye, eye));
            lastBody = bodyPosition;
            lastEye = eye;
            var cue = FindFirstObjectByType<RecoveryPileResetCue>();
            if (cue)
            {
                var heading = cue.transform.Find("Countdown panel/Reset heading").GetComponent<TMPro.TMP_Text>();
                for (int n = 1; n <= 3; n++)
                {
                    if (heading.text != GameLocalization.Format("Haystack reset in {0}s", n)) continue;
                    var orbit = cue.transform.Find("Reset Pile cinematic camera");
                    if (orbit && Mathf.Abs(Mathf.DeltaAngle(orbit.eulerAngles.x, 60f)) < 1f)
                    {
                        if (float.IsNaN(firstOrbitYaw)) firstOrbitYaw = orbit.eulerAngles.y;
                        orbitSweep = Mathf.Abs(Mathf.DeltaAngle(firstOrbitYaw, orbit.eulerAngles.y));
                    }
                    stayed &= campaign.ActiveRunSeed == seed && Vector3.ProjectOnPlane(player.transform.position - before, Vector3.up).magnitude < 1f;
                    controls &= player.AcceptGameplayInput && !cue.GetComponent<CanvasGroup>().blocksRaycasts;
                    if (saw.Add(heading.text) && n == 2)
                        ScreenCapture.CaptureScreenshot(Path.Combine(output, locale + "-warning.png"));
                    if (n == 1 && !capturedOvercast && cue.Overcast >= .99f)
                    {
                        capturedOvercast = true;
                        darkDaylight = sky ? sky.GetFloat("_Daylight") : 0f;
                        darkSun = sun ? sun.intensity : 0f;
                        ScreenCapture.CaptureScreenshot(Path.Combine(output, locale + "-weather-peak.png"));
                    }
                }
                if (heading.text == (locale == "en" ? "Resetting the pile…" : "草堆重置中…")) sawTransition = true;
                if (heading.text == (locale == "en" ? "Flying back to spawn" : "正在飞回出生点"))
                {
                    darkThroughReturn &= cue.Overcast >= .99f;
                    var gather = GameObject.Find("Reset hay rain");
                    sustained &= gather && gather.GetComponent<RecoveryHayWaterfall>().LiveParticles > 20000;
                    float door = (float)typeof(CampaignVanHub).GetField("returnDoorOpening", Flags).GetValue(CampaignVanHub.Active);
                    if (doorOpening >= .99f && door > 0f && door < .99f) sawClosing = true;
                    peak = Mathf.Max(peak, bodyPosition.y);
                    doorOpening = Mathf.Max(doorOpening, (float)typeof(CampaignVanHub).GetField("returnDoorOpening", Flags).GetValue(CampaignVanHub.Active));
                    if (bodyPosition.y > Mathf.Max(before.y, spawn.position.y) + 2f) airborneFrames++;
                    if (ragdoll && ragdoll.IsRagdolling && ragdoll.HipsBody && !ragdoll.HipsBody.isKinematic)
                    {
                        if (ragdollFrames++ == 0) firstHipRotation = ragdoll.HipsBody.rotation;
                        hipTurn = Mathf.Max(hipTurn, Quaternion.Angle(firstHipRotation, ragdoll.HipsBody.rotation));
                    }
                    if (!capturedFlight && Vector3.Distance(bodyPosition, before) >= routeLength * .45f)
                    {
                        capturedFlight = true;
                        ScreenCapture.CaptureScreenshot(Path.Combine(output, locale + "-flight.png"));
                    }
                }
                if (!sawComplete && heading.text == (locale == "en" ? "Pile reset" : "草堆已重置"))
                {
                    if (revealAt < 0) revealAt = Time.unscaledTime;
                    if (Time.unscaledTime - revealAt >= .65f)
                    {
                        clearedOnFinish = !GameObject.Find("Reset hay rain") && (float)typeof(CampaignVanHub).GetField("returnDoorOpening", Flags).GetValue(CampaignVanHub.Active) == 0f;
                        sawComplete = true;
                        ScreenCapture.CaptureScreenshot(Path.Combine(output, locale + "-return.png"));
                    }
                }
            }
            if (changedAfter < 0 && campaign.ActiveRunSeed != seed) changedAfter = Time.unscaledTime - start;
            if (!cue && sawComplete) break;
            yield return null;
        }
        if (recording != null) { recordReset = false; yield return recording; }
        yield return new WaitForEndOfFrame();
        float restoredDaylight = sky ? sky.GetFloat("_Daylight") : 0f;
        float restoredSun = sun ? sun.intensity : 0f;
        Check(locale + " sky and sunlight stay bright", capturedOvercast && clearDaylight > 0 && Mathf.Abs(darkDaylight - clearDaylight) < .1f && clearSun > 0 && Mathf.Abs(darkSun - clearSun) < .15f,
            $"sky {clearDaylight:F3} -> {darkDaylight:F3}; sun {clearSun:F3} -> {darkSun:F3}");
        Check(locale + " overcast holds through return and clears", capturedFlight && darkThroughReturn && CampaignVanHub.PileResetOvercast == 0f &&
            Mathf.Abs(restoredDaylight - clearDaylight) < .1f && Mathf.Abs(restoredSun - clearSun) < .15f,
            $"restored sky={restoredDaylight:F3} sun={restoredSun:F3}");
        File.WriteAllText(Path.Combine(output, locale + "-path.csv"), trace.ToString());
        float fromSpawn = float.PositiveInfinity;
        if (player.TryResolveSafeRespawnPose(out var destination))
            fromSpawn = Vector3.ProjectOnPlane(player.transform.position - destination.position, Vector3.up).magnitude;
        Check(locale + " dense hay through flight and door closure", sustained && sawClosing && clearedOnFinish);
        Check(locale + " three countdown frames before reset", saw.Count == 3 && stayed, string.Join(", ", saw));
        Check(locale + " 60-degree orbit", orbitSweep > 50f, $"yaw sweep={orbitSweep:F1}");
        Check(locale + " physical player ragdoll during flight", ragdollFrames >= 12 && hipTurn >= 30f && !ragdoll.IsRagdolling,
            $"ragdollFrames={ragdollFrames} hipRotation={hipTurn:F1}");
        Check(locale + " gameplay input during warning", controls && saw.Count > 0);
        Check(locale + " native reset after warning", changedAfter >= 3f && sawTransition, "seconds=" + changedAfter);
        Check(locale + " continuous body and camera travel", capturedFlight && airborneFrames >= 12 && maxBodyStep < routeLength * .09f && maxEyeStep < routeLength * .09f,
            $"route={routeLength:F2}m peak={peak-before.y:F2}m airborneFrames={airborneFrames} maxBodyStep={maxBodyStep:F2}m maxEyeStep={maxEyeStep:F2}m");
        Check(locale + " opened van doors during approach", doorOpening >= .99f);
        Check(locale + " returned from field to spawn", Vector3.Distance(before, spawn.position) > 3 && fromSpawn < 2f, "distance=" + fromSpawn);
        Check(locale + " finished and cleared screen", sawComplete && !FindFirstObjectByType<RecoveryPileResetCue>() && player.AcceptGameplayInput);
    }

    IEnumerator RecordResetClip()
    {
        string frames = Path.Combine(output, "frames");
        Directory.CreateDirectory(frames);
        var screen = new RenderTexture(Screen.width, Screen.height, 0);
        var scaled = new RenderTexture(768, 432, 0);
        var frame = new Texture2D(768, 432, TextureFormat.RGB24, false);
        var endOfFrame = new WaitForEndOfFrame();
        var times = new System.Text.StringBuilder();
        int index = 0;
        float next = 0f;
        try
        {
            while (recordReset)
            {
                yield return endOfFrame;
                if (Time.unscaledTime < next) continue;
                next = Time.unscaledTime + .05f;
                var previous = RenderTexture.active;
                ScreenCapture.CaptureScreenshotIntoRenderTexture(screen);
                if (SystemInfo.graphicsUVStartsAtTop)
                    Graphics.Blit(screen, scaled, new Vector2(1, -1), Vector2.up);
                else
                    Graphics.Blit(screen, scaled);
                RenderTexture.active = scaled;
                frame.ReadPixels(new Rect(0, 0, 768, 432), 0, 0, false);
                RenderTexture.active = previous;
                File.WriteAllBytes(Path.Combine(frames, index.ToString("D4") + ".jpg"), frame.EncodeToJPG(83));
                times.AppendLine(Time.unscaledTime.ToString("F4", System.Globalization.CultureInfo.InvariantCulture));
                index++;
            }
        }
        finally
        {
            File.WriteAllText(Path.Combine(frames, "times.txt"), times.ToString());
            Destroy(frame);
            screen.Release(); scaled.Release(); Destroy(screen); Destroy(scaled);
        }
    }

    IEnumerator CheckReturnFromCabin(RecoveryGiftPanel gifts, PhysicsPlayerController player)
    {
        Vector3 start = player.transform.position;
        int seed = CampaignProgressService.Instance.ActiveRunSeed;
        float maxTravel = 0f;
        bool started = false;
        Check("already at spawn gift accepted", gifts.Trigger("ResetGameNow", "{}"));
        float deadline = Time.unscaledTime + 18f;
        while (Time.unscaledTime < deadline)
        {
            maxTravel = Mathf.Max(maxTravel, Vector3.Distance(start, player.transform.position));
            bool visible = FindFirstObjectByType<RecoveryPileResetCue>() != null;
            started |= visible;
            if (started && !visible) break;
            yield return null;
        }
        Check("cabin return stays inside", started && CampaignProgressService.Instance.ActiveRunSeed != seed && maxTravel < 1f, $"travel={maxTravel:F2}m");
        Check("controls and physics restored", player.AcceptGameplayInput && !player.Body.isKinematic && player.Body.useGravity && player.Body.detectCollisions);
    }
}


