using System.Collections;
using System.IO;
using System.Reflection;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

// Explicitly requested preview in the player's normal continued campaign.
public sealed class RecoveryEngravingSessionPreview : MonoBehaviour
{
    IEnumerator Start()
    {
        float deadline = Time.realtimeSinceStartup + 180;
        ProductionCanvasHud hud = null;
        while (Time.realtimeSinceStartup < deadline)
        {
            hud = FindFirstObjectByType<ProductionCanvasHud>();
            if (hud && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Lobby" && ShaderWarmupGate.IsReady) break;
            yield return null;
        }
        if (!hud) yield break;
        yield return new WaitForSecondsRealtime(3);
        typeof(ProductionCanvasHud).GetMethod("ContinueDefaultCampaign", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(hud, null);
        while (!HaystackDirector.ActiveLocalDirector && Time.realtimeSinceStartup < deadline) yield return null;
        yield return new WaitForSecondsRealtime(12);
        var pile = HaystackDirector.ActiveLocalDirector;
        if (!pile) yield break;
        var player = FindFirstObjectByType<PhysicsPlayerController>();
        if (!player) yield break;
        var view = player.ViewCamera;
        Vector3 front = Vector3.ProjectOnPlane(view.transform.position - pile.DomeCenterWorld, Vector3.up).normalized;
        if (front.sqrMagnitude < .01f) front = Vector3.back;
        Vector3 target = pile.DomeCenterWorld + Vector3.up * pile.DomeHeight * .55f;
        if (pile.UsesPhysicsPile) target.y = Mathf.Lerp(pile.DomeCenterWorld.y, pile.PhysicsHay.SurfaceHeight(pile.DomeCenterWorld), .55f);
        Vector3 viewingPosition = pile.DomeCenterWorld + front * (pile.DomeRadius * 1.8f + 12);
        foreach (var terrain in Terrain.activeTerrains)
        {
            Vector3 relative = viewingPosition - terrain.transform.position;
            if (relative.x >= 0 && relative.z >= 0 && relative.x <= terrain.terrainData.size.x && relative.z <= terrain.terrainData.size.z)
                viewingPosition.y = terrain.SampleHeight(viewingPosition) + terrain.transform.position.y + 1.5f;
        }
        var look = Quaternion.LookRotation(target - viewingPosition - Vector3.up * 1.5f);
        player.ServerCommandTeleport(viewingPosition, look.eulerAngles.y);
        float pitch = Mathf.DeltaAngle(0, look.eulerAngles.x);
        typeof(PhysicsPlayerController).GetProperty("OwnerPitch", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).SetValue(player, pitch);
        typeof(PhysicsPlayerController).GetField("ownerTargetPitch", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(player, pitch);
        Debug.Log("[EngravingSession] physics=" + pile.UsesPhysicsPile + " player=" + player.transform.position + " target=" + target + " view=" + look.eulerAngles);
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-engraving-manual-preview") >= 0) yield break;
        long before = pile.RemainingPileHay;
        RecoveryHayEngraving.Enqueue("123wawa");
        yield return new WaitForSecondsRealtime(12);
        string output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../Evidence/HayEngraving-20261120"));
        Directory.CreateDirectory(output);
        ScreenCapture.CaptureScreenshot(Path.Combine(output, "continued-session.png"));
        File.WriteAllText(Path.Combine(output, "colour-runtime.txt"), "Physics=" + pile.UsesPhysicsPile + " Before=" + before + " After=" + pile.RemainingPileHay + "\n");
        yield return new WaitForSecondsRealtime(2);
        foreach (float angle in new[] { 0f, 30f })
        {
            Vector3 direction = Quaternion.Euler(0, angle, 0) * front;
            Vector3 position = pile.DomeCenterWorld + direction * (pile.DomeRadius + 8);
            foreach (var terrain in Terrain.activeTerrains)
            {
                Vector3 relative = position - terrain.transform.position;
                if (relative.x >= 0 && relative.z >= 0 && relative.x <= terrain.terrainData.size.x && relative.z <= terrain.terrainData.size.z)
                    position.y = terrain.SampleHeight(position) + terrain.transform.position.y + 1.5f;
            }
            look = Quaternion.LookRotation(target - position - Vector3.up * 1.5f);
            player.ServerCommandTeleport(position, look.eulerAngles.y);
            pitch = Mathf.DeltaAngle(0, look.eulerAngles.x);
            typeof(PhysicsPlayerController).GetProperty("OwnerPitch", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).SetValue(player, pitch);
            typeof(PhysicsPlayerController).GetField("ownerTargetPitch", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(player, pitch);
            yield return new WaitForSecondsRealtime(3);
            ScreenCapture.CaptureScreenshot(Path.Combine(output, angle == 0 ? "colour-close.png" : "colour-side.png"));
            yield return new WaitForSecondsRealtime(2);
        }
    }
}
