using System.IO;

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

    float began, ended = -1f;
    void Start()
    {
        active = this;
        began = Time.time;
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
        screen.enabled = false;
        movie = canvas.gameObject.AddComponent<VideoPlayer>();
        movie.playOnAwake = false;
        movie.isLooping = false;
        movie.waitForFirstFrame = true;
        movie.renderMode = VideoRenderMode.APIOnly;
        movie.audioOutputMode = VideoAudioOutputMode.Direct;
        movie.url = Path.Combine(folder, "intro.mp4");
        movie.loopPointReached += End;
        movie.errorReceived += Failed;
        GameplayBackgroundMusic.PlayVideo(movie);
    }
    void End(VideoPlayer player) { if (ended < 0) ended = Time.time; }
    void Failed(VideoPlayer player, string reason) { Debug.LogWarning("[Airstrike film] " + reason); End(player); }
    void Update()
    {
        if (ended < 0 && Time.time - began > Mathf.Max(15f, (float)movie.length + 10f)) End(movie);
        if (ended < 0)
        {
            if (movie.texture && movie.frame >= 0) { screen.texture = movie.texture; screen.enabled = true; }
            return;
        }
        screen.color = new Color(1, 1, 1, Mathf.MoveTowards(screen.color.a, 0, Time.deltaTime * 3f));
        if (screen.color.a <= 0) Destroy(this);
    }
    void OnDestroy()
    {
        if (active == this) active = null;
        if (movie) { movie.loopPointReached -= End; movie.errorReceived -= Failed; GameplayBackgroundMusic.StopVideo(movie); Destroy(movie.gameObject); }
    }
}
