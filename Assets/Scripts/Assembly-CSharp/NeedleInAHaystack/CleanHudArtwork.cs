using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
    // Independently drawn geometric glyphs. No source-game pixels or fonts.
    internal static class CleanHudArtwork
    {
        internal static readonly Color Ink = new Color32(242, 236, 217, 255);
        internal static readonly Color Gold = new Color32(232, 201, 127, 255);
        internal static readonly Color Panel = new Color32(25, 53, 47, 226);
        internal static readonly Color Cream = new Color32(255, 246, 211, 248);
        internal static readonly Color Butter = new Color32(255, 218, 109, 250);
        internal static readonly Color GrassInk = new Color32(11, 75, 24, 255);
        internal static readonly Color OchreInk = new Color32(134, 67, 4, 255);
        internal static readonly Color Grass = new Color32(60, 150, 48, 255);
        internal static readonly Color Track = new Color32(208, 228, 171, 255);
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
        static TMPro.TMP_FontAsset cleanFont;
        internal static TMPro.TMP_FontAsset Font
        {
            get
            {
                if(cleanFont)return cleanFont;
                var path=System.IO.Path.Combine(global::RecoveryArt.PayloadPath,"Fonts","ComicNeue-Bold.ttf");
                if(System.IO.File.Exists(path))cleanFont=TMPro.TMP_FontAsset.CreateFontAsset(path,0,64,6,UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,1024,1024);
                if(cleanFont)
                {
                    cleanFont.name="Clean HUD / Comic Neue OFL";cleanFont.isMultiAtlasTexturesEnabled=true;
                    var cn=global::RecoveryArt.Bundle?global::RecoveryArt.Bundle.LoadAsset<Font>("assets/art/fonts/lxgwwenkai-regular.ttf"):null;
                    cleanFont.fallbackFontAssetTable=new List<TMPro.TMP_FontAsset>();
                    if(cn){var fallback=TMPro.TMP_FontAsset.CreateFontAsset(cn);fallback.name="Clean HUD / WenKai OFL";fallback.isMultiAtlasTexturesEnabled=true;cleanFont.fallbackFontAssetTable.Add(fallback);}
                    foreach (var code in new[] { "ar", "he", "my" })
                    {
                        var localeFont = GameLocalizationSupplement.Font(code);
                        if (localeFont)
                            cleanFont.fallbackFontAssetTable.Add(localeFont);
                    }
                }
                return cleanFont;
            }
        }
        internal static void ApplyFont(TMPro.TMP_Text text)
        {
            if(!text || !Font)return;
            GameUiTypography.KeepOwnFont(text);
            // Legacy outline subscribes to willRenderCanvases, after the HUD's
            // LateUpdate. It must not replace the atlas after TMP builds glyph UVs.
            var outline=text.GetComponent<PlainTextOutline>();if(outline)outline.enabled=false;
            text.font=Font;text.fontSharedMaterial=Font.material;
            foreach(var effect in text.GetComponents<UnityEngine.UI.Shadow>())effect.enabled=false;
        }

        internal static bool TryMouse(string token, out Sprite sprite)
        {
            sprite = null;
            string t = (token ?? "").ToUpperInvariant().Replace(" ", "");
            if (t == "LMB" || t == "MOUSE0" || t == "MOUSELEFT" || t == "LEFTBUTTON" || t=="LEFTMOUSEBUTTON" || t=="LEFTCLICK" || t == "<MOUSE>/LEFTBUTTON") sprite = Glyph("mouse-left");
            if (t == "RMB" || t == "MOUSE1" || t == "MOUSERIGHT" || t == "RIGHTBUTTON" || t=="RIGHTMOUSEBUTTON" || t=="RIGHTCLICK" || t == "<MOUSE>/RIGHTBUTTON") sprite = Glyph("mouse-right");
            return sprite != null;
        }

        internal static Sprite Glyph(string name)
        {
            if (cache.TryGetValue(name, out var result)) return result;
            const int n = 96;
            var pixels = new Color[n*n];
            void Line(float ax, float ay, float bx, float by, float width, Color c)
            {
                var a = new Vector2(ax, ay); var v = new Vector2(bx-ax, by-ay);
                for (int y=0;y<n;y++) for(int x=0;x<n;x++)
                { var p = new Vector2(x+.5f,y+.5f); float t = Mathf.Clamp01(Vector2.Dot(p-a,v)/Mathf.Max(.001f,v.sqrMagnitude)); if((p-a-v*t).sqrMagnitude<width*width) pixels[y*n+x]=c; }
            }
            if (name == "book")
            {
                Line(12,72,48,64,2,Gold); Line(48,64,84,72,2,Gold);
                Line(12,72,12,25,2,Gold);Line(84,72,84,25,2,Gold);
                Line(12,25,48,17,2,Gold);Line(48,17,84,25,2,Gold);Line(48,64,48,17,2,Gold);
                Line(21,57,37,53,1.5f,Gold);Line(59,53,75,57,1.5f,Gold);
                Line(21,44,37,40,1.5f,Gold);Line(59,40,75,44,1.5f,Gold);
            }
            else if(name == "pill")
            {
                for(int y=0;y<n;y++)for(int x=0;x<n;x++)
                {float dx=Mathf.Max(0,Mathf.Abs(x-47.5f)-32),dy=Mathf.Max(0,Mathf.Abs(y-47.5f)-32);if(dx*dx+dy*dy<225)pixels[y*n+x]=Color.white;}
            }
            else
            {
                bool left = name == "mouse-left";
                for(int y=0;y<n;y++)for(int x=0;x<n;x++)
                {
                    // Capsule shell, divided buttons and visible scroll wheel.
                    float cy = Mathf.Clamp(y,32,64); float d = new Vector2(x-48,y-cy).magnitude;
                    if (d<26 && d>22) pixels[y*n+x]=GrassInk;
                    if(y>52 && y<75 && ((left&&x>27&&x<44)||(!left&&x>52&&x<69))) pixels[y*n+x]=OchreInk;
                }
                Line(24,51,72,51,1.4f,GrassInk);Line(48,52,48,86,1.4f,GrassInk);Line(48,62,48,73,2.2f,OchreInk);
            }
            var tex = new Texture2D(n,n,TextureFormat.RGBA32,false) { name="Clean HUD / "+name, hideFlags=HideFlags.DontSave };
            tex.SetPixels(pixels);tex.Apply(false,true);
            result=Sprite.Create(tex,new Rect(0,0,n,n),new Vector2(.5f,.5f),96,0,SpriteMeshType.FullRect,name=="pill"?new Vector4(18,18,18,18):Vector4.zero);
            result.name=tex.name;result.hideFlags=HideFlags.DontSave;cache[name]=result;return result;
        }
    }
}
