using System;
using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NeedleInAHaystack
{
	[DefaultExecutionOrder(1100)]
	[DisallowMultipleComponent]
	public sealed class MarketingStagingController : MonoBehaviour
	{
		public enum TransformMode : byte
		{
			Translate = 0,
			Rotate = 1
		}

		public enum TransformAxis : byte
		{
			X = 0,
			Y = 1,
			Z = 2
		}

		private sealed class StagedBodyState
		{
			public Rigidbody Body;

			public bool IsKinematic;

			public bool UseGravity;

			public RigidbodyConstraints Constraints;

			public RigidbodyInterpolation Interpolation;

			public CollisionDetectionMode CollisionDetectionMode;

			public Vector3 LinearVelocity;

			public Vector3 AngularVelocity;

			public bool WasSleeping;

			public bool PoseChanged;
		}

		private sealed class RaycastHitDistanceComparer : IComparer<RaycastHit>
		{
			public static readonly RaycastHitDistanceComparer Instance = new RaycastHitDistanceComparer();

			public int Compare(RaycastHit left, RaycastHit right)
			{
				return left.distance.CompareTo(right.distance);
			}
		}

		private const float MinimumTranslationStep = 0.0025f;

		private const float MaximumTranslationStep = 2f;

		private const float MinimumRotationStep = 0.1f;

		private const float MaximumRotationStep = 45f;

		private const float MinimumCameraSpeed = 0.5f;

		private const float MaximumCameraSpeed = 40f;

		private const float FastCameraMultiplier = 4f;

		private const float FineCameraMultiplier = 0.2f;

		private const float MinimumLookSensitivity = 0.005f;

		private const float MaximumLookSensitivity = 0.25f;

		private const float InitialNudgeRepeatDelay = 0.32f;

		private const float NudgeRepeatInterval = 0.055f;

		private const float PickDistance = 1000f;

		private const int CaptureWidth = 1920;

		private const int CaptureHeight = 1080;

		private const float CaptureFrameInterval = 1f / 30f;

		private static readonly Color XColor = new Color(0.96f, 0.18f, 0.16f, 1f);

		private static readonly Color YColor = new Color(0.24f, 0.92f, 0.3f, 1f);

		private static readonly Color ZColor = new Color(0.18f, 0.48f, 1f, 1f);

		private static readonly Rect WindowRect = new Rect(18f, 18f, 390f, 500f);

		private static MarketingStagingController active;

		[Header("Precise transform steps")]
		[SerializeField]
		[Min(0.0025f)]
		private float translationStep = 0.05f;

		[SerializeField]
		[Min(0.1f)]
		private float rotationStep = 1f;

		[Header("Camera")]
		[SerializeField]
		[Min(0.5f)]
		private float cameraSpeed = 5.5f;

		[SerializeField]
		[Range(0.005f, 0.25f)]
		private float lookSensitivity = 0.055f;

		[SerializeField]
		private LayerMask selectionLayers = -1;

		private readonly Dictionary<int, StagedBodyState> stagedBodies = new Dictionary<int, StagedBodyState>();

		private readonly RaycastHit[] pickHits = new RaycastHit[64];

		private readonly LineRenderer[] axisLines = new LineRenderer[3];

		private readonly Material[] axisMaterials = new Material[3];

		private PhysicsPlayerController player;

		private Camera sourceCamera;

		private Camera stagingCamera;

		private AudioListener sourceListener;

		private AudioListener stagingListener;

		private MarketingActorDirector marketingActors;

		private bool sourceCameraWasEnabled;

		private bool sourceListenerWasEnabled;

		private string sourceCameraTag;

		private Rigidbody selectedBody;

		private TransformMode transformMode;

		private TransformAxis transformAxis = TransformAxis.Y;

		private bool localSpace;

		private bool modeActive;

		private bool overlayVisible = true;

		private bool pointerOverPanel;

		private float yaw;

		private float pitch;

		private float nextNudgeTime;

		private int repeatingNudgeDirection;

		private string notice = string.Empty;

		private float noticeUntil;

		private Vector2 panelScroll;

		private Texture2D whiteTexture;

		private GUIStyle titleStyle;

		private GUIStyle labelStyle;

		private GUIStyle noticeStyle;

		private RenderTexture captureTexture;

		private bool recording;

		private float recordAccumulator;

		private double recordStartedAt;

		private string recordingFileName = string.Empty;

		public static bool IsActive
		{
			get
			{
				if (active != null)
				{
					return active.modeActive;
				}
				return false;
			}
		}

		public static bool IsDeveloperFeatureAvailable => DeveloperAccessPolicy.IsLocalDeveloper;

		public static string AvailabilityMessage
		{
			get
			{
				NetworkManager singleton = NetworkManager.Singleton;
				if (singleton != null && singleton.IsListening && !singleton.IsHost)
				{
					return "Host only while connected";
				}
				return "Ready (local developer tool)";
			}
		}

		public static bool IsAvailableOnThisPeer
		{
			get
			{
				if (!IsDeveloperFeatureAvailable)
				{
					return false;
				}
				NetworkManager singleton = NetworkManager.Singleton;
				if (!(singleton == null) && singleton.IsListening)
				{
					return singleton.IsHost;
				}
				return true;
			}
		}

		public bool ModeActive => modeActive;

		public int StagedBodyCount => stagedBodies.Count;

		public Rigidbody SelectedBody => selectedBody;

		public TransformMode Mode => transformMode;

		public TransformAxis Axis => transformAxis;

		public bool UsesLocalSpace => localSpace;

		public bool IsRecording => recording;

		public string RecordingFileName => recordingFileName;

		public float TranslationStep
		{
			get
			{
				return translationStep;
			}
			set
			{
				translationStep = Mathf.Clamp(value, 0.0025f, 2f);
			}
		}

		public float RotationStep
		{
			get
			{
				return rotationStep;
			}
			set
			{
				rotationStep = Mathf.Clamp(value, 0.1f, 45f);
			}
		}

		public float CameraSpeed
		{
			get
			{
				return cameraSpeed;
			}
			set
			{
				cameraSpeed = Mathf.Clamp(value, 0.5f, 40f);
			}
		}

		public float LookSensitivity
		{
			get
			{
				return lookSensitivity;
			}
			set
			{
				lookSensitivity = Mathf.Clamp(value, 0.005f, 0.25f);
			}
		}

		public static bool ToggleOn(GameObject componentHost)
		{
			if (!IsDeveloperFeatureAvailable || componentHost == null)
			{
				return false;
			}
			MarketingStagingController marketingStagingController = componentHost.GetComponent<MarketingStagingController>();
			if (marketingStagingController == null)
			{
				marketingStagingController = componentHost.AddComponent<MarketingStagingController>();
			}
			return marketingStagingController.Toggle();
		}

		public bool Toggle()
		{
			if (modeActive)
			{
				Exit();
				return false;
			}
			return Enter();
		}

		public bool Enter()
		{
			if (modeActive)
			{
				return true;
			}
			if (!IsAvailableOnThisPeer)
			{
				ShowNotice("MARKETING STAGING IS HOST ONLY");
				return false;
			}
			if (active != null && active != this)
			{
				active.Exit();
			}
			if (FilmCameraController.IsActive)
			{
				FilmCameraController.ExitActive();
			}
			player = ResolveLocalPlayer();
			sourceCamera = ((player != null && player.ViewCamera != null) ? player.ViewCamera : Camera.main);
			if (sourceCamera == null)
			{
				ShowNotice("NO LOCAL CAMERA AVAILABLE");
				return false;
			}
			CreateStagingCamera(sourceCamera);
			if (stagingCamera == null)
			{
				return false;
			}
			marketingActors = GetComponent<MarketingActorDirector>();
			if (marketingActors == null)
			{
				marketingActors = base.gameObject.AddComponent<MarketingActorDirector>();
			}
			marketingActors.Configure(player, stagingCamera);
			sourceCameraWasEnabled = sourceCamera.enabled;
			sourceListener = sourceCamera.GetComponent<AudioListener>();
			sourceListenerWasEnabled = sourceListener != null && sourceListener.enabled;
			if (player != null && player.IsOwner)
			{
				player.GetComponent<TwoHandGrabController>()?.ForceReleaseAllServer();
				player.SetFilmModeLocal(active: true);
			}
			else
			{
				sourceCamera.enabled = false;
				if (sourceListener != null)
				{
					sourceListener.enabled = false;
				}
			}
			modeActive = true;
			overlayVisible = true;
			active = this;
			Cursor.lockState = CursorLockMode.None;
			Cursor.visible = true;
			ShowNotice("MARKETING STAGING ENABLED");
			return true;
		}

		public void Exit()
		{
			if (!modeActive && active != this)
			{
				return;
			}
			StopRecording(announce: true);
			marketingActors?.LeaveStaging();
			RestoreAllStagedBodies(simultaneousFall: false);
			selectedBody = null;
			modeActive = false;
			if (active == this)
			{
				active = null;
			}
			DestroyAxisGizmo();
			if (player != null && player.IsOwner)
			{
				Cursor.lockState = CursorLockMode.Locked;
				Cursor.visible = false;
				player.SetFilmModeLocal(active: false);
				if (sourceCamera != null)
				{
					sourceCamera.enabled = sourceCameraWasEnabled;
				}
				if (sourceListener != null)
				{
					sourceListener.enabled = sourceListenerWasEnabled;
				}
			}
			else
			{
				if (sourceCamera != null)
				{
					sourceCamera.enabled = sourceCameraWasEnabled;
				}
				if (sourceListener != null)
				{
					sourceListener.enabled = sourceListenerWasEnabled;
				}
				Cursor.lockState = CursorLockMode.Locked;
				Cursor.visible = false;
			}
			if (sourceCamera != null && !string.IsNullOrEmpty(sourceCameraTag))
			{
				sourceCamera.tag = sourceCameraTag;
			}
			if (stagingCamera != null)
			{
				UnityEngine.Object.Destroy(stagingCamera.gameObject);
			}
			ReleaseCaptureResources();
			stagingCamera = null;
			stagingListener = null;
			sourceCamera = null;
			sourceListener = null;
			player = null;
		}

		public bool TryStageBody(Rigidbody target)
		{
			if (!modeActive)
			{
				return false;
			}
			if (!CanManipulate(target, out var rejection))
			{
				if (!string.IsNullOrEmpty(rejection))
				{
					ShowNotice(rejection);
				}
				return false;
			}
			int instanceID = target.GetInstanceID();
			if (!stagedBodies.ContainsKey(instanceID))
			{
				StagedBodyState value = new StagedBodyState
				{
					Body = target,
					IsKinematic = target.isKinematic,
					UseGravity = target.useGravity,
					Constraints = target.constraints,
					Interpolation = target.interpolation,
					CollisionDetectionMode = target.collisionDetectionMode,
					LinearVelocity = target.linearVelocity,
					AngularVelocity = target.angularVelocity,
					WasSleeping = target.IsSleeping()
				};
				stagedBodies.Add(instanceID, value);
				ReleaseCrewGrips(target);
				target.linearVelocity = Vector3.zero;
				target.angularVelocity = Vector3.zero;
				target.useGravity = false;
				target.isKinematic = true;
				target.interpolation = RigidbodyInterpolation.None;
			}
			selectedBody = target;
			EnsureAxisGizmo();
			ShowNotice("SELECTED  " + CleanObjectName(target.name));
			return true;
		}

		public bool TrySelectAtScreenPoint(Vector2 screenPoint)
		{
			if (!modeActive || stagingCamera == null)
			{
				return false;
			}
			Ray ray;
			if (stagingCamera.targetTexture != null)
			{
				Rect rect = AspectFitRect(Screen.width, Screen.height);
				if (!rect.Contains(screenPoint))
				{
					Deselect();
					return false;
				}
				Vector2 vector = new Vector2((screenPoint.x - rect.x) / Mathf.Max(1f, rect.width), (screenPoint.y - rect.y) / Mathf.Max(1f, rect.height));
				ray = stagingCamera.ViewportPointToRay(vector);
			}
			else
			{
				ray = stagingCamera.ScreenPointToRay(screenPoint);
			}
			int num = Physics.RaycastNonAlloc(ray, pickHits, 1000f, selectionLayers, QueryTriggerInteraction.Ignore);
			if (num <= 0)
			{
				Deselect();
				return false;
			}
			Array.Sort(pickHits, 0, num, RaycastHitDistanceComparer.Instance);
			RaycastHit raycastHit = pickHits[0];
			Rigidbody rigidbody = ((raycastHit.rigidbody != null) ? raycastHit.rigidbody : raycastHit.collider.GetComponentInParent<Rigidbody>());
			if (rigidbody == null)
			{
				Deselect();
				ShowNotice("THAT SCENE OBJECT HAS NO MOVABLE BODY");
				return false;
			}
			return TryStageBody(rigidbody);
		}

		public void Deselect()
		{
			selectedBody = null;
			SetAxisGizmoVisible(visible: false);
		}

		public void SetTransformMode(TransformMode value)
		{
			transformMode = value;
		}

		public void SetTransformAxis(TransformAxis value)
		{
			transformAxis = value;
		}

		public void SetLocalSpace(bool value)
		{
			localSpace = value;
		}

		public void SetOverlayVisible(bool value)
		{
			overlayVisible = value;
		}

		public bool NudgeSelected(int direction)
		{
			if (!modeActive || selectedBody == null || direction == 0)
			{
				return false;
			}
			if (!stagedBodies.TryGetValue(selectedBody.GetInstanceID(), out var value))
			{
				return false;
			}
			direction = ((direction > 0) ? 1 : (-1));
			Vector3 vector = AxisVector(transformAxis);
			if (transformMode == TransformMode.Translate)
			{
				Vector3 vector2 = (localSpace ? (selectedBody.rotation * vector) : vector);
				selectedBody.position += vector2 * (translationStep * (float)direction);
			}
			else
			{
				Quaternion quaternion = Quaternion.AngleAxis(rotationStep * (float)direction, vector);
				selectedBody.rotation = (localSpace ? (selectedBody.rotation * quaternion) : (quaternion * selectedBody.rotation));
			}
			value.PoseChanged = true;
			selectedBody.linearVelocity = Vector3.zero;
			selectedBody.angularVelocity = Vector3.zero;
			SnapNetworkPose(selectedBody);
			return true;
		}

		public void ReleaseAllStaged()
		{
			if (modeActive && CanAuthorWorld())
			{
				int count = stagedBodies.Count;
				RestoreAllStagedBodies(simultaneousFall: true);
				selectedBody = null;
				SetAxisGizmoVisible(visible: false);
				ShowNotice((count > 0) ? $"RELEASED {count} STAGED OBJECTS" : "NOTHING IS STAGED");
			}
		}

		public void FocusSelected()
		{
			if (!(selectedBody == null) && !(stagingCamera == null))
			{
				Bounds bounds = CalculateBodyBounds(selectedBody);
				float num = Mathf.Max(0.35f, bounds.extents.magnitude);
				float f = Mathf.Max(5f, stagingCamera.fieldOfView * 0.5f) * (MathF.PI / 180f);
				float num2 = Mathf.Max(num * 1.25f / Mathf.Tan(f), num * 2.2f);
				Vector3 forward = stagingCamera.transform.forward;
				if (forward.sqrMagnitude < 0.5f)
				{
					forward = Vector3.forward;
				}
				stagingCamera.transform.position = bounds.center - forward.normalized * num2;
				stagingCamera.transform.rotation = Quaternion.LookRotation((bounds.center - stagingCamera.transform.position).normalized, Vector3.up);
				ReadCameraAngles();
			}
		}

		private void CreateStagingCamera(Camera source)
		{
			GameObject gameObject = new GameObject("Marketing Staging Camera")
			{
				hideFlags = HideFlags.DontSave
			};
			stagingCamera = gameObject.AddComponent<Camera>();
			stagingCamera.CopyFrom(source);
			gameObject.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
			int num = LayerMask.NameToLayer("OwnerViewmodel");
			if (num >= 0)
			{
				stagingCamera.cullingMask &= ~(1 << num);
			}
			int num2 = LayerMask.NameToLayer("OwnerFirstPerson");
			if (num2 >= 0)
			{
				stagingCamera.cullingMask &= ~(1 << num2);
			}
			int num3 = LayerMask.NameToLayer("OwnerFirstPersonFeet");
			if (num3 >= 0)
			{
				stagingCamera.cullingMask &= ~(1 << num3);
			}
			int num4 = LayerMask.NameToLayer("OwnerBodyFilmed");
			if (num4 >= 0)
			{
				stagingCamera.cullingMask |= 1 << num4;
			}
			UniversalAdditionalCameraData universalAdditionalCameraData = source.GetUniversalAdditionalCameraData();
			UniversalAdditionalCameraData universalAdditionalCameraData2 = stagingCamera.GetUniversalAdditionalCameraData();
			if (universalAdditionalCameraData != null && universalAdditionalCameraData2 != null)
			{
				universalAdditionalCameraData2.renderPostProcessing = universalAdditionalCameraData.renderPostProcessing;
				universalAdditionalCameraData2.antialiasing = universalAdditionalCameraData.antialiasing;
				universalAdditionalCameraData2.renderShadows = universalAdditionalCameraData.renderShadows;
			}
			sourceCameraTag = source.tag;
			source.tag = "Untagged";
			stagingCamera.tag = "MainCamera";
			stagingListener = gameObject.AddComponent<AudioListener>();
			ReadCameraAngles();
		}

		private void ReadCameraAngles()
		{
			if (!(stagingCamera == null))
			{
				Vector3 eulerAngles = stagingCamera.transform.eulerAngles;
				yaw = eulerAngles.y;
				pitch = ((eulerAngles.x > 180f) ? (eulerAngles.x - 360f) : eulerAngles.x);
			}
		}

		public void ToggleRecording()
		{
			if (recording)
			{
				StopRecording(announce: true);
			}
			else
			{
				StartRecording();
			}
		}

		private void StartRecording()
		{
			ShowNotice("DIRECT MP4 IS EDITOR-ONLY - KEEP STAGING OPEN AND USE STEAM RECORDING / OBS");
		}

		private void CaptureTick()
		{
		}

		private void StopRecording(bool announce)
		{
			bool num = recording;
			recording = false;
			DisposeEncoder();
			if (stagingCamera != null && stagingCamera.targetTexture == captureTexture)
			{
				stagingCamera.targetTexture = null;
			}
			ReleaseCaptureResources();
			SetAxisGizmoVisible(modeActive && overlayVisible && selectedBody != null);
			if ((num & announce) && !string.IsNullOrEmpty(recordingFileName))
			{
				ShowNotice("SAVED  Recordings/" + recordingFileName);
			}
		}

		private void EnsureCaptureTexture()
		{
			if (!(captureTexture != null))
			{
				captureTexture = new RenderTexture(1920, 1080, 24)
				{
					name = "Marketing Staging Capture",
					antiAliasing = 1,
					hideFlags = HideFlags.HideAndDontSave
				};
				captureTexture.Create();
			}
		}

		private void DisposeEncoder()
		{
		}

		private void ReleaseCaptureResources()
		{
			if (!(captureTexture == null))
			{
				captureTexture.Release();
				UnityEngine.Object.Destroy(captureTexture);
				captureTexture = null;
			}
		}

		private void Update()
		{
			if (!modeActive || stagingCamera == null)
			{
				return;
			}
			if (!IsAvailableOnThisPeer)
			{
				Exit();
				return;
			}
			Keyboard current = Keyboard.current;
			Mouse current2 = Mouse.current;
			if (current == null || current2 == null)
			{
				return;
			}
			if (current.f7Key.wasPressedThisFrame)
			{
				ToggleRecording();
			}
			if (recording)
			{
				CaptureTick();
			}
			pointerOverPanel = overlayVisible && IsPointerInsidePanel(current2.position.ReadValue());
			if (current2.rightButton.isPressed)
			{
				Vector2 vector = current2.delta.ReadValue() * lookSensitivity;
				yaw += vector.x;
				pitch = Mathf.Clamp(pitch - vector.y, -89f, 89f);
				stagingCamera.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
			}
			Vector3 zero = Vector3.zero;
			Transform transform = stagingCamera.transform;
			if (!(marketingActors != null) || !marketingActors.IsCapturingActor)
			{
				if (current.wKey.isPressed)
				{
					zero += transform.forward;
				}
				if (current.sKey.isPressed)
				{
					zero -= transform.forward;
				}
				if (current.dKey.isPressed)
				{
					zero += transform.right;
				}
				if (current.aKey.isPressed)
				{
					zero -= transform.right;
				}
				if (current.eKey.isPressed)
				{
					zero += Vector3.up;
				}
				if (!RecoveryIsolation.PlayerRelease && current.qKey.isPressed)
				{
					zero -= Vector3.up;
				}
			}
			if (zero.sqrMagnitude > 1f)
			{
				zero.Normalize();
			}
			float num = cameraSpeed;
			if (current.leftShiftKey.isPressed)
			{
				num *= 4f;
			}
			if (current.leftCtrlKey.isPressed)
			{
				num *= 0.2f;
			}
			transform.position += zero * num * Time.unscaledDeltaTime;
			if (current2.leftButton.wasPressedThisFrame && !pointerOverPanel)
			{
				TrySelectAtScreenPoint(current2.position.ReadValue());
			}
			if (current.gKey.wasPressedThisFrame)
			{
				transformMode = TransformMode.Translate;
			}
			if (current.rKey.wasPressedThisFrame)
			{
				transformMode = TransformMode.Rotate;
			}
			if (current.xKey.wasPressedThisFrame)
			{
				transformAxis = TransformAxis.X;
			}
			if (current.yKey.wasPressedThisFrame)
			{
				transformAxis = TransformAxis.Y;
			}
			if (current.zKey.wasPressedThisFrame)
			{
				transformAxis = TransformAxis.Z;
			}
			if (current.lKey.wasPressedThisFrame)
			{
				localSpace = !localSpace;
			}
			if (current.fKey.wasPressedThisFrame)
			{
				FocusSelected();
			}
			if (current.backspaceKey.wasPressedThisFrame)
			{
				Deselect();
			}
			if (current.hKey.wasPressedThisFrame)
			{
				overlayVisible = !overlayVisible;
				SetAxisGizmoVisible(overlayVisible && !recording && selectedBody != null);
			}
			if (current.leftBracketKey.wasPressedThisFrame)
			{
				ScaleCurrentStep(0.5f);
			}
			if (current.rightBracketKey.wasPressedThisFrame)
			{
				ScaleCurrentStep(2f);
			}
			if (current.enterKey.wasPressedThisFrame || current.numpadEnterKey.wasPressedThisFrame)
			{
				ReleaseAllStaged();
			}
			HandleNudgeInput(current, current2);
		}

		private void LateUpdate()
		{
			if (!modeActive)
			{
				return;
			}
			if (sourceCamera != null)
			{
				sourceCamera.enabled = false;
			}
			if (sourceListener != null)
			{
				sourceListener.enabled = false;
			}
			Cursor.lockState = CursorLockMode.None;
			Cursor.visible = true;
			foreach (StagedBodyState value in stagedBodies.Values)
			{
				Rigidbody body = value.Body;
				if (!(body == null))
				{
					body.useGravity = false;
					body.isKinematic = true;
				}
			}
			UpdateAxisGizmo();
		}

		private void HandleNudgeInput(Keyboard keyboard, Mouse mouse)
		{
			int num = 0;
			bool flag = false;
			if (keyboard.upArrowKey.isPressed || keyboard.pageUpKey.isPressed)
			{
				num = 1;
				flag = keyboard.upArrowKey.wasPressedThisFrame || keyboard.pageUpKey.wasPressedThisFrame;
			}
			else if (keyboard.downArrowKey.isPressed || keyboard.pageDownKey.isPressed)
			{
				num = -1;
				flag = keyboard.downArrowKey.wasPressedThisFrame || keyboard.pageDownKey.wasPressedThisFrame;
			}
			if (!pointerOverPanel)
			{
				float y = mouse.scroll.ReadValue().y;
				if (Mathf.Abs(y) > 0.01f)
				{
					NudgeSelected((y > 0f) ? 1 : (-1));
				}
			}
			if (num == 0)
			{
				repeatingNudgeDirection = 0;
			}
			else if (flag || repeatingNudgeDirection != num)
			{
				repeatingNudgeDirection = num;
				nextNudgeTime = Time.unscaledTime + 0.32f;
				NudgeSelected(num);
			}
			else if (Time.unscaledTime >= nextNudgeTime)
			{
				nextNudgeTime = Time.unscaledTime + 0.055f;
				NudgeSelected(num);
			}
		}

		private void ScaleCurrentStep(float multiplier)
		{
			if (transformMode == TransformMode.Translate)
			{
				TranslationStep *= multiplier;
				ShowNotice($"MOVE STEP  {translationStep:0.####} m");
			}
			else
			{
				RotationStep *= multiplier;
				ShowNotice($"ROTATE STEP  {rotationStep:0.###} deg");
			}
		}

		private bool CanManipulate(Rigidbody target, out string rejection)
		{
			rejection = string.Empty;
			if (!CanAuthorWorld())
			{
				rejection = "MARKETING STAGING IS HOST ONLY";
				return false;
			}
			if (target == null)
			{
				rejection = "NO MOVABLE BODY SELECTED";
				return false;
			}
			if (target.GetComponentInParent<PhysicsPlayerController>() != null || target.GetComponentInParent<CrewRagdoll>() != null)
			{
				rejection = "CREW BODIES CANNOT BE STAGED";
				return false;
			}
			NetworkObject componentInParent = target.GetComponentInParent<NetworkObject>();
			if (componentInParent != null && componentInParent.IsPlayerObject)
			{
				rejection = "PLAYERS CANNOT BE STAGED";
				return false;
			}
			NetworkManager singleton = NetworkManager.Singleton;
			if (componentInParent != null && componentInParent.IsSpawned && singleton != null && singleton.IsListening && (!singleton.IsHost || !singleton.IsServer))
			{
				rejection = "NETWORKED OBJECTS ARE HOST ONLY";
				return false;
			}
			return true;
		}

		private static bool CanAuthorWorld()
		{
			if (!IsDeveloperFeatureAvailable)
			{
				return false;
			}
			NetworkManager singleton = NetworkManager.Singleton;
			if (!(singleton == null) && singleton.IsListening)
			{
				if (singleton.IsHost)
				{
					return singleton.IsServer;
				}
				return false;
			}
			return true;
		}

		private static void ReleaseCrewGrips(Rigidbody target)
		{
			GrabbableBody grabbableBody = target.GetComponent<GrabbableBody>();
			if (grabbableBody == null)
			{
				grabbableBody = target.GetComponentInParent<GrabbableBody>();
			}
			if (grabbableBody == null)
			{
				return;
			}
			TwoHandGrabController[] array = UnityEngine.Object.FindObjectsByType<TwoHandGrabController>(FindObjectsSortMode.None);
			foreach (TwoHandGrabController twoHandGrabController in array)
			{
				if (twoHandGrabController != null && twoHandGrabController.IsServer)
				{
					twoHandGrabController.ForceReleaseGrabbableForAllPlayersServer(grabbableBody);
				}
			}
			grabbableBody.ReleaseAllPoints();
		}

		private void RestoreAllStagedBodies(bool simultaneousFall)
		{
			foreach (StagedBodyState value in stagedBodies.Values)
			{
				RestoreBodyState(value, simultaneousFall);
			}
			stagedBodies.Clear();
		}

		private static void RestoreBodyState(StagedBodyState state, bool simultaneousFall)
		{
			Rigidbody body = state.Body;
			if (body == null)
			{
				return;
			}
			SnapNetworkPose(body);
			body.constraints = state.Constraints;
			body.interpolation = state.Interpolation;
			body.useGravity = state.UseGravity;
			body.isKinematic = state.IsKinematic;
			body.collisionDetectionMode = state.CollisionDetectionMode;
			if (!body.isKinematic)
			{
				bool flag = simultaneousFall || state.PoseChanged;
				body.linearVelocity = (flag ? Vector3.zero : state.LinearVelocity);
				body.angularVelocity = (flag ? Vector3.zero : state.AngularVelocity);
				if (state.WasSleeping && !state.PoseChanged && !simultaneousFall)
				{
					body.Sleep();
				}
				else
				{
					body.WakeUp();
				}
			}
		}

		private static void SnapNetworkPose(Rigidbody body)
		{
			if (!(body == null))
			{
				NetworkObject networkObject = body.GetComponent<NetworkObject>();
				if (networkObject == null)
				{
					networkObject = body.GetComponentInParent<NetworkObject>();
				}
				NetworkTransform networkTransform = ((networkObject != null) ? networkObject.GetComponent<NetworkTransform>() : body.GetComponent<NetworkTransform>());
				NetworkManager singleton = NetworkManager.Singleton;
				if (!(networkObject == null) && !(networkTransform == null) && networkObject.IsSpawned && !(singleton == null) && singleton.IsListening && singleton.IsServer)
				{
					Transform transform = networkObject.transform;
					networkTransform.Teleport(transform.position, transform.rotation, transform.localScale);
				}
			}
		}

		private static Vector3 AxisVector(TransformAxis axis)
		{
			return axis switch
			{
				TransformAxis.X => Vector3.right, 
				TransformAxis.Y => Vector3.up, 
				_ => Vector3.forward, 
			};
		}

		private static Bounds CalculateBodyBounds(Rigidbody body)
		{
			Collider[] componentsInChildren = body.GetComponentsInChildren<Collider>(includeInactive: true);
			bool flag = false;
			Bounds result = new Bounds(body.worldCenterOfMass, Vector3.one * 0.5f);
			foreach (Collider collider in componentsInChildren)
			{
				if (!(collider == null) && !collider.isTrigger)
				{
					if (!flag)
					{
						result = collider.bounds;
						flag = true;
					}
					else
					{
						result.Encapsulate(collider.bounds);
					}
				}
			}
			if (flag)
			{
				return result;
			}
			Renderer[] componentsInChildren2 = body.GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer in componentsInChildren2)
			{
				if (!(renderer == null))
				{
					if (!flag)
					{
						result = renderer.bounds;
						flag = true;
					}
					else
					{
						result.Encapsulate(renderer.bounds);
					}
				}
			}
			return result;
		}

		private void EnsureAxisGizmo()
		{
			if (axisLines[0] != null)
			{
				SetAxisGizmoVisible(overlayVisible && !recording && selectedBody != null);
				return;
			}
			Shader shader = Shader.Find("Sprites/Default");
			if (shader == null)
			{
				shader = Shader.Find("Universal Render Pipeline/Unlit");
			}
			if (!(shader == null))
			{
				GameObject gameObject = new GameObject("Marketing Staging Axis Gizmo")
				{
					hideFlags = HideFlags.DontSave
				};
				gameObject.transform.SetParent(base.transform, worldPositionStays: false);
				Color[] array = new Color[3] { XColor, YColor, ZColor };
				for (int i = 0; i < axisLines.Length; i++)
				{
					GameObject obj = new GameObject(((TransformAxis)i/*cast due to constrained. prefix*/).ToString() + " Axis");
					obj.hideFlags = HideFlags.DontSave;
					obj.transform.SetParent(gameObject.transform, worldPositionStays: false);
					LineRenderer lineRenderer = obj.AddComponent<LineRenderer>();
					Material material = new Material(shader)
					{
						hideFlags = HideFlags.HideAndDontSave,
						color = array[i]
					};
					axisMaterials[i] = material;
					lineRenderer.sharedMaterial = material;
					lineRenderer.positionCount = 2;
					lineRenderer.useWorldSpace = true;
					lineRenderer.alignment = LineAlignment.View;
					lineRenderer.textureMode = LineTextureMode.Stretch;
					lineRenderer.numCapVertices = 3;
					lineRenderer.shadowCastingMode = ShadowCastingMode.Off;
					lineRenderer.receiveShadows = false;
					axisLines[i] = lineRenderer;
				}
				SetAxisGizmoVisible(overlayVisible && !recording && selectedBody != null);
			}
		}

		private void UpdateAxisGizmo()
		{
			if (selectedBody == null || stagingCamera == null || axisLines[0] == null)
			{
				SetAxisGizmoVisible(visible: false);
				return;
			}
			Vector3 worldCenterOfMass = selectedBody.worldCenterOfMass;
			float num = Mathf.Clamp(Vector3.Distance(stagingCamera.transform.position, worldCenterOfMass) * 0.085f, 0.32f, 4f);
			float num2 = Mathf.Clamp(num * 0.035f, 0.012f, 0.085f);
			for (int i = 0; i < axisLines.Length; i++)
			{
				LineRenderer lineRenderer = axisLines[i];
				if (!(lineRenderer == null))
				{
					Vector3 vector = AxisVector((TransformAxis)i);
					if (localSpace)
					{
						vector = selectedBody.rotation * vector;
					}
					lineRenderer.SetPosition(0, worldCenterOfMass);
					lineRenderer.SetPosition(1, worldCenterOfMass + vector * num);
					lineRenderer.widthMultiplier = (((int)transformAxis == i) ? (num2 * 1.8f) : num2);
					lineRenderer.enabled = overlayVisible && !recording;
				}
			}
		}

		private void SetAxisGizmoVisible(bool visible)
		{
			for (int i = 0; i < axisLines.Length; i++)
			{
				if (axisLines[i] != null)
				{
					axisLines[i].enabled = visible;
				}
			}
		}

		private void DestroyAxisGizmo()
		{
			GameObject gameObject = ((axisLines[0] != null && axisLines[0].transform.parent != null) ? axisLines[0].transform.parent.gameObject : null);
			for (int i = 0; i < axisLines.Length; i++)
			{
				axisLines[i] = null;
				if (axisMaterials[i] != null)
				{
					UnityEngine.Object.Destroy(axisMaterials[i]);
					axisMaterials[i] = null;
				}
			}
			if (gameObject != null)
			{
				UnityEngine.Object.Destroy(gameObject);
			}
		}

		private void OnGUI()
		{
        using var sahurUi = SahurImpactFeedback.OffsetGui();
			GameUiTypography.ApplyLegacySkin();
			if (ModalCanvasIsolation.IsActive || !modeActive)
			{
				return;
			}
			EnsureGuiResources();
			if (recording && captureTexture != null)
			{
				GUI.color = Color.black;
				GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), whiteTexture);
				GUI.color = Color.white;
				GUI.DrawTexture(AspectFitRect(Screen.width, Screen.height), captureTexture, ScaleMode.ScaleToFit, alphaBlend: false);
			}
			if (overlayVisible)
			{
				GUILayout.BeginArea(GetVisibleWindowRect(), GUI.skin.window);
				GUILayout.BeginVertical();
				panelScroll = GUILayout.BeginScrollView(panelScroll);
				GUILayout.Label("MARKETING STAGING", titleStyle);
				GUILayout.Label((selectedBody != null) ? ("Selected: " + CleanObjectName(selectedBody.name)) : "Click a movable object to select it", labelStyle);
				GUILayout.Label($"Parked objects: {stagedBodies.Count}", labelStyle);
				GUILayout.BeginHorizontal();
				if (GUILayout.Toggle(transformMode == TransformMode.Translate, "MOVE", "Button"))
				{
					transformMode = TransformMode.Translate;
				}
				if (GUILayout.Toggle(transformMode == TransformMode.Rotate, "ROTATE", "Button"))
				{
					transformMode = TransformMode.Rotate;
				}
				GUILayout.EndHorizontal();
				GUILayout.BeginHorizontal();
				if (GUILayout.Toggle(transformAxis == TransformAxis.X, "X", "Button"))
				{
					transformAxis = TransformAxis.X;
				}
				if (GUILayout.Toggle(transformAxis == TransformAxis.Y, "Y", "Button"))
				{
					transformAxis = TransformAxis.Y;
				}
				if (GUILayout.Toggle(transformAxis == TransformAxis.Z, "Z", "Button"))
				{
					transformAxis = TransformAxis.Z;
				}
				GUILayout.EndHorizontal();
				localSpace = GUILayout.Toggle(localSpace, localSpace ? "LOCAL axes" : "WORLD axes", "Button");
				GUILayout.Label((transformMode == TransformMode.Translate) ? $"Exact step: {translationStep:0.####} metres" : $"Exact step: {rotationStep:0.###} degrees", labelStyle);
				GUILayout.BeginHorizontal();
				if (GUILayout.Button("HALVE STEP"))
				{
					ScaleCurrentStep(0.5f);
				}
				if (GUILayout.Button("DOUBLE STEP"))
				{
					ScaleCurrentStep(2f);
				}
				GUILayout.EndHorizontal();
				GUILayout.Label($"Camera speed: {cameraSpeed:0.0} m/s", labelStyle);
				CameraSpeed = GUILayout.HorizontalSlider(cameraSpeed, 0.5f, 40f);
				GUILayout.Label($"Look sensitivity: {lookSensitivity:0.000}", labelStyle);
				LookSensitivity = GUILayout.HorizontalSlider(lookSensitivity, 0.005f, 0.25f);
				GUI.enabled = selectedBody != null;
				GUILayout.BeginHorizontal();
				if (GUILayout.Button("- STEP"))
				{
					NudgeSelected(-1);
				}
				if (GUILayout.Button("+ STEP"))
				{
					NudgeSelected(1);
				}
				if (GUILayout.Button("FOCUS"))
				{
					FocusSelected();
				}
				if (GUILayout.Button("DESELECT"))
				{
					Deselect();
				}
				GUILayout.EndHorizontal();
				GUI.enabled = stagedBodies.Count > 0;
				if (GUILayout.Button("RELEASE ALL STAGED OBJECTS"))
				{
					ReleaseAllStaged();
				}
				GUI.enabled = true;
				GUILayout.Label("F7 record MP4   RMB look   WASD + Q/E fly\nG/R mode   X/Y/Z axis\nUp/Down or wheel nudge   [/] step   L space   F focus\nEnter release all   Backspace deselect   H hide overlay", labelStyle);
				GUILayout.EndScrollView();
				bool num = GUILayout.Button("EXIT STAGING", GUILayout.Height(30f));
				GUILayout.EndVertical();
				GUILayout.EndArea();
				if (num)
				{
					Exit();
					return;
				}
				marketingActors?.DrawGui();
			}
			if (overlayVisible && Time.unscaledTime < noticeUntil && !string.IsNullOrEmpty(notice))
			{
				Rect position = new Rect(0f, (float)Screen.height - 54f, Screen.width, 32f);
				GUI.color = new Color(0f, 0f, 0f, 0.68f);
				GUI.DrawTexture(position, whiteTexture);
				GUI.color = Color.white;
				GUI.Label(position, notice, noticeStyle);
			}
		}

		private static Rect AspectFitRect(float screenWidth, float screenHeight)
		{
			float num = Mathf.Min(screenWidth / 1920f, screenHeight / 1080f);
			float num2 = 1920f * num;
			float num3 = 1080f * num;
			return new Rect((screenWidth - num2) * 0.5f, (screenHeight - num3) * 0.5f, num2, num3);
		}

		private void EnsureGuiResources()
		{
			if (whiteTexture == null)
			{
				whiteTexture = new Texture2D(1, 1, TextureFormat.RGBA32, mipChain: false)
				{
					hideFlags = HideFlags.HideAndDontSave
				};
				whiteTexture.SetPixel(0, 0, Color.white);
				whiteTexture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
			}
			if (titleStyle == null)
			{
				titleStyle = new GUIStyle(GUI.skin.label)
				{
					fontSize = 17,
					fontStyle = FontStyle.Bold,
					alignment = TextAnchor.MiddleCenter,
					normal = 
					{
						textColor = Color.white
					}
				};
				labelStyle = new GUIStyle(GUI.skin.label)
				{
					fontSize = 12,
					normal = 
					{
						textColor = new Color(0.92f, 0.95f, 0.98f, 1f)
					}
				};
				noticeStyle = new GUIStyle(titleStyle)
				{
					fontSize = 14
				};
			}
		}

		private static bool IsPointerInsidePanel(Vector2 inputSystemPoint)
		{
			Vector2 point = new Vector2(inputSystemPoint.x, (float)Screen.height - inputSystemPoint.y);
			if (!GetVisibleWindowRect().Contains(point))
			{
				return MarketingActorDirector.GetVisiblePanelRect().Contains(point);
			}
			return true;
		}

		private static Rect GetVisibleWindowRect()
		{
			float width = Mathf.Min(WindowRect.width, Mathf.Max(220f, (float)Screen.width - WindowRect.x - 12f));
			float height = Mathf.Min(WindowRect.height, Mathf.Max(130f, (float)Screen.height - WindowRect.y - 12f));
			return new Rect(WindowRect.x, WindowRect.y, width, height);
		}

		private void ShowNotice(string message)
		{
			notice = message ?? string.Empty;
			noticeUntil = Time.unscaledTime + 3.5f;
		}

		private void OnDisable()
		{
			if (modeActive || active == this)
			{
				Exit();
			}
		}

		private void OnDestroy()
		{
			if (modeActive || active == this)
			{
				Exit();
			}
			DestroyAxisGizmo();
			if (whiteTexture != null)
			{
				UnityEngine.Object.Destroy(whiteTexture);
				whiteTexture = null;
			}
		}

		private static string CleanObjectName(string value)
		{
			if (string.IsNullOrEmpty(value))
			{
				return "OBJECT";
			}
			return value.Replace("(Clone)", string.Empty).Trim();
		}

		private static PhysicsPlayerController ResolveLocalPlayer()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			NetworkObject networkObject = ((singleton != null && singleton.LocalClient != null) ? singleton.LocalClient.PlayerObject : null);
			if (networkObject != null && networkObject.TryGetComponent<PhysicsPlayerController>(out var component))
			{
				return component;
			}
			PhysicsPlayerController[] array = UnityEngine.Object.FindObjectsByType<PhysicsPlayerController>(FindObjectsSortMode.None);
			foreach (PhysicsPlayerController physicsPlayerController in array)
			{
				if (physicsPlayerController != null && physicsPlayerController.IsSpawned && physicsPlayerController.IsOwner)
				{
					return physicsPlayerController;
				}
			}
			return null;
		}
	}
}

