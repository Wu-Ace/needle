using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class MenuPlaneFlyby : MonoBehaviour
	{
		public const float DefaultInitialDelaySeconds = 3.5f;

		public const float DefaultFlybySpeedMetersPerSecond = 24f;

		public const float DefaultSmokeTrailScale = 1.7f;

		private const float EngineVolume = 0.7f;

		private const float EngineFadeSeconds = 0.65f;

		private const float EngineMinimumDistance = 8f;

		private const float EngineMaximumDistance = 120f;

		private static readonly Vector2 DefaultViewportStart = new Vector2(-0.18f, 0.8f);

		private static readonly Vector2 DefaultViewportEnd = new Vector2(1.18f, 0.84f);

		public static readonly Vector2 DefaultViewportControl = new Vector2(0.48f, 1.02f);

		[Header("References")]
		[SerializeField]
		private Camera routeCamera;

		[Tooltip("A child containing the decorative supply-plane prefab. The child is disabled outside the pass.")]
		[SerializeField]
		private Transform planeVisual;

		[SerializeField]
		[HideInInspector]
		private bool planeVisualExplicitlyConfigured;

		[Tooltip("The same spatial engine loop used by the in-game supply plane.")]
		[SerializeField]
		private AudioClip planeEngineLoopClip;

		[Header("Timeline (unscaled seconds)")]
		[SerializeField]
		[Min(0f)]
		private float initialDelaySeconds = 3.5f;

		[SerializeField]
		[Min(0.01f)]
		private float flybySpeedMetersPerSecond = 24f;

		[Header("Camera-relative route")]
		[SerializeField]
		private Vector2 viewportStart = new Vector2(-0.18f, 0.8f);

		[Tooltip("Quadratic Bezier control point in viewport space. Raise Y for a broader arc.")]
		[SerializeField]
		private Vector2 viewportControl = new Vector2(0.48f, 1.02f);

		[SerializeField]
		private Vector2 viewportEnd = new Vector2(1.18f, 0.84f);

		[SerializeField]
		[Min(0.1f)]
		private float routeDepth = 22f;

		[SerializeField]
		[Range(0.5f, 3f)]
		private float smokeTrailScale = 1.7f;

		private double enabledAtUnscaledTime;

		private AudioSource planeEngineSource;

		private float planeEngineLevel;

		public Camera RouteCamera => routeCamera;

		public Transform PlaneVisual => planeVisual;

		public AudioClip PlaneEngineLoopClip => planeEngineLoopClip;

		public float InitialDelaySeconds => initialDelaySeconds;

		public float FlybySpeedMetersPerSecond => flybySpeedMetersPerSecond;

		public float FlybyDurationSeconds => CalculateFlybyDurationSeconds();

		public Vector2 ViewportStart => viewportStart;

		public Vector2 ViewportControl => viewportControl;

		public Vector2 ViewportEnd => viewportEnd;

		public float RouteDepth => routeDepth;

		public float SmokeTrailScale => smokeTrailScale;

		public double EnabledAtUnscaledTime => enabledAtUnscaledTime;

		public bool IsConfigured
		{
			get
			{
				if (ResolveCamera() != null)
				{
					return ResolvePlaneVisual() != null;
				}
				return false;
			}
		}

		public void Configure(Camera configuredCamera, Transform configuredPlaneVisual)
		{
			routeCamera = configuredCamera;
			planeVisualExplicitlyConfigured = true;
			planeVisual = ((configuredPlaneVisual != null && configuredPlaneVisual != base.transform && configuredPlaneVisual.IsChildOf(base.transform)) ? configuredPlaneVisual : null);
			HidePlane();
		}

		public void ConfigureEngineAudio(AudioClip configuredEngineLoop)
		{
			planeEngineLoopClip = configuredEngineLoop;
			if (planeEngineSource != null)
			{
				planeEngineSource.clip = global::RecoveryAudio.Resolve(planeEngineLoopClip);
			}
			PrepareEngineAudio();
		}

		public void ConfigureFlightProfile(float speedMetersPerSecond, Vector2 controlPoint, float configuredSmokeTrailScale)
		{
			flybySpeedMetersPerSecond = Mathf.Max(0.01f, speedMetersPerSecond);
			viewportControl = controlPoint;
			smokeTrailScale = Mathf.Clamp(configuredSmokeTrailScale, 0.5f, 3f);
		}

		public void RestartTimeline()
		{
			enabledAtUnscaledTime = Time.unscaledTimeAsDouble;
			HidePlane();
			StopPlaneEngineImmediate();
		}

		private void Awake()
		{
			ResolveCamera();
			ResolvePlaneVisual();
			PrepareEngineAudio();
		}

		private void OnEnable()
		{
			RestartTimeline();
		}

		private void OnDisable()
		{
			HidePlane();
			StopPlaneEngineImmediate();
		}

		private void OnValidate()
		{
			initialDelaySeconds = Mathf.Max(0f, initialDelaySeconds);
			flybySpeedMetersPerSecond = Mathf.Max(0.01f, flybySpeedMetersPerSecond);
			routeDepth = Mathf.Max(0.1f, routeDepth);
			smokeTrailScale = Mathf.Clamp(smokeTrailScale, 0.5f, 3f);
			if (viewportStart == viewportEnd)
			{
				viewportStart = DefaultViewportStart;
				viewportEnd = DefaultViewportEnd;
			}
		}

		private void Update()
		{
			ApplyElapsedTime(Time.unscaledTimeAsDouble - enabledAtUnscaledTime);
		}

		public void ApplyElapsedTime(double elapsedSeconds)
		{
			Transform transform = ResolvePlaneVisual();
			Camera camera = ResolveCamera();
			if (transform == null || camera == null || !TryEvaluateTimeline(elapsedSeconds, out var normalizedFlyby))
			{
				HidePlane();
				return;
			}
			Vector3 position = EvaluateWorldPosition(normalizedFlyby);
			Quaternion rotation = EvaluateWorldRotation(normalizedFlyby);
			transform.SetPositionAndRotation(position, rotation);
			if (!transform.gameObject.activeSelf)
			{
				transform.gameObject.SetActive(value: true);
			}
			PlaneSmokeTrail.SetEmitting(transform, active: true, smokeTrailScale);
			UpdatePlaneEngineAudio(flying: true, normalizedFlyby, position);
		}

		public bool TryEvaluateTimeline(double elapsedSeconds, out float normalizedFlyby)
		{
			normalizedFlyby = 0f;
			if (elapsedSeconds < (double)initialDelaySeconds)
			{
				return false;
			}
			double num = elapsedSeconds - (double)initialDelaySeconds;
			float num2 = CalculateFlybyDurationSeconds();
			if (num >= (double)num2)
			{
				return false;
			}
			normalizedFlyby = Mathf.Clamp01((float)(num / (double)num2));
			return true;
		}

		public float CalculateFlybyDurationSeconds()
		{
			float num = CalculateRouteLengthMeters();
			return Mathf.Max(0.01f, num / Mathf.Max(0.01f, flybySpeedMetersPerSecond));
		}

		public float CalculateRouteLengthMeters()
		{
			float num = 0f;
			Vector3 a = EvaluateWorldPosition(0f);
			for (int i = 1; i <= 24; i++)
			{
				Vector3 vector = EvaluateWorldPosition((float)i / 24f);
				num += Vector3.Distance(a, vector);
				a = vector;
			}
			return num;
		}

		public Vector3 EvaluateWorldPosition(float normalizedFlyby)
		{
			Camera camera = ResolveCamera();
			if (camera == null)
			{
				return base.transform.position;
			}
			float z = Mathf.Max(routeDepth, camera.nearClipPlane + 0.1f);
			float num = Mathf.Clamp01(normalizedFlyby);
			float num2 = 1f - num;
			Vector2 vector = num2 * num2 * viewportStart + 2f * num2 * num * viewportControl + num * num * viewportEnd;
			return camera.ViewportToWorldPoint(new Vector3(vector.x, vector.y, z));
		}

		public Vector3 EvaluateWorldTangent(float normalizedFlyby)
		{
			Camera camera = ResolveCamera();
			if (camera == null)
			{
				return base.transform.forward;
			}
			float z = Mathf.Max(routeDepth, camera.nearClipPlane + 0.1f);
			float num = Mathf.Clamp01(normalizedFlyby);
			float num2 = 1f - num;
			Vector2 vector = num2 * num2 * viewportStart + 2f * num2 * num * viewportControl + num * num * viewportEnd;
			Vector2 vector2 = 2f * num2 * (viewportControl - viewportStart) + 2f * num * (viewportEnd - viewportControl);
			Vector3 vector3 = camera.ViewportToWorldPoint(new Vector3(vector.x, vector.y, z));
			Vector3 vector4 = camera.ViewportToWorldPoint(new Vector3(vector.x + vector2.x, vector.y + vector2.y, z)) - vector3;
			if (!(vector4.sqrMagnitude > 1E-06f))
			{
				return camera.transform.right;
			}
			return vector4.normalized;
		}

		public Quaternion EvaluateWorldRotation(float normalizedFlyby)
		{
			Vector3 vector = EvaluateWorldTangent(normalizedFlyby);
			Vector3 vector2 = Vector3.ProjectOnPlane(Vector3.up, vector);
			if (vector2.sqrMagnitude < 1E-06f)
			{
				Camera camera = ResolveCamera();
				vector2 = ((camera != null) ? Vector3.ProjectOnPlane(camera.transform.up, vector) : Vector3.ProjectOnPlane(Vector3.forward, vector));
			}
			if (vector2.sqrMagnitude < 1E-06f)
			{
				vector2 = Vector3.ProjectOnPlane(Vector3.forward, vector);
			}
			if (vector2.sqrMagnitude < 1E-06f)
			{
				vector2 = Vector3.ProjectOnPlane(Vector3.right, vector);
			}
			return Quaternion.LookRotation(vector, vector2.normalized);
		}

		private Camera ResolveCamera()
		{
			if (routeCamera == null)
			{
				routeCamera = Camera.main;
			}
			return routeCamera;
		}

		private Transform ResolvePlaneVisual()
		{
			if (planeVisual != null && planeVisual != base.transform && planeVisual.IsChildOf(base.transform))
			{
				return planeVisual;
			}
			planeVisual = null;
			if (planeVisualExplicitlyConfigured)
			{
				return null;
			}
			if (base.transform.childCount > 0)
			{
				planeVisual = base.transform.GetChild(0);
			}
			return planeVisual;
		}

		private void HidePlane()
		{
			Transform transform = ResolvePlaneVisual();
			if (transform != null)
			{
				PlaneSmokeTrail.SetEmitting(transform, active: false);
				if (transform.gameObject.activeSelf)
				{
					transform.gameObject.SetActive(value: false);
				}
			}
			UpdatePlaneEngineAudio(flying: false, 0f, Vector3.zero);
		}

		private void PrepareEngineAudio()
		{
			if (!(planeEngineLoopClip == null) && Application.isPlaying)
			{
				planeEngineLoopClip.LoadAudioData();
				EnsurePlaneEngineSource();
			}
		}

		private void UpdatePlaneEngineAudio(bool flying, float normalizedFlyby, Vector3 position)
		{
			float num = 0f;
			if (flying)
			{
				float num2 = CalculateFlybyDurationSeconds();
				float num3 = Mathf.Clamp(0.65f / num2, 0.01f, 0.45f);
				num = Mathf.Clamp01(normalizedFlyby / num3) * Mathf.Clamp01((1f - normalizedFlyby) / num3);
			}
			if (num <= 0f && planeEngineLevel <= 0f)
			{
				return;
			}
			AudioSource audioSource = EnsurePlaneEngineSource();
			if (audioSource == null)
			{
				return;
			}
			if (flying)
			{
				audioSource.transform.position = position;
			}
			planeEngineLevel = Mathf.MoveTowards(planeEngineLevel, num, Time.unscaledDeltaTime / 0.65f);
			if (planeEngineLevel <= 0f)
			{
				audioSource.volume = 0f;
				if (audioSource.isPlaying)
				{
					audioSource.Stop();
				}
			}
			else
			{
				if (!audioSource.isPlaying)
				{
					audioSource.Play();
				}
				GameplaySfxPlayback.ApplyLoopVolume(audioSource, 0.7f * planeEngineLevel);
			}
		}

		private AudioSource EnsurePlaneEngineSource()
		{
			if (planeEngineSource != null)
			{
				return planeEngineSource;
			}
			if (planeEngineLoopClip == null || !Application.isPlaying)
			{
				return null;
			}
			GameObject gameObject = new GameObject("Menu Supply Plane Engine Audio");
			gameObject.transform.SetParent(base.transform, worldPositionStays: false);
			planeEngineSource = gameObject.AddComponent<AudioSource>();
			GameplaySfxPlayback.ConfigureSpatialLoopSource(planeEngineSource, 8f, 120f);
			planeEngineSource.clip = global::RecoveryAudio.Resolve(planeEngineLoopClip);
			planeEngineSource.volume = 0f;
			return planeEngineSource;
		}

		private void StopPlaneEngineImmediate()
		{
			planeEngineLevel = 0f;
			if (!(planeEngineSource == null))
			{
				planeEngineSource.volume = 0f;
				if (planeEngineSource.isPlaying)
				{
					planeEngineSource.Stop();
				}
			}
		}
	}
}
