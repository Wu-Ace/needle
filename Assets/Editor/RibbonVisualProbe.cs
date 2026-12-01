using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using NeedleInAHaystack;

[InitializeOnLoad]
internal static class RibbonVisualProbe
{
    const string Output = @"E:\Codex\MigratedData\DocumentsCodex\2026-12-01\hou\outputs\red-ribbon-in-unity.png";
    static RibbonVisualProbe() => EditorApplication.update += Check;

    static void Check()
    {
        if (!EditorApplication.isPlaying || File.Exists(Output)) return;
        var player = Object.FindFirstObjectByType<PhysicsPlayerController>();
        if (!player) return;
        foreach (var component in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
        {
            const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var type = component.GetType();
            var show = type.GetMethod("ShowFarmNeedleReveal", Flags);
            if (show == null) continue;
            var index = type.GetField("farmNeedleRevealType", Flags);
            var isNew = type.GetField("farmNeedleRevealIsNew", Flags);
            if ((int)index.GetValue(component) >= 0) return;
            EditorApplication.update -= Check;
            object oldNew = isNew.GetValue(component);
            index.SetValue(component, 0);
            isNew.SetValue(component, true);
            try
            {
                show.Invoke(component, new object[] { player });
                var ribbon = GameObject.Find("Unlock ribbon").GetComponent<RawImage>();
                if (!ribbon.texture) throw new System.InvalidOperationException("Ribbon texture did not load.");
                
            }
            finally
            {
                double captureAt = EditorApplication.timeSinceStartup + 1.5;
                bool captured = false;
                void CaptureAndClose()

                {
                    if (EditorApplication.timeSinceStartup < captureAt) return;
                    if (!captured)
                    {
                        ScreenCapture.CaptureScreenshot(Output);
                        captured = true;
                        return;
                    }
                    if (!File.Exists(Output)) return;
                    EditorApplication.update -= CaptureAndClose;
                    type.GetMethod("CloseFarmNeedleReveal", Flags).Invoke(component, null);
                    isNew.SetValue(component, oldNew);
                }
                EditorApplication.update += CaptureAndClose;
            }
            return;
        }
    }
}
