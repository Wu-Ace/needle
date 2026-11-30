using System.IO;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

internal sealed class AirstrikeIntro : MonoBehaviour
{
    internal const float RouteDelay = 1.5f;
    static AirstrikeIntro active;
    internal static bool CoversHud => active;
    internal static bool Playing => active && active.ended < 0;
    VideoPlayer movie;
    RawImage screen;
    Texture2D first, last;
    float began, ended = -1f;
    bool contact;
    Texture2D LoadFrame(string folder, string name)
    {
        var file = Path.Combine(folder, name);
        if (!File.Exists(file)) return null;
        var frame = new Texture2D(2, 2);
        frame.LoadImage(File.ReadAllBytes(file));
        return frame;
    }
    void Start()
    {
        active = this;
        began = Time.unscaledTime;
        var folder = Path.Combine(Application.streamingAssetsPath, "Airstrike");
        var canvas = new GameObject("Airstrike film", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
        canvas.transform.SetParent(transform, false);
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32767;
        screen = new GameObject("Picture", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        screen.transform.SetParent(canvas.transform, false);
        screen.rectTransform.anchorMin = Vector2.zero;
        screen.rectTransform.anchorMax = Vector2.one;
        screen.rectTransform.offsetMin = screen.rectTransform.offsetMax = Vector2.zero;
        screen.raycastTarget = false;
        first = LoadFrame(folder, "first.jpg");
        last = LoadFrame(folder, "last.jpg");
        screen.texture = first;
        movie = canvas.gameObject.AddComponent<VideoPlayer>();
        movie.playOnAwake = false;
        movie.renderMode = VideoRenderMode.APIOnly;
        movie.audioOutputMode = VideoAudioOutputMode.Direct;
        movie.url = Path.Combine(folder, "intro.mp4");
        movie.loopPointReached += End;
        movie.errorReceived += Failed;
        BombFindItem.GiftGroundContact += Impact;
        movie.Play();
    }
    void Impact(Vector3 point, bool hay) { contact = true; }
    void End(VideoPlayer player) { if (ended < 0) ended = Time.unscaledTime; }
    void Failed(VideoPlayer player, string reason) { Debug.LogWarning("[Airstrike film] " + reason); End(player); }
    void Update()
    {
        if (ended < 0 && Time.unscaledTime - began > 15f) End(movie);
        if (ended < 0)
        {
            if (movie.texture && movie.frame >= 0) screen.texture = movie.texture;
            return;
        }
        if (last) screen.texture = last;
        if (!contact && Time.unscaledTime - ended < 0.7f) return;
        screen.color = new Color(1, 1, 1, Mathf.MoveTowards(screen.color.a, 0, Time.unscaledDeltaTime * 3f));
        if (screen.color.a <= 0) Destroy(this);
    }
    void OnDestroy()
    {
        if (active == this) active = null;
        BombFindItem.GiftGroundContact -= Impact;
        if (movie) { movie.loopPointReached -= End; movie.errorReceived -= Failed; movie.Stop(); Destroy(movie.gameObject); }
        if (first) Destroy(first);
        if (last) Destroy(last);
    }
}
