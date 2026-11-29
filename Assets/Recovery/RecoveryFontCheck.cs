using System;
using System.Collections;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using NeedleInAHaystack;
public sealed class RecoveryFontCheck:MonoBehaviour
{
 private static bool LocaleCheck => Array.IndexOf(Environment.GetCommandLineArgs(), "-recovery-locale-test") >= 0;
 internal static bool LaunchLocaleCheck => Array.IndexOf(Environment.GetCommandLineArgs(), "-recovery-ls-language-test") >= 0;
 public static void Install(GameObject host){if(LaunchLocaleCheck || LocaleCheck || Array.IndexOf(Environment.GetCommandLineArgs(),"-recovery-font-test")>=0)host.AddComponent<RecoveryFontCheck>();}
 IEnumerator Start(){
 if (LaunchLocaleCheck)
 {
     yield return CheckLaunchLocale();
     yield break;
 }
 if (LocaleCheck)
 {
     yield return CheckLocales();
     yield break;
 }

 yield return new WaitForSecondsRealtime(15);
 var path=Path.Combine(RecoveryArt.RuntimeFolder,"FontVerification");Directory.CreateDirectory(path);
 foreach(var code in GameLocalization.Codes){
 GameLocalization.SetLanguage(code);
 var hud=FindFirstObjectByType<ProductionCanvasHud>();if(hud)typeof(ProductionCanvasHud).GetMethod("OpenCreatePage",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(hud,null);
 yield return new WaitForSecondsRealtime(2);
 if(code=="zh-Hans"){
 var probeObject=new GameObject("Font material regression probe",typeof(RectTransform));
 var probe=probeObject.AddComponent<TextMeshProUGUI>();probe.font=GameUiTypography.MainFont;
 probe.fontSharedMaterial=GameLocalization.Catalog.japaneseFont.material;
 bool reproduced=!GameUiTypography.MaterialMatchesFont(probe.fontSharedMaterial,probe.font);
 GameUiTypography.Apply(probe);
 File.WriteAllText(Path.Combine(path,"regression.txt"),(reproduced&&GameUiTypography.MaterialMatchesFont(probe.fontSharedMaterial,probe.font)?"PASS":"FAIL")+" same-font label with foreign atlas is repaired\n");Destroy(probeObject);
 }
 var lines=new System.Collections.Generic.List<string>();
 foreach(var t in FindObjectsByType<TMP_Text>(FindObjectsSortMode.None)){
 var mat=t.fontSharedMaterial;var atlas=t.font?t.font.atlasTexture:null;
 lines.Add(t.name+"\t"+(t.text??string.Empty).Replace('\n',' ')+"\t"+(t.font?t.font.name:"")+"\t"+(mat?mat.name:"")+"\tatlas="+(atlas?atlas.GetInstanceID():0)+" materialAtlas="+(mat&&mat.mainTexture?mat.mainTexture.GetInstanceID():0));
 }
 File.WriteAllLines(Path.Combine(path,code+".tsv"),lines);
 ScreenCapture.CaptureScreenshot(Path.Combine(path,code+".png"));yield return new WaitForSecondsRealtime(1);
 }
 Application.Quit();
 }

 private IEnumerator CheckLaunchLocale()
 {
     float deadline = Time.realtimeSinceStartup + 45;
     while (Time.realtimeSinceStartup < deadline)
     {
         if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Lobby" &&
             FindFirstObjectByType<ProductionCanvasHud>())
         {
             string code = GameLocalization.CurrentCode;
             string label = GameLocalization.Text("NEW GAME");
             Debug.Log($"[LS Language Check] locale={code} menu={label}");
             Application.Quit(0);
             yield break;
         }
         yield return null;
     }
     Debug.LogError("[LS Language Check] Main menu did not load");
     Application.Quit(1);
 }

 private IEnumerator CheckLocales()
 {
     ProductionCanvasHud hud = null;
     float deadline = Time.realtimeSinceStartup + 45;
     while ((!hud || UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Lobby") && Time.realtimeSinceStartup < deadline)
     {
         hud = FindFirstObjectByType<ProductionCanvasHud>();
         yield return null;
     }
     if (!hud)
     {
         Debug.LogError("[Locale Check] Main menu did not load");
         Application.Quit(1);
         yield break;
     }

     string[] codes = GameLocalization.Codes;
     string[] sources = new[] { "NEW GAME", "CONTINUE GAME", "SETTINGS", "Needle journal", "QUIT", "Asset Credits", "Language" }
         .Concat(GameLocalizationSupplement.GuideSources).ToArray();
     var probeObject = new GameObject("Locale glyph check", typeof(RectTransform));
     var probe = probeObject.AddComponent<TextMeshProUGUI>();
     int failures = 0;
     foreach (string requestedCode in codes)
     {
         string code = GameLocalization.NormalizeCode(requestedCode);
         GameLocalization.SetLanguage(code);
         yield return null;
         GameUiTypography.Apply(probe);
         bool selectable = GameLocalization.CurrentCode == code &&
                           GameLocalization.MenuOrder.Contains(code) &&
                           (requestedCode == "en" || code != "en");
         if (!selectable)
             failures++;
         foreach (string source in sources)
         {
             string translated = GameLocalization.Text(source);
             string visual = probe.textPreprocessor.PreprocessText(source);
             bool missing = visual.Any(character => character > 127 && !probe.font.HasCharacter(character, searchFallbacks: true, tryAddCharacter: true));
             if (missing || string.IsNullOrWhiteSpace(translated) ||
                 (code != "en" && string.Equals(source, translated, StringComparison.OrdinalIgnoreCase)))
             {
                 Debug.LogWarning($"[Locale Check] {requestedCode} {source} => {translated} missingGlyph={missing}");
                 failures++;
             }
         }
         if (GameLocalizationSupplement.HasTranslations(code))
         {
             const string sentence = "A teammate is down. Go revive them.";
             const string format = "Clear {0}% of the remaining haystack";
             const string expanded = "Clear 37% of the remaining haystack";
             string text = GameLocalization.Text(sentence);
             string formatted = GameLocalization.Format(format, 37);
             string dynamic = GameLocalization.Text(expanded);
             var table = GameLocalization.Catalog.Table(code);
             bool passed = text != sentence && formatted != expanded && formatted.Contains("37") &&
                           dynamic == formatted && table != null && table.LocaleIdentifier.Code == code &&
                           table.Values.Any(entry => entry.LocalizedValue == text);
             Debug.Log($"[Locale Import Check] {code} passed={passed} sample={text} format={formatted} dynamic={dynamic}");
             if (!passed)
                 failures++;
         }
         var gaps = GameLocalizationSupplement.LoadTableGaps(code);
         if (gaps != null)
         {
             var table = GameLocalization.Catalog.Table(code);
             string format = GameLocalization.Format("Dawn in {0}", 37);
             bool passed = table != null && gaps.All(entry => table.GetEntry(entry.Key)?.LocalizedValue == entry.Value) &&
                           format != "Dawn in 37" && format.Contains("37");
             Debug.Log($"[Locale Gap Check] {code} entries={gaps.Count} passed={passed} format={format}");
             if (!passed)
                 failures++;
         }
         Debug.Log($"[Locale Check] {requestedCode} => {GameLocalization.CurrentCode} selectable={selectable} font={probe.font?.name}");
     }
     Debug.Log($"[Locale Check] {codes.Length} languages, {sources.Length} labels each, {failures} failures");
     Destroy(probeObject);
     Application.Quit(failures == 0 ? 0 : 1);
 }
}




