using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;

// Exercises the actual menu button listeners using a dedicated persistent-data root.
public sealed class RecoveryCampaignMenuCheck : MonoBehaviour
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    string output, report;
    bool passed = true;
    ProductionCanvasHud Hud => FindFirstObjectByType<ProductionCanvasHud>();
    ProductionCanvasView View => FindFirstObjectByType<ProductionCanvasView>();
    Dictionary<string, ProductionCanvasView.NamedButton> Buttons =>
        (Dictionary<string, ProductionCanvasView.NamedButton>)typeof(ProductionCanvasView).GetField("buttonLookup", Private).GetValue(View);
    string ScreenName => (string)typeof(ProductionCanvasHud).GetField("lastScreen", Private).GetValue(Hud);
    void Check(bool ok, string message) { passed &= ok; File.AppendAllText(report, (ok ? "PASS " : "FAIL ") + message + "\n"); }
    void Click(string id) { var b = Buttons[id].button; Check(b.gameObject.activeInHierarchy && b.interactable, "clickable " + id); b.onClick.Invoke(); }
    IEnumerator WaitFor(Func<bool> condition, float seconds = 90) { float end = Time.realtimeSinceStartup + seconds; while (!condition() && Time.realtimeSinceStartup < end) yield return null; }
    IEnumerator Shot(string name) { ScreenCapture.CaptureScreenshot(Path.Combine(output, name + ".png")); yield return new WaitForSecondsRealtime(2); }
    bool Gameplay => SceneManager.GetActiveScene().name == "NeedleInAHaystack" && FindFirstObjectByType<PhysicsPlayerController>() && HaystackDirector.ActiveLocalDirector;
    IEnumerator Start()
    {
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-journal-menu-test") >= 0)
        {
            output=Path.GetFullPath(Path.Combine(Application.dataPath,"../../../../Evidence/NeedleJournalMenus"));
            report=Path.Combine(output,"runtime.txt");
            File.WriteAllText(report,"Save="+RecoveryIsolation.PersistentDataPath+"\n");
            if (!RecoveryIsolation.PersistentDataPath.EndsWith("CampaignMenuTestV2")) {Application.Quit(1);yield break;}
            yield return WaitFor(()=>Hud && View && ScreenName=="main");
            yield return new WaitForSecondsRealtime(3);
            yield return Shot("main");
            Click("main_journal");
            Check(View.JournalOpen,"open from main");
            if (!View.JournalOpen) {Application.Quit(1);yield break;}
            yield return Shot("journal");
            var panel=(RectTransform)typeof(ProductionCanvasView).GetField("journalPanel",Private).GetValue(View);
            panel.GetComponentsInChildren<Button>()[1].onClick.Invoke();
            Check((int)typeof(ProductionCanvasView).GetField("journalPage",Private).GetValue(View)==1,"next page");
            panel.GetComponentsInChildren<Button>()[2].onClick.Invoke();
            Check(!View.JournalOpen && ScreenName=="main","back to main");
            int testPort;
            using (var socket = new System.Net.Sockets.UdpClient(0))
                testPort = ((System.Net.IPEndPoint)socket.Client.LocalEndPoint).Port;
            typeof(GameNetworkSession).GetField("directPort",Private).SetValue(FindFirstObjectByType<GameNetworkSession>(),testPort);
            FindFirstObjectByType<RecoveryGiftPanel>().StartCoroutine("StartRun");
            yield return WaitFor(()=>Gameplay,180);
            if (!Gameplay) {Check(false,"entered gameplay"); Application.Quit(1); yield break;}
            yield return new WaitForSecondsRealtime(12);
            typeof(ProductionCanvasHud).GetMethod("TogglePause",Private).Invoke(Hud,null);
            yield return WaitFor(()=>ScreenName=="pause",15);
            yield return Shot("pause");
            Click("pause_journal");
            Check(View.JournalOpen,"open from pause");
            View.CloseJournal();
            Check(ScreenName=="pause","back to pause");
            File.AppendAllText(report,passed?"PASS\n":"FAIL\n");
            Application.Quit(passed?0:1);yield break;
        }
        output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../Evidence/CampaignMenu-20261119/Verified"));
        Directory.CreateDirectory(output);
        bool resume = Array.IndexOf(Environment.GetCommandLineArgs(), "-campaign-menu-resume-test") >= 0;
        report = Path.Combine(output, resume ? "resume-runtime.txt" : "new-runtime.txt");
        File.WriteAllText(report, "Save=" + RecoveryIsolation.PersistentDataPath + "\n");
        Check(RecoveryIsolation.PersistentDataPath.EndsWith("CampaignMenuTestV2"), "isolated save root");
        if (!passed) { Application.Quit(1); yield break; }
        yield return WaitFor(() => Hud && View && ScreenName == "main");
        yield return new WaitForSecondsRealtime(4);
        if (!Hud || !View) { Check(false, "menu available"); Application.Quit(1); yield break; }
        var main = (CanvasGroup)typeof(ProductionCanvasView).GetField("mainMenuScreen", Private).GetValue(View);
        int visible = 0;
        foreach (Button b in main.GetComponentsInChildren<Button>(true)) if (b.gameObject.activeInHierarchy) visible++;
        Check(visible == 5, "exactly five main menu buttons: " + visible);
        Check(Buttons["settings"].button.gameObject.activeInHierarchy && Buttons["quit"].button.gameObject.activeInHierarchy, "settings and quit retained");
        Check(Buttons["load"].button.interactable == resume, "continue enabled only with progress");
        yield return Shot(resume ? "main-with-progress" : "main-first-run");
        Click("settings");
        yield return WaitFor(() => ScreenName == "settings", 10);
        Check(ScreenName == "settings", "basic settings open");
        yield return Shot(resume ? "settings-resume" : "settings");
        Click("settings_back");
        yield return WaitFor(() => ScreenName == "main", 10);
        Check(ScreenName == "main", "settings return to main menu");
        Click(resume ? "load" : "create");
        yield return WaitFor(() => Gameplay);
        yield return new WaitForSecondsRealtime(8);
        Check(Gameplay, "button enters actual gameplay without configuration or slot page");
        if (!Gameplay) { Application.Quit(1); yield break; }
        var p = CampaignProgressService.Instance;
        var saved = p.GetSlotSummary(p.SelectedSlotIndex);
        Check(!saved.FreePlay && !saved.Competitive && !saved.ImpossibleMode && !saved.ChillMode && saved.PhysicsHaystack && saved.Map == NeedleMap.Haystack && !p.ActiveEndlessHaystack, "default physics campaign flags");
        if (resume) Check(saved.RunSeed.ToString() == File.ReadAllText(Path.Combine(output, "run-seed.txt")), "same campaign seed after process restart");
        else File.WriteAllText(Path.Combine(output, "run-seed.txt"), saved.RunSeed.ToString());
        yield return Shot(resume ? "resumed-gameplay" : "new-gameplay");
        typeof(ProductionCanvasHud).GetMethod("LeaveCrew", Private).Invoke(Hud, null);
        yield return WaitFor(() => Hud && ScreenName == "main");
        yield return new WaitForSecondsRealtime(4);
        Check(Buttons["load"].button.interactable, "continue enabled after returning to menu");
        Click("create");
        yield return null;
        Check(typeof(ProductionCanvasHud).GetField("pendingConfirmAction", Private).GetValue(Hud) != null, "new game protects existing progress with confirmation");
        yield return Shot(resume ? "restart-confirm-resume" : "restart-confirm");
        Click("confirm_no");
        yield return null;
        Check(p.GetSlotSummary(saved.SlotIndex).RunSeed == saved.RunSeed, "cancel leaves progress unchanged");
        if (resume)
        {
            Click("create");
            yield return null;
            Click("confirm_yes");
            yield return WaitFor(() => Gameplay);
            yield return new WaitForSecondsRealtime(8);
            p = CampaignProgressService.Instance;
            var replacement = p.GetSlotSummary(p.SelectedSlotIndex);
            Check(Gameplay && replacement.RunSeed != saved.RunSeed && replacement.SlotIndex == saved.SlotIndex, "confirmed new game replaces the same automatic progress slot");
            Check(!replacement.FreePlay && !replacement.ImpossibleMode && !replacement.ChillMode && !replacement.Competitive && replacement.PhysicsHaystack, "replacement also uses default campaign");
        }
        File.AppendAllText(report, passed ? "PASS\n" : "FAIL\n");
        Application.Quit(passed ? 0 : 1);
    }
}
