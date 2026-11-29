using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.UI;

public sealed class RecoveryHudCheck : MonoBehaviour
{
    const BindingFlags Fields=BindingFlags.Instance|BindingFlags.NonPublic;
    string output;
    IEnumerator Start()
    {
        output=Path.GetFullPath(Path.Combine(Application.dataPath,"../../../../Evidence/HudRedesign-20261119/FontFixStable"));
        Directory.CreateDirectory(output);
        File.WriteAllText(Path.Combine(output,"state.txt"),"Save="+RecoveryIsolation.PersistentDataPath+"\n");
        float deadline=Time.realtimeSinceStartup+240;
        while((UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Lobby"||!ShaderWarmupGate.IsReady)&&Time.realtimeSinceStartup<deadline)yield return null;
        yield return new WaitForSecondsRealtime(3);
        var network=FindFirstObjectByType<GameNetworkSession>();
        // Ask the OS for an available local UDP port so a user's preview can remain open.
        if(network)
        {
            int port;
            using(var socket=new System.Net.Sockets.UdpClient(0))port=((System.Net.IPEndPoint)socket.Client.LocalEndPoint).Port;
            typeof(GameNetworkSession).GetField("directPort",Fields)?.SetValue(network,port);
            File.AppendAllText(Path.Combine(output,"state.txt"),"TestPort="+port+"\n");
        }
        var gift=FindFirstObjectByType<RecoveryGiftPanel>();
        if(!gift){File.AppendAllText(Path.Combine(output,"state.txt"),"FAIL gift host unavailable\n");yield break;}
        gift.StartCoroutine("StartRun");
        while(!HaystackDirector.ActiveLocalDirector&&Time.realtimeSinceStartup<deadline)yield return null;
        yield return new WaitForSecondsRealtime(25);
        var view=FindFirstObjectByType<ProductionCanvasView>();
        while(view&&view.LoadingCoverAlpha>.01f&&Time.realtimeSinceStartup<deadline)yield return null;
        yield return new WaitForSecondsRealtime(2);
        File.AppendAllText(Path.Combine(output,"state.txt"),"Scene="+UnityEngine.SceneManagement.SceneManager.GetActiveScene().name+"\nDirector="+(HaystackDirector.ActiveLocalDirector!=null)+"\n");
        ScreenCapture.CaptureScreenshot(Path.Combine(output,"gameplay.png"));
        var rates=typeof(ProductionCanvasView).GetField("crewRatesRoot",Fields)?.GetValue(view) as RectTransform;
        Check(!rates||!rates.gameObject.activeSelf,"rates removed from constant HUD");
        var hotbar=FindFirstObjectByType<HayToolHotbarView>(FindObjectsInactive.Include);
        if(!hotbar)hotbar=HayToolHotbarView.Ensure();
        hotbar.SetSnapshot(HayTool.Tutorial,true,HayTool.None,false,HayTool.None,false,0);
        yield return null;yield return null;
        var roots=hotbar?typeof(HayToolHotbarView).GetField("slotRoots",Fields)?.GetValue(hotbar) as RectTransform[]:null;
        Check(roots!=null&&roots.All(r=>!r.gameObject.activeSelf),"initial guide and empty slots hidden");
        hotbar.SetSnapshot(HayTool.None,false,HayTool.None,false,HayTool.Pitchfork,true,2);
        yield return null;yield return null;
        Check(roots!=null&&!roots[0].gameObject.activeSelf&&!roots[1].gameObject.activeSelf&&roots[2].gameObject.activeSelf,"noncontiguous occupied slot stays slot 3");
        hotbar.SetSnapshot(HayTool.Tutorial,true,HayTool.None,false,HayTool.None,false,0);
        Check(FindObjectsByType<BuildVersionLabel>(FindObjectsSortMode.None).All(v=>v.Label&&!v.Label.enabled),"version hidden in gameplay");
        var hud=FindFirstObjectByType<ProductionCanvasHud>();
        typeof(ProductionCanvasHud).GetMethod("TogglePause",Fields)?.Invoke(hud,null);
        yield return new WaitForSecondsRealtime(2);
        ScreenCapture.CaptureScreenshot(Path.Combine(output,"pause.png"));
        var button=typeof(ProductionCanvasView).GetField("cleanHelpButton",Fields)?.GetValue(view) as Button;
        Check(button&&button.gameObject.activeInHierarchy&&button.IsInteractable(),"pause help reachable");
        if(button)button.onClick.Invoke();
        yield return new WaitForSecondsRealtime(1);
        ScreenCapture.CaptureScreenshot(Path.Combine(output,"help.png"));
        var details=typeof(ProductionCanvasView).GetField("cleanDetails",Fields)?.GetValue(view) as TMPro.TMP_Text;
        Check(details&&!string.IsNullOrWhiteSpace(details.text)&&details.text.Contains("1."),"help has session guide content");
        if(button)button.onClick.Invoke();
        yield return new WaitForSecondsRealtime(.5f);
        Check(!(bool)typeof(ProductionCanvasView).GetField("cleanHelpOpen",Fields).GetValue(view),"help returns to overview");
        string previousLanguage=GameLocalization.CurrentCode;
        foreach(var locale in new[]{"en","zh-Hans"})
        {
            GameLocalization.SetLanguage(locale);
            yield return new WaitForSecondsRealtime(2);
            ScreenCapture.CaptureScreenshot(Path.Combine(output,locale+"-pause.png"));
            yield return new WaitForEndOfFrame();yield return null;
            AuditFonts(locale+" pause");
            if(button)button.onClick.Invoke();
            yield return new WaitForSecondsRealtime(2);
            ScreenCapture.CaptureScreenshot(Path.Combine(output,locale+"-help.png"));
            yield return new WaitForEndOfFrame();yield return null;
            AuditFonts(locale+" help");
            if(button)button.onClick.Invoke();
            typeof(ProductionCanvasHud).GetMethod("ClosePause",Fields)?.Invoke(hud,null);
            yield return new WaitForSecondsRealtime(2);
            ScreenCapture.CaptureScreenshot(Path.Combine(output,locale+"-hud.png"));
            yield return new WaitForEndOfFrame();yield return null;
            AuditFonts(locale+" hud");
            typeof(ProductionCanvasHud).GetMethod("TogglePause",Fields)?.Invoke(hud,null);
            yield return new WaitForSecondsRealtime(1);
        }
        GameLocalization.SetLanguage(previousLanguage);
        typeof(ProductionCanvasHud).GetMethod("ClosePause",Fields)?.Invoke(hud,null);
        yield return new WaitForSecondsRealtime(12);
        ScreenCapture.CaptureScreenshot(Path.Combine(output,"restored-language-stable.png"));
        yield return new WaitForEndOfFrame();yield return null;
        AuditFonts("restored locale after 12 seconds");
        File.AppendAllText(Path.Combine(output,"state.txt"),"READY native UI review; process left running\n");
    }
    void Check(bool ok,string label){File.AppendAllText(Path.Combine(output,"state.txt"),(ok?"PASS ":"FAIL ")+label+"\n");}
    void AuditFonts(string state)
    {
        var labels=FindObjectsByType<TMPro.TMP_Text>(FindObjectsInactive.Include,FindObjectsSortMode.None).Where(t=>t.font&&t.font.name.StartsWith("Clean HUD /")).ToArray();
        int bad=0;
        foreach(var text in labels)
        {
            if(!GameUiTypography.MaterialMatchesFont(text.fontSharedMaterial,text.font))bad++;
            File.AppendAllText(Path.Combine(output,"font-bindings.tsv"),state+"\t"+text.name+"\t"+text.font.name+"\t"+GameUiTypography.MaterialMatchesFont(text.fontSharedMaterial,text.font)+"\t"+text.text.Replace('\n',' ') +"\n");
        }
        Check(labels.Length>=5&&bad==0,state+" font/material atlas match; labels="+labels.Length+"; mismatches="+bad);
    }
}
