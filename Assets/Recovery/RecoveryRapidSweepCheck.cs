using System.Collections;
using System.IO;
using System.Reflection;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

internal sealed class RecoveryRapidSweepCheck : MonoBehaviour
{
    private IEnumerator Start()
    {
        if (!RecoveryIsolation.PersistentDataPath.EndsWith("RapidSweepTest"))
            yield break;
        string output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../Evidence/RapidSweep-Translucent-20261121"));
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
        typeof(ProductionCanvasHud).GetMethod("StartDefaultCampaignConfirmed", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(hud, null);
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

        player.ServerCommandTeleport(pile.DomeCenterWorld + new Vector3(0f, 1f, -pile.DomeRadius - 0.5f), 0f);
        yield return new WaitForSecondsRealtime(3f);
        long before = pile.PhysicsHay.TotalPieces;
        long cashBefore = pile.CrewCash;
        int processedBefore = pile.ProcessedHayUnits;
        var keyboard = InputSystem.AddDevice<Keyboard>();
        keyboard.MakeCurrent();
        bool usedHotkey = Application.isFocused;
        if (!usedHotkey)
            FindFirstObjectByType<RecoveryGiftPanel>().Trigger(RecoveryRapidSweep.GiftName, "{\"nickname\":\"Tester\"}");
        else
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.LeftCtrl, Key.Digit5));
        yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return new WaitForSeconds(0.12f);
        var sweep = player.GetComponent<RecoveryRapidSweep>();
        bool playing = sweep && sweep.isActiveAndEnabled;
        for (int i = 0; i < 12; i++)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(output, $"sweep-{i:D2}.png"));
            yield return new WaitForSeconds(0.045f);
        }

        yield return new WaitForSeconds(3f);
        long after = pile.PhysicsHay.TotalPieces;
        bool finished = sweep && !sweep.isActiveAndEnabled;
        bool passed = playing && finished && after < before && pile.CrewCash > cashBefore && pile.ProcessedHayUnits > processedBefore;
        File.WriteAllText(Path.Combine(output, "runtime.txt"),
            $"MVID={GetType().Assembly.ManifestModule.ModuleVersionId}\nFocused={Application.isFocused}\nUsedHotkey={usedHotkey}\nPlaying={playing}\nHay={before}->{after}\nCash={cashBefore}->{pile.CrewCash}\nProcessed={processedBefore}->{pile.ProcessedHayUnits}\nFinished={finished}\nCamera={player.ViewCamera.transform.position} {player.ViewCamera.transform.forward}\nPass={passed}\n");
        var states = (Unity.Netcode.NetworkList<HayPlayerToolState>)typeof(HaystackDirector)
            .GetField("networkPlayerTools", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(pile);
        int index = 0;
        while (index < states.Count && states[index].ClientId != player.OwnerClientId)
            index++;
        if (index == states.Count)
        {
            Application.Quit(1);
            yield break;
        }
        var original = states[index];
        foreach (HayTool tool in new[] { HayTool.Shovel, HayTool.Pitchfork, HayTool.Bucket, HayTool.Vacuum })
        {
            float azimuth = ((int)tool + 1) * 11f;
            Vector3 radial = Quaternion.Euler(0f, azimuth, 0f) * Vector3.back;
            Vector3 spot = pile.DomeCenterWorld + radial * (pile.DomeRadius + 0.15f) + Vector3.up;
            player.ServerCommandTeleport(spot, azimuth);
            var state = original;
            state.SetSlot(0, tool);
            state.SelectedSlot = 0;
            state.SetSlotActive(0, false);
            states[index] = state;
            yield return new WaitForSeconds(0.45f);
            long cashBeforeTool = pile.CrewCash;
            FindFirstObjectByType<RecoveryGiftPanel>().Trigger(RecoveryRapidSweep.GiftName, "{}");
            yield return new WaitForSeconds(0.90f);
            int models = 0;
            for (int frame = 0; frame < 5; frame++)
            {
                yield return new WaitForEndOfFrame();
                models = Mathf.Max(models, System.Array.FindAll(player.GetComponentsInChildren<MeshRenderer>(),
                    renderer => renderer.name == $"Rapid Sweep {tool} model").Length);
                ScreenCapture.CaptureScreenshot(Path.Combine(output, tool + "-" + frame + ".png"));
                yield return new WaitForSeconds(0.05f);
            }
            yield return new WaitForSeconds(2.40f);
            state = states[index];
            bool toolPassed = models >= 6 && pile.CrewCash > cashBeforeTool && !state.IsSlotActive(0) && !sweep.isActiveAndEnabled;
            passed &= toolPassed;
            File.AppendAllText(Path.Combine(output, "runtime.txt"),
                $"{tool}: models={models} cash={cashBeforeTool}->{pile.CrewCash} active={state.IsSlotActive(0)} pass={toolPassed}\n");
        }
        states[index] = original;
        File.AppendAllText(Path.Combine(output, "runtime.txt"), $"EquipmentAndHandsPass={passed}\n");
        Application.Quit(passed ? 0 : 1);
    }
}
