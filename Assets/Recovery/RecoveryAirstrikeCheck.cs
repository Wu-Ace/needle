using System.Collections;
using System.IO;
using System.Reflection;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

public sealed class RecoveryAirstrikeCheck : MonoBehaviour
{
    IEnumerator Start()
    {
        string output=Path.GetFullPath(Path.Combine(Application.dataPath,"../../../Evidence/AirstrikeImmediate-20261119"));
        bool cinematic = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-airstrike-cinematic") >= 0;
        if (cinematic) output = Path.Combine(Path.GetDirectoryName(output), "AirstrikeEarlyDrop-20261121");
        bool survival = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-airstrike-survival") >= 0;
        if (survival) output = Path.Combine(Path.GetDirectoryName(output), "AirstrikeSurvival");
        Directory.CreateDirectory(output);
        string report=Path.Combine(output,"state.txt");
        File.WriteAllText(report,"Save="+RecoveryIsolation.PersistentDataPath+"\n");
        float deadline=Time.realtimeSinceStartup+240;
        while((UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Lobby"||!ShaderWarmupGate.IsReady)&&Time.realtimeSinceStartup<deadline)yield return null;
        var network=FindFirstObjectByType<GameNetworkSession>();
        using(var socket=new System.Net.Sockets.UdpClient(0))
            typeof(GameNetworkSession).GetField("directPort",BindingFlags.Instance|BindingFlags.NonPublic)?.SetValue(network,((System.Net.IPEndPoint)socket.Client.LocalEndPoint).Port);
        var gifts=FindFirstObjectByType<RecoveryGiftPanel>();
        if (cinematic)
        {
            var hud = FindFirstObjectByType<ProductionCanvasHud>();
            typeof(ProductionCanvasHud).GetMethod("ContinueDefaultCampaign", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(hud, null);
        }
        else gifts.StartCoroutine("StartRun");
        while(!HaystackDirector.ActiveLocalDirector&&Time.realtimeSinceStartup<deadline)yield return null;
        yield return new WaitForSecondsRealtime(25);
        long hayBefore = HaystackDirector.ActiveLocalDirector.PhysicsHay?.TotalPieces ?? HaystackDirector.ActiveLocalDirector.RemainingPileHay;
        var targetVitals = FindFirstObjectByType<PlayerVitals>();
        bool startedAlive = targetVitals && !targetVitals.IsDead;


        if (cinematic)
        {
            var pile = HaystackDirector.ActiveLocalDirector;
            var outsidePlayer = FindFirstObjectByType<PhysicsPlayerController>();
            outsidePlayer.ServerCommandTeleport(pile.DomeCenterWorld + new Vector3(0f, 1f, -pile.DomeRadius - 12f), 0f);
            yield return new WaitForSecondsRealtime(2f);
        }
        int groundContacts = 0, hayContacts = 0;
        BombFindItem.GiftGroundContact += (_, onHay) => { if (onHay) hayContacts++; else groundContacts++; };
        bool accepted=gifts.Trigger("Airstrike");
        yield return new WaitForSecondsRealtime(.25f);
        var plane=FindFirstObjectByType<AirstrikeFlyby>();
        File.AppendAllText(report,"Trigger="+accepted+"\nPlaneAtQuarterSecond="+(plane!=null)+"\nVisible="+(plane&&plane.Visible)+"\nElapsed="+(plane?plane.PresentationElapsed:-999)+"\n");
        if (cinematic)
        {
            float dispatchDeadline = Time.realtimeSinceStartup + 5f;
            while (!plane && Time.realtimeSinceStartup < dispatchDeadline)
            {
                yield return null;
                plane = FindFirstObjectByType<AirstrikeFlyby>();
            }
            var shot = FindFirstObjectByType<AirstrikeGiftCamera>();
            var remote = FindFirstObjectByType<AirstrikeRemoteFindItem>();
            File.AppendAllText(report, $"Dispatch: plane={(plane != null)} shot={(shot != null)} remote={(remote != null)}\n");
            if (!accepted || !plane || !shot || !remote) { Application.Quit(1); yield break; }
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(output, "plane-entry.png"));
            float began = Time.unscaledTime - remote.GiftElapsed;
            File.AppendAllText(report, $"Expected duration={remote.ExpectedDuration:F2}s; configured bombs={AirstrikePolicy.BombCount}\n");
            float until = Time.realtimeSinceStartup + remote.ExpectedDuration + 45f;
            while (shot && shot.ShowingFlyby && remote && remote.GiftElapsed < 4f) yield return null;
            float introEndedAt = remote.GiftElapsed;
            File.AppendAllText(report, $"Intro returned at {introEndedAt:F2}s; beforeDrop={!remote.HasDropped}\n");
            while (remote && !remote.HasDropped && Time.realtimeSinceStartup < until) yield return null;
            if (!remote || !remote.HasDropped || !plane || !shot) { Application.Quit(1); yield break; }
            float firstDrop = remote.GiftElapsed;
            float expectedDrop = remote.ExpectedFirstDrop;
            File.AppendAllText(report, $"Drop started at {firstDrop:F2}s; expected={expectedDrop:F2}s; advance={AirstrikePolicy.GiftApproachAdvance:F2}s\n");
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(output, "first-drop-player-view.png"));
            var player = FindFirstObjectByType<PhysicsPlayerController>();
            var start = player.transform.position;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D));
            yield return new WaitForSecondsRealtime(0.65f);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            InputSystem.RemoveDevice(keyboard);
            var movement = Vector3.ProjectOnPlane(player.transform.position - start, Vector3.up).magnitude;
            bool standingDuringDrop = targetVitals && !targetVitals.IsDowned && !targetVitals.IsDead;
            bool flightContinuing = plane && plane.Visible;
            File.AppendAllText(report, $"First drop: elapsed={remote.GiftElapsed:F2}; movement={movement:F2}; alive={standingDuringDrop}; plane={flightContinuing}\n");
            while (groundContacts == 0 && shot && Time.realtimeSinceStartup < until) yield return null;
            yield return new WaitForSecondsRealtime(0.5f);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(output, "ground-blast.png"));
            int peakBlasts = 0;
            while (shot && Time.realtimeSinceStartup < until)
            {
                int count = System.Array.FindAll(FindObjectsByType<ExplosionFlashPresentation>(FindObjectsSortMode.None),
                    effect => effect.name == "Airstrike fire and smoke").Length;
                if (count > peakBlasts)
                {
                    peakBlasts = count;
                    yield return new WaitForEndOfFrame();
                    ScreenCapture.CaptureScreenshot(Path.Combine(output, "dense-blasts.png"));
                }
                yield return new WaitForSecondsRealtime(0.25f);
            }
            File.AppendAllText(report, $"Peak concurrent 3D blasts={peakBlasts}\n");
            while (remote && remote.VariantStage == 1 && Time.realtimeSinceStartup < until) yield return null;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(output, "clear-weather.png"));
            long hayAfter = HaystackDirector.ActiveLocalDirector.PhysicsHay?.TotalPieces ?? HaystackDirector.ActiveLocalDirector.RemainingPileHay;
            bool complete = firstDrop >= expectedDrop - 0.05f && firstDrop <= expectedDrop + 0.50f && peakBlasts >= 7 && introEndedAt >= 2f && introEndedAt < 2.35f && startedAlive && standingDuringDrop && flightContinuing && movement > 0.1f
                && groundContacts > 0 && groundContacts + hayContacts == AirstrikePolicy.BombCount && hayAfter == hayBefore && !shot && (!plane || !plane.Visible) && (!remote || remote.VariantStage == 2);
            File.AppendAllText(report, $"Weather cleared={!shot}; elapsed={Time.unscaledTime-began:F2}s; grass={hayBefore}->{hayAfter}; ground={groundContacts}; pile={hayContacts}; completed={complete}\n");
            var pile = HaystackDirector.ActiveLocalDirector;
            targetVitals.ResetServer();
            var standing = pile.DomeCenterWorld + Vector3.back * (pile.DomeRadius + 18f) + Vector3.up;
            player.ServerCommandTeleport(standing, 0f);
            yield return new WaitForSecondsRealtime(1f);
            standing = player.transform.position;
            var bomb = BuriedFindRuntimeCoordinator.SpawnPurchasedExplosiveServer(pile, BuriedFindType.Bomb,
                new Pose(standing + Vector3.right * 11f + Vector3.up * 32f, Quaternion.identity), out _) as BombFindItem;
            bool beganStanding = !targetVitals.IsDowned && !targetVitals.IsDead;
            if (bomb) bomb.BeginAirstrikeDropServer(player.OwnerClientId, true);
            float blastDeadline = Time.realtimeSinceStartup + 6f;
            while (bomb && bomb.IsSpawned && Time.realtimeSinceStartup < blastDeadline) yield return null;
            bool knockedOut = targetVitals.IsDowned || targetVitals.IsDead;
            File.AppendAllText(report, $"Offset hit 11m: standing={beganStanding}; knockedOut={knockedOut}\n");
            complete &= beganStanding && knockedOut;
            File.AppendAllText(report, $"Final={complete}\n");
			            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit(complete ? 0 : 1);
            yield break;
        }

        if (survival)
        {
            var remote = FindFirstObjectByType<AirstrikeRemoteFindItem>();
            var vitals = FindFirstObjectByType<PlayerVitals>();
            if (!remote || !vitals || !plane) { Application.Quit(1); yield break; }
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            vitals.KillInstantlyServer();
            bool down = vitals.IsDowned;
            yield return new WaitForSecondsRealtime(1);
            typeof(PlayerVitals).GetMethod("DieServer", flags).Invoke(vitals, null);
            bool dead = vitals.IsDead;
            var seen = new System.Collections.Generic.HashSet<ulong>();
            while (remote && remote.VariantStage == 1 && Time.realtimeSinceStartup < deadline)
            {
                foreach (var bomb in FindObjectsByType<BombFindItem>(FindObjectsSortMode.None))
                    if (bomb.IsSpawned && bomb.IsAirstrikeBomb) seen.Add(bomb.NetworkObjectId);
                yield return null;
            }
            bool ok = accepted && down && dead && remote && remote.VariantStage == 2 && seen.Count == AirstrikePolicy.BombCount;
            File.AppendAllText(report, $"Down={down} Dead={dead} Bombs={seen.Count}/{AirstrikePolicy.BombCount} Completed={ok}\n");
            Application.Quit(ok ? 0 : 1);
            yield break;
        }
        yield return new WaitForSecondsRealtime(1);
        if(plane&&Camera.main)
        {
            // Dedicated inspection camera; this is not evidence of the player's natural framing.
            var camera=new GameObject("Airstrike inspection camera").AddComponent<Camera>();
            camera.CopyFrom(Camera.main);camera.depth=100;
            camera.transform.position=plane.transform.position+new Vector3(40,15,40);
            camera.transform.LookAt(plane.transform);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(output,"plane.png"));
            yield return new WaitForSecondsRealtime(1);
            Destroy(camera.gameObject);
        }
        if(plane)plane.Release(FindFirstObjectByType<AirstrikeRemoteFindItem>(),true);
        yield return new WaitForSecondsRealtime(2);
        File.AppendAllText(report,"Finished=true\n");
        Application.Quit();
    }
}
