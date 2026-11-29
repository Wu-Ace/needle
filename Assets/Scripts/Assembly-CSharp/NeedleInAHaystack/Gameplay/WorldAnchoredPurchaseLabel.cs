using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	internal sealed class WorldAnchoredPurchaseLabel : MonoBehaviour
	{
		private enum FeedbackPulse : byte
		{
			None = 0,
			Pending = 1,
			Denied = 2,
			Success = 3
		}

		private const float ScreenLift = 3f;

		private const float VisibilityFadeSeconds = 0.11f;

		private const float SettleSeconds = 0.18f;

		private const float PulseSeconds = 0.28f;

		private static readonly Color SuccessColor = new Color(0.72f, 1f, 0.7f, 1f);

		private static readonly Color DeniedColor = new Color(1f, 0.38f, 0.38f, 1f);

		private static WorldAnchoredPurchaseLabel active;

		private static bool gameplayHudVisible = true;

		private CanvasGroup canvasGroup;

		private RectTransform canvasRect;

		private RectTransform labelRect;

		private TextMeshProUGUI label;

		private UnityEngine.Object owner;

		private Camera worldCamera;

		private Vector3 worldAnchor;

		private Vector2 projectedPosition;

		private Color baseColor = Color.white;

		private bool targetVisible;

		private float visibilityStartedAt = -1f;

		private float visibilityStartAlpha;

		private float settleStartedAt = -1f;

		private FeedbackPulse feedbackPulse;

		private float feedbackPulseStartedAt = -1f;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetSession()
		{
			active = null;
			gameplayHudVisible = true;
			WorldAnchoredPurchaseLabel[] array = Resources.FindObjectsOfTypeAll<WorldAnchoredPurchaseLabel>();
			foreach (WorldAnchoredPurchaseLabel worldAnchoredPurchaseLabel in array)
			{
				if (worldAnchoredPurchaseLabel.gameObject.scene.IsValid() || worldAnchoredPurchaseLabel.gameObject.hideFlags == HideFlags.DontSave)
				{
					worldAnchoredPurchaseLabel.ClearImmediately();
					UnityEngine.Object.DestroyImmediate(worldAnchoredPurchaseLabel.gameObject);
				}
			}
		}

		internal static void Show(UnityEngine.Object requestOwner, Camera camera, Vector3 anchor, string content, Color color, TMP_FontAsset preferredFont)
		{
			if (!gameplayHudVisible || requestOwner == null || camera == null || string.IsNullOrWhiteSpace(content))
			{
				Hide(requestOwner);
				return;
			}
			WorldAnchoredPurchaseLabel worldAnchoredPurchaseLabel = Ensure();
			worldAnchoredPurchaseLabel.owner = requestOwner;
			worldAnchoredPurchaseLabel.worldCamera = camera;
			worldAnchoredPurchaseLabel.worldAnchor = anchor;
			if (!string.Equals(worldAnchoredPurchaseLabel.label.text, content, StringComparison.Ordinal))
			{
				worldAnchoredPurchaseLabel.label.text = content;
			}
			worldAnchoredPurchaseLabel.baseColor = color;
			if (worldAnchoredPurchaseLabel.feedbackPulse == FeedbackPulse.None && worldAnchoredPurchaseLabel.label.color != color)
			{
				worldAnchoredPurchaseLabel.label.color = color;
			}
			TMP_FontAsset tMP_FontAsset = ((GameUiTypography.MainFont != null) ? GameUiTypography.MainFont : preferredFont);
			if (tMP_FontAsset != null && worldAnchoredPurchaseLabel.label.font != tMP_FontAsset)
			{
				worldAnchoredPurchaseLabel.label.font = tMP_FontAsset;
			}
			worldAnchoredPurchaseLabel.RefreshPresentation();
		}

		internal static void PulseAttempt(UnityEngine.Object requestOwner, bool affordable)
		{
			if (!(active == null) && !(requestOwner == null) && !(active.owner != requestOwner))
			{
				active.BeginFeedbackPulse(affordable ? FeedbackPulse.Pending : FeedbackPulse.Denied);
				if (!affordable)
				{
					GameplayEventSfx.PlayUiDenied();
				}
			}
		}

		internal static void PulseSuccess()
		{
			if (!(active == null) && !(active.owner == null))
			{
				active.BeginFeedbackPulse(FeedbackPulse.Success);
			}
		}

		internal static void Hide(UnityEngine.Object requestOwner)
		{
			if (!(active == null) && !(requestOwner == null) && !(active.owner != requestOwner))
			{
				active.owner = null;
				active.worldCamera = null;
				active.SetVisible(visible: false);
			}
		}

		internal static void SetGameplayVisibility(bool visible)
		{
			gameplayHudVisible = visible;
			if (!visible && active != null)
			{
				active.ClearImmediately();
			}
		}

		private void ClearImmediately()
		{
			owner = null;
			worldCamera = null;
			targetVisible = false;
			visibilityStartedAt = (settleStartedAt = (feedbackPulseStartedAt = -1f));
			feedbackPulse = FeedbackPulse.None;
			if (canvasGroup != null)
			{
				canvasGroup.alpha = 0f;
			}
			if (label != null)
			{
				label.text = string.Empty;
			}
			if (TryGetComponent<Canvas>(out var component))
			{
				component.enabled = false;
			}
		}

		private void OnDisable()
		{
			ClearImmediately();
		}

		private static WorldAnchoredPurchaseLabel Ensure()
		{
			if (active != null)
			{
				active.EnsureUsable();
				return active;
			}
			active = UnityEngine.Object.FindFirstObjectByType<WorldAnchoredPurchaseLabel>(FindObjectsInactive.Include);
			if (active != null)
			{
				active.EnsureUsable();
				return active;
			}
			GameObject obj = new GameObject("World Anchored Purchase Label", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
			UnityEngine.Object.DontDestroyOnLoad(obj);
			active = obj.AddComponent<WorldAnchoredPurchaseLabel>();
			active.EnsureUsable();
			return active;
		}

		private void EnsureUsable()
		{
			if (!base.gameObject.activeSelf)
			{
				base.gameObject.SetActive(value: true);
			}
			if (!base.enabled)
			{
				base.enabled = true;
			}
			if (label == null || canvasGroup == null || canvasRect == null || labelRect == null)
			{
				Build();
			}
			Canvas component = GetComponent<Canvas>();
			if (component != null && !component.enabled)
			{
				component.enabled = true;
			}
		}

		private void Awake()
		{
			if (active != null && active != this)
			{
				UnityEngine.Object.Destroy(base.gameObject);
				return;
			}
			active = this;
			Build();
			SetVisible(visible: false);
		}

		private void LateUpdate()
		{
			if (owner == null || worldCamera == null)
			{
				SetVisible(visible: false);
			}
			else
			{
				RefreshPresentation();
			}
			UpdateAnimation();
		}

		private void OnDestroy()
		{
			if (active == this)
			{
				active = null;
			}
		}

		private void Build()
		{
			Canvas component = GetComponent<Canvas>();
			component.renderMode = RenderMode.ScreenSpaceOverlay;
			component.overrideSorting = true;
			component.sortingOrder = 74;
			CanvasScaler component2 = GetComponent<CanvasScaler>();
			component2.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
			component2.referenceResolution = new Vector2(1920f, 1080f);
			component2.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
			component2.matchWidthOrHeight = 0.5f;
			canvasGroup = GetComponent<CanvasGroup>();
			canvasGroup.interactable = false;
			canvasGroup.blocksRaycasts = false;
			canvasGroup.alpha = 0f;
			canvasRect = (RectTransform)base.transform;
			Transform transform = base.transform.Find("Purchase Label");
			GameObject gameObject = ((transform != null) ? transform.gameObject : new GameObject("Purchase Label", typeof(RectTransform)));
			if (transform == null)
			{
				gameObject.transform.SetParent(base.transform, worldPositionStays: false);
			}
			labelRect = (RectTransform)gameObject.transform;
			RectTransform rectTransform = labelRect;
			Vector2 anchorMin = (labelRect.anchorMax = new Vector2(0.5f, 0.5f));
			rectTransform.anchorMin = anchorMin;
			labelRect.pivot = new Vector2(0.5f, 0f);
			labelRect.sizeDelta = new Vector2(500f, 78f);
			label = gameObject.GetComponent<TextMeshProUGUI>() ?? gameObject.AddComponent<TextMeshProUGUI>();
			GameUiTypography.Apply(label);
			label.alignment = TextAlignmentOptions.Bottom;
			label.enableAutoSizing = true;
			label.fontSizeMin = 15f;
			label.fontSizeMax = 28f;
			label.fontStyle = FontStyles.Bold;
			label.textWrappingMode = TextWrappingModes.NoWrap;
			label.overflowMode = TextOverflowModes.Overflow;
			label.raycastTarget = false;
			HudOutline.Text(label);
		}

		private void RefreshPresentation()
		{
			if (DevAdminPanel.HideGameplayHud || worldCamera == null || !worldCamera.isActiveAndEnabled)
			{
				SetVisible(visible: false);
				return;
			}
			Vector3 vector = worldCamera.WorldToViewportPoint(worldAnchor);
			if (vector.z <= worldCamera.nearClipPlane || vector.x < 0f || vector.x > 1f || vector.y < 0f || vector.y > 1f)
			{
				SetVisible(visible: false);
				return;
			}
			Vector3 vector2 = worldCamera.WorldToScreenPoint(worldAnchor);
			if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, vector2, null, out var localPoint))
			{
				SetVisible(visible: false);
				return;
			}
			projectedPosition = localPoint;
			SetVisible(visible: true);
		}

		private void SetVisible(bool visible)
		{
			if (!(canvasGroup == null) && targetVisible != visible)
			{
				targetVisible = visible;
				visibilityStartAlpha = canvasGroup.alpha;
				visibilityStartedAt = Time.unscaledTime;
				if (visible)
				{
					settleStartedAt = Time.unscaledTime;
				}
			}
		}

		private void BeginFeedbackPulse(FeedbackPulse pulse)
		{
			feedbackPulse = pulse;
			feedbackPulseStartedAt = Time.unscaledTime;
		}

		private void UpdateAnimation()
		{
			if (canvasGroup == null || labelRect == null || label == null)
			{
				return;
			}
			float unscaledTime = Time.unscaledTime;
			if (visibilityStartedAt >= 0f)
			{
				float num = Mathf.Clamp01((unscaledTime - visibilityStartedAt) / 0.11f);
				float t = num * num * (3f - 2f * num);
				canvasGroup.alpha = Mathf.Lerp(visibilityStartAlpha, targetVisible ? 1f : 0f, t);
				if (num >= 1f)
				{
					visibilityStartedAt = -1f;
				}
			}
			float num2 = 0f;
			if (targetVisible && settleStartedAt >= 0f && !GameplayPresentationSettings.ReducedMotion)
			{
				float num3 = Mathf.Clamp01((unscaledTime - settleStartedAt) / 0.18f);
				float num4 = 1f - Mathf.Pow(1f - num3, 3f);
				num2 = (1f - num4) * 9f;
				if (num3 >= 1f)
				{
					settleStartedAt = -1f;
				}
			}
			labelRect.anchoredPosition = projectedPosition + Vector2.up * (3f + num2);
			Color color = baseColor;
			float num5 = 1f;
			if (feedbackPulse != FeedbackPulse.None && feedbackPulseStartedAt >= 0f)
			{
				float num6 = Mathf.Clamp01((unscaledTime - feedbackPulseStartedAt) / 0.28f);
				float num7 = Mathf.Sin(num6 * MathF.PI);
				Color b = feedbackPulse switch
				{
					FeedbackPulse.Denied => DeniedColor, 
					FeedbackPulse.Success => SuccessColor, 
					_ => Color.white, 
				};
				float t2 = ((feedbackPulse == FeedbackPulse.Pending) ? (num7 * 0.28f) : (num7 * 0.86f));
				color = Color.Lerp(baseColor, b, t2);
				if (!GameplayPresentationSettings.ReducedMotion)
				{
					num5 = 1f + num7 * ((feedbackPulse == FeedbackPulse.Denied) ? 0.055f : 0.075f);
				}
				if (num6 >= 1f)
				{
					feedbackPulse = FeedbackPulse.None;
					feedbackPulseStartedAt = -1f;
					color = baseColor;
					num5 = 1f;
				}
			}
			label.color = color;
			labelRect.localScale = Vector3.one * num5;
		}
	}
}
