using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
// Offline-readable acknowledgement document, distributed beside the executable.
public sealed class RecoveryAssetCredits:MonoBehaviour {
 static readonly System.Collections.Generic.Dictionary<string,Font> LocaleFonts = new System.Collections.Generic.Dictionary<string,Font>();
 void OnGUI(){
        using var sahurUi = SahurImpactFeedback.OffsetGui();if(SceneManager.GetActiveScene().name!="Lobby")return;
 if(DrawButton(new Rect(18,Screen.height-44,300,30),"Asset Credits"))Open();}
 static bool DrawButton(Rect bounds,string source)
 {
     string code=NeedleInAHaystack.GameLocalization.CurrentCode;
     string text=NeedleInAHaystack.GameLocalizationSupplement.ForDisplay(NeedleInAHaystack.GameLocalization.Text(source),code);
     string fontName=NeedleInAHaystack.GameLocalizationSupplement.OsFontName(code);
     if(fontName==null)return GUI.Button(bounds,text);
     if(!LocaleFonts.TryGetValue(fontName,out var font))
         LocaleFonts[fontName]=font=Font.CreateDynamicFontFromOSFont(fontName,14);
     var style=new GUIStyle(GUI.skin.button){font=font};
     return GUI.Button(bounds,text,style);
 }
 public static void Open(){string p=Path.Combine(RecoveryArt.RuntimeFolder,"ASSET_CREDITS.html");if(File.Exists(p))Application.OpenURL(new Uri(p).AbsoluteUri);else Debug.LogError("[AssetCredits] Missing acknowledgement document");}
}


