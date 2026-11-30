using UnityEngine;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	internal sealed class DamageEdgePulse : MonoBehaviour
	{
		private const float PulseDuration = 0.3f;

		private const int VignetteTextureSize = 256;

		private static DamageEdgePulse instance;

		private static Sprite vignetteSprite;

		private CanvasGroup canvasGroup;

		private float startedAt = float.NegativeInfinity;

		private float peakAlpha;

		public static void Show(Transform victim, Vector3 sourceWorld, bool hasDirection, float strength)
		{
			if (Application.isPlaying && !(victim == null) && ShouldRenderGameplayOverlay())
			{
				EnsureInstance().Begin(strength);
			}
		}

		private static bool ShouldRenderGameplayOverlay()
		{
			if (!FilmCameraController.IsActive && !MarketingStagingController.IsActive)
			{
				return !DevAdminPanel.HideGameplayHud;
			}
			return false;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			instance = null;
			vignetteSprite = null;
		}

		private static DamageEdgePulse EnsureInstance()
		{
			if (instance != null)
			{
				return instance;
			}
			GameObject gameObject = new GameObject("Damage Vignette", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
			Object.DontDestroyOnLoad(gameObject);
			Canvas component = gameObject.GetComponent<Canvas>();
			component.renderMode = RenderMode.ScreenSpaceOverlay;
			component.overrideSorting = true;
			component.sortingOrder = 32720;
			instance = gameObject.AddComponent<DamageEdgePulse>();
			instance.canvasGroup = gameObject.GetComponent<CanvasGroup>();
			instance.canvasGroup.interactable = false;
			instance.canvasGroup.blocksRaycasts = false;
			instance.BuildVignette(gameObject.transform);
			return instance;
		}

		private void BuildVignette(Transform parent)
		{
			GameObject obj = new GameObject("Smooth Red Vignette", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
			obj.transform.SetParent(parent, worldPositionStays: false);
			RectTransform obj2 = (RectTransform)obj.transform;
			obj2.anchorMin = Vector2.zero;
			obj2.anchorMax = Vector2.one;
			obj2.offsetMin = Vector2.zero;
			obj2.offsetMax = Vector2.zero;
			Image component = obj.GetComponent<Image>();
			component.raycastTarget = false;
			component.sprite = EnsureVignetteSprite();
			component.type = Image.Type.Simple;
			component.preserveAspect = false;
			component.color = new Color(0.78f, 0.025f, 0.018f, 1f);
		}

		private static Sprite EnsureVignetteSprite()
		{
			if (vignetteSprite != null)
			{
				return vignetteSprite;
			}
			Texture2D texture2D = new Texture2D(256, 256, TextureFormat.RGBA32, mipChain: false, linear: true)
			{
				name = "Smooth Damage Vignette",
				filterMode = FilterMode.Bilinear,
				wrapMode = TextureWrapMode.Clamp,
				hideFlags = HideFlags.HideAndDontSave
			};
			Color[] array = new Color[65536];
			for (int i = 0; i < 256; i++)
			{
				float num = Mathf.Abs(((float)i + 0.5f) / 256f * 2f - 1f);
				for (int j = 0; j < 256; j++)
				{
					float num2 = Mathf.Abs(((float)j + 0.5f) / 256f * 2f - 1f);
					float value = Mathf.Sqrt(num2 * num2 + num * num);
					float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.46f, 1.08f, value));
					array[i * 256 + j] = new Color(1f, 1f, 1f, a);
				}
			}
			texture2D.SetPixels(array);
			texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
			vignetteSprite = Sprite.Create(texture2D, new Rect(0f, 0f, 256f, 256f), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect);
			vignetteSprite.name = "Smooth Damage Vignette";
			vignetteSprite.hideFlags = HideFlags.HideAndDontSave;
			return vignetteSprite;
		}

		private void Begin(float strength)
		{
			peakAlpha = Mathf.Lerp(0.3f, 0.62f, Mathf.Clamp01(strength));
			startedAt = Time.unscaledTime;
			if (canvasGroup != null)
			{
				canvasGroup.alpha = peakAlpha;
			}
			base.enabled = true;
		}

		private void Update()
		{
			if (!ShouldRenderGameplayOverlay())
			{
				UpdateVisuals(0f);
				base.enabled = false;
				return;
			}
			float num = (GameplayPresentationSettings.ReducedMotion ? 0.21600002f : 0.3f);
			float num2 = Mathf.Clamp01((Time.unscaledTime - startedAt) / num);
			float num3 = 1f - Mathf.SmoothStep(0f, 1f, num2);
			UpdateVisuals(peakAlpha * num3);
			if (num2 >= 1f)
			{
				base.enabled = false;
			}
		}

		private void UpdateVisuals(float alpha)
		{
			if (canvasGroup != null)
			{
				canvasGroup.alpha = Mathf.Clamp01(alpha);
			}
		}
	}
}
