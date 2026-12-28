using UnityEngine;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SnakeAgent))]
    internal sealed class SnakeHealthBar : MonoBehaviour
    {

        [SerializeField] private Texture2D frameTexture;
        [SerializeField] private Texture2D fillTexture;
        [SerializeField] private Vector3 headOffset = new Vector3(0f, 0.26f, 0.60f);
        [SerializeField] private float worldWidth = 0.55f;

        private SnakeAgent snake;
        private WorldHealthBar bar;

        private void Awake()
        {
            snake = GetComponent<SnakeAgent>();
        }

        private void LateUpdate()
        {
            Camera camera = null;
            if (snake.IsSpawned && snake.IsClient && snake.IsActive && !snake.IsDead && snake.Health > 0)
                camera = Camera.main;

            if (camera == null || frameTexture == null || fillTexture == null)
            {
                bar?.SetVisible(false);
                return;
            }

            bar ??= new WorldHealthBar(transform, headOffset, worldWidth, frameTexture, fillTexture);
            bar.Face(camera);
            bar.SetFraction(snake.HealthFraction);
            bar.SetVisible(true);
        }

        private void OnDisable() => bar?.SetVisible(false);
    }

    internal sealed class WorldHealthBar
    {
        private const float FrameWidth = 320f;
        private const float FrameHeight = 36f;
        private const float FillInset = 4f;

        private readonly RectTransform root;
        private readonly RawImage fill,trail;
        private float trailStart,changedAt;
        private float lastFraction = -1f;

        internal WorldHealthBar(Transform parent, Vector3 offset, float width, Texture2D frameTexture, Texture2D fillTexture,bool damageTrail=false)
        {
            var canvas = new GameObject("Overhead Health Bar", typeof(RectTransform), typeof(Canvas));
            canvas.layer = parent.gameObject.layer;
            root = (RectTransform)canvas.transform;
            root.SetParent(parent, false);
            root.localPosition = offset;
            root.sizeDelta = new Vector2(FrameWidth, FrameHeight);
            root.localScale = Vector3.one * (width / FrameWidth);
            canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;

            RectTransform frameRect = CreateImage("Frame", frameTexture).rectTransform;
            frameRect.anchorMin = Vector2.zero;
            frameRect.anchorMax = Vector2.one;
            frameRect.offsetMin = Vector2.zero;
            frameRect.offsetMax = Vector2.zero;

            if(damageTrail){trail=CreateImage("Recent damage",Texture2D.whiteTexture);trail.color=new Color(1,.83f,.65f,.85f);var tr=trail.rectTransform;tr.anchorMin=tr.anchorMax=tr.pivot=new Vector2(0,.5f);tr.anchoredPosition=new Vector2(FillInset,0);tr.sizeDelta=new Vector2(0,FrameHeight-2*FillInset);}
            fill = CreateImage("Fill", fillTexture);
            RectTransform fillRect = fill.rectTransform;
            fillRect.anchorMin = fillRect.anchorMax = new Vector2(0f, 0.5f);
            fillRect.pivot = new Vector2(0f, 0.5f);
            fillRect.anchoredPosition = new Vector2(FillInset, 0f);
            fillRect.sizeDelta = new Vector2(0f, FrameHeight - 2f * FillInset);
        }

        internal void Face(Camera camera){root.rotation=camera.transform.rotation;if(trail){float f=Mathf.Lerp(trailStart,lastFraction,Mathf.Clamp01((Time.time-changedAt)/.25f));trail.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,(FrameWidth-2*FillInset)*f);}}

        internal void SetVisible(bool visible)
        {
            if (root.gameObject.activeSelf != visible)
                root.gameObject.SetActive(visible);
        }

        internal void SetFraction(float fraction)
        {
            fraction = Mathf.Clamp01(fraction);
            if (lastFraction == fraction)
                return;

            if(trail){trailStart=lastFraction<0?fraction:Mathf.Max(lastFraction,Mathf.Lerp(trailStart,lastFraction,Mathf.Clamp01((Time.time-changedAt)/.25f)));changedAt=Time.time;}
            lastFraction = fraction;
            fill.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                (FrameWidth - 2f * FillInset) * fraction);
            fill.uvRect = new Rect(0f, 0f, fraction, 1f);
        }

        private RawImage CreateImage(string objectName, Texture2D texture)
        {
            var child = new GameObject(objectName, typeof(RectTransform), typeof(RawImage));
            child.layer = root.gameObject.layer;
            child.transform.SetParent(root, false);
            var image = child.GetComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            return image;
        }
    }
}
