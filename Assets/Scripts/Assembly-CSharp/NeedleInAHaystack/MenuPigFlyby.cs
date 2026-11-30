using System;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class MenuPigFlyby : MonoBehaviour
	{
		public const float DefaultInitialDelaySeconds = 10f;

		public const float DefaultRepeatIntervalSeconds = 300f;

		public const float DefaultHopDurationSeconds = 0.7f;

		public const int DefaultHopCount = 12;

		public const float DefaultHopHeight = 0.72f;

		public const float DefaultGroundClearance = 0.09f;

		public const float DefaultRouteDepth = 4f;

		public static readonly Vector2 DefaultViewportStart = new Vector2(-0.24f, 0.135f);

		public static readonly Vector2 DefaultViewportEnd = new Vector2(1.24f, 0.135f);

		[Header("References")]
		[SerializeField]
		private Camera routeCamera;

		[Tooltip("VisualRoot cloned from the existing stylized pig prefab. No gameplay components are used.")]
		[SerializeField]
		private Transform pigVisual;

		[SerializeField]
		private Transform proceduralVisual;

		[Header("Timeline (unscaled seconds)")]
		[SerializeField]
		[Min(0f)]
		private float initialDelaySeconds = 10f;

		[SerializeField]
		[Min(1f)]
		private float repeatIntervalSeconds = 300f;

		[SerializeField]
		[HideInInspector]
		private float hopDurationSeconds = 0.7f;

		[SerializeField]
		[HideInInspector]
		private int hopCount = 12;

		[Header("Camera-relative route")]
		[SerializeField]
		private Vector2 viewportStart = new Vector2(-0.24f, 0.135f);

		[SerializeField]
		private Vector2 viewportEnd = new Vector2(1.24f, 0.135f);

		[SerializeField]
		[Min(0.1f)]
		private float routeDepth = 4f;

		[SerializeField]
		[HideInInspector]
		private float hopHeight = 0.72f;

		[SerializeField]
		[Min(0f)]
		private float groundClearance = 0.09f;

		private double enabledAtUnscaledTime;

		private Vector3 proceduralRestPosition;

		private Quaternion proceduralRestRotation = Quaternion.identity;

		private Vector3 proceduralRestScale = Vector3.one;

		private bool proceduralRestCached;

		private Terrain routeTerrain;

		private float visualGroundOffset = 0.42f;

		private bool visualGroundOffsetCached;

		private PigGrazingRig walkingRig;

		private double previousWalkElapsed = double.NaN;

		private bool crossingSfxPlayed;

		private ProductionCanvasView canvasView;

		private bool visibleMenuClockStarted;

		public Camera RouteCamera => routeCamera;

		public Transform PigVisual => pigVisual;

		public Transform ProceduralVisual => proceduralVisual;

		public float InitialDelaySeconds => initialDelaySeconds;

		public float RepeatIntervalSeconds => repeatIntervalSeconds;

		public float HopDurationSeconds => hopDurationSeconds;

		public int HopCount => hopCount;

		public float CrossingDurationSeconds => (float)Mathf.Max(1, hopCount) * Mathf.Max(0.1f, hopDurationSeconds);

		public Vector2 ViewportStart => viewportStart;

		public Vector2 ViewportEnd => viewportEnd;

		public float RouteDepth => routeDepth;

		public float HopHeight => hopHeight;

		public float GroundClearance => groundClearance;

		public float VisualGroundOffset => visualGroundOffset;

		public bool IsConfigured
		{
			get
			{
				if (ResolveCamera() != null)
				{
					return ResolvePigVisual() != null;
				}
				return false;
			}
		}

		public void Configure(Camera configuredCamera, Transform configuredPigVisual)
		{
			routeCamera = configuredCamera;
			pigVisual = ((configuredPigVisual != null && configuredPigVisual != base.transform && configuredPigVisual.IsChildOf(base.transform)) ? configuredPigVisual : null);
			routeDepth = 4f;
			groundClearance = 0.09f;
			routeTerrain = null;
			if (pigVisual != null)
			{
				Renderer[] componentsInChildren = pigVisual.GetComponentsInChildren<Renderer>(includeInactive: true);
				for (int i = 0; i < componentsInChildren.Length; i++)
				{
					componentsInChildren[i].allowOcclusionWhenDynamic = false;
				}
			}
			proceduralVisual = null;
			proceduralRestCached = false;
			visualGroundOffsetCached = false;
			CacheProceduralRestPose();
			CacheVisualGroundOffset();
			HidePig();
		}

		public void ConfigureTiming(float configuredInitialDelay, float configuredRepeatInterval)
		{
			initialDelaySeconds = Mathf.Max(0f, configuredInitialDelay);
			repeatIntervalSeconds = Mathf.Max(CrossingDurationSeconds + 0.1f, configuredRepeatInterval);
		}

		public void RestartTimeline()
		{
			enabledAtUnscaledTime = Time.unscaledTimeAsDouble;
			visibleMenuClockStarted = false;
			HidePig();
		}

		private void Awake()
		{
			ResolveCamera();
			ResolvePigVisual();
			CacheProceduralRestPose();
		}

		private void OnEnable()
		{
			RestartTimeline();
		}

		private void OnDisable()
		{
			HidePig();
		}

		private void OnValidate()
		{
			initialDelaySeconds = Mathf.Max(0f, initialDelaySeconds);
			hopDurationSeconds = Mathf.Max(0.1f, hopDurationSeconds);
			hopCount = Mathf.Max(1, hopCount);
			repeatIntervalSeconds = Mathf.Max(CrossingDurationSeconds + 0.1f, repeatIntervalSeconds);
			routeDepth = Mathf.Max(0.1f, routeDepth);
			hopHeight = Mathf.Max(0f, hopHeight);
			groundClearance = Mathf.Max(0f, groundClearance);
			if (viewportEnd.x <= viewportStart.x)
			{
				viewportStart = DefaultViewportStart;
				viewportEnd = DefaultViewportEnd;
			}
		}

		private void Update()
		{
			if (!TryStartVisibleMenuClock())
			{
				HidePig();
			}
			else
			{
				ApplyElapsedTime(Time.unscaledTimeAsDouble - enabledAtUnscaledTime);
			}
		}

		private bool TryStartVisibleMenuClock()
		{
			if (visibleMenuClockStarted)
			{
				return true;
			}
			if (canvasView == null)
			{
				canvasView = UnityEngine.Object.FindFirstObjectByType<ProductionCanvasView>(FindObjectsInactive.Include);
			}
			if (canvasView != null && !canvasView.IsMainMenuScreenVisible)
			{
				return false;
			}
			enabledAtUnscaledTime = Time.unscaledTimeAsDouble;
			visibleMenuClockStarted = true;
			return true;
		}

		public void ApplyElapsedTime(double elapsedSeconds)
		{
			Transform transform = ResolvePigVisual();
			Camera camera = ResolveCamera();
			if (transform == null || camera == null || !TryEvaluateTimeline(elapsedSeconds, out var normalizedCrossing, out var _))
			{
				HidePig();
				return;
			}
			float travel = Mathf.Clamp01(normalizedCrossing);
			ResolveGroundContact(camera, travel, out var groundPoint, out var _);
			CacheVisualGroundOffset();
			Vector3 position = groundPoint + Vector3.up * (visualGroundOffset + groundClearance);
			Vector3 vector = Vector3.ProjectOnPlane(camera.transform.right, Vector3.up);
			if (vector.sqrMagnitude < 0.0001f)
			{
				vector = camera.transform.right;
			}
			Quaternion rotation = Quaternion.LookRotation(vector.normalized, Vector3.up);
			transform.SetPositionAndRotation(position, rotation);
			ApplyProceduralWalk(elapsedSeconds);
			if (!transform.gameObject.activeSelf)
			{
				transform.gameObject.SetActive(value: true);
			}
			if (!crossingSfxPlayed)
			{
				GameplayEventSfx.PlayAttached(GameplaySfxEvent.PigGrunt, transform, 1f, 0.58f);
				crossingSfxPlayed = true;
			}
		}

		public bool TryEvaluateTimeline(double elapsedSeconds, out float normalizedCrossing, out float normalizedHop)
		{
			normalizedCrossing = 0f;
			normalizedHop = 0f;
			if (elapsedSeconds < (double)initialDelaySeconds)
			{
				return false;
			}
			double num = elapsedSeconds - (double)initialDelaySeconds;
			double num2 = Mathf.Max(CrossingDurationSeconds + 0.1f, repeatIntervalSeconds);
			double num3 = num - Math.Floor(num / num2) * num2;
			double num4 = CrossingDurationSeconds;
			if (num3 < 0.0 || num3 >= num4)
			{
				return false;
			}
			normalizedCrossing = Mathf.Clamp01((float)(num3 / num4));
			float num5 = normalizedCrossing * (float)Mathf.Max(1, hopCount);
			normalizedHop = num5 - Mathf.Floor(num5);
			return true;
		}

		public float EvaluateTravel01(float normalizedCrossing, float normalizedHop)
		{
			return Mathf.Clamp01(normalizedCrossing);
		}

		private Camera ResolveCamera()
		{
			if (routeCamera == null)
			{
				routeCamera = Camera.main;
			}
			return routeCamera;
		}

		private Transform ResolvePigVisual()
		{
			if (pigVisual != null && pigVisual != base.transform && pigVisual.IsChildOf(base.transform))
			{
				return pigVisual;
			}
			pigVisual = ((base.transform.childCount > 0) ? base.transform.GetChild(0) : null);
			return pigVisual;
		}

		private void CacheProceduralRestPose()
		{
			if (proceduralRestCached)
			{
				return;
			}
			Transform transform = ResolvePigVisual();
			if (!(transform == null))
			{
				proceduralVisual = transform.Find("ProceduralVisual");
				if (proceduralVisual == null && transform.childCount > 0)
				{
					proceduralVisual = transform.GetChild(0);
				}
				if (!(proceduralVisual == null))
				{
					proceduralRestPosition = proceduralVisual.localPosition;
					proceduralRestRotation = proceduralVisual.localRotation;
					proceduralRestScale = proceduralVisual.localScale;
					proceduralRestCached = true;
				}
			}
		}

		private void CacheVisualGroundOffset()
		{
			if (visualGroundOffsetCached)
			{
				return;
			}
			Transform transform = ResolvePigVisual();
			if (transform == null)
			{
				return;
			}
			Renderer[] componentsInChildren = transform.GetComponentsInChildren<Renderer>(includeInactive: true);
			float num = float.PositiveInfinity;
			foreach (Renderer renderer in componentsInChildren)
			{
				if (!(renderer == null) && (walkingRig == null || !(renderer is SkinnedMeshRenderer)))
				{
					num = Mathf.Min(num, renderer.bounds.min.y);
				}
			}
			if (!float.IsPositiveInfinity(num))
			{
				visualGroundOffset = Mathf.Max(0.02f, transform.position.y - num);
			}
			visualGroundOffsetCached = true;
		}

		private void ResolveGroundContact(Camera camera, float travel01, out Vector3 groundPoint, out Vector3 groundNormal)
		{
			float z = Mathf.Max(routeDepth, camera.nearClipPlane + 0.1f);
			Vector2 vector = Vector2.LerpUnclamped(viewportStart, viewportEnd, travel01);
			Vector3 vector2 = camera.ViewportToWorldPoint(new Vector3(vector.x, vector.y, z));
			Terrain terrain = ResolveRouteTerrain(vector2);
			if (terrain == null || terrain.terrainData == null)
			{
				groundPoint = vector2;
				groundNormal = Vector3.up;
				return;
			}
			TerrainData terrainData = terrain.terrainData;
			Vector3 position = terrain.transform.position;
			float x = Mathf.Clamp01((vector2.x - position.x) / terrainData.size.x);
			float y = Mathf.Clamp01((vector2.z - position.z) / terrainData.size.z);
			groundPoint = new Vector3(vector2.x, terrain.SampleHeight(vector2) + position.y, vector2.z);
			groundNormal = terrainData.GetInterpolatedNormal(x, y);
			if (groundNormal.sqrMagnitude < 0.0001f)
			{
				groundNormal = Vector3.up;
			}
			else
			{
				groundNormal.Normalize();
			}
		}

		private Terrain ResolveRouteTerrain(Vector3 routePoint)
		{
			if (ContainsRoutePoint(routeTerrain, routePoint))
			{
				return routeTerrain;
			}
			Terrain[] activeTerrains = Terrain.activeTerrains;
			foreach (Terrain terrain in activeTerrains)
			{
				if (!(terrain == null) && !(terrain.gameObject.scene != base.gameObject.scene) && ContainsRoutePoint(terrain, routePoint))
				{
					routeTerrain = terrain;
					return routeTerrain;
				}
			}
			routeTerrain = null;
			return null;
		}

		private static bool ContainsRoutePoint(Terrain terrain, Vector3 point)
		{
			if (terrain == null || terrain.terrainData == null || !terrain.isActiveAndEnabled)
			{
				return false;
			}
			Vector3 position = terrain.transform.position;
			Vector3 size = terrain.terrainData.size;
			if (point.x >= position.x && point.x <= position.x + size.x && point.z >= position.z)
			{
				return point.z <= position.z + size.z;
			}
			return false;
		}

		private void ApplyProceduralWalk(double elapsedSeconds)
		{
			CacheProceduralRestPose();
			if (proceduralVisual == null)
			{
				return;
			}
			proceduralVisual.localPosition = proceduralRestPosition;
			proceduralVisual.localRotation = proceduralRestRotation;
			proceduralVisual.localScale = proceduralRestScale;
			if (walkingRig == null)
			{
				walkingRig = PigGrazingRig.Create(proceduralVisual);
				Renderer[] componentsInChildren = proceduralVisual.GetComponentsInChildren<Renderer>(includeInactive: true);
				for (int i = 0; i < componentsInChildren.Length; i++)
				{
					componentsInChildren[i].allowOcclusionWhenDynamic = false;
				}
			}
			double num = elapsedSeconds - previousWalkElapsed;
			bool flag = double.IsNaN(previousWalkElapsed) || num < 0.0 || num > 0.25;
			walkingRig?.UpdateWalk(!flag, flag, flag ? 0f : ((float)num));
			previousWalkElapsed = elapsedSeconds;
		}

		private void HidePig()
		{
			if (!double.IsNaN(previousWalkElapsed))
			{
				walkingRig?.UpdateWalk(moving: false, reset: true, 0f);
			}
			previousWalkElapsed = double.NaN;
			CacheProceduralRestPose();
			if (proceduralVisual != null)
			{
				proceduralVisual.localPosition = proceduralRestPosition;
				proceduralVisual.localRotation = proceduralRestRotation;
				proceduralVisual.localScale = proceduralRestScale;
			}
			Transform transform = ResolvePigVisual();
			if (transform != null && transform.gameObject.activeSelf)
			{
				transform.gameObject.SetActive(value: false);
			}
			crossingSfxPlayed = false;
		}
	}
}
