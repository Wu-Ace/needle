using System.Collections;
using System.Collections.Generic;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class RecoveryPileResetCue : MonoBehaviour
{

    static readonly Color Amber = new Color32(255, 190, 78, 255);
    Image progress;
    CanvasGroup group;
    TextMeshProUGUI title;
    TextMeshProUGUI detail;
    float finishedAt = -1f;
    float overcastAtFinish;
    Camera shotCamera;
    ParticleSystemRenderer cinematicStraw;
    PhysicsPlayerController revealedPlayer;
    Transform pig;
    RawImage portrait;
    TextMeshProUGUI senderLabel;
    readonly List<Material> pigMaterials = new List<Material>();
    internal float Overcast { get; private set; }
    internal bool HasPigContact => pig;

    internal static RecoveryPileResetCue Create(Transform owner)
    {
        var root = new GameObject("Reset Pile warning", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        root.transform.SetParent(owner, false);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 31000;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.matchWidthOrHeight = .5f;
        var cue = root.AddComponent<RecoveryPileResetCue>();
        cue.Build();
        return cue;
    }

    void Build()
    {
        group = GetComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;
        var center = new Vector2(.5f, .77f);
        var panel = Graphic<Image>("Countdown panel", transform, center, center);
        panel.rectTransform.sizeDelta = new Vector2(414, 91);
        panel.color = CleanHudArtwork.Panel;
        title = Label("Reset heading", panel.transform, .42f, .96f, 31, CleanHudArtwork.Ink);
        detail = Label("Return to spawn", panel.transform, .09f, .44f, 21, Amber);
        var track = Graphic<Image>("Time left", panel.transform, Vector2.zero, new Vector2(1f, 0f));
        track.rectTransform.sizeDelta = new Vector2(0, 4);
        track.color = new Color32(78, 81, 61, 255);
        progress = Graphic<Image>("Countdown fill", track.transform, Vector2.zero, Vector2.one);
        progress.rectTransform.pivot = new Vector2(0, .5f);
        progress.color = Amber;
        var badge = Graphic<Image>("Viewer nameplate", transform, new Vector2(.5f, .78f), new Vector2(.5f, .78f));
        badge.rectTransform.sizeDelta = new Vector2(310, 60);
        badge.color = CleanHudArtwork.Panel;
        portrait = Graphic<RawImage>("Viewer avatar", badge.transform, new Vector2(.03f, .1f), new Vector2(.185f, .9f));
        senderLabel = Label("Viewer name", badge.transform, .08f, .92f, 27, CleanHudArtwork.Ink);
        senderLabel.rectTransform.anchorMin = new Vector2(.21f, .08f);
        badge.gameObject.SetActive(false);
    }

    static T Graphic<T>(string name, Transform parent, Vector2 min, Vector2 max) where T : MaskableGraphic
    {
        var child = new GameObject(name, typeof(RectTransform));
        var rect = (RectTransform)child.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        var graphic = child.AddComponent<T>();
        graphic.raycastTarget = false;
        return graphic;
    }

    static TextMeshProUGUI Label(string name, Transform parent, float bottom, float top, int size, Color color)
    {
        var label = Graphic<TextMeshProUGUI>(name, parent, new Vector2(.03f, bottom), new Vector2(.97f, top));
        label.alignment = TextAlignmentOptions.Center;
        label.enableAutoSizing = true;
        label.fontSizeMin = size * .63f;
        label.fontSizeMax = size;
        label.color = color;
        return label;
    }

    static void ApplyLocaleFont(TextMeshProUGUI label)
    {
        var font = GameUiTypography.MainFont;
        if (font)
        {
            label.font = font;
            label.fontSharedMaterial = font.material;
        }
        if (GameLocalization.CurrentCode == "en" || GameLocalization.CurrentCode.StartsWith("zh"))
            CleanHudArtwork.ApplyFont(label);
    }

    static string LocalText(string english, string simplified, string traditional, string catalogKey)
    {
        switch (GameLocalization.CurrentCode)
        {
            case "en": return english;
            case "zh-Hans": return simplified;
            case "zh-Hant": return traditional;
            default: return GameLocalization.Text(catalogKey);
        }
    }

    RecoveryHayWaterfall resetSuction;

    void StopSuction()
    {
        if (resetSuction) Destroy(resetSuction.gameObject);
        resetSuction = null;
    }

    void OnDisable()
    {
        EndCamera();
        Overcast = 0f;
        StopSuction();
    }

    internal static float PileDrawdown { get; private set; }

    RecoveryViewerGifts.Sender refillSender;
    long oldHay;
    internal void BeginRefill(RecoveryViewerGifts viewers, RecoveryViewerGifts.Sender sender)
    {
        finishedAt = -1f;
        gameObject.SetActive(true);
        group.alpha = 1f;
        title.transform.parent.gameObject.SetActive(false);
        senderLabel.transform.parent.gameObject.SetActive(sender != null);
        senderLabel.text = sender?.Name ?? "";
        ApplyLocaleFont(senderLabel);
        if (viewers && sender != null) portrait.texture = viewers.Portrait(sender);

        var pile = HaystackDirector.ActiveLocalDirector;
        var source = Camera.main;
        if (!pile || !source) return;
        refillSender=sender;
        oldHay=pile.PhysicsHay?.TotalPieces ?? pile.RemainingPileHay;
        if(viewers && sender!=null)viewers.Present("ResetGameNow",sender,20,pile.transform,lift:pile.DomeHeight);
        shotCamera = new GameObject("Reset Pile cinematic camera").AddComponent<Camera>();
        shotCamera.transform.SetParent(transform);
        shotCamera.CopyFrom(source);
        shotCamera.depth = source.depth + 10f;
        shotCamera.clearFlags = CameraClearFlags.Skybox;
        shotCamera.targetTexture = null;
        shotCamera.cullingMask &= ~LayerMask.GetMask("OwnerViewmodel", "OwnerHeldItem", "OwnerFirstPerson");
        shotCamera.orthographic = false;
        shotCamera.fieldOfView = 51f;
        PileDrawdown = 1f;
        FrameRefill(pile, 0f);
    }

    void FrameRefill(HaystackDirector pile, float growth)
    {
        Vector3 center = pile.DomeCenterWorld;
        Vector3 eye = center + Quaternion.Euler(0f, -34f, 0f) * Vector3.back *
            (pile.DomeRadius * Mathf.Max(2.05f, 1.55f / shotCamera.aspect));
        eye.y += pile.DomeHeight * .31f;
        Vector3 focus = center + Vector3.up * (pile.DomeHeight * Mathf.Lerp(.22f, .51f, growth));
        shotCamera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(focus - eye));
    }

    internal IEnumerator HoldRefilledPile()
    {
        var pile = HaystackDirector.ActiveLocalDirector;
        if (refillSender!=null && pile)
        {
            refillSender.Removed=oldHay;
            refillSender.Added=pile.PhysicsHay?.TotalPieces ?? pile.RemainingPileHay;
        }
        if (shotCamera && pile)
        {
            float elapsed = 0f;
            const float duration = 2f;
            while (elapsed < duration && shotCamera && pile)
            {
                float growth = Mathf.SmoothStep(0f, 1f, elapsed / duration);
                PileDrawdown = 1f - growth;
                FrameRefill(pile, growth);
                yield return null;
                elapsed += Mathf.Min(Time.unscaledDeltaTime, .05f);
            }
            PileDrawdown = 0f;
            yield return new WaitForSecondsRealtime(.3f);
        }
        EndCamera();
    }

    internal IEnumerator PigCharge(PhysicsPlayerController player, Vector3 destination)
    {
        if (!shotCamera || !player) yield break;
        Vector3 hit = player.Body.position;
        Vector3 direction = Vector3.ProjectOnPlane(destination - hit, Vector3.up).normalized;
        if (direction.sqrMagnitude < .01f) direction = player.transform.forward;
        Vector3 side = Vector3.Cross(Vector3.up, direction);
        Vector3 start = hit - direction * 5f;
        if (Physics.Raycast(start + Vector3.up * 3f, Vector3.down, out var ground, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            start.y = ground.point.y;
        pig = new GameObject("Reset Pile pig").transform;
        pig.SetParent(transform);
        if(refillSender!=null)refillSender.Model=pig;
        pig.SetPositionAndRotation(start, Quaternion.LookRotation(direction));
        pig.localScale = Vector3.one * 1.65f;
        if (!RecoveryGiftSupplierModels.Load("PigParade", pig, pigMaterials))
        {
            EndCamera();
            yield break;
        }
        shotCamera.orthographic = false;
        shotCamera.fieldOfView = 39f;
        if (resetSuction)
        {
            cinematicStraw = resetSuction.GetComponent<ParticleSystemRenderer>();
            if (cinematicStraw) cinematicStraw.forceRenderingOff = true;
        }
        title.transform.parent.gameObject.SetActive(false);
        senderLabel.transform.parent.gameObject.SetActive(true);
        float started = Time.unscaledTime;
        while (player && shotCamera && Time.unscaledTime - started < 1.35f)
        {
            float t = (Time.unscaledTime - started) / 1.35f;
            Frame(start + direction * Mathf.Lerp(2.8f, 2.35f, t) + side * .9f + Vector3.up * .75f, start + Vector3.up * .95f);
            yield return null;
        }
        senderLabel.transform.parent.gameObject.SetActive(false);
        if (!player || !shotCamera) yield break;
        if (!player.FilmBackgroundBodyVisible)
        {
            revealedPlayer = player;
            player.SetFilmBackgroundBodyVisibleLocal(true);
        }
        started = Time.unscaledTime;
        shotCamera.fieldOfView = 64f;
        while (player && shotCamera && Time.unscaledTime - started < .45f)
        {
            float t = (Time.unscaledTime - started) / .45f;
            var contact = hit - direction * .65f;
            contact.y = start.y;
            pig.position = Vector3.Lerp(start, contact, t * t);
            Frame(hit - direction * 5f + side * 7f + Vector3.up * 3f, hit + Vector3.up);
            yield return null;
        }
        if (pig)
            pig.position = new Vector3(hit.x - direction.x * .65f, start.y, hit.z - direction.z * .65f);
    }

    internal void TrackFlight(PhysicsPlayerController player, Vector3 destination, float progress)
    {
        if (!shotCamera || !pig || !player) return;
        if (progress >= .86f)
        {
            EndCamera();
            return;
        }
        Vector3 position = player.Body.position;
        var ragdoll = player.GetComponent<CrewRagdoll>();
        Vector3 subject = ragdoll && ragdoll.IsRagdolling && ragdoll.HipsAnchor ?
            ragdoll.HipsAnchor.position : position + Vector3.up;
        Vector3 forward = Vector3.ProjectOnPlane(destination - position, Vector3.up).normalized;
        if (forward.sqrMagnitude < .01f) forward = pig.forward;
        float side = Mathf.Lerp(7f, 2.2f, progress);
        float shake = Mathf.Sin(progress * 280f) * Mathf.Max(0f, 1f - progress * 20f) * .16f;
        Frame(subject - forward * 4f + Vector3.Cross(Vector3.up, forward) * (side + shake) + Vector3.up * 2f,
            subject + Vector3.up * .25f + forward * 1.15f);
    }

    void Frame(Vector3 eye, Vector3 target)
    {
        shotCamera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye));
    }

    internal void EndCamera()
    {
        PileDrawdown = 0f;
        if (shotCamera)
        {
            shotCamera.enabled = false;
            Destroy(shotCamera.gameObject);
        }
        shotCamera = null;
        if (cinematicStraw) cinematicStraw.forceRenderingOff = false;
        cinematicStraw = null;
        if (revealedPlayer) revealedPlayer.SetFilmBackgroundBodyVisibleLocal(false);
        revealedPlayer = null;
        if (pig)
        {
            pig.gameObject.SetActive(false);
            Destroy(pig.gameObject);
        }
        pig = null;
        foreach (var material in pigMaterials) if (material) Destroy(material);
        pigMaterials.Clear();
    }

    internal void ShowFlight()
    {
        senderLabel.transform.parent.gameObject.SetActive(false);
        title.transform.parent.gameObject.SetActive(true);
        title.text = LocalText("Flying back to spawn", "正在飞回出生点", "正在飛回出生點", "Respawn");
        detail.text = "";
        title.rectTransform.anchorMin = new Vector2(.03f, .06f);
    }

    internal void ShowFlightProgress(float fraction)
    {
        progress.rectTransform.localScale = new Vector3(fraction, 1f, 1f);
    }

    internal void Finish(bool succeeded)
    {
        EndCamera();
        senderLabel.transform.parent.gameObject.SetActive(false);
        title.transform.parent.gameObject.SetActive(true);
        StopSuction();
        title.text = succeeded ? LocalText("Pile reset", "草堆已重置", "草堆已重置", "Ready")
                               : LocalText("Reset interrupted", "草堆重置中断", "草堆重置中斷", "Cancelled");
        detail.text = "";
        title.rectTransform.anchorMin = new Vector2(.03f, .06f);
        overcastAtFinish = Overcast;
        finishedAt = Time.unscaledTime;
    }

    void Update()
    {
        if (finishedAt < 0f) return;
        float elapsed = Time.unscaledTime - finishedAt;
        Overcast = Mathf.SmoothStep(overcastAtFinish, 0f, elapsed / 1.2f);
        group.alpha = 1f - Mathf.SmoothStep(0f, 1f, (elapsed - .75f) / .45f);
        if (elapsed >= 1.2f) gameObject.SetActive(false);
    }
}
