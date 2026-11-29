using System.Collections;
using System.IO;
using System.Reflection;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class RecoveryStrawAscensionCheck : MonoBehaviour
{
    IEnumerator Start()
    {
        string save = RecoveryIsolation.PersistentDataPath;
        if (Path.GetFileName(save) != "StrawAscensionTest") { Application.Quit(2); yield break; }
        string output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../Evidence/StrawAscension-Unity/FixedClear"));
        Directory.CreateDirectory(output);
        string report = Path.Combine(output, "runtime.txt");
        File.WriteAllText(report, "Assembly " + GetType().Assembly.ManifestModule.ModuleVersionId + "\nSave " + save + "\n");
        float deadline = Time.realtimeSinceStartup + 180;
        while ((SceneManager.GetActiveScene().name != "Lobby" || !ShaderWarmupGate.IsReady)
            && Time.realtimeSinceStartup < deadline) yield return null;
        var network = FindFirstObjectByType<GameNetworkSession>();
        if (!network) { File.AppendAllText(report, "FAIL lobby\n"); Application.Quit(1); yield break; }
        using (var socket = new System.Net.Sockets.UdpClient(0))
            typeof(GameNetworkSession).GetField("directPort", BindingFlags.Instance|BindingFlags.NonPublic)
                .SetValue(network, ((System.Net.IPEndPoint)socket.Client.LocalEndPoint).Port);
        var gifts = GetComponent<RecoveryGiftPanel>();
        gifts.StartCoroutine("StartRun");
        while ((!HaystackDirector.ActiveLocalDirector || !Camera.main) && Time.realtimeSinceStartup < deadline) yield return null;
        var view = FindFirstObjectByType<ProductionCanvasView>();
        while (view && view.LoadingCoverAlpha > .001f && Time.realtimeSinceStartup < deadline) yield return null;
        var pile = HaystackDirector.ActiveLocalDirector;
        var player = FindFirstObjectByType<PhysicsPlayerController>();
        if (pile && player)
        {
            yield return new WaitForSecondsRealtime(2f);
            Vector3 standing = pile.DomeCenterWorld + Vector3.back * (pile.DomeRadius * 2.3f);
            foreach (var terrain in Terrain.activeTerrains)
            {
                var relative = standing - terrain.transform.position;
                if (relative.x >= 0 && relative.z >= 0 && relative.x <= terrain.terrainData.size.x && relative.z <= terrain.terrainData.size.z)
                    standing.y = terrain.SampleHeight(standing) + terrain.transform.position.y + 1.5f;
            }
            Vector3 focus = pile.DomeCenterWorld + Vector3.up * (pile.DomeHeight*.37f + pile.DomeRadius*.61f);
            var rotation = Quaternion.LookRotation(focus - standing - Vector3.up * 1.5f);
            player.ServerCommandTeleport(standing, rotation.eulerAngles.y);
            const BindingFlags flags = BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
            float pitch = Mathf.DeltaAngle(0,rotation.eulerAngles.x);
            typeof(PhysicsPlayerController).GetProperty("OwnerPitch",flags).SetValue(player,pitch);
            typeof(PhysicsPlayerController).GetField("ownerTargetPitch",flags).SetValue(player,pitch);
            yield return new WaitForSecondsRealtime(.8f);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(output, "before.png"));
        }
        var effect = GetComponent<RecoveryStrawAscension>();
        long originalHay = pile ? pile.RemainingPileHay : 0;
        string key = "https://example.invalid/ascension-reference.png";
        var views = GetComponent<RecoveryViewerGifts>();
        var cached = (System.Collections.Generic.Dictionary<string,Texture2D>)typeof(RecoveryViewerGifts)
            .GetField("portraits",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(views);
        var asset = new Texture2D(2,2,TextureFormat.RGBA32,false);
        bool reference = ImageConversion.LoadImage(asset,File.ReadAllBytes(Path.Combine(output,"../V12/reference.png")));
        if (reference) cached.Add(key,asset); else Destroy(asset);
        string payload = "{\"viewer_name\":\"HAY KING\",\"event_id\":\"cinematic-1\",\"avatar_url\":\"" + key + "\"}";
        bool accepted = gifts.Trigger(RecoveryStrawAscension.GiftName, payload);
        bool duplicate = gifts.Trigger(RecoveryStrawAscension.GiftName, payload);
        var camera = Camera.main;
        deadline = Time.realtimeSinceStartup + 35;
        while (!effect.Playing && Time.realtimeSinceStartup < deadline && accepted) yield return null;
        float[] shots = { .68f, 2.98f, 3.55f, 5.79f };
        int captured = 0;
        bool restored = true;
        var system = effect.GetComponentInChildren<ParticleSystem>();
        int peak = 0;
        int held = 0;
        bool intactWhileVisible = true;
        long previousHay = originalHay;
        int decreasesWhileVisible = 0;
        int decreasesDuringHold = 0;
        int liftPeak = 0;
        int liftHoldPeak = 0;
        int tailLift = int.MaxValue;
        bool impactObserved = false, sweepObserved = false;
        float holdAt = -1;
        bool heldLit = false;
        bool heldOvercast = false;
        bool starless = false;
        while (effect.Playing && Time.realtimeSinceStartup < deadline)
        {
            yield return new WaitForEndOfFrame();
            if (!camera || Camera.main != camera) restored = false;
            peak = Mathf.Max(peak, system ? system.particleCount : 0);
            impactObserved |= effect.ImpactPlayed;
            sweepObserved |= effect.SweepActive;
            liftPeak = Mathf.Max(liftPeak,effect.VisibleLiftBundles);
            if (effect.Playing && pile)
            {
                long current = pile.RemainingPileHay;
                if (effect.Elapsed < 2.66f) intactWhileVisible &= current == originalHay;
                if (current < previousHay)
                {
                    decreasesWhileVisible++;
                    if (effect.Holding) decreasesDuringHold++;
                }
                previousHay = current;
            }
            if (effect.Holding)
            {
                liftHoldPeak = Mathf.Max(liftHoldPeak,effect.VisibleLiftBundles);
                if (holdAt < 0) holdAt = Time.unscaledTime;
                if (Time.unscaledTime - holdAt >= 4.15f)
                    tailLift = Mathf.Min(tailLift,effect.VisibleLiftBundles);
                held = Mathf.Max(held,system ? system.particleCount : 0);
                foreach (var light in effect.GetComponentsInChildren<Light>())
                    heldLit |= light.enabled && light.intensity>0;
                heldOvercast |= RecoveryStrawAscension.SkyDaylight <= .13f;
                var sky = RenderSettings.skybox;
                starless |= sky && sky.HasProperty("_StarVisibility") && sky.GetFloat("_StarVisibility") == 0f;
                if (captured == shots.Length && Time.unscaledTime - holdAt >= 3f)
                    ScreenCapture.CaptureScreenshot(Path.Combine(output, "shot-"+(++captured)+".png"));
            }
            if (captured >= shots.Length || effect.Elapsed < shots[captured]) continue;
            ScreenCapture.CaptureScreenshot(Path.Combine(output, "shot-"+(++captured)+".png"));
        }
        float hold = holdAt < 0 ? 0 : Time.unscaledTime - holdAt;
        yield return new WaitForSecondsRealtime(.7f);
        float dawn = RecoveryStrawAscension.SkyDaylight;
        yield return new WaitForSecondsRealtime(1.1f);
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(Path.Combine(output, "after.png"));
        bool clean = !effect.Playing && system && system.particleCount == 0 && RecoveryStrawAscension.SkyDaylight == 1f;
        foreach (var light in effect.GetComponentsInChildren<Light>()) clean &= !light.enabled;
        long afterHay = pile ? pile.RemainingPileHay : 0;
        long[] remaining = { originalHay, afterHay, -1, -1 };
        bool repeatsCompleted = true;
        for (int send = 2; send <= 3; send++)
        {
            bool triggered = gifts.Trigger(RecoveryStrawAscension.GiftName, payload.Replace("cinematic-1", "cinematic-" + send));
            float repeatDeadline = Time.realtimeSinceStartup + 60;
            while (triggered && !effect.Playing && Time.realtimeSinceStartup < repeatDeadline) yield return null;
            bool started = effect.Playing;
            bool capturedRepeat = false;
            while (effect.Playing && Time.realtimeSinceStartup < repeatDeadline)
            {
                if (effect.Holding && !capturedRepeat)
                {
                    ScreenCapture.CaptureScreenshot(Path.Combine(output, "hold-send-" + send + ".png"));
                    capturedRepeat = true;
                }
                yield return null;
            }
            repeatsCompleted &= triggered && started && !effect.Playing;
            remaining[send] = pile ? pile.RemainingPileHay : -1;
        }
        long firstClear = remaining[0] - remaining[1];
        long secondClear = remaining[1] - remaining[2];
        long thirdClear = remaining[2] - remaining[3];
        bool consistentClear = firstClear > 0 && System.Math.Abs(secondClear - firstClear) <= firstClear / 100;
        bool clearedRemainder = remaining[2] > 0 && remaining[2] < secondClear && remaining[3] == 0;
        bool pass = accepted && !duplicate && captured == shots.Length+1 && clean && restored
            && peak >= 12000 && held >= 9900 && hold >= 4.9f && intactWhileVisible && afterHay < originalHay
            && liftPeak >= 2650 && liftHoldPeak >= 2650 && tailLift < liftHoldPeak / 3
            && impactObserved && sweepObserved
            && decreasesWhileVisible >= 4 && decreasesDuringHold >= 2
            && heldLit && heldOvercast && starless && dawn > .12f && dawn < 1f && reference
            && repeatsCompleted && consistentClear && clearedRemainder;
        File.AppendAllText(report, $"starlessHold={starless}\n");
        File.AppendAllText(report, $"impactTriggered={impactObserved} worldSweep={sweepObserved}\n");
        File.AppendAllText(report, $"liftPeak={liftPeak} liftHoldPeak={liftHoldPeak} tailLift={tailLift}\n");
        File.AppendAllText(report, $"decreasesWhileVisible={decreasesWhileVisible} decreasesDuringHold={decreasesDuringHold}\n");
        File.AppendAllText(report, $"dawnIntermediate={dawn:F3}\n");
        File.AppendAllText(report, $"accepted={accepted} duplicate={duplicate} captured={captured} clean={clean} mainCameraRetained={restored} peak={peak} held={held} hold={hold:F2}s intactWhileVisible={intactWhileVisible} hay={string.Join("->", remaining)} heldLit={heldLit} heldOvercast={heldOvercast} reference={reference} physics={pile && pile.UsesPhysicsPile}\n");
        File.AppendAllText(report, $"removed={firstClear}/{secondClear}/{thirdClear} repeatsCompleted={repeatsCompleted} consistentClear={consistentClear} clearedRemainder={clearedRemainder}\n{(pass?"PASS":"FAIL")}\n");
        yield return new WaitForSecondsRealtime(.6f);
        Application.Quit(pass?0:1);
    }
}
