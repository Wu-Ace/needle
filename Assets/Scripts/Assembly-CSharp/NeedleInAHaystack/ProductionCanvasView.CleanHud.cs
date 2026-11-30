using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using NeedleInAHaystack.Gameplay;

namespace NeedleInAHaystack
{
    public sealed partial class ProductionCanvasView
    {
        RectTransform cleanResourcePanel;
        Image cleanProgress, cleanQuotaPanel;
        float cleanHintsUntil = -1;
        string cleanLastHintKeys;

        static RectTransform CleanRect(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            r.SetParent(parent,false);r.anchorMin=r.anchorMax=anchor;r.pivot=pivot;r.anchoredPosition=pos;r.sizeDelta=size;return r;
        }
        static Image CleanPanel(RectTransform rect)
        {
            var im=rect.gameObject.GetComponent<Image>() ?? rect.gameObject.AddComponent<Image>();
            im.sprite=CleanHudArtwork.Glyph("pill");im.type=Image.Type.Sliced;im.material=null;im.color=CleanHudArtwork.Panel;im.raycastTarget=false;return im;
        }
        static void CleanPlace(RectTransform r, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        { r.anchorMin=r.anchorMax=anchor;r.pivot=pivot;r.anchoredPosition=pos;r.sizeDelta=size;r.localScale=Vector3.one; }
        static void CleanLabel(TMP_Text t, Vector2 pos, Vector2 size, float max)
        {
            if(!t)return;
            CleanPlace(t.rectTransform,new Vector2(0,1),new Vector2(0,1),pos,size);
            t.alignment=TextAlignmentOptions.MidlineLeft;t.enableAutoSizing=true;t.fontSizeMin=Mathf.Min(22,max);t.fontSizeMax=max;
            t.overflowMode=TextOverflowModes.Overflow;t.color=CleanHudArtwork.Ink;t.textWrappingMode=TextWrappingModes.NoWrap;
            CleanHudArtwork.ApplyFont(t);
        }
        TMP_Text CleanText(string name, Transform parent, Vector2 pos, Vector2 size, float fontSize)
        {
            var r=CleanRect(name,parent,new Vector2(0,1),new Vector2(0,1),pos,size);
            var t=r.gameObject.AddComponent<TextMeshProUGUI>();t.font=GameUiTypography.MainFont;t.raycastTarget=false;
            CleanLabel(t,pos,size,fontSize);t.fontSizeMin=14;return t;
        }
        void RefreshCleanHud()
        {
            // The original game mode HUD remains authoritative for timers/rankings.
            bool ordinary = CompetitiveRace.Active == null;
            if (crewRatesRoot && ordinary) crewRatesRoot.gameObject.SetActive(false);
            if (quotaRoot && ordinary)
            {
                CleanPlace(quotaRoot,new Vector2(.5f,1),new Vector2(.5f,1),new Vector2(0,-24),new Vector2(426, cleanProgress && cleanProgress.transform.parent.gameObject.activeSelf ? 114 : 142));
                if(!cleanQuotaPanel)
                {
                    var bg=CleanRect("Clean objective panel",quotaRoot,Vector2.zero,Vector2.zero,Vector2.zero,Vector2.zero);
                    bg.anchorMax=Vector2.one;bg.offsetMin=bg.offsetMax=Vector2.zero;
                    cleanQuotaPanel=CleanPanel(bg);cleanQuotaPanel.color=CleanHudArtwork.Cream;bg.SetAsFirstSibling();
                    var track=CleanRect("Objective progress track",quotaRoot,new Vector2(0,1),new Vector2(0,1),new Vector2(22,-98),new Vector2(386,8));
                    track.gameObject.AddComponent<Image>().color=CleanHudArtwork.Track;track.GetComponent<Image>().raycastTarget=false;
                    var fill=CleanRect("Objective progress",track,new Vector2(0,.5f),new Vector2(0,.5f),Vector2.zero,new Vector2(0,8));
                    cleanProgress=fill.gameObject.AddComponent<Image>();cleanProgress.color=CleanHudArtwork.Grass;cleanProgress.raycastTarget=false;
                }
                CleanLabel(quotaHeading,new Vector2(22,-5),new Vector2(386,39),30);
                CleanLabel(quotaAmount,new Vector2(22,-44),new Vector2(386,54),39);
                if (quotaAmount)
                {
                    quotaAmount.color = CleanHudArtwork.GrassInk;
                    quotaAmount.textWrappingMode = TextWrappingModes.Normal;
                    quotaAmount.fontSizeMin = 16;
                    quotaAmount.overflowMode = TextOverflowModes.Ellipsis;
                }
                CleanLabel(quotaStatus,new Vector2(22,-100),new Vector2(386,30),23);
                if (quotaStatus) quotaStatus.color = CleanHudArtwork.GrassInk;
                if (quotaHeading) { quotaHeading.textWrappingMode = TextWrappingModes.Normal; quotaHeading.color = CleanHudArtwork.OchreInk; }
                var d=HaystackDirector.ActiveLocalDirector;
                bool milestone = d && d.IsSpawned && !d.IsCompetitive && !d.DailyQuotaVisible && d.CurrentMilestone>0;
                cleanProgress.transform.parent.gameObject.SetActive(milestone);
                if(milestone)cleanProgress.rectTransform.sizeDelta=new Vector2(386*Mathf.Clamp01((float)d.MilestoneProgress/Mathf.Max(1,MilestonePolicy.Target(d.CurrentMilestone))),8);
            }
            if(textLookup.TryGetValue("hud_money",out var money)&&money&&hudTimerCanvas)
            {
                if(!cleanResourcePanel)
                {
                    cleanResourcePanel=CleanRect("Clean resources",hudTimerCanvas,Vector2.one,Vector2.one,new Vector2(-24,-24),new Vector2(356,74));
                    CleanPanel(cleanResourcePanel).color=CleanHudArtwork.Cream;
                    var divider = CleanRect("Resource divider", cleanResourcePanel, new Vector2(0, 1),
                        new Vector2(0, 1), new Vector2(171, -16), new Vector2(2, 42));
                    divider.gameObject.AddComponent<Image>().raycastTarget = false;
                    divider.GetComponent<Image>().color = CleanHudArtwork.Track;
                }
                var farm = HaystackDirector.ActiveLocalDirector;
                bool showResources = !(farm && farm.ClearingFarm);
                if (cleanResourcePanel.gameObject.activeSelf != showResources) cleanResourcePanel.gameObject.SetActive(showResources);
                money.transform.SetParent(cleanResourcePanel,false);
                CleanLabel(money,new Vector2(17,-4),new Vector2(152,66),49);money.color=CleanHudArtwork.OchreInk;
                if(money.text.Contains("<color"))money.text=System.Text.RegularExpressions.Regex.Replace(money.text,@"</?color[^>]*>","");
                if(sessionHayText)
                {
                    sessionHayText.transform.SetParent(cleanResourcePanel,false);
                    CleanLabel(sessionHayText,new Vector2(216,-4),new Vector2(126,66),46);
                    sessionHayText.color=CleanHudArtwork.GrassInk;
                }
                if(sessionHayIcon)
                {
                    sessionHayIcon.transform.SetParent(cleanResourcePanel,false);
                    sessionHayIcon.color=CleanHudArtwork.GrassInk;
                    CleanPlace(sessionHayIcon.rectTransform,new Vector2(0,1),new Vector2(.5f,.5f),new Vector2(194,-37),new Vector2(27,27));
                }
                var old=FindDeepChild(hudTimerCanvas,"Money and timer counters");
                if(old){foreach(var im in old.GetComponentsInChildren<Image>(true))im.enabled=false;}
                if(sessionHayBorder)sessionHayBorder.gameObject.SetActive(false);
                if(notifications) ((RectTransform)notifications.transform).anchoredPosition=new Vector2(-24,-132);
            }
            float promptWidth = Mathf.Min(680, hudPromptCanvas is RectTransform promptCanvas && promptCanvas.rect.width > 48 ? promptCanvas.rect.width - 48 : 680);
            if (interactionPromptText)
            {
                CleanPlace(interactionPromptText.rectTransform, new Vector2(.5f,0), new Vector2(.5f,0),
                    new Vector2(0,195), new Vector2(promptWidth,64));
                StyleLivePrompt(interactionPromptText, 34);
            }
            for (int i = 0; i < lookPromptRows.Length; i++)
            {
                var row = lookPromptRows[i];
                if (!row.root || !hudPromptCanvas) continue;
                if (row.root.transform.parent != hudPromptCanvas) row.root.transform.SetParent(hudPromptCanvas,false);
                var rect = (RectTransform)row.root.transform;
                CleanPlace(rect, new Vector2(.5f,0), new Vector2(.5f,0),
                    new Vector2(0,264+i*50), new Vector2(promptWidth,46));
                if (!rect.GetComponent<Image>())
                {
                    var backdrop = CleanPanel(rect);
                    backdrop.color = new Color(.07f,.10f,.08f,.94f);
                }
                StyleLivePrompt(row.labelText, 30);
            }
            if(defaultHandsGroup)
            {
                CleanPlace((RectTransform)defaultHandsGroup.transform,new Vector2(0,0),Vector2.zero,new Vector2(28,80),new Vector2(300,34));
                if(Time.unscaledTime>cleanHintsUntil)defaultHandsGroup.alpha=0;
            }
            if(defaultVoiceGroup)
            {CleanPlace((RectTransform)defaultVoiceGroup.transform,Vector2.zero,Vector2.zero,new Vector2(28,38),new Vector2(300,34));if(microphoneTargetLevel<.01f)defaultVoiceGroup.alpha=0;}
        }
        static void StyleLivePrompt(TMP_Text text, float size)
        {
            if (!text) return;
            text.enableAutoSizing = true;
            text.fontSizeMin = 20;
            text.fontSizeMax = size;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Overflow;
        }
    }
}
