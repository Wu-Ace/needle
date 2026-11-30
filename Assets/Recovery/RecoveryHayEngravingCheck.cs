using System.Collections;
using System.IO;
using System.Reflection;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

public sealed class RecoveryHayEngravingCheck : MonoBehaviour
{
    IEnumerator Start()
    {
        bool continued = RecoveryIsolation.PersistentDataPath.EndsWith("EngravingGameAcceptance");
        if (!continued && !RecoveryIsolation.PersistentDataPath.EndsWith("HoleFlowTest")) { Application.Quit(2); yield break; }
        string output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../Evidence/HayEngraving-20261120"));
        Directory.CreateDirectory(output);
        float deadline = Time.realtimeSinceStartup + 180;
        while ((UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Lobby" || !ShaderWarmupGate.IsReady) && Time.realtimeSinceStartup < deadline) yield return null;
        var network = FindFirstObjectByType<GameNetworkSession>();
        using (var socket = new System.Net.Sockets.UdpClient(0)) typeof(GameNetworkSession).GetField("directPort", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(network, ((System.Net.IPEndPoint)socket.Client.LocalEndPoint).Port);
        if (continued)
            typeof(ProductionCanvasHud).GetMethod("ContinueDefaultCampaign", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(FindFirstObjectByType<ProductionCanvasHud>(), null);
        else GetComponent<RecoveryGiftPanel>().StartCoroutine("StartRun");
        while (!HaystackDirector.ActiveLocalDirector && Time.realtimeSinceStartup < deadline) yield return null;
        yield return new WaitForSecondsRealtime(18);
        var pile = HaystackDirector.ActiveLocalDirector;
        if (!pile) { Application.Quit(3); yield break; }
        var clones = FindFirstObjectByType<RecoveryStreamerClones>();
        while (clones && !clones.RosterReady && Time.realtimeSinceStartup < deadline) yield return null;
        var cam = new GameObject("Engraving inspection camera").AddComponent<Camera>();
        cam.CopyFrom(Camera.main);
        cam.depth = 100;
        cam.tag = "MainCamera";
        Camera.main.tag = "Untagged";
        Vector3 front = Vector3.back;
        cam.transform.position = pile.DomeCenterWorld + front * (pile.DomeRadius + 14) + Vector3.up * pile.DomeHeight * .6f;
        cam.transform.LookAt(pile.DomeCenterWorld + Vector3.up * pile.DomeHeight * .55f);
        long before = pile.RemainingPileHay;
        ScreenCapture.CaptureScreenshot(Path.Combine(output, "before.png"));
        var panel = GetComponent<RecoveryGiftPanel>();
        bool accepted = panel.Trigger("BananaPeel", "{\"viewer_name\":\"Other\"}");
        bool isolated = !RecoveryEngravingMark.Active.Exists(m => m && m.Mask);
        accepted &= panel.Trigger("HayEngraving", "{\"viewer_name\":\"123wawa\"}");
        var first = RecoveryEngravingMark.Active.Find(m => m && m.Mask);
        yield return new WaitForSecondsRealtime(3);
        ScreenCapture.CaptureScreenshot(Path.Combine(output, "during.png"));
        accepted &= panel.Trigger("HayEngraving", "{\"viewer_name\":\"小樹\"}");
        var second = RecoveryEngravingMark.Active.Find(m => m && m.Mask && m != first);
        bool coexist = first && second && first.Center.y - second.Center.y >= (first.Height + second.Height) * .5f;
        if (!coexist) { Debug.LogError($"[EngravingCheck] accepted={accepted} physics={pile.UsesPhysicsPile} first={first} second={second}"); Application.Quit(1); yield break; }
        float firstExpiry = first.ExpiresAt, secondExpiry = second.ExpiresAt;
        yield return new WaitForSecondsRealtime(Mathf.Max(0, firstExpiry - Time.unscaledTime - .5f));
        bool beforeExpiry = first && second && first.Progress >= 1 && second.Progress > 0;
        yield return new WaitForSecondsRealtime(1);
        bool independent = !first && second;
        yield return new WaitForSecondsRealtime(Mathf.Max(0, secondExpiry - Time.unscaledTime + .25f));
        bool expired = !second;
        ScreenCapture.CaptureScreenshot(Path.Combine(output, "after.png"));
        File.WriteAllText(Path.Combine(output, "runtime.txt"), "GiftAccepted=" + accepted + " Before=" + before + " After=" + pile.RemainingPileHay + "\n");
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-engraving-demo") >= 0)
        {
            while (true)
            {
                yield return new WaitForSecondsRealtime(40);
                RecoveryHayEngraving.Enqueue("123wawa");
            }
        }
        yield return new WaitForSecondsRealtime(2);
        Debug.Log($"[EngravingCheck] accepted={accepted} isolated={isolated} coexist={coexist} beforeExpiry={beforeExpiry} independent={independent} expired={expired}");
        Application.Quit(accepted && isolated && coexist && beforeExpiry && independent && expired ? 0 : 1);
    }
}
