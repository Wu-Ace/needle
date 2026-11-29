using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	public sealed class HayGloveUpgradeStationMarker : MonoBehaviour
	{
		private static readonly HashSet<HayGloveUpgradeStationMarker> ActiveStations = new HashSet<HayGloveUpgradeStationMarker>();

		private static readonly Color UnaffordableLabelColor = new Color(1f, 0.48f, 0.48f, 1f);

		private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

		private static readonly int ColorId = Shader.PropertyToID("_Color");

		private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

		private static readonly int MetallicId = Shader.PropertyToID("_Metallic");

		private static readonly int CrewCustomizationEnabledId = Shader.PropertyToID("_CrewCustomizationEnabled");

		private static readonly int CrewPartOverrideId = Shader.PropertyToID("_CrewPartOverride");

		private static readonly int CrewGlovesColorId = Shader.PropertyToID("_CrewGlovesColor");

		[SerializeField]
		private bool backpackUpgrade;

		[SerializeField]
		private HayTool toolUpgrade;

		[SerializeField]
		private Collider interactionCollider;

		[SerializeField]
		private Transform displayVisual;

		[SerializeField]
		private TextMeshPro hoverLabel;

		private static HayGloveUpgradeStationMarker localHovered;

		private static Camera localCamera;

		private Renderer[] previewRenderers;

		private MaterialPropertyBlock previewPropertyBlock;

		private int appliedPreviewLevel = int.MinValue;

		private Vector3 displayBaseScale = Vector3.one;

		private float tierPulseStartedAt = float.NegativeInfinity;

		private int cachedLabelLevel = int.MinValue;

		private int cachedLabelPrice = int.MinValue;

		private bool cachedLabelHasNext;

		private string cachedLabelContent = string.Empty;

		private const float TierPulseDuration = 0.34f;

		public bool IsBackpackUpgrade => backpackUpgrade;

		public HayTool UpgradeTool => toolUpgrade;

		public bool IsToolUpgrade => CrewToolUpgradeBalance.Supports(toolUpgrade);

		public Collider InteractionCollider
		{
			get
			{
				if (!(interactionCollider != null))
				{
					return GetComponent<Collider>();
				}
				return interactionCollider;
			}
		}

		public Transform DisplayVisual
		{
			get
			{
				if (!(displayVisual != null))
				{
					return base.transform;
				}
				return displayVisual;
			}
		}

		public void ConfigureToolUpgrade(HayTool tool)
		{
			toolUpgrade = tool;
			appliedPreviewLevel = int.MinValue;
			Renderer[] componentsInChildren = GetComponentsInChildren<Renderer>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				componentsInChildren[i].SetPropertyBlock(null);
			}
		}

		public bool TryGetNextPrice(HaystackDirector director, out int price)
		{
			int num = ((!(director != null)) ? 1 : director.TargetPlayerCount);
			int num2 = ResolveAppliedLevel();
			bool result;
			if (IsToolUpgrade)
			{
				price = (CrewToolUpgradeBalance.PurchasesEnabled ? CrewToolUpgradeBalance.Price(toolUpgrade, num2, num) : 0);
				result = price > 0;
			}
			else
			{
				result = (backpackUpgrade ? BackpackUpgradeBalance.TryGetNextPrice(num2, num, out price) : HayGloveUpgradeBalance.TryGetNextPrice(num2, num, out price));
			}
			price = RoyaleEconomy.Price(price);
			return result;
		}

		public void ConfigureBackpack()
		{
			backpackUpgrade = true;
			appliedPreviewLevel = int.MinValue;
			Renderer[] componentsInChildren = GetComponentsInChildren<Renderer>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				componentsInChildren[i].SetPropertyBlock(null);
			}
		}

		private void Reset()
		{
			interactionCollider = GetComponent<Collider>();
		}

		private void Awake()
		{
			CaptureDisplayBaseScale();
			CachePreviewRenderers();
			ApplyPreviewTier(ResolveAppliedLevel(), force: true);
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetActiveStations()
		{
			ActiveStations.Clear();
		}

		internal static void CopyActiveStations(List<HayGloveUpgradeStationMarker> destination)
		{
			destination.Clear();
			foreach (HayGloveUpgradeStationMarker activeStation in ActiveStations)
			{
				if (activeStation != null && activeStation.isActiveAndEnabled)
				{
					destination.Add(activeStation);
				}
			}
		}

		private void OnEnable()
		{
			ActiveStations.Add(this);
			appliedPreviewLevel = int.MinValue;
		}

		private void OnValidate()
		{
			if (interactionCollider == null)
			{
				interactionCollider = GetComponent<Collider>();
			}
			if (hoverLabel == null)
			{
				hoverLabel = GetComponentInChildren<TextMeshPro>(includeInactive: true);
			}
			CachePreviewRenderers();
		}

		private void LateUpdate()
		{
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			int num = ResolveAppliedLevel();
			ApplyPreviewTier(num);
			TickTierPulse(num);
			bool num2 = localHovered == this && localCamera != null;
			if (hoverLabel != null && hoverLabel.gameObject.activeSelf)
			{
				hoverLabel.gameObject.SetActive(value: false);
			}
			if (!num2)
			{
				WorldAnchoredPurchaseLabel.Hide(this);
				return;
			}
			bool flag = TryGetNextPrice(activeLocalDirector, out var price);
			string labelContent = GetLabelContent(num, price, flag);
			Color color = ((flag && activeLocalDirector != null && activeLocalDirector.CrewCash < price) ? UnaffordableLabelColor : Color.white);
			if (hoverLabel != null)
			{
				hoverLabel.text = labelContent;
				hoverLabel.color = color;
			}
			Bounds bounds = ((previewRenderers != null && previewRenderers.Length != 0) ? previewRenderers[0].bounds : new Bounds(base.transform.position, Vector3.one * 0.3f));
			if (previewRenderers != null)
			{
				for (int i = 1; i < previewRenderers.Length; i++)
				{
					bounds.Encapsulate(previewRenderers[i].bounds);
				}
			}
			WorldAnchoredPurchaseLabel.Show(anchor: new Vector3(bounds.center.x, bounds.max.y + 0.07f, bounds.center.z), requestOwner: this, camera: localCamera, content: labelContent, color: color, preferredFont: (hoverLabel != null) ? hoverLabel.font : null);
		}

		private string GetLabelContent(int level, int price, bool hasNext)
		{
			if (IsToolUpgrade)
			{
				string text = GameLocalization.Format("{0} · Level {1}", HayToolNames.DisplayName(toolUpgrade), hasNext ? (level + 1) : level);
				return text + "\n" + GameLocalization.Text("For the whole crew") + "\n" + CrewToolUpgradeBalance.Effect(toolUpgrade, hasNext ? (level + 1) : level) + "\n<size=70%>" + (hasNext ? EconomyDisplay.MoneyText("[E] Upgrade · ${0:N0}", price) : GameLocalization.Text("Max level")) + "</size>";
			}
			if (backpackUpgrade)
			{
				string text2 = GameLocalization.Format("Backpack · Level {0}", level);
				string text3 = (hasNext ? GameLocalization.Format("Crew capacity: {0:0} → {1:0} kg", BackpackUpgradeBalance.Capacity(level), BackpackUpgradeBalance.Capacity(level + 1)) : GameLocalization.Format("Crew capacity: {0:0} kg", BackpackUpgradeBalance.Capacity(level)));
				return text2 + "\n" + GameLocalization.Text("For the whole crew") + "\n" + text3 + "\n<size=70%>" + (hasNext ? EconomyDisplay.MoneyText("[E] Upgrade · ${0:N0}", price) : GameLocalization.Text("Max level")) + "</size>";
			}
			string text4 = GameLocalization.Format("{0} · Level {1}", HayToolNames.DisplayName(HayTool.StrongGrip), hasNext ? (level + 1) : level);
			return text4 + "\n" + GameLocalization.Text("For the whole crew") + "\n<size=70%>" + (hasNext ? EconomyDisplay.MoneyText("[E] Upgrade · ${0:N0}", price) : GameLocalization.Text("Max level")) + "</size>";
		}

		private void OnDisable()
		{
			ActiveStations.Remove(this);
			if (localHovered == this)
			{
				ClearLocalHover();
			}
			if (hoverLabel != null)
			{
				hoverLabel.gameObject.SetActive(value: false);
			}
			WorldAnchoredPurchaseLabel.Hide(this);
		}

		public void Configure(Collider configuredCollider, Transform configuredVisual, TextMeshPro configuredHoverLabel)
		{
			interactionCollider = ((configuredCollider != null) ? configuredCollider : GetComponent<Collider>());
			displayVisual = configuredVisual;
			hoverLabel = configuredHoverLabel;
			if (hoverLabel != null)
			{
				hoverLabel.gameObject.SetActive(value: false);
			}
			CaptureDisplayBaseScale();
			CachePreviewRenderers();
			ApplyPreviewTier(ResolveAppliedLevel(), force: true);
		}

		private void CaptureDisplayBaseScale()
		{
			Transform transform = DisplayVisual;
			if (transform != null)
			{
				displayBaseScale = transform.localScale;
			}
		}

		private void CachePreviewRenderers()
		{
			Transform transform = ((displayVisual != null) ? displayVisual : base.transform);
			previewRenderers = ((transform != null) ? transform.GetComponentsInChildren<Renderer>(includeInactive: true) : Array.Empty<Renderer>());
			if (previewPropertyBlock == null)
			{
				previewPropertyBlock = new MaterialPropertyBlock();
			}
			appliedPreviewLevel = int.MinValue;
		}

		private void ApplyPreviewTier(int currentLevel, bool force = false)
		{
			currentLevel = HayGloveUpgradeBalance.NormalizeLevel(currentLevel);
			if (force || currentLevel != appliedPreviewLevel)
			{
				if (previewRenderers == null)
				{
					CachePreviewRenderers();
				}
				int num = appliedPreviewLevel;
				appliedPreviewLevel = currentLevel;
				if (!force && num >= 0 && currentLevel > num)
				{
					tierPulseStartedAt = Time.unscaledTime;
				}
				if (!backpackUpgrade && !IsToolUpgrade)
				{
					ApplyPreviewColor(HayGloveUpgradeBalance.GetStorePreviewColor(currentLevel));
				}
			}
		}

		private void TickTierPulse(int currentLevel)
		{
			Transform transform = DisplayVisual;
			if (transform == null)
			{
				return;
			}
			float num = Time.unscaledTime - tierPulseStartedAt;
			if (num < 0f || num >= 0.34f)
			{
				transform.localScale = displayBaseScale;
				if (num >= 0.34f && tierPulseStartedAt > float.NegativeInfinity)
				{
					tierPulseStartedAt = float.NegativeInfinity;
					if (!backpackUpgrade && !IsToolUpgrade)
					{
						ApplyPreviewColor(HayGloveUpgradeBalance.GetStorePreviewColor(currentLevel));
					}
				}
			}
			else
			{
				float num2 = Mathf.Sin(Mathf.Clamp01(num / 0.34f) * MathF.PI);
				float num3 = (GameplayPresentationSettings.ReducedMotion ? 0f : num2);
				transform.localScale = displayBaseScale * (1f + num3 * 0.1f);
				Color a = HayGloveUpgradeBalance.GetStorePreviewColor(currentLevel);
				if (!backpackUpgrade && !IsToolUpgrade)
				{
					ApplyPreviewColor(Color.Lerp(a, Color.white, num2 * 0.48f));
				}
			}
		}

		private void ApplyPreviewColor(Color color)
		{
			for (int i = 0; i < previewRenderers.Length; i++)
			{
				Renderer renderer = previewRenderers[i];
				if (!(renderer == null))
				{
					previewPropertyBlock.Clear();
					renderer.GetPropertyBlock(previewPropertyBlock);
					previewPropertyBlock.SetColor(BaseColorId, color);
					previewPropertyBlock.SetColor(ColorId, color);
					previewPropertyBlock.SetFloat(SmoothnessId, 0.18f);
					previewPropertyBlock.SetFloat(MetallicId, 0.04f);
					previewPropertyBlock.SetFloat(CrewCustomizationEnabledId, 1f);
					previewPropertyBlock.SetFloat(CrewPartOverrideId, 1f);
					previewPropertyBlock.SetColor(CrewGlovesColorId, color);
					renderer.SetPropertyBlock(previewPropertyBlock);
				}
			}
		}

		private int ResolveAppliedLevel()
		{
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			if (IsToolUpgrade)
			{
				if (!(activeLocalDirector != null))
				{
					return 0;
				}
				return activeLocalDirector.ToolUpgradeLevel(toolUpgrade);
			}
			if (backpackUpgrade)
			{
				if (!(activeLocalDirector != null))
				{
					return 0;
				}
				return activeLocalDirector.BackpackUpgradeLevel;
			}
			if (!(activeLocalDirector != null))
			{
				return 0;
			}
			return activeLocalDirector.GloveUpgradeLevel;
		}

		public static void PublishLocalHover(HayGloveUpgradeStationMarker marker, Camera camera)
		{
			if (localHovered != null && localHovered != marker)
			{
				if (localHovered.hoverLabel != null)
				{
					localHovered.hoverLabel.gameObject.SetActive(value: false);
				}
				WorldAnchoredPurchaseLabel.Hide(localHovered);
			}
			localHovered = marker;
			localCamera = ((marker != null) ? camera : null);
		}

		public static void ClearLocalHover()
		{
			HayGloveUpgradeStationMarker hayGloveUpgradeStationMarker = localHovered;
			localHovered = null;
			localCamera = null;
			if (!(hayGloveUpgradeStationMarker == null))
			{
				if (hayGloveUpgradeStationMarker.hoverLabel != null)
				{
					hayGloveUpgradeStationMarker.hoverLabel.gameObject.SetActive(value: false);
				}
				WorldAnchoredPurchaseLabel.Hide(hayGloveUpgradeStationMarker);
			}
		}

		public static bool TryGetLocalHovered(out HayGloveUpgradeStationMarker marker)
		{
			marker = localHovered;
			if (marker != null)
			{
				return marker.isActiveAndEnabled;
			}
			return false;
		}
	}
}
