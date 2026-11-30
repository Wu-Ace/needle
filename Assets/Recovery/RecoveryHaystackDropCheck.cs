using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

public sealed class RecoveryHaystackDropCheck : MonoBehaviour
{
    IEnumerator Start()
    {
        if (!RecoveryIsolation.PersistentDataPath.EndsWith("HaystackDropTest")) yield break;
        string output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../Evidence/HaystackDropWinter-20261122"));
        Directory.CreateDirectory(output);
        float deadline = Time.realtimeSinceStartup + 150;
        ProductionCanvasHud hud = null;
        while (Time.realtimeSinceStartup < deadline)
        {
            hud = FindFirstObjectByType<ProductionCanvasHud>();
            if (hud && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Lobby" && ShaderWarmupGate.IsReady) break;
            yield return null;
        }
        if (!hud) { Application.Quit(1); yield break; }
        yield return new WaitForSecondsRealtime(2);
        typeof(ProductionCanvasHud).GetMethod("StartDefaultCampaignConfirmed", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(hud, null);
        while ((!HaystackDirector.ActiveLocalDirector || !FindFirstObjectByType<PhysicsPlayerController>()) && Time.realtimeSinceStartup < deadline) yield return null;
        yield return new WaitForSecondsRealtime(8);
        var player = FindFirstObjectByType<PhysicsPlayerController>();
        if (!player || !player.ViewCamera) { Application.Quit(1); yield break; }

        var pile = HaystackDirector.ActiveLocalDirector;
        Vector3 position = pile.DomeCenterWorld + Vector3.back * (pile.DomeRadius * 1.8f + 12f);
        foreach (var terrain in Terrain.activeTerrains)
        {
            Vector3 relative = position - terrain.transform.position;
            if (relative.x >= 0 && relative.z >= 0 && relative.x <= terrain.terrainData.size.x && relative.z <= terrain.terrainData.size.z)
                position.y = terrain.SampleHeight(position) + terrain.transform.position.y + 1.5f;
        }
        player.ServerCommandTeleport(position, 0f);
        yield return new WaitForSecondsRealtime(3);
        var pickupsBefore = FindObjectsByType<HayPiecePickup>(FindObjectsSortMode.None).ToHashSet();
        var keyboard = InputSystem.AddDevice<Keyboard>();
        keyboard.MakeCurrent();
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.EnableDevice(keyboard);
        var hudView = FindFirstObjectByType<ProductionCanvasView>();
        while (hudView && hudView.LoadingCoverAlpha > .001f && Time.realtimeSinceStartup < deadline) yield return null;
        player.SetMenuInputMode(false);
        player.SetTransitionInputMode(false);
        Cursor.lockState = CursorLockMode.Locked;
        var body = player.GetComponent<Rigidbody>();
        float baseline = 0f;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
        float jumpUntil = Time.time + .5f;
        while (Time.time < jumpUntil)
        {
            baseline = Mathf.Max(baseline, body.linearVelocity.y);
            yield return null;
        }
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return new WaitForSeconds(1f);
        var gifts = FindFirstObjectByType<RecoveryGiftPanel>();
        bool queued = gifts && gifts.Trigger("HaystackDrop");
        var drop = FindFirstObjectByType<RecoveryHaystackDrop>();
        for (int frame = 0; queued && !drop && frame < 30; frame++)
        {
            yield return null;
            drop = FindFirstObjectByType<RecoveryHaystackDrop>();
        }
        if (!drop)
        {
            File.WriteAllText(Path.Combine(output, "runtime.txt"), "FAIL gift queue route, focused=" + Application.isFocused);
            Application.Quit(1);
            yield break;
        }
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D));
        yield return new WaitForEndOfFrame();
        yield return new WaitForSeconds(.22f);
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(Path.Combine(output, "descent.png"));
        while (drop && drop.ImpactAge < 0) yield return null;
        int depositedHay = drop ? drop.DepositedHay : 0;
        Vector3 start = player.transform.position;
        bool input = player.AcceptGameplayInput;
        float impactJump = 0f;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D, Key.Space));
        float lastImpactAge = 0;
        bool captured = false;
        while (drop && drop.ImpactAge < RecoveryHaystackDrop.ImpactSeconds)
        {
            yield return new WaitForEndOfFrame();
            if (!drop || drop.ImpactAge >= RecoveryHaystackDrop.ImpactSeconds) break;
            input &= player.AcceptGameplayInput;
            impactJump = Mathf.Max(impactJump, body.linearVelocity.y);
            lastImpactAge = drop.ImpactAge;
            if (!captured && lastImpactAge >= .07f)
            {
                ScreenCapture.CaptureScreenshot(Path.Combine(output, "impact.png"));
                captured = true;
            }
            yield return null;
        }
        float strafe = Vector3.ProjectOnPlane(player.transform.position - start, Vector3.up).magnitude;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(Path.Combine(output, "clear.png"));
        var newPickups = FindObjectsByType<HayPiecePickup>(FindObjectsSortMode.None)
            .Where(pickup => !pickupsBefore.Contains(pickup)).ToArray();
        bool groundPileCreated = depositedHay == 480 && newPickups.Length == 1 && newPickups[0].IsFallenChunk;
        if (groundPileCreated)
        {
            var view = player.ViewCamera;
            var proof = new GameObject("Ground pile verification camera").AddComponent<Camera>();
            proof.CopyFrom(view);
            Vector3 center = newPickups[0].transform.position;
            proof.transform.position = center + new Vector3(1.8f, 1.4f, -2.4f);
            proof.transform.LookAt(center);
            view.enabled = false;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(output, "ground-pile.png"));
            yield return null;
            view.enabled = true;
            Destroy(proof.gameObject);
        }
        while (drop) yield return null;
        bool passed = captured && input && strafe > .2f && groundPileCreated && baseline > 1f && Mathf.Abs(impactJump - baseline) < .75f;
        File.WriteAllText(Path.Combine(output, "runtime.txt"), $"MVID={GetType().Assembly.ManifestModule.ModuleVersionId}\nGiftQueue=True\nInput={input}\nStrafe={strafe:F3}m\nLastImpactFrame={lastImpactAge:F3}s\nNormalJumpVelocity={baseline:F3}\nImpactJumpVelocity={impactJump:F3}\nGroundPileCreated={groundPileCreated}\nPickupDelta={newPickups.Length}\nDeposited={depositedHay}\nCleanedUp={!drop}\nPass={passed}\n");
        yield return new WaitForSecondsRealtime(1);
        Application.Quit(passed ? 0 : 1);
    }
}
