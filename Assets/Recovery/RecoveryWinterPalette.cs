using System;
using UnityEngine;

internal static class RecoveryWinterPalette
{
    internal static readonly bool Enabled = Application.isPlaying &&
        (RecoveryIsolation.PlayerRelease || Array.IndexOf(Environment.GetCommandLineArgs(), "-winter-color-preview") >= 0);

    internal static readonly bool RicherMaterials = Enabled &&
        (RecoveryIsolation.PlayerRelease || Array.IndexOf(Environment.GetCommandLineArgs(), "-winter-saturation-preview") >= 0);

    internal static Color Saturate(Color color, float multiplier)
    {
        Color.RGBToHSV(color, out float hue, out float saturation, out float value);
        Color result = Color.HSVToRGB(hue, Mathf.Clamp01(saturation * multiplier), value);
        result.a = color.a;
        return result;
    }
}
