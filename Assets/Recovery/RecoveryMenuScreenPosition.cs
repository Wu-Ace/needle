using UnityEngine;

// Authored menu rows live inside a narrow left column. Use the root canvas,
// rather than that column's anchors, to place the whole clickable row.
public sealed class RecoveryMenuScreenPosition : MonoBehaviour
{
    readonly Vector3[] corners = new Vector3[4];
    void OnEnable() { Canvas.willRenderCanvases += Position; }
    void OnDisable() { Canvas.willRenderCanvases -= Position; }
    void Position()
    {
        var rect = transform as RectTransform;
        var canvas = GetComponentInParent<Canvas>();
        if (!rect || !canvas) return;
        canvas = canvas.rootCanvas;
        var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        rect.GetWorldCorners(corners);
        var left = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
        var current = RectTransformUtility.WorldToScreenPoint(camera, rect.position);
        // Keep a readable column for translated labels even in 4:3 windows.
        float labelColumn = Mathf.Min(Screen.width * .56f, Screen.height * .78f);
        current.x += Screen.width * .97f - labelColumn - left.x;
        if (RectTransformUtility.ScreenPointToWorldPointInRectangle(rect.parent as RectTransform, current, camera, out var world))
            rect.position = world;
    }
}

