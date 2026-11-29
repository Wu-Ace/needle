using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	public sealed class ControllerFocusBox : MonoBehaviour
	{
		private static ControllerFocusBox instance;

		private static readonly Color Accent = new Color32(byte.MaxValue, 206, 72, byte.MaxValue);

		private static readonly Color Shadow = new Color(0f, 0f, 0f, 0.55f);

		private RectTransform box;

		private RectTransform shadowBox;

		private Image image;

		private Image shadow;

		private Canvas overlay;

		private GameObject target;

		private float nextScrollbarScan;

		private bool wasMenuInteractive;

		private Vector2 shownCenter;

		private Vector2 shownSize;

		private readonly Vector3[] corners = new Vector3[4];

		public static bool Active
		{
			get
			{
				if (instance != null && instance.image != null)
				{
					return instance.image.enabled;
				}
				return false;
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Install()
		{
			if (!(instance != null))
			{
				GameObject gameObject = new GameObject("Controller focus box", typeof(Canvas));
				Object.DontDestroyOnLoad(gameObject);
				instance = gameObject.AddComponent<ControllerFocusBox>();
				instance.Build(gameObject.GetComponent<Canvas>());
			}
		}

		private void Build(Canvas canvas)
		{
			overlay = canvas;
			overlay.renderMode = RenderMode.ScreenSpaceOverlay;
			overlay.sortingOrder = 32000;
			GameObject gameObject = new GameObject("Box shadow", typeof(RectTransform), typeof(Image));
			shadowBox = (RectTransform)gameObject.transform;
			shadowBox.SetParent(base.transform, worldPositionStays: false);
			RectTransform rectTransform = shadowBox;
			RectTransform rectTransform2 = shadowBox;
			Vector2 vector = (shadowBox.pivot = new Vector2(0.5f, 0.5f));
			Vector2 anchorMin = (rectTransform2.anchorMax = vector);
			rectTransform.anchorMin = anchorMin;
			shadow = gameObject.GetComponent<Image>();
			GameObject gameObject2 = new GameObject("Box", typeof(RectTransform), typeof(Image));
			box = (RectTransform)gameObject2.transform;
			box.SetParent(base.transform, worldPositionStays: false);
			RectTransform rectTransform3 = box;
			RectTransform rectTransform4 = box;
			vector = (box.pivot = new Vector2(0.5f, 0.5f));
			anchorMin = (rectTransform4.anchorMax = vector);
			rectTransform3.anchorMin = anchorMin;
			image = gameObject2.GetComponent<Image>();
			image.sprite = CreateFrameSprite();
			image.type = Image.Type.Sliced;
			image.raycastTarget = false;
			image.color = Accent;
			image.enabled = false;
			shadow.sprite = image.sprite;
			shadow.type = Image.Type.Sliced;
			shadow.raycastTarget = false;
			shadow.color = Shadow;
			shadow.enabled = false;
		}

		private void LateUpdate()
		{
			bool flag = Cursor.lockState != CursorLockMode.Locked;
			bool flag2 = flag && !wasMenuInteractive;
			wasMenuInteractive = flag;
			if (((nextScrollbarScan <= 0f) | flag2) || (flag && Time.unscaledTime >= nextScrollbarScan))
			{
				SkipScrollbars();
			}
			LocalPauseSettingsService localPauseSettingsService = LocalPauseSettingsService.Instance;
			GameObject gameObject = ((EventSystem.current != null) ? EventSystem.current.currentSelectedGameObject : null);
			Vector2 center = default;
			Vector2 size = default;
			bool flag3;
			if (!(localPauseSettingsService != null) || !localPauseSettingsService.LastInputWasGamepad || Cursor.lockState == CursorLockMode.Locked || !TryGetScreenRect(gameObject, out center, out size))
			{
				Image obj = image;
				flag3 = (shadow.enabled = false);
				obj.enabled = flag3;
				target = null;
				return;
			}
			float num = Mathf.Max(1f, (float)Screen.height / 1080f);
			size += Vector2.one * 14f * num;
			if (!image.enabled || gameObject != target)
			{
				if (!image.enabled)
				{
					shownCenter = center;
					shownSize = size;
				}
				target = gameObject;
			}
			float t = 1f - Mathf.Exp(-22f * Time.unscaledDeltaTime);
			shownCenter = Vector2.Lerp(shownCenter, center, t);
			shownSize = Vector2.Lerp(shownSize, size, t);
			box.anchoredPosition = shownCenter - new Vector2(Screen.width, Screen.height) * 0.5f;
			box.sizeDelta = shownSize;
			shadowBox.anchoredPosition = box.anchoredPosition;
			shadowBox.sizeDelta = shownSize + Vector2.one * 8f * num;
			float a = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 5f);
			image.color = new Color(Accent.r, Accent.g, Accent.b, a);
			Image obj2 = image;
			float pixelsPerUnitMultiplier = (shadow.pixelsPerUnitMultiplier = 1f / num);
			obj2.pixelsPerUnitMultiplier = pixelsPerUnitMultiplier;
			Image obj3 = image;
			flag3 = (shadow.enabled = true);
			obj3.enabled = flag3;
		}

		private void SkipScrollbars()
		{
			nextScrollbarScan = Time.unscaledTime + 2f;
			Scrollbar[] array = Object.FindObjectsByType<Scrollbar>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			foreach (Scrollbar scrollbar in array)
			{
				if (scrollbar.navigation.mode != Navigation.Mode.None)
				{
					scrollbar.navigation = new Navigation
					{
						mode = Navigation.Mode.None
					};
				}
			}
		}

		private bool TryGetScreenRect(GameObject selected, out Vector2 center, out Vector2 size)
		{
			center = (size = Vector2.zero);
			if (selected == null || !selected.activeInHierarchy || !(selected.transform is RectTransform rectTransform))
			{
				return false;
			}
			Canvas componentInParent = selected.GetComponentInParent<Canvas>();
			if (componentInParent == null || !componentInParent.isActiveAndEnabled || componentInParent.renderMode == RenderMode.WorldSpace)
			{
				return false;
			}
			Canvas rootCanvas = componentInParent.rootCanvas;
			Camera cam = ((rootCanvas.renderMode == RenderMode.ScreenSpaceCamera) ? rootCanvas.worldCamera : null);
			rectTransform.GetWorldCorners(corners);
			Vector2 vector = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
			Vector2 vector2 = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
			if (selected.TryGetComponent<CarouselStepper>(out var component))
			{
				RectTransform[] array = new RectTransform[2] { component.PreviousRect, component.NextRect };
				foreach (RectTransform rectTransform2 in array)
				{
					if (!(rectTransform2 == null) && !(rectTransform2 == rectTransform) && rectTransform2.gameObject.activeInHierarchy)
					{
						rectTransform2.GetWorldCorners(corners);
						vector = Vector2.Min(vector, RectTransformUtility.WorldToScreenPoint(cam, corners[0]));
						vector2 = Vector2.Max(vector2, RectTransformUtility.WorldToScreenPoint(cam, corners[2]));
					}
				}
			}
			size = vector2 - vector;
			if (size.x < 4f || size.y < 4f)
			{
				return false;
			}
			center = (vector + vector2) * 0.5f;
			return true;
		}

		private static Sprite CreateFrameSprite()
		{
			Texture2D texture2D = new Texture2D(48, 48, TextureFormat.RGBA32, mipChain: false)
			{
				name = "Controller focus frame",
				wrapMode = TextureWrapMode.Clamp,
				hideFlags = HideFlags.HideAndDontSave
			};
			for (int i = 0; i < 48; i++)
			{
				for (int j = 0; j < 48; j++)
				{
					float num = Mathf.Max(0f, Mathf.Max((float)(12 - j) - 0.5f, (float)j + 0.5f - 36f));
					float num2 = Mathf.Max(0f, Mathf.Max((float)(12 - i) - 0.5f, (float)i + 0.5f - 36f));
					float num3 = Mathf.Sqrt(num * num + num2 * num2) - 12f;
					float num4 = Mathf.Clamp01(0.5f - num3);
					float num5 = Mathf.Clamp01(0.5f + num3 + 6f);
					texture2D.SetPixel(j, i, new Color(1f, 1f, 1f, num4 * num5));
				}
			}
			texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
			return Sprite.Create(texture2D, new Rect(0f, 0f, 48f, 48f), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect, new Vector4(14f, 14f, 14f, 14f));
		}
	}
}
