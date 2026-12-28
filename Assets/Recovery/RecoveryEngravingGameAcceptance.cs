using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// Opt-in native input replay. The campaign copy has its own persistent-data root.
public sealed class RecoveryEngravingGameAcceptance : MonoBehaviour
{
    string output, report;
    bool passed = true;
    void Check(string name, bool value, string detail = "")
    {
        passed &= value;
        File.AppendAllText(report, (value ? "PASS " : "FAIL ") + name + " " + detail + "\n");
    }
    IEnumerator Start()
    {

        bool blindboxCheck = Array.IndexOf(Environment.GetCommandLineArgs(), "-blindbox-acceptance") >= 0;
        if (blindboxCheck)
        {
            if (Application.productName != "Needle Blindbox QA 20261204") yield break;
            var expected = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Application.dataPath), "ClearingPlaytestSave"));
            if (!string.Equals(Path.GetFullPath(RecoveryIsolation.PersistentDataPath), expected, StringComparison.OrdinalIgnoreCase))
            {
                Debug.LogError("Blindbox acceptance did not open its portable test save.");
                Application.Quit(2);
                yield break;
            }
        }
        else if (!RecoveryIsolation.PersistentDataPath.EndsWith("EngravingGameAcceptance")) yield break;
        output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../Evidence/HayEngraving-20261120/GameAcceptance"));
        if (blindboxCheck) output = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Acceptance");
        Directory.CreateDirectory(output);
        report = Path.Combine(output, "runtime.txt");
        File.WriteAllText(report, "Save=" + RecoveryIsolation.PersistentDataPath + "\nMVID=" + GetType().Assembly.ManifestModule.ModuleVersionId + "\n");
        float deadline = Time.realtimeSinceStartup + 180;
        bool renderCheck = Array.IndexOf(Environment.GetCommandLineArgs(), "-engraving-render-check") >= 0;
        GameNetworkSession network = null;
        while (!(network = FindFirstObjectByType<GameNetworkSession>()) && Time.realtimeSinceStartup < deadline) yield return null;
        if (network)
        {
            using (var socket = new System.Net.Sockets.UdpClient(0))
                typeof(GameNetworkSession).GetField("directPort", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(network, ((System.Net.IPEndPoint)socket.Client.LocalEndPoint).Port);
        }
        if (renderCheck)
        {
            while ((!ShaderWarmupGate.IsReady || UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Lobby") &&
                   Time.realtimeSinceStartup < deadline) yield return null;
            var hud = FindFirstObjectByType<ProductionCanvasHud>();
            if (!HaystackDirector.ActiveLocalDirector && hud)
                typeof(ProductionCanvasHud).GetMethod(blindboxCheck ? "StartDefaultCampaignConfirmed" : "ContinueDefaultCampaign", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(hud, null);
        }
        while ((!HaystackDirector.ActiveLocalDirector || !FindFirstObjectByType<PhysicsPlayerController>()) && Time.realtimeSinceStartup < deadline) yield return null;
        yield return new WaitForSecondsRealtime(20);
        var player = FindFirstObjectByType<PhysicsPlayerController>();
        if (!player) { Check("player", false); Application.Quit(1); yield break; }
        if (renderCheck)
        {
            var pile = HaystackDirector.ActiveLocalDirector;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-blindbox-acceptance") >= 0)
            {

                var mouseInput = InputSystem.AddDevice<Mouse>();
                mouseInput.MakeCurrent();
                var buttonField = typeof(HaystackDirector).GetField("farmOpeningButton", BindingFlags.Instance | BindingFlags.NonPublic);
                for (int page = 0; page < 3 && pile.IsFarmOpeningPlaying; ++page)
                {
                    yield return new WaitForEndOfFrame();
                    var button = (Rect)buttonField.GetValue(pile);
                    var position = new Vector2(button.center.x, Screen.height - button.center.y);
                    InputSystem.QueueStateEvent(mouseInput, new MouseState { position = position }.WithButton(MouseButton.Left));
                    yield return null;
                    InputSystem.QueueStateEvent(mouseInput, new MouseState { position = position });
                    yield return null;
                }
                Check("opening tutorial dismissed", !pile.IsFarmOpeningPlaying);
                InputSystem.RemoveDevice(mouseInput);
                var blindbox = pile.GetComponent<RecoveryBlindbox>();
                Check("round blindbox exists", blindbox);
                if (blindbox)
                {
                    var keys = InputSystem.AddDevice<Keyboard>();
                    keys.MakeCurrent();
                    InputSystem.QueueStateEvent(keys, new KeyboardState(Key.F7));
                    yield return null;
                    InputSystem.QueueStateEvent(keys, new KeyboardState());
                    yield return null;
                    var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                    var panelField = typeof(RecoveryBlindbox).GetField("panel", flags);
                    Check("F7 opens blindbox panel", (bool)panelField.GetValue(blindbox));
                    ScreenCapture.CaptureScreenshot(Path.Combine(output, "blindbox-f7.png"));
                    yield return new WaitForEndOfFrame();
                    InputSystem.QueueStateEvent(keys, new KeyboardState(Key.F7));
                    yield return null;
                    InputSystem.QueueStateEvent(keys, new KeyboardState());
                    yield return null;
                    Check("F7 closes blindbox panel", !(bool)panelField.GetValue(blindbox));
                    var catalog = (string[])typeof(RecoveryBlindbox).GetField("models", flags).GetValue(blindbox);
                    var show = typeof(RecoveryBlindbox).GetMethod("Show", flags);
                    foreach (var entry in catalog)
                    {
                        show.Invoke(blindbox, new object[] { entry });
                        var display = (GameObject)typeof(RecoveryBlindbox).GetField("display", flags).GetValue(blindbox);
                        Check("runtime model " + entry, display && display.name == "Blindbox " + entry && blindbox.TryBounds(out _));

                        yield return new WaitForEndOfFrame();
                        ScreenCapture.CaptureScreenshot(Path.Combine(output, "model-" + entry + ".png"));
                        yield return null;
                    }
                    show.Invoke(blindbox, new object[] { "deal-with-it-doge" });
                    InputSystem.RemoveDevice(keys);
                }
            }
            var camera = new GameObject("Engraving inspection camera").AddComponent<Camera>();
            camera.CopyFrom(player.ViewCamera);
            camera.depth = 100;
            Vector3 target = pile.DomeCenterWorld + Vector3.up * pile.DomeHeight * .55f;
            camera.transform.position = target + Vector3.back * (pile.DomeRadius + 14) + Vector3.up * pile.DomeHeight * .25f;
            camera.transform.LookAt(target);
            var panel = GetComponent<RecoveryGiftPanel>();
            bool accepted = panel.Trigger("HayEngraving", "{\"viewer_name\":\"小樹やま하늘 A9\"}");
            Check("dedicated-gift-accepted", accepted,
                (string)typeof(RecoveryGiftPanel).GetField("status", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(panel));
            yield return new WaitForSecondsRealtime(1.1f);
            ScreenCapture.CaptureScreenshot(Path.Combine(output, "low-poly-fire-smoke.png"));
            float multilingualDeadline = Time.realtimeSinceStartup + 15;
            while (!RecoveryEngravingMark.Active.Exists(mark => mark && mark.Mask && mark.Progress >= 1f) &&
                   Time.realtimeSinceStartup < multilingualDeadline) yield return null;
            var multilingual = RecoveryEngravingMark.Active.Find(mark => mark && mark.Mask && mark.Progress >= 1f);
            Check("multilingual-nickname-reveal-completes", multilingual);
            if (multilingual)
            {
                File.WriteAllBytes(Path.Combine(output, "multilingual-mask.png"), multilingual.Mask.EncodeToPNG());
                if (blindboxCheck) yield return new WaitForSecondsRealtime(1.35f);
                ScreenCapture.CaptureScreenshot(Path.Combine(output, "multilingual-complete.png"));
                yield return new WaitForEndOfFrame();
            }
            Application.Quit(passed ? 0 : 1);
            yield break;
        }
        while (!Application.isFocused && Time.realtimeSinceStartup < deadline) yield return null;
        Check("focused-native-game", Application.isFocused);
        var gifts = GetComponent<RecoveryGiftPanel>();
        typeof(RecoveryGiftPanel).GetField("body", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(gifts, "{\"viewer_name\":\"Instant Test\"}");
        var keyboard = InputSystem.AddDevice<Keyboard>();
        var mouse = InputSystem.AddDevice<Mouse>();
        keyboard.MakeCurrent(); mouse.MakeCurrent();
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return null;
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(Path.Combine(output, "before.png"));
        var materialShaders = new Dictionary<Material, Shader>();
        foreach (var renderer in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            foreach (var material in renderer.sharedMaterials) if (material) materialShaders[material] = material.shader;
        Vector4 lightColour = Shader.GetGlobalVector("_MainLightColor"), lightPosition = Shader.GetGlobalVector("_MainLightPosition");
        int cameraCount = Camera.allCamerasCount;
        yield return null;
        // Open the actual panel and use the dedicated engraving shortcut.
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F8));
        yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return null;
        bool panelOpened = (bool)typeof(RecoveryGiftPanel).GetField("open", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(gifts);
        Check("F8-opens-panel", panelOpened);
        int triggerFrame = Time.frameCount;
        float triggerTime = Time.realtimeSinceStartup;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.LeftCtrl, Key.Digit1));
        yield return null;
        yield return new WaitForEndOfFrame();
        bool visible = false;
        foreach (var mark in RecoveryEngravingMark.Active)
            visible |= mark && mark.Mask && mark.Progress > 0 && mark.GetComponentInChildren<ParticleSystem>()?.particleCount > 0;
        Check("gift-key-immediate-first-glyph", visible && Time.frameCount - triggerFrame <= 2,
            "frames=" + (Time.frameCount - triggerFrame) + " elapsedMs=" + ((Time.realtimeSinceStartup-triggerTime)*1000).ToString("F1"));
        Check("gift-panel-closes-and-releases-input", player.AcceptGameplayInput && Cursor.lockState == CursorLockMode.Locked);
        ScreenCapture.CaptureScreenshot(Path.Combine(output, "first-glyph.png"));
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        float revealDeadline = Time.realtimeSinceStartup + 12;
        while (!RecoveryEngravingMark.Active.Exists(mark => mark && mark.Progress >= 1) &&
               Time.realtimeSinceStartup < revealDeadline) yield return null;
        yield return new WaitForEndOfFrame();
        var completed = RecoveryEngravingMark.Active.Find(mark => mark && mark.Mask && mark.Progress >= 1f);
        Check("nickname-reveal-completes", completed);
        if (completed) File.WriteAllBytes(Path.Combine(output, "glyph-mask.png"), completed.Mask.EncodeToPNG());
        ScreenCapture.CaptureScreenshot(Path.Combine(output, "complete.png"));
        bool shadersSame = true;
        foreach (var pair in materialShaders) if (pair.Key && pair.Key.shader != pair.Value) shadersSame = false;
        Check("surrounding-material-shaders-stable", shadersSame, "materials=" + materialShaders.Count);
        Check("lighting-stable", Shader.GetGlobalVector("_MainLightColor") == lightColour && Shader.GetGlobalVector("_MainLightPosition") == lightPosition);
        Check("camera-count-stable", Camera.allCamerasCount == cameraCount);
        Vector3 before = player.transform.position;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D));
        yield return new WaitForSecondsRealtime(1.5f);
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return null;
        float strafe = Vector3.ProjectOnPlane(player.transform.position-before,Vector3.up).magnitude;
        Check("actual-strafe-after-gift", strafe > .5f, "metres=" + strafe.ToString("F3"));
        before = player.transform.position;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
        yield return new WaitForSecondsRealtime(1.5f);
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return null;
        float forward = Vector3.ProjectOnPlane(player.transform.position-before,Vector3.up).magnitude;
        Check("actual-walk-after-gift", forward > .5f, "metres=" + forward.ToString("F3"));
        Quaternion rotation = player.ViewCamera.transform.rotation;
        InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(100,0) });
        yield return null;
        yield return new WaitForSecondsRealtime(.5f);
        Check("actual-look-after-gift", Quaternion.Angle(rotation,player.ViewCamera.transform.rotation)>1, "degrees="+Quaternion.Angle(rotation,player.ViewCamera.transform.rotation).ToString("F2"));
        ScreenCapture.CaptureScreenshot(Path.Combine(output, "after-movement.png"));
        InputSystem.RemoveDevice(mouse); InputSystem.RemoveDevice(keyboard);
        File.AppendAllText(report, passed ? "PASS\n" : "FAIL\n");
        yield return new WaitForSecondsRealtime(2);
        Application.Quit(passed ? 0 : 1);
    }
}


