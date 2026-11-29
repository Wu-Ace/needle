using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

internal sealed class RecoveryNeedleZone
{
    private HaystackDirector lastFarm;
    private Texture2D needleIcon;
    private ProductionCanvasView hud;

    internal void Draw(HaystackDirector farm, Camera camera)
    {
        if(NeedleInAHaystack.ProductionCanvasHud.CoveringFarm) return;
        if (Event.current.type != EventType.Repaint) return;
        if (farm != lastFarm)
        {
            hud = Object.FindFirstObjectByType<ProductionCanvasView>();
            lastFarm = farm;
        }
        if (!farm.TryGetFarmNeedleZone(out var center)) return;

        float radius = 31f * Mathf.Clamp(Screen.height / 1080f, .65f, 2f);
        var flightCamera = RecoveryYeetCannon.NatureVisibilityCamera;
        var displayCamera = flightCamera && flightCamera.isActiveAndEnabled ? flightCamera : camera;
        Vector3 point = Project(displayCamera, center);
        var safe = new Rect(radius + 12, radius + 12, Screen.width - 2 * (radius + 12), Screen.height - 2 * (radius + 12));
        if (point.z <= 0 || !safe.Contains(point))
        {
            Vector2 direction = (Vector2)point - safe.center;
            if (point.z <= 0) direction = -direction;
            if (direction.sqrMagnitude < .01f) direction = Vector2.up;
            float factor = Mathf.Min(safe.width * .5f / Mathf.Max(.01f, Mathf.Abs(direction.x)),
                safe.height * .5f / Mathf.Max(.01f, Mathf.Abs(direction.y)));
            point = safe.center + direction * factor;
        }

        if (hud && hud.TryGetQuotaBounds(out var quota) &&
            point.x + radius > quota.xMin && point.x - radius < quota.xMax &&
            point.y + radius > quota.yMin && point.y - radius < quota.yMax)
            point.y = quota.yMax + radius + 8f;

        var circle = new Rect(point.x - radius, point.y - radius, radius * 2, radius * 2);
        float alpha = farm.FarmTaskStage >= 7 ? .66f : .50f;
        GUI.DrawTexture(circle, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
            new Color(1f, 1f, 1f, alpha), 0f, radius);
        if (!needleIcon) needleIcon = CreateNeedleIcon();
        GUI.DrawTexture(circle, needleIcon);
    }

    private static Texture2D CreateNeedleIcon()
    {
        const int size = 128;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float along = ((x - 63.5f) + (y - 63.5f)) * .7071f;
            float across = Mathf.Abs(x - y) * .7071f;
            float width = along < 35f ? Mathf.Lerp(0, 7, (along + 48) / 83f)
                : Mathf.Sqrt(Mathf.Max(0, 49 - (along - 35) * (along - 35)));
            float edge = Mathf.Min(width - across, Mathf.Min(along + 48, 42 - along));
            float eye = Mathf.Sqrt(across * across + (along - 32) * (along - 32) * .16f) - 2.7f;
            pixels[y * size + x] = new Color32(25, 42, 39,
                (byte)(255 * Mathf.Clamp01(Mathf.Min(edge, eye) + .5f)));
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }
    private static Camera renderedCamera;
    private static Matrix4x4 renderedView, renderedProjection;
    private static int renderedFrame = -100;

    internal static void CaptureBroadcastCamera(Camera camera)
    {
        renderedCamera = camera;
        renderedView = camera.worldToCameraMatrix;
        renderedProjection = camera.projectionMatrix;
        renderedFrame = Time.frameCount;
    }

    private static Vector3 Project(Camera camera, Vector3 point)
    {
        if (renderedCamera == camera && Time.frameCount - renderedFrame <= 1)
        {
            Vector3 view = renderedView.MultiplyPoint3x4(point);
            Vector4 clip = renderedProjection * new Vector4(view.x, view.y, view.z, 1);
            float divisor = Mathf.Abs(clip.w) < .001f ? .001f : clip.w;
            var rect = camera.pixelRect;
            return new Vector3(rect.x + (.5f + .5f * clip.x / divisor) * rect.width,
                Screen.height - rect.y - (.5f + .5f * clip.y / divisor) * rect.height, -view.z);
        }
        var screen = camera.WorldToScreenPoint(point);
        screen.y = Screen.height - screen.y;
        return screen;
    }

}
