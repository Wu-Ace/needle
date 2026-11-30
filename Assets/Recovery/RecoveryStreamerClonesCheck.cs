using System.Collections;
using System.IO;
using System.Reflection;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;



internal sealed class RecoveryStreamerClonesCheck : MonoBehaviour
{
    private IEnumerator Start()
    {
        bool copiedSave = RecoveryIsolation.PersistentDataPath.EndsWith("StreamerClonesSaveCopy");
        if (!copiedSave && !RecoveryIsolation.PersistentDataPath.EndsWith("StreamerClonesTest"))
            yield break;
        string output = Path.GetFullPath(Path.Combine(Application.dataPath, copiedSave ? "../../../../Evidence/StreamerClonesPrewarmFinal-20261122" : "../../../../Evidence/StreamerClonesFrontSpray-20261121"));
        Directory.CreateDirectory(output);
        float deadline = Time.realtimeSinceStartup + 120f;
        ProductionCanvasHud hud = null;
        while (Time.realtimeSinceStartup < deadline)
        {
            hud = FindFirstObjectByType<ProductionCanvasHud>();
            if (hud && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Lobby" && ShaderWarmupGate.IsReady)
                break;
            yield return null;
        }
        if (!hud || Time.realtimeSinceStartup >= deadline)
        {
            Application.Quit(1);
            yield break;
        }
        yield return new WaitForSecondsRealtime(2f);
        var network = FindFirstObjectByType<GameNetworkSession>();
        using (var socket = new System.Net.Sockets.UdpClient(0))
        {
            int port = ((System.Net.IPEndPoint)socket.Client.LocalEndPoint).Port;
            typeof(GameNetworkSession).GetField("directPort", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(network, port);
        }
        typeof(ProductionCanvasHud).GetMethod(copiedSave ? "ContinueDefaultCampaign" : "StartDefaultCampaignConfirmed", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(hud, null);
        while ((!HaystackDirector.ActiveLocalDirector || !FindFirstObjectByType<PhysicsPlayerController>()) && Time.realtimeSinceStartup < deadline)
            yield return null;
        yield return new WaitForSecondsRealtime(8f);
        var pile = HaystackDirector.ActiveLocalDirector;
        var player = FindFirstObjectByType<PhysicsPlayerController>();
        if (!player || !player.ViewCamera || !pile || pile.PhysicsHay == null)
        {
            Application.Quit(1);
            yield break;
        }

        if (!copiedSave)
        {
            var model = System.Array.Find(player.GetComponentsInChildren<SkinnedMeshRenderer>(true),
                renderer => renderer.sharedMesh && renderer.sharedMesh.name.StartsWith("Original replacement streamer"));
            if (!model || !model.sharedMesh || model.sharedMesh.vertexCount == 0)
            {
                Application.Quit(1);
                yield break;
            }
        }

        player.ServerCommandTeleport(pile.DomeCenterWorld + new Vector3(0f, 1f, -pile.DomeRadius - 22f), 0f);
        yield return new WaitForSecondsRealtime(3f);
        var panel = FindFirstObjectByType<RecoveryGiftPanel>();
        long before = pile.PhysicsHay.TotalPieces;
        long startingCash = pile.CrewCash;
        bool accepted = true;
        var counts = new int[4];
        int flyingStraw = 0;
        int dustDuringRun = 0;
        int dustAfterArrival = -1;
        bool noSalesDuringRun = false;
        float prepareDeadline = Time.realtimeSinceStartup + 30f;
        while (Time.realtimeSinceStartup < prepareDeadline &&
            !(player.GetComponent<RecoveryStreamerClones>() is { RosterReady: true }))
            yield return null;
        float firstTrigger = Time.realtimeSinceStartup;
        float firstSpawnDelay = -1f;
        for (int i = 0; i < counts.Length; i++)
        {
            string sender = i < 2 ? "Alex" : "Taylor";
            accepted &= panel.Trigger(RecoveryStreamerClones.GiftName,
                "{\"viewer_name\":\"" + sender + "\",\"event_id\":\"clone-test-" + i + "\"}");
            if (i == 0)
            {
                float spawnDeadline = Time.realtimeSinceStartup + 30f;
                var firstSquad = player.GetComponent<RecoveryStreamerClones>();
                while ((!firstSquad || firstSquad.ActiveCount == 0) && Time.realtimeSinceStartup < spawnDeadline)
                {
                    yield return null;
                    firstSquad = player.GetComponent<RecoveryStreamerClones>();
                }
                firstSpawnDelay = Time.realtimeSinceStartup - firstTrigger;
                firstTrigger = Time.realtimeSinceStartup;
                yield return new WaitForSecondsRealtime(.75f);
                var running = player.GetComponent<RecoveryStreamerClones>();

                noSalesDuringRun = running && running.ActiveCount == 50 && running.HandContacts == 0 && running.TotalPaid == 0;
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(output, "running.png"));
                var runner = player.GetComponent<RecoveryStreamerClones>()?.WorkerRoot?.Find("Streamer clone");
                Camera approachCamera = null;
                if (runner)
                {
                    approachCamera = new GameObject("Run verification").AddComponent<Camera>();
                    approachCamera.CopyFrom(player.ViewCamera);
                    approachCamera.depth = player.ViewCamera.depth + 1;
                }
                for (int sample = 0; sample < 6; sample++)
                {
                    yield return new WaitForSecondsRealtime(.15f);
                    if (running) dustDuringRun = Mathf.Max(dustDuringRun, running.FootDustCount);
                    if (approachCamera)
                    {
                        approachCamera.transform.position = runner.position + runner.right * 2.6f -
                            runner.forward * .65f + Vector3.up * 1.1f;
                        approachCamera.transform.LookAt(runner.position + Vector3.up * .73f);
                        yield return new WaitForEndOfFrame();
                        ScreenCapture.CaptureScreenshot(Path.Combine(output, $"run-side-{sample}.png"));
                    }
                }
                if (approachCamera) Destroy(approachCamera.gameObject);
                yield return new WaitForSecondsRealtime(1.8f);
            }
            else
            {
                yield return new WaitForSecondsRealtime(.85f);
            }
            var clones = player.GetComponent<RecoveryStreamerClones>();
            counts[i] = clones ? clones.ActiveCount : 0;
            if (i == 0 && clones)
            {
                dustAfterArrival = clones.FootDustCount;
                flyingStraw = clones.FlyingStrawCount;
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(output, "wide.png"));
                var subject = player.GetComponent<RecoveryStreamerClones>()?.WorkerRoot?.Find("Streamer clone");
                if (subject)
                {
                    var close = new GameObject("Slot 6 close-up").AddComponent<Camera>();
                    close.CopyFrom(player.ViewCamera);
                    close.depth = player.ViewCamera.depth + 1;
                    close.transform.position = subject.position - subject.forward * 17f + Vector3.up * 1.3f;
                    close.transform.LookAt(pile.DomeCenterWorld + Vector3.up * (pile.DomeRadius * .30f));
                    yield return new WaitForEndOfFrame();
                    ScreenCapture.CaptureScreenshot(Path.Combine(output, "front.png"));
                    for (int frame = 0; frame < 4; frame++)
                    {
                        close.transform.position = subject.position - subject.forward * 1.65f +
                            subject.right * (frame < 2 ? .5f : 1.35f) + Vector3.up * 1.05f;
                        close.transform.LookAt(subject.position + Vector3.up * .80f);
                        yield return new WaitForEndOfFrame();
                        ScreenCapture.CaptureScreenshot(Path.Combine(output, $"slot6-{frame}.png"));
                        yield return new WaitForSecondsRealtime(.11f);
                    }
                    Destroy(close.gameObject);
                }
            }
        }
        long after = pile.PhysicsHay.TotalPieces;
        ScreenCapture.CaptureScreenshot(Path.Combine(output, "squads.png"));
        float expirySample = firstTrigger + 11f;
        var worker = player.GetComponent<RecoveryStreamerClones>()?.WorkerRoot?.Find("Streamer clone");
        if (worker)
        {
            var camera = new GameObject("Close-up verification").AddComponent<Camera>();
            camera.CopyFrom(player.ViewCamera);
            camera.depth = player.ViewCamera.depth + 1;
            camera.transform.position = worker.position - worker.forward * .65f + worker.right * 1.7f + Vector3.up * 1.20f;
            camera.transform.LookAt(worker.position + Vector3.up * .75f);
            for (int frame = 0; frame < 8; frame++)
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(output, $"hand-{frame}.png"));
                yield return new WaitForSecondsRealtime(.16f);
            }
            Destroy(camera.gameObject);
        }
        while (Time.realtimeSinceStartup < expirySample) yield return null;
        var effect = player.GetComponent<RecoveryStreamerClones>();
        int afterFirst = effect ? effect.ActiveCount : 0;
        yield return new WaitForSecondsRealtime(10f);
        int afterAll = effect ? effect.ActiveCount : 0;
        long cashDelta = pile.CrewCash - startingCash;
        var variants = new System.Collections.Generic.HashSet<string>();
        foreach (var renderer in player.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (renderer.sharedMesh && renderer.sharedMesh.name.EndsWith(" clone")) variants.Add(renderer.sharedMesh.name);
        bool pass = firstSpawnDelay >= 0f && firstSpawnDelay < 1f && variants.Count == 8 && dustDuringRun > 0 && dustAfterArrival == 0 && effect && cashDelta > 0 && cashDelta == effect.TotalPaid && noSalesDuringRun && accepted && counts[0] == 50 && counts[1] == 100 &&
            counts[2] == 150 && counts[3] == 200 && after < before &&
            afterFirst == 150 && afterAll == 0 && effect.HandContacts > 0 && flyingStraw > 0;
        File.WriteAllText(Path.Combine(output, "runtime.txt"),
            $"MVID={GetType().Assembly.ManifestModule.ModuleVersionId}\n" +
            $"First spawn delay={firstSpawnDelay:F3}s\nVariants={variants.Count}\nAccepted={accepted}\nActive={string.Join(",", counts)}\nHay={before}->{after}\n" +
            $"After first expiry={afterFirst}\nAfter all expiries={afterAll}\nHand contacts={effect.HandContacts}\nFirst squad flying straw={flyingStraw}\nDust during run={dustDuringRun}\nDust after arrival={dustAfterArrival}\nDuration={RecoveryStreamerClones.Duration}s\nNo sales during approach={noSalesDuringRun}\nCash delta={cashDelta}\nClone sales={effect.TotalPaid}\nPass={pass}\n");
        Application.Quit(pass ? 0 : 1);
    }
}
