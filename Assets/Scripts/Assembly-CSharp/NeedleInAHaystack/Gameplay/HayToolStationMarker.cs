using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	public sealed class HayToolStationMarker : MonoBehaviour
	{
		private static readonly HashSet<HayToolStationMarker> ActiveStations = new HashSet<HayToolStationMarker>();

		private const float PurchaseReactionSeconds = 0.24f;

		private static readonly Color UnaffordableLabelColor = new Color(1f, 0.48f, 0.48f, 1f);

		[SerializeField]
		private HayTool tool = HayTool.Pitchfork;

		[SerializeField]
		private Collider interactionCollider;

		[SerializeField]
		private bool purchaseDisplay;

		[SerializeField]
		private Transform displayVisual;

		[SerializeField]
		private TextMeshPro hoverLabel;

		private static HayToolStationMarker localHovered;

		private static Camera localHoverCamera;

		private GameObject cachedBoundsRoot;

		private Renderer[] cachedBoundsRenderers;

		private Transform purchaseReactionVisual;

		private Vector3 purchaseReactionBasePosition;

		private Vector3 purchaseReactionBaseScale;

		private float purchaseReactionStartedAt = float.NegativeInfinity;

		private int cachedLabelTool = -1;

		private int cachedLabelPrice = int.MinValue;

		private string cachedLabelContent = string.Empty;

		private const string SolidDisplayName = "Display solid";

		public HayTool Tool => tool;

		public bool IsPurchaseDisplay => purchaseDisplay;

		public Transform DisplayVisual
		{
			get
			{
				if (!(displayVisual != null))
				{
					return ResolveDisplayVisual();
				}
				return displayVisual;
			}
		}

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

		internal static void CreateFanDisplay(Transform market, Collider template)
		{
			var station = new GameObject("Fan Purchase Display");
			station.SetActive(false);
			station.transform.SetParent(market, false);
			station.transform.position = template.bounds.center;
			station.layer = template.gameObject.layer;

			var collider = station.AddComponent<BoxCollider>();
			collider.size = new Vector3(1.25f, 1.4f, 1.25f);
			collider.isTrigger = true;

			var visual = new GameObject("Fan Preview").transform;
			visual.SetParent(station.transform, false);
			var marker = station.AddComponent<HayToolStationMarker>();
			marker.tool = HayTool.Fan;
			marker.purchaseDisplay = true;
			marker.interactionCollider = collider;
			marker.displayVisual = visual;
			station.SetActive(true);
		}

		private void Reset()
		{
			interactionCollider = GetComponent<Collider>();
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetActiveStations()
		{
			ActiveStations.Clear();
		}

		internal static void CopyActiveStations(List<HayToolStationMarker> destination)
		{
			destination.Clear();
			foreach (HayToolStationMarker activeStation in ActiveStations)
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
			if (Application.isPlaying)
			{
				MakeDisplayVolumeWalkable();
				EnsureSolidDisplay();
			}
		}

		private void EnsureSolidDisplay()
		{
			if (!purchaseDisplay)
			{
				return;
			}
			Transform transform = DisplayVisual;
			if (transform == null || transform == base.transform)
			{
				return;
			}
			Transform transform2 = transform.Find("Display solid");
			Collider[] componentsInChildren = transform.GetComponentsInChildren<Collider>(includeInactive: true);
			foreach (Collider collider in componentsInChildren)
			{
				if (!collider.isTrigger && collider.enabled && (transform2 == null || collider.transform != transform2))
				{
					return;
				}
			}
			Matrix4x4 worldToLocalMatrix = transform.worldToLocalMatrix;
			bool flag = false;
			Bounds bounds = default;
			Renderer[] componentsInChildren2 = transform.GetComponentsInChildren<Renderer>(includeInactive: false);
			foreach (Renderer renderer in componentsInChildren2)
			{
				if (!renderer.enabled || renderer.GetComponent<TMP_Text>() != null || renderer is ParticleSystemRenderer || renderer is TrailRenderer || renderer is LineRenderer)
				{
					continue;
				}
				Bounds bounds2 = ((renderer is SkinnedMeshRenderer skinnedMeshRenderer) ? skinnedMeshRenderer.localBounds : ((renderer.TryGetComponent<MeshFilter>(out var component) && component.sharedMesh != null) ? component.sharedMesh.bounds : default(Bounds)));
				if (bounds2.size == Vector3.zero)
				{
					continue;
				}
				Matrix4x4 matrix4x = worldToLocalMatrix * renderer.transform.localToWorldMatrix;
				for (int j = 0; j < 8; j++)
				{
					Vector3 vector = matrix4x.MultiplyPoint3x4(bounds2.center + Vector3.Scale(bounds2.extents, new Vector3(((j & 1) != 0) ? 1 : (-1), ((j & 2) != 0) ? 1 : (-1), ((j & 4) != 0) ? 1 : (-1))));
					if (!flag)
					{
						bounds = new Bounds(vector, Vector3.zero);
						flag = true;
					}
					else
					{
						bounds.Encapsulate(vector);
					}
				}
			}
			if (flag)
			{
				if (transform2 == null)
				{
					transform2 = new GameObject("Display solid").transform;
					transform2.SetParent(transform, worldPositionStays: false);
				}
				transform2.gameObject.layer = transform.gameObject.layer;
				if (!transform2.TryGetComponent<BoxCollider>(out var component2))
				{
					component2 = transform2.gameObject.AddComponent<BoxCollider>();
				}
				component2.isTrigger = false;
				component2.center = bounds.center;
				component2.size = Vector3.Max(bounds.size, Vector3.one * 0.04f);
			}
		}

		private void MakeDisplayVolumeWalkable()
		{
			if (purchaseDisplay)
			{
				Collider collider = InteractionCollider;
				if (collider != null && collider.gameObject == base.gameObject && !collider.isTrigger && !(collider is MeshCollider { convex: false }))
				{
					collider.isTrigger = true;
				}
			}
		}

		private void OnValidate()
		{
			if (!HaystackBalance.IsValidTool(tool))
			{
				tool = HayTool.Pitchfork;
			}
			if (interactionCollider == null)
			{
				interactionCollider = GetComponent<Collider>();
			}
			if (displayVisual == null)
			{
				displayVisual = ResolveDisplayVisual();
			}
			if (hoverLabel == null)
			{
				hoverLabel = GetComponentInChildren<TextMeshPro>(includeInactive: true);
			}
		}

		private void LateUpdate()
		{
			UpdatePurchaseReaction();
			bool num = purchaseDisplay && localHovered == this && localHoverCamera != null;
			if (hoverLabel != null && hoverLabel.gameObject.activeSelf)
			{
				hoverLabel.gameObject.SetActive(value: false);
			}
			if (!num)
			{
				WorldAnchoredPurchaseLabel.Hide(this);
				return;
			}
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			int targetPlayerCount = ((activeLocalDirector != null) ? activeLocalDirector.TargetPlayerCount : 4);
			int toolPrice = activeLocalDirector ? activeLocalDirector.MarketPrice(tool) : HaystackBalance.GetToolPrice(tool, targetPlayerCount);
			Color color = ((activeLocalDirector != null && activeLocalDirector.CrewCash < toolPrice) ? UnaffordableLabelColor : Color.white);
			Transform transform = DisplayVisual;
			Bounds bounds = CalculateVisualBoundsCached((transform != null) ? transform.gameObject : base.gameObject);
			Vector3 anchor = new Vector3(bounds.center.x, bounds.max.y + 0.07f, bounds.center.z);
			string text = GetLabelContent(toolPrice);
			if (activeLocalDirector != null && !activeLocalDirector.FactoryItemUnlocked(tool))
			{
				string text2 = activeLocalDirector.FactoryUnlockHint(tool);
				if (!string.IsNullOrEmpty(text2))
				{
					text = text + "\n" + text2;
					color = UnaffordableLabelColor;
				}
			}
			WorldAnchoredPurchaseLabel.Show(this, localHoverCamera, anchor, text, color, (hoverLabel != null) ? hoverLabel.font : null);
		}

		private string GetLabelContent(int price)
		{
			if (cachedLabelTool == (int)tool && cachedLabelPrice == price && !string.IsNullOrEmpty(cachedLabelContent))
			{
				return cachedLabelContent;
			}
			cachedLabelTool = (int)tool;
			cachedLabelPrice = price;
			string arg = ((tool == HayTool.Conveyor) ? "CONVEYOR BELT" : ((tool == HayTool.Shredder) ? "Hay shredder" : (AutomationBalance.IsBlueprint(tool) ? AutomationBalance.Name(tool) : HayToolNames.UpperDisplayName(tool))));
			cachedLabelContent = $"{arg}  ${EconomyDisplay.Money(price)}\n<size=70%>[E] BUY</size>";
			return cachedLabelContent;
		}

		private void OnDisable()
		{
			ActiveStations.Remove(this);
			RestorePurchaseReaction();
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

		public void Configure(HayTool configuredTool, Collider configuredCollider)
		{
			tool = ((!HaystackBalance.IsValidTool(configuredTool)) ? HayTool.Pitchfork : configuredTool);
			cachedLabelTool = -1;
			cachedLabelPrice = int.MinValue;
			cachedLabelContent = string.Empty;
			interactionCollider = ((configuredCollider != null) ? configuredCollider : GetComponent<Collider>());
			purchaseDisplay = false;
		}

		public void ConfigureMarketDisplay(HayTool configuredTool, Collider configuredCollider)
		{
			ConfigureMarketDisplay(configuredTool, configuredCollider, null, null);
		}

		public void ConfigureMarketDisplay(HayTool configuredTool, Collider configuredCollider, Transform configuredVisual, TextMeshPro configuredHoverLabel)
		{
			Configure(configuredTool, configuredCollider);
			purchaseDisplay = true;
			displayVisual = ((configuredVisual != null) ? configuredVisual : ResolveDisplayVisual());
			cachedBoundsRoot = null;
			cachedBoundsRenderers = null;
			hoverLabel = configuredHoverLabel;
			if (hoverLabel != null)
			{
				hoverLabel.gameObject.SetActive(value: false);
			}
			if (Application.isPlaying && base.isActiveAndEnabled)
			{
				EnsureSolidDisplay();
			}
		}

		public static void PublishLocalHover(HayToolStationMarker marker, Camera camera)
		{
			if (localHovered != null && localHovered != marker)
			{
				if (localHovered.hoverLabel != null)
				{
					localHovered.hoverLabel.gameObject.SetActive(value: false);
				}
				WorldAnchoredPurchaseLabel.Hide(localHovered);
			}
			localHovered = ((marker != null && marker.purchaseDisplay) ? marker : null);
			localHoverCamera = ((localHovered != null) ? camera : null);
		}

		public static void ClearLocalHover()
		{
			HayToolStationMarker hayToolStationMarker = localHovered;
			localHovered = null;
			localHoverCamera = null;
			if (!(hayToolStationMarker == null))
			{
				if (hayToolStationMarker.hoverLabel != null)
				{
					hayToolStationMarker.hoverLabel.gameObject.SetActive(value: false);
				}
				WorldAnchoredPurchaseLabel.Hide(hayToolStationMarker);
			}
		}

		public static bool TryGetLocalHovered(out HayToolStationMarker marker)
		{
			marker = localHovered;
			if (marker != null && marker.isActiveAndEnabled)
			{
				return marker.purchaseDisplay;
			}
			return false;
		}

		internal static void PlayPurchaseReaction(HayTool purchasedTool, Vector3 stationWorldPosition)
		{
			HayToolStationMarker[] array = UnityEngine.Object.FindObjectsByType<HayToolStationMarker>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
			HayToolStationMarker hayToolStationMarker = null;
			float num = float.PositiveInfinity;
			foreach (HayToolStationMarker hayToolStationMarker2 in array)
			{
				if (!(hayToolStationMarker2 == null) && hayToolStationMarker2.purchaseDisplay && hayToolStationMarker2.tool == purchasedTool)
				{
					float sqrMagnitude = (hayToolStationMarker2.transform.position - stationWorldPosition).sqrMagnitude;
					if (!(sqrMagnitude >= num))
					{
						hayToolStationMarker = hayToolStationMarker2;
						num = sqrMagnitude;
					}
				}
			}
			hayToolStationMarker?.BeginPurchaseReaction();
		}

		private void BeginPurchaseReaction()
		{
			Transform transform = DisplayVisual;
			if (!(transform == null) && !(transform == base.transform))
			{
				if (purchaseReactionVisual != transform || float.IsNegativeInfinity(purchaseReactionStartedAt))
				{
					RestorePurchaseReaction();
					purchaseReactionVisual = transform;
					purchaseReactionBasePosition = transform.localPosition;
					purchaseReactionBaseScale = transform.localScale;
				}
				purchaseReactionStartedAt = Time.unscaledTime;
			}
		}

		private void UpdatePurchaseReaction()
		{
			if (!(purchaseReactionVisual == null) && !float.IsNegativeInfinity(purchaseReactionStartedAt))
			{
				float num = Mathf.Clamp01((Time.unscaledTime - purchaseReactionStartedAt) / 0.24f);
				if (GameplayPresentationSettings.ReducedMotion)
				{
					num = 1f;
				}
				float num2 = Mathf.Sin(num * MathF.PI);
				purchaseReactionVisual.localPosition = purchaseReactionBasePosition + Vector3.up * (num2 * 0.035f);
				purchaseReactionVisual.localScale = purchaseReactionBaseScale * (1f + num2 * 0.035f);
				if (num >= 1f)
				{
					RestorePurchaseReaction();
				}
			}
		}

		private void RestorePurchaseReaction()
		{
			if (purchaseReactionVisual != null)
			{
				purchaseReactionVisual.localPosition = purchaseReactionBasePosition;
				purchaseReactionVisual.localScale = purchaseReactionBaseScale;
			}
			purchaseReactionVisual = null;
			purchaseReactionStartedAt = float.NegativeInfinity;
		}

		private Transform ResolveDisplayVisual()
		{
			Transform transform = base.transform.Find(tool.ToString() + " Preview");
			if (transform != null)
			{
				return transform;
			}
			foreach (Transform item in base.transform)
			{
				if (item.name.EndsWith(" Preview", StringComparison.Ordinal))
				{
					return item;
				}
			}
			return null;
		}

		private Bounds CalculateVisualBoundsCached(GameObject root)
		{
			if (cachedBoundsRoot != root || cachedBoundsRenderers == null)
			{
				cachedBoundsRoot = root;
				Renderer[] componentsInChildren = root.GetComponentsInChildren<Renderer>(includeInactive: true);
				List<Renderer> list = new List<Renderer>(componentsInChildren.Length);
				foreach (Renderer renderer in componentsInChildren)
				{
					if (!(renderer == null) && renderer.enabled && renderer.gameObject.activeInHierarchy && !(renderer.GetComponent<TMP_Text>() != null) && !(renderer is ParticleSystemRenderer) && !(renderer is TrailRenderer) && !(renderer is LineRenderer))
					{
						list.Add(renderer);
					}
				}
				cachedBoundsRenderers = list.ToArray();
			}
			Renderer[] array = cachedBoundsRenderers;
			if (array.Length == 0)
			{
				return new Bounds(root.transform.position, Vector3.one * 0.2f);
			}
			Bounds bounds = array[0].bounds;
			for (int j = 1; j < array.Length; j++)
			{
				bounds.Encapsulate(array[j].bounds);
			}
			return bounds;
		}
	}
}
