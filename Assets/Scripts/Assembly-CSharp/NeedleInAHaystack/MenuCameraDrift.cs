using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack
{
	[DefaultExecutionOrder(-50)]
	[DisallowMultipleComponent]
	public sealed class MenuCameraDrift : MonoBehaviour
	{
		private struct ChildRest
		{
			public Transform Transform;

			public Vector3 LocalPosition;

			public Quaternion LocalRotation;
		}

		public const string MenuSceneName = "Lobby";

		public const string MenuCameraName = "Lobby Camera";

		public const float DefaultPeriodSeconds = 48f;

		public const float DefaultLateralMeters = 0.13f;

		public const float DefaultVerticalMeters = 0.03f;

		public const float DefaultFocusDistanceMeters = 3f;

		public const float RampInSeconds = 4f;

		public const float RampOutSeconds = 1.5f;

		public const float MaximumRevealWaitSeconds = 12f;

		internal const float MaximumClockStepSeconds = 0.1f;

		private const float RevealPollIntervalSeconds = 0.25f;

		[Tooltip("Seconds for one full left-right sweep. The vertical rise repeats twice per sweep.")]
		[SerializeField]
		[Min(8f)]
		private float periodSeconds = 48f;

		[Tooltip("Peak sideways travel from the authored position, in metres.")]
		[SerializeField]
		[Range(0f, 1.5f)]
		private float lateralMeters = 0.13f;

		[Tooltip("Peak vertical travel from the authored position, in metres.")]
		[SerializeField]
		[Range(0f, 0.3f)]
		private float verticalMeters = 0.03f;

		[Tooltip("Distance along the authored line of sight that stays centred while the camera drifts.")]
		[SerializeField]
		[Min(2f)]
		private float focusDistanceMeters = 3f;

		private ChildRest[] children = Array.Empty<ChildRest>();

		private bool initialized;

		private bool hasRest;

		private bool offsetWritten;

		private Vector3 restLocalPosition;

		private Quaternion restLocalRotation = Quaternion.identity;

		private Vector3 writtenLocalPosition;

		private Quaternion writtenLocalRotation = Quaternion.identity;

		private float cycleSeconds;

		private float weight;

		private bool revealed;

		private float enabledAt;

		private float nextRevealPollAt;

		private ProductionCanvasView canvasView;

		public float Weight => weight;

		public float CycleSeconds => cycleSeconds;

		public bool HasRevealed => revealed;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetSceneHook()
		{
			SceneManager.sceneLoaded -= HandleSceneLoaded;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
		private static void InstallSceneHook()
		{
			SceneManager.sceneLoaded -= HandleSceneLoaded;
			SceneManager.sceneLoaded += HandleSceneLoaded;
			Application.quitting -= RemoveSceneHook;
			Application.quitting += RemoveSceneHook;
		}

		private static void RemoveSceneHook()
		{
			SceneManager.sceneLoaded -= HandleSceneLoaded;
			Application.quitting -= RemoveSceneHook;
		}

		private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
		{
			AttachToMenuCamera(scene);
		}

		internal static MenuCameraDrift AttachToMenuCamera(Scene scene)
		{
			if (!Application.isPlaying || !scene.IsValid() || !scene.isLoaded || !string.Equals(scene.name, "Lobby", StringComparison.Ordinal))
			{
				return null;
			}
			Camera camera = FindMenuCamera(scene);
			if (camera == null)
			{
				return null;
			}
			MenuCameraDrift component = camera.GetComponent<MenuCameraDrift>();
			if (!(component != null))
			{
				return camera.gameObject.AddComponent<MenuCameraDrift>();
			}
			return component;
		}

		private static Camera FindMenuCamera(Scene scene)
		{
			Camera camera = null;
			GameObject[] rootGameObjects = scene.GetRootGameObjects();
			foreach (GameObject gameObject in rootGameObjects)
			{
				if (!(gameObject == null) && gameObject.TryGetComponent<Camera>(out var component))
				{
					if (string.Equals(gameObject.name, "Lobby Camera", StringComparison.Ordinal))
					{
						return component;
					}
					if (camera == null && gameObject.CompareTag("MainCamera"))
					{
						camera = component;
					}
				}
			}
			return camera;
		}

		public static Pose EvaluateOffset(float cycleSeconds, float amplitude)
		{
			return EvaluateOffset(cycleSeconds, amplitude, 48f, 0.13f, 0.03f, 3f);
		}

		public static Pose EvaluateOffset(float cycleSeconds, float amplitude, float periodSeconds, float lateralMeters, float verticalMeters, float focusDistanceMeters)
		{
			amplitude = Mathf.Clamp01(amplitude);
			float num = cycleSeconds / Mathf.Max(1f, periodSeconds) * (MathF.PI * 2f);
			Vector3 position = new Vector3(Mathf.Sin(num) * lateralMeters, Mathf.Sin(num * 2f) * verticalMeters, 0f) * amplitude;
			float num2 = Mathf.Max(0.5f, focusDistanceMeters);
			float y = Mathf.Atan2(0f - position.x, num2) * 57.29578f;
			float x = Mathf.Atan2(position.y, Mathf.Sqrt(num2 * num2 + position.x * position.x)) * 57.29578f;
			return new Pose(position, Quaternion.Euler(x, y, 0f));
		}

		internal static bool IsMotionAllowed()
		{
			if (GameplayPresentationSettings.ReducedMotion)
			{
				return false;
			}
			LocalPauseSettingsService instance = LocalPauseSettingsService.Instance;
			return ((instance != null) ? instance.EffectiveSettings : null)?.screenShake ?? true;
		}

		internal static float Ease(float value)
		{
			value = Mathf.Clamp01(value);
			return value * value * (3f - 2f * value);
		}

		private void OnEnable()
		{
			enabledAt = Time.unscaledTime;
			nextRevealPollAt = 0f;
		}

		private void OnDisable()
		{
			RestoreRestPose();
		}

		private void Update()
		{
			Step(Time.unscaledDeltaTime, ResolveRevealed(), IsMotionAllowed());
		}

		internal void Step(float unscaledDeltaTime, bool menuRevealed, bool motionAllowed)
		{
			EnsureInitialized();
			float num = Mathf.Clamp(unscaledDeltaTime, 0f, 0.1f);
			if (menuRevealed)
			{
				revealed = true;
			}
			float num2 = ((revealed & motionAllowed) ? 1f : 0f);
			float num3 = ((num2 > weight) ? 4f : 1.5f);
			weight = Mathf.MoveTowards(weight, num2, num / num3);
			if (revealed && weight > 0f)
			{
				cycleSeconds = Mathf.Repeat(cycleSeconds + num, Mathf.Max(1f, periodSeconds));
			}
			ApplyPose(Ease(weight));
		}

		internal void RestoreRestPose()
		{
			if (initialized && offsetWritten)
			{
				SyncRestWithExternalMoves();
				base.transform.SetLocalPositionAndRotation(restLocalPosition, restLocalRotation);
			}
			offsetWritten = false;
			weight = 0f;
			for (int i = 0; i < children.Length; i++)
			{
				Transform transform = children[i].Transform;
				if (transform != null && transform.parent == base.transform)
				{
					transform.SetLocalPositionAndRotation(children[i].LocalPosition, children[i].LocalRotation);
				}
			}
			initialized = false;
			hasRest = false;
		}

		private void EnsureInitialized()
		{
			if (!initialized)
			{
				initialized = true;
				int childCount = base.transform.childCount;
				if (children.Length != childCount)
				{
					children = new ChildRest[childCount];
				}
				for (int i = 0; i < childCount; i++)
				{
					Transform child = base.transform.GetChild(i);
					children[i] = new ChildRest
					{
						Transform = child,
						LocalPosition = child.localPosition,
						LocalRotation = child.localRotation
					};
				}
			}
		}

		private void ApplyPose(float amplitude)
		{
			if (!hasRest)
			{
				restLocalPosition = base.transform.localPosition;
				restLocalRotation = base.transform.localRotation;
				hasRest = true;
			}
			else if (offsetWritten)
			{
				SyncRestWithExternalMoves();
			}
			else
			{
				restLocalPosition = base.transform.localPosition;
				restLocalRotation = base.transform.localRotation;
			}
			if (amplitude <= 0f)
			{
				if (offsetWritten)
				{
					base.transform.SetLocalPositionAndRotation(restLocalPosition, restLocalRotation);
					offsetWritten = false;
					PlantChildren(Vector3.zero, Quaternion.identity);
				}
			}
			else
			{
				Pose pose = EvaluateOffset(cycleSeconds, amplitude, periodSeconds, lateralMeters, verticalMeters, focusDistanceMeters);
				writtenLocalPosition = restLocalPosition + restLocalRotation * pose.position;
				writtenLocalRotation = restLocalRotation * pose.rotation;
				base.transform.SetLocalPositionAndRotation(writtenLocalPosition, writtenLocalRotation);
				offsetWritten = true;
				PlantChildren(pose.position, pose.rotation);
			}
		}

		private void SyncRestWithExternalMoves()
		{
			Vector3 localPosition = base.transform.localPosition;
			Quaternion localRotation = base.transform.localRotation;
			if (localPosition != writtenLocalPosition)
			{
				restLocalPosition += localPosition - writtenLocalPosition;
			}
			if (localRotation != writtenLocalRotation)
			{
				restLocalRotation = localRotation * Quaternion.Inverse(writtenLocalRotation) * restLocalRotation;
			}
		}

		private void PlantChildren(Vector3 offsetPosition, Quaternion offsetRotation)
		{
			Quaternion quaternion = Quaternion.Inverse(offsetRotation);
			for (int i = 0; i < children.Length; i++)
			{
				Transform transform = children[i].Transform;
				if (!(transform == null) && !(transform.parent != base.transform))
				{
					transform.SetLocalPositionAndRotation(quaternion * (children[i].LocalPosition - offsetPosition), quaternion * children[i].LocalRotation);
				}
			}
		}

		private bool ResolveRevealed()
		{
			if (revealed)
			{
				return true;
			}
			float unscaledTime = Time.unscaledTime;
			if (unscaledTime - enabledAt >= 12f)
			{
				return true;
			}
			if (unscaledTime < nextRevealPollAt)
			{
				return false;
			}
			nextRevealPollAt = unscaledTime + 0.25f;
			if (canvasView == null)
			{
				canvasView = UnityEngine.Object.FindFirstObjectByType<ProductionCanvasView>(FindObjectsInactive.Include);
			}
			if (!(canvasView == null))
			{
				return canvasView.IsMainMenuScreenVisible;
			}
			return true;
		}
	}
}
