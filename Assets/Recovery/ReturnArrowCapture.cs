using System;
using System.Collections;
using System.IO;
using System.Reflection;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

internal sealed class ReturnArrowCapture : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-return-arrow-capture") < 0) return;
        var owner = new GameObject("Return arrow capture");
        DontDestroyOnLoad(owner);
        owner.AddComponent<ReturnArrowCapture>();
    }

    IEnumerator Start()
    {
        while (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Lobby" || !ShaderWarmupGate.IsReady)
            yield return null;
        FindFirstObjectByType<RecoveryGiftPanel>().StartCoroutine("StartRun");
        while (!HaystackDirector.ActiveLocalDirector) yield return null;
        yield return new WaitForSecondsRealtime(10);
        var pile = HaystackDirector.ActiveLocalDirector;
        typeof(HaystackDirector).GetMethod("CloseFarmOpening", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(pile,null);
        var player = FindFirstObjectByType<PhysicsPlayerController>();
        Vector3 target = pile.DomeCenterWorld;
        for (int step = 0; step < 400 && pile.DistanceBeyondReturnGuide(target) <= 5f; step++)
            target += Vector3.back;
        if (pile.DistanceBeyondReturnGuide(target) <= 5f) { Debug.LogError("Return guide boundary not reached"); Application.Quit(1); yield break; }
        Vector3 near = target + Vector3.forward * 12f;
        Debug.Log($"[Return guide distance] outside={pile.DistanceBeyondReturnGuide(target)} inside={pile.DistanceBeyondReturnGuide(near)}");
        if (Physics.Raycast(target + Vector3.up * 80f, Vector3.down, out var ground, 180f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) target.y = ground.point.y + .5f;
        player.ServerCommandTeleport(target,0f);
        yield return new WaitForSecondsRealtime(3);
        var arrow = pile.transform.Find("Return to hay ground arrow");
        Debug.Log("[Return arrow] far=" + (arrow && arrow.gameObject.activeInHierarchy) + " pos=" + player.transform.position);
        ScreenCapture.CaptureScreenshot(Path.Combine(Path.GetDirectoryName(Application.dataPath),"ReturnArrow.png"));
        yield return new WaitForSecondsRealtime(2);
        player.ServerCommandTeleport(near + Vector3.up,0f);
        yield return new WaitForSecondsRealtime(1);
        Debug.Log("[Return arrow] back=" + (arrow && arrow.gameObject.activeInHierarchy));
        ScreenCapture.CaptureScreenshot(Path.Combine(Path.GetDirectoryName(Application.dataPath),"InsideGuideDistance.png"));
        yield return new WaitForSecondsRealtime(1);
        Application.Quit();
    }
}
