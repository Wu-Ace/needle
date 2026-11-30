using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	public sealed class DroppedItemDots : MonoBehaviour
	{
		private sealed class RestState
		{
			public Vector3 position;

			public float since;
		}

		private struct GroundProbe
		{
			public Bounds Bounds;

			public bool Grounded;
		}

		internal const float Range = 22.5f;

		private const float DotSize = 5f;

		internal const float NeedleDotScale = 1.25f;

		private const float RestDelay = 3f;

		private const float FadeDuration = 0.6f;

		private readonly Dictionary<HandheldItem, RestState> resting = new Dictionary<HandheldItem, RestState>();

		private readonly Dictionary<HandheldItem, GroundProbe> groundProbes = new Dictionary<HandheldItem, GroundProbe>();

		private readonly List<HandheldItem> staleResting = new List<HandheldItem>();

		private readonly HashSet<HandheldItem> trackedItems = new HashSet<HandheldItem>();

		private readonly RaycastHit[] groundHits = new RaycastHit[8];

		private const int MaximumDots = 128;

		private static readonly List<Collider> markerColliders = new List<Collider>(16);

		private static readonly List<Renderer> markerRenderers = new List<Renderer>(16);

		private readonly List<(HandheldItem item, float distance)> candidates = new List<(HandheldItem, float)>();

		private readonly List<Graphic> dots = new List<Graphic>();

		private Graphic template;

		private RectTransform parent;

		private Canvas canvas;

		private bool visible;

		private float nextScan;

		public void Configure(Transform crosshair, bool show)
		{
			if (template == null && crosshair != null)
			{
				template = crosshair.GetComponent<Graphic>();
				parent = crosshair.parent as RectTransform;
				canvas = crosshair.GetComponentInParent<Canvas>();
			}
			visible = show;
			if (!show)
			{
				HideFrom(0);
			}
		}

		internal static float DistanceAlpha(float distance)
		{
			return Mathf.Clamp01((22.5f - distance) / 10f) * 0.85f;
		}

		internal static bool IsNeedle(HandheldItem item)
		{
			if (FullGameFeatures.Enabled)
			{
				if (item is HayPiecePickup hayPiecePickup)
				{
					return hayPiecePickup.IsNeedle;
				}
				return false;
			}
			return false;
		}

		private static bool Eligible(HandheldItem item)
		{
			Bounds bounds;
			return Eligible(item, out bounds);
		}

		private static bool Eligible(HandheldItem item, out Bounds bounds)
		{
			bounds = default;
			if (item == null || !item.IsSpawned || !item.isActiveAndEnabled || !item.IsWorldPickup || item is RockFindItem || item is PigNpcItem || item.TryGetComponent<IAnimalToolTarget>(out var _))
			{
				return false;
			}
			if (item is HayInventoryWorldItem { ToolActive: not false })
			{
				return false;
			}
			if (item is CarrotFindItem { IsPlanted: not false } || item is BuriedFindItem { IsBuriedAnchored: not false })
			{
				return false;
			}
			return TryGetMarkerBounds(item, out bounds);
		}

		internal static bool TryGetMarkerBounds(HandheldItem item, out Bounds bounds)
		{
			bounds = default;
			if (item == null)
			{
				return false;
			}
			bool flag = false;
			item.GetComponentsInChildren(includeInactive: false, markerColliders);
			foreach (Collider markerCollider in markerColliders)
			{
				if (!(markerCollider == null) && markerCollider.enabled && !markerCollider.isTrigger && markerCollider.gameObject.activeInHierarchy)
				{
					if (!flag)
					{
						bounds = markerCollider.bounds;
						flag = true;
					}
					else
					{
						bounds.Encapsulate(markerCollider.bounds);
					}
				}
			}
			markerColliders.Clear();
			if (flag)
			{
				return true;
			}
			item.GetComponentsInChildren(includeInactive: false, markerRenderers);
			foreach (Renderer markerRenderer in markerRenderers)
			{
				if (!(markerRenderer == null) && markerRenderer.enabled && markerRenderer.gameObject.activeInHierarchy)
				{
					if (!flag)
					{
						bounds = markerRenderer.bounds;
						flag = true;
					}
					else
					{
						bounds.Encapsulate(markerRenderer.bounds);
					}
				}
			}
			markerRenderers.Clear();
			return flag;
		}

		private bool IsRestingOnGround(HandheldItem item, Bounds bounds)
		{
			if (item.Body != null && (item.Body.linearVelocity.sqrMagnitude > 0.01f || item.Body.angularVelocity.sqrMagnitude > 0.04f))
			{
				return false;
			}
			if (groundProbes.TryGetValue(item, out var value) && value.Bounds == bounds)
			{
				return value.Grounded;
			}
			bool flag = ProbeGroundBelow(item, bounds);
			groundProbes[item] = new GroundProbe
			{
				Bounds = bounds,
				Grounded = flag
			};
			return flag;
		}

		private bool ProbeGroundBelow(HandheldItem item, Bounds bounds)
		{
			int num = Physics.RaycastNonAlloc(new Vector3(bounds.center.x, bounds.min.y + 0.04f, bounds.center.z), Vector3.down, groundHits, 0.14f, -1, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit = groundHits[i];
				if (!(raycastHit.collider == null) && !raycastHit.transform.IsChildOf(item.transform) && !(raycastHit.normal.y < 0.5f) && !(raycastHit.rigidbody != null) && !(raycastHit.transform.GetComponentInParent<HandheldItem>() != null))
				{
					return true;
				}
			}
			return false;
		}

		private float RestAlpha(HandheldItem item, Bounds bounds)
		{
			if (!IsRestingOnGround(item, bounds))
			{
				resting.Remove(item);
				return 0f;
			}
			if (!resting.TryGetValue(item, out var value))
			{
				value = new RestState
				{
					position = item.transform.position,
					since = Time.unscaledTime
				};
				resting.Add(item, value);
			}
			if ((item.transform.position - value.position).sqrMagnitude > 0.0001f)
			{
				value.position = item.transform.position;
				value.since = Time.unscaledTime;
			}
			return Mathf.Clamp01((Time.unscaledTime - value.since - 3f) / 0.6f);
		}

		private void LateUpdate()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			NetworkObject networkObject = ((!(singleton != null)) ? null : singleton.LocalClient?.PlayerObject);
			PhysicsPlayerController physicsPlayerController = ((networkObject != null) ? networkObject.GetComponent<PhysicsPlayerController>() : null);
			Camera camera = ((physicsPlayerController != null) ? physicsPlayerController.ViewCamera : null);
			if (!visible || template == null || parent == null || camera == null || !physicsPlayerController.AcceptGameplayInput)
			{
				HideFrom(0);
				return;
			}
			Vector3 position = camera.transform.position;
			if (Time.unscaledTime >= nextScan)
			{
				nextScan = Time.unscaledTime + 0.5f;
				candidates.Clear();
				groundProbes.Clear();
				foreach (NetworkObject spawnedObjects in singleton.SpawnManager.SpawnedObjectsList)
				{
					if (!(spawnedObjects == null) && spawnedObjects.TryGetComponent<HandheldItem>(out var component))
					{
						float sqrMagnitude = (component.transform.position - position).sqrMagnitude;
						if (sqrMagnitude <= 506.25f && Eligible(component))
						{
							candidates.Add((component, sqrMagnitude));
						}
					}
				}
				candidates.Sort(((HandheldItem item, float distance) a, (HandheldItem item, float distance) b) => a.distance.CompareTo(b.distance));
				if (candidates.Count > 128)
				{
					candidates.RemoveRange(128, candidates.Count - 128);
				}
				for (int num = candidates.Count - 1; num >= 0; num--)
				{
					HandheldItem item = candidates[num].item;
					if (!TryGetMarkerBounds(item, out var bounds))
					{
						candidates.RemoveAt(num);
					}
					else
					{
						Vector3 vector = new Vector3(bounds.center.x, bounds.max.y + 0.16f, bounds.center.z) - position;
						if (Physics.Raycast(position, vector.normalized, out var hitInfo, vector.magnitude, -1, QueryTriggerInteraction.Ignore) && !hitInfo.transform.IsChildOf(item.transform) && hitInfo.transform.GetComponentInParent<PhysicsPlayerController>() != physicsPlayerController)
						{
							candidates.RemoveAt(num);
						}
					}
				}
				trackedItems.Clear();
				foreach (var candidate in candidates)
				{
					trackedItems.Add(candidate.item);
				}
				staleResting.Clear();
				foreach (KeyValuePair<HandheldItem, RestState> item3 in resting)
				{
					if (!trackedItems.Contains(item3.Key))
					{
						staleResting.Add(item3.Key);
					}
				}
				foreach (HandheldItem item4 in staleResting)
				{
					resting.Remove(item4);
				}
			}
			int num2 = 0;
			foreach (var candidate2 in candidates)
			{
				HandheldItem item2 = candidate2.item;
				if (!Eligible(item2, out var bounds2))
				{
					resting.Remove(item2);
					continue;
				}
				Vector3 vector2 = new Vector3(bounds2.center.x, bounds2.max.y + 0.16f, bounds2.center.z);
				Vector3 vector3 = camera.WorldToScreenPoint(vector2);
				bool flag = IsNeedle(item2);
				float num3 = DistanceAlpha(Vector3.Distance(position, vector2)) * (flag ? 1f : RestAlpha(item2, bounds2));
				if (vector3.z <= 0f || num3 <= 0f || vector3.x < 0f || vector3.x > (float)Screen.width || vector3.y < 0f || vector3.y > (float)Screen.height)
				{
					continue;
				}
				if (num2 == dots.Count)
				{
					Graphic graphic = Object.Instantiate(template, parent);
					for (int num4 = graphic.transform.childCount - 1; num4 >= 0; num4--)
					{
						GameObject obj = graphic.transform.GetChild(num4).gameObject;
						obj.SetActive(value: false);
						Object.Destroy(obj);
					}
					graphic.name = "Dropped item dot";
					graphic.raycastTarget = false;
					graphic.rectTransform.localScale = Vector3.one;
					RectTransform rectTransform = graphic.rectTransform;
					Vector2 anchorMin = (graphic.rectTransform.anchorMax = new Vector2(0.5f, 0.5f));
					rectTransform.anchorMin = anchorMin;
					graphic.rectTransform.pivot = new Vector2(0.5f, 0.5f);
					dots.Add(graphic);
				}
				Graphic graphic2 = dots[num2++];
				graphic2.gameObject.SetActive(value: true);
				graphic2.rectTransform.sizeDelta = Vector2.one * (flag ? 6.25f : 5f);
				Color color = template.color;
				color.a = num3;
				graphic2.color = color;
				if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, vector3, (canvas.renderMode == RenderMode.ScreenSpaceOverlay) ? null : canvas.worldCamera, out var localPoint))
				{
					graphic2.rectTransform.localPosition = new Vector3(localPoint.x, localPoint.y, 0f);
				}
			}
			HideFrom(num2);
		}

		private void HideFrom(int start)
		{
			for (int i = start; i < dots.Count; i++)
			{
				if (dots[i] != null)
				{
					dots[i].gameObject.SetActive(value: false);
				}
			}
		}

		private void OnDisable()
		{
			HideFrom(0);
			resting.Clear();
			groundProbes.Clear();
		}

		private void OnDestroy()
		{
			foreach (Graphic dot in dots)
			{
				if (dot != null)
				{
					Object.Destroy(dot.gameObject);
				}
			}
		}
	}
}
