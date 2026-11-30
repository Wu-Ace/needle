using System;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class FilmCameraController : MonoBehaviour
	{
		private const float BaseFlySpeed = 5.5f;

		private const float FastFlyMultiplier = 3.6f;

		private const float LookSensitivity = 0.055f;

		private const float MinimumFieldOfView = 18f;

		private const float MaximumFieldOfView = 92f;

		private const int CaptureWidth = 1920;

		private const int CaptureHeight = 1080;

		private const float CaptureFrameInterval = 1f / 30f;

		private const string PreviewPrefKey = "ctr-film-pip-preview";

		private const string FlySpeedPrefKey = "ctr-spectator-camera-speed";

		private static float? savedFlySpeed;

		private static FilmCameraController active;

		private static FilmCameraController environmentVisibilityOwner;

		private static bool previewPrefLoaded;

		private static bool previewPrefValue;

		private PhysicsPlayerController player;

		private Camera filmCamera;

		private AudioListener filmListener;

		private Camera[] spectatorSourceCameras = Array.Empty<Camera>();

		private bool[] spectatorSourceCameraEnabled = Array.Empty<bool>();

		private AudioListener[] spectatorSourceListeners = Array.Empty<AudioListener>();

		private bool[] spectatorSourceListenerEnabled = Array.Empty<bool>();

		private bool playerlessSpectator;

		private bool filming;

		private bool backgroundMode;

		private bool portraitGuide;

		private bool characterControl;

		private float hintUntil;

		private Vector3 flyVelocity;

		private float yaw;

		private float pitch;

		private float fieldOfViewTarget;

		private Texture2D guideTexture;

		private Texture2D recordTexture;

		private GUIStyle hintStyle;

		private string notice = string.Empty;

		private float noticeUntil;

		private RenderTexture captureTexture;

		private bool recording;

		private float recordAccumulator;

		private double recordStartedAt;

		private string recordingFileName = string.Empty;

		public static float FlySpeed
		{
			get
			{
				float valueOrDefault = savedFlySpeed.GetValueOrDefault();
				if (!savedFlySpeed.HasValue)
				{
					valueOrDefault = SanitizeFlySpeed(global::RecoveryPrefs.GetFloat("ctr-spectator-camera-speed", 5.5f));
					savedFlySpeed = valueOrDefault;
					return valueOrDefault;
				}
				return valueOrDefault;
			}
			set
			{
				savedFlySpeed = SanitizeFlySpeed(value);
				global::RecoveryPrefs.SetFloat("ctr-spectator-camera-speed", savedFlySpeed.Value);
			}
		}

		public static bool IsActive
		{
			get
			{
				if (active != null && active.filming)
				{
					return active.filmCamera != null;
				}
				return false;
			}
		}

		public static bool BackgroundPreviewEnabled
		{
			get
			{
				if (!previewPrefLoaded)
				{
					previewPrefLoaded = true;
					previewPrefValue = global::RecoveryPrefs.GetInt("ctr-film-pip-preview", 0) == 1;
				}
				return previewPrefValue;
			}
			set
			{
				if (BackgroundPreviewEnabled != value)
				{
					previewPrefValue = value;
					global::RecoveryPrefs.SetInt("ctr-film-pip-preview", value ? 1 : 0);
				}
			}
		}

		private static float SanitizeFlySpeed(float value)
		{
			if (!float.IsFinite(value))
			{
				return 5.5f;
			}
			return Mathf.Clamp(value, 0.5f, 40f);
		}

		public static bool TryGetEnvironmentVisibilityCamera(out Camera visibilityCamera)
		{
			visibilityCamera = null;
			FilmCameraController filmCameraController = environmentVisibilityOwner;
			if (filmCameraController == null || filmCameraController.filmCamera == null || !filmCameraController.filmCamera.isActiveAndEnabled || (!filmCameraController.filming && !filmCameraController.backgroundMode))
			{
				return false;
			}
			visibilityCamera = filmCameraController.filmCamera;
			return true;
		}

		internal static void EndSessionView()
		{
			FilmCameraController[] array = UnityEngine.Object.FindObjectsByType<FilmCameraController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			for (int i = 0; i < array.Length; i++)
			{
				array[i].TearDown();
			}
		}

		public static void ExitActive()
		{
			if (active != null)
			{
				active.ExitViewMode();
			}
		}

		public void Toggle()
		{
			if (DeveloperAccessPolicy.IsLocalDeveloper)
			{
				DropDestroyedView();
				if (filming)
				{
					ExitViewMode();
				}
				else if (backgroundMode)
				{
					EnterFlyingFromBackground();
				}
				else
				{
					EnterFilmView();
				}
			}
		}

		public void EnterNetworkSpectatorView()
		{
			if (!DeveloperAccessPolicy.IsLocalDeveloper || !IsLocalNetworkSpectator())
			{
				return;
			}
			DropDestroyedView();
			if (!filming)
			{
				if (backgroundMode)
				{
					EnterFlyingFromBackground();
				}
				else
				{
					EnterFilmView();
				}
			}
		}

		private void DropDestroyedView()
		{
			if ((filming || backgroundMode) && filmCamera == null)
			{
				TearDown();
			}
		}

		internal static void FinishNetworkSpectatorView()
		{
			if (!(active == null) && active.playerlessSpectator)
			{
				active.spectatorSourceCameras = Array.Empty<Camera>();
				active.spectatorSourceListeners = Array.Empty<AudioListener>();
				active.TearDown();
			}
		}

		private void EnterFilmView()
		{
			player = ResolveLocalPlayer();
			bool flag = player != null && player.IsSpawned && player.ViewCamera != null && !player.IsCollapsed && !player.IsRagdollActive;
			playerlessSpectator = !flag && IsLocalNetworkSpectator();
			if (flag || playerlessSpectator)
			{
				Camera camera = (flag ? player.ViewCamera : ResolveSpectatorSourceCamera());
				GameObject gameObject = new GameObject("Film Camera");
				filmCamera = gameObject.AddComponent<Camera>();
				if (camera != null)
				{
					filmCamera.CopyFrom(camera);
				}
				int num = LayerMask.NameToLayer("OwnerViewmodel");
				if (num >= 0)
				{
					filmCamera.cullingMask |= 1 << num;
				}
				int num2 = LayerMask.NameToLayer("OwnerFirstPerson");
				if (num2 >= 0)
				{
					filmCamera.cullingMask &= ~(1 << num2);
				}
				int num3 = LayerMask.NameToLayer("OwnerFirstPersonFeet");
				if (num3 >= 0)
				{
					filmCamera.cullingMask &= ~(1 << num3);
				}
				int num4 = LayerMask.NameToLayer("OwnerBodyFilmed");
				if (num4 >= 0)
				{
					filmCamera.cullingMask |= 1 << num4;
				}
				UniversalAdditionalCameraData universalAdditionalCameraData = ((camera != null) ? camera.GetUniversalAdditionalCameraData() : null);
				UniversalAdditionalCameraData universalAdditionalCameraData2 = filmCamera.GetUniversalAdditionalCameraData();
				if (universalAdditionalCameraData != null && universalAdditionalCameraData2 != null)
				{
					universalAdditionalCameraData2.renderPostProcessing = universalAdditionalCameraData.renderPostProcessing;
					universalAdditionalCameraData2.antialiasing = universalAdditionalCameraData.antialiasing;
					universalAdditionalCameraData2.renderShadows = universalAdditionalCameraData.renderShadows;
				}
				if (camera != null)
				{
					gameObject.transform.SetPositionAndRotation(camera.transform.position, camera.transform.rotation);
				}
				else
				{
					ResolveSpectatorStartPose(out var position, out var rotation);
					gameObject.transform.SetPositionAndRotation(position, rotation);
				}
				Vector3 eulerAngles = gameObject.transform.eulerAngles;
				yaw = eulerAngles.y;
				pitch = ((eulerAngles.x > 180f) ? (eulerAngles.x - 360f) : eulerAngles.x);
				fieldOfViewTarget = filmCamera.fieldOfView;
				flyVelocity = Vector3.zero;
				if (playerlessSpectator)
				{
					CacheAndDisableSpectatorSources();
				}
				filmListener = gameObject.AddComponent<AudioListener>();
				if (flag)
				{
					player.SetFilmModeLocal(active: true);
				}
				filming = true;
				backgroundMode = false;
				characterControl = false;
				hintUntil = Time.unscaledTime + 5f;
				active = this;
				environmentVisibilityOwner = this;
				ApplyCameraOutput();
			}
		}

		private void ExitViewMode()
		{
			if (filming)
			{
				if (recording)
				{
					EnterBackground();
				}
				else
				{
					TearDown();
				}
			}
		}

		private void EnterBackground()
		{
			filming = false;
			characterControl = false;
			backgroundMode = true;
			if (active == this)
			{
				active = null;
			}
			if (filmListener != null)
			{
				filmListener.enabled = false;
			}
			if (player != null && player.IsSpawned)
			{
				player.SetFilmModeLocal(active: false);
				player.SetFilmBackgroundBodyVisibleLocal(visible: true);
			}
			hintUntil = Time.unscaledTime + 5f;
			ApplyCameraOutput();
		}

		private void EnterFlyingFromBackground()
		{
			if (filmCamera == null)
			{
				backgroundMode = false;
				return;
			}
			player = ResolveLocalPlayer();
			bool flag = player != null && player.IsSpawned && !player.IsCollapsed && !player.IsRagdollActive;
			if (flag || (playerlessSpectator && IsLocalNetworkSpectator()))
			{
				backgroundMode = false;
				filming = true;
				characterControl = false;
				Vector3 eulerAngles = filmCamera.transform.eulerAngles;
				yaw = eulerAngles.y;
				pitch = ((eulerAngles.x > 180f) ? (eulerAngles.x - 360f) : eulerAngles.x);
				flyVelocity = Vector3.zero;
				if (filmListener != null)
				{
					filmListener.enabled = true;
				}
				if (flag)
				{
					player.SetFilmBackgroundBodyVisibleLocal(visible: false);
					player.SetFilmModeLocal(active: true);
				}
				hintUntil = Time.unscaledTime + 5f;
				active = this;
				environmentVisibilityOwner = this;
				ApplyCameraOutput();
			}
		}

		private void TearDown()
		{
			StopRecording(announce: false);
			filming = false;
			backgroundMode = false;
			characterControl = false;
			if (active == this)
			{
				active = null;
			}
			if (environmentVisibilityOwner == this)
			{
				environmentVisibilityOwner = null;
			}
			if (filmCamera != null)
			{
				UnityEngine.Object.Destroy(filmCamera.gameObject);
				filmCamera = null;
				filmListener = null;
			}
			RestoreSpectatorSources();
			if (captureTexture != null)
			{
				captureTexture.Release();
				UnityEngine.Object.Destroy(captureTexture);
				captureTexture = null;
			}
			if (player != null && player.IsSpawned)
			{
				player.SetFilmBackgroundBodyVisibleLocal(visible: false);
				player.SetFilmModeLocal(active: false);
			}
			player = null;
			playerlessSpectator = false;
		}

		private void ApplyCameraOutput()
		{
			if (!(filmCamera == null))
			{
				bool flag = recording || backgroundMode;
				if (flag)
				{
					EnsureCaptureTexture();
				}
				filmCamera.targetTexture = (flag ? captureTexture : null);
				filmCamera.gameObject.tag = (filming ? "MainCamera" : "Untagged");
			}
		}

		private void EnsureCaptureTexture()
		{
			if (!(captureTexture != null))
			{
				captureTexture = new RenderTexture(1920, 1080, 24)
				{
					name = "Film Capture Target",
					antiAliasing = 1
				};
				captureTexture.Create();
			}
		}

		private void Update()
		{
			if (filmCamera == null && !filming && !backgroundMode)
			{
				return;
			}
			if (playerlessSpectator && !IsLocalNetworkSpectator())
			{
				TearDown();
				return;
			}
			Keyboard current = Keyboard.current;
			Mouse current2 = Mouse.current;
			if (current == null || current2 == null)
			{
				return;
			}
			if (filmCamera != null && current.f7Key.wasPressedThisFrame)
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
			if (recording)
			{
				CaptureTick();
			}
			if (backgroundMode)
			{
				bool num;
				if (!playerlessSpectator)
				{
					if (player == null)
					{
						goto IL_00d3;
					}
					num = !player.IsSpawned;
				}
				else
				{
					num = !IsLocalNetworkSpectator();
				}
				if (!num && !(filmCamera == null))
				{
					if (player != null)
					{
						player.SetFilmBackgroundBodyVisibleLocal(!player.IsRagdollActive);
					}
					return;
				}
				goto IL_00d3;
			}
			if (!filming)
			{
				return;
			}
			bool num2;
			if (!playerlessSpectator)
			{
				if (player == null || !player.IsSpawned || player.IsCollapsed)
				{
					goto IL_0164;
				}
				num2 = player.IsRagdollActive;
			}
			else
			{
				num2 = !IsLocalNetworkSpectator();
			}
			if (!num2 && !(filmCamera == null))
			{
				LocalPauseSettingsService instance = LocalPauseSettingsService.Instance;
				if (((object)instance != null && instance.IsPauseMenuOpen) || NeedleVictoryCinematic.BlocksGameplay || ModalCanvasIsolation.IsActive || DevAdminPanel.IsLocalOpen || VanWardrobeLocker.IsLocalOpen || PlayerFeedbackForm.IsLocalOpen)
				{
					flyVelocity = Vector3.zero;
					return;
				}
				if (!playerlessSpectator && current.f8Key.wasPressedThisFrame)
				{
					characterControl = !characterControl;
					player.SetFilmCharacterControlLocal(characterControl);
					flyVelocity = Vector3.zero;
					hintUntil = Time.unscaledTime + 5f;
				}
				if (characterControl)
				{
					if (Cursor.lockState != CursorLockMode.Locked)
					{
						ExitViewMode();
					}
					return;
				}
				if (Cursor.lockState != CursorLockMode.Locked)
				{
					Cursor.lockState = CursorLockMode.Locked;
					Cursor.visible = false;
				}
				Vector2 vector = current2.delta.ReadValue() * 0.055f;
				yaw += vector.x;
				pitch = Mathf.Clamp(pitch - vector.y, -89f, 89f);
				Transform transform = filmCamera.transform;
				transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
				Vector3 zero = Vector3.zero;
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
				if (current.spaceKey.isPressed)
				{
					zero += Vector3.up;
				}
				if (current.leftCtrlKey.isPressed)
				{
					zero -= Vector3.up;
				}
				if (zero.sqrMagnitude > 1f)
				{
					zero.Normalize();
				}
				float num3 = FlySpeed * (current.leftShiftKey.isPressed ? 3.6f : 1f);
				float t = 1f - Mathf.Exp(-7.5f * Time.unscaledDeltaTime);
				flyVelocity = Vector3.Lerp(flyVelocity, zero * num3, t);
				transform.position += flyVelocity * Time.unscaledDeltaTime;
				float y = current2.scroll.ReadValue().y;
				if (Mathf.Abs(y) > 0.01f)
				{
					fieldOfViewTarget = Mathf.Clamp(fieldOfViewTarget - Mathf.Sign(y) * 3.5f, 18f, 92f);
				}
				filmCamera.fieldOfView = Mathf.Lerp(filmCamera.fieldOfView, fieldOfViewTarget, 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
				if (current.vKey.wasPressedThisFrame)
				{
					portraitGuide = !portraitGuide;
				}
				return;
			}
			goto IL_0164;
			IL_0164:
			ExitViewMode();
			return;
			IL_00d3:
			TearDown();
		}

		private void StartRecording()
		{
			ShowNotice("IN-GAME RECORDING IS EDITOR-ONLY FOR NOW - USE OBS IN A BUILD");
		}

		private void CaptureTick()
		{
		}

		private void StopRecording(bool announce)
		{
			if (!recording)
			{
				DisposeEncoder();
				return;
			}
			recording = false;
			DisposeEncoder();
			if (announce && !string.IsNullOrEmpty(recordingFileName))
			{
				ShowNotice("SAVED Recordings/" + recordingFileName);
			}
			ApplyCameraOutput();
		}

		private void DisposeEncoder()
		{
		}

		private void ShowNotice(string text)
		{
			notice = text;
			noticeUntil = Time.unscaledTime + 5f;
		}

		private void OnGUI()
		{
        using var sahurUi = SahurImpactFeedback.OffsetGui();
			GameUiTypography.ApplyLegacySkin();
			if (ModalCanvasIsolation.IsActive || (!filming && !backgroundMode))
			{
				return;
			}
			EnsureGuiResources();
			if (filming && recording && captureTexture != null)
			{
				GUI.color = Color.black;
				GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), guideTexture);
				GUI.color = Color.white;
				GUI.DrawTexture(AspectFitRect(Screen.width, Screen.height), captureTexture, ScaleMode.ScaleToFit, alphaBlend: false);
			}
			if (filming && portraitGuide)
			{
				float num = (float)Screen.height * 0.5625f;
				float num2 = Mathf.Max(0f, ((float)Screen.width - num) * 0.5f);
				if (num2 > 0f)
				{
					GUI.color = new Color(0f, 0f, 0f, 0.55f);
					GUI.DrawTexture(new Rect(0f, 0f, num2, Screen.height), guideTexture);
					GUI.DrawTexture(new Rect((float)Screen.width - num2, 0f, num2, Screen.height), guideTexture);
					GUI.color = Color.white;
				}
			}
			if (backgroundMode && captureTexture != null && (recording || BackgroundPreviewEnabled))
			{
				float num3 = Mathf.Round((float)Screen.width * 0.22f);
				float num4 = Mathf.Round(num3 * 1080f / 1920f);
				Rect position = new Rect((float)Screen.width - num3 - 18f, (float)Screen.height - num4 - 18f, num3, num4);
				Rect position2 = new Rect(position.x - 2f, position.y - 2f, position.width + 4f, position.height + 4f);
				GUI.color = (recording ? new Color(0.85f, 0.2f, 0.16f, 0.9f) : new Color(0f, 0f, 0f, 0.7f));
				GUI.DrawTexture(position2, guideTexture);
				GUI.color = Color.white;
				GUI.DrawTexture(position, captureTexture, ScaleMode.ScaleToFit, alphaBlend: false);
			}
			if (recording)
			{
				double num5 = Time.unscaledTimeAsDouble - recordStartedAt;
				Rect position3 = new Rect((float)Screen.width - 176f, 16f, 160f, 30f);
				GUI.color = new Color(0f, 0f, 0f, 0.5f);
				GUI.DrawTexture(position3, guideTexture);
				Rect position4 = new Rect(position3.x + 10f, position3.y + 9f, 12f, 12f);
				GUI.color = new Color(0.9f, 0.16f, 0.12f, 1f);
				GUI.DrawTexture(position4, recordTexture);
				GUI.color = Color.white;
				GUI.Label(position3, $"REC  {(int)(num5 / 60.0):0}:{num5 % 60.0:00}", hintStyle);
			}
			float num6 = noticeUntil - Time.unscaledTime;
			if (num6 > 0f && !string.IsNullOrEmpty(notice))
			{
				float num7 = Mathf.Clamp01(num6);
				Rect position5 = new Rect(0f, 20f, Screen.width, 28f);
				GUI.color = new Color(0f, 0f, 0f, 0.45f * num7);
				GUI.DrawTexture(position5, guideTexture);
				GUI.color = new Color(1f, 1f, 1f, num7);
				GUI.Label(position5, notice, hintStyle);
				GUI.color = Color.white;
			}
			float num8 = hintUntil - Time.unscaledTime;
			if (!(num8 <= 0f) && (filming || backgroundMode))
			{
				float num9 = Mathf.Clamp01(num8);
				string text = (backgroundMode ? "CAMERA PARKED IN BACKGROUND    F7 STOP / START TAKE    F9 RETURN TO CAMERA" : (playerlessSpectator ? "WASD FLY    SPACE / CTRL RISE - SINK    SHIFT FAST    SCROLL ZOOM    V GUIDE    F7 RECORD    F9 EXIT" : (characterControl ? "CAMERA PARKED - CHARACTER CONTROL LIVE    F8 BACK TO CAMERA    F7 RECORD    F9 EXIT" : "WASD FLY    SPACE / CTRL RISE - SINK    SHIFT FAST    SCROLL ZOOM    V GUIDE    F7 RECORD    F8 PLAY IN THE SHOT    F9 EXIT")));
				Rect position6 = new Rect(0f, (float)Screen.height - 64f, Screen.width, 30f);
				GUI.color = new Color(0f, 0f, 0f, 0.45f * num9);
				GUI.DrawTexture(position6, guideTexture);
				GUI.color = new Color(1f, 1f, 1f, num9);
				GUI.Label(position6, text, hintStyle);
				GUI.color = Color.white;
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
			if (guideTexture == null)
			{
				guideTexture = new Texture2D(1, 1, TextureFormat.RGBA32, mipChain: false)
				{
					hideFlags = HideFlags.HideAndDontSave
				};
				guideTexture.SetPixel(0, 0, new Color(1f, 1f, 1f, 1f));
				guideTexture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
			}
			if (recordTexture == null)
			{
				recordTexture = new Texture2D(1, 1, TextureFormat.RGBA32, mipChain: false)
				{
					hideFlags = HideFlags.HideAndDontSave
				};
				recordTexture.SetPixel(0, 0, Color.white);
				recordTexture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
			}
			if (hintStyle == null)
			{
				hintStyle = new GUIStyle
				{
					fontSize = 15,
					alignment = TextAnchor.MiddleCenter,
					normal = 
					{
						textColor = Color.white
					}
				};
			}
		}

		private void OnDisable()
		{
			TearDown();
		}

		private void OnDestroy()
		{
			if (environmentVisibilityOwner == this)
			{
				environmentVisibilityOwner = null;
			}
			StopRecording(announce: false);
			if (guideTexture != null)
			{
				UnityEngine.Object.Destroy(guideTexture);
				guideTexture = null;
			}
			if (recordTexture != null)
			{
				UnityEngine.Object.Destroy(recordTexture);
				recordTexture = null;
			}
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

		private bool IsLocalNetworkSpectator()
		{
			GameNetworkSession gameNetworkSession = GetComponent<GameNetworkSession>() ?? UnityEngine.Object.FindFirstObjectByType<GameNetworkSession>();
			if (gameNetworkSession != null)
			{
				return gameNetworkSession.IsLocalSpectatorClient;
			}
			return false;
		}

		private static Camera ResolveSpectatorSourceCamera()
		{
			Camera main = Camera.main;
			if (main != null)
			{
				return main;
			}
			Camera[] array = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			for (int i = 0; i < array.Length; i++)
			{
				if (array[i] != null && array[i].isActiveAndEnabled)
				{
					return array[i];
				}
			}
			PhysicsPlayerController[] array2 = UnityEngine.Object.FindObjectsByType<PhysicsPlayerController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			for (int j = 0; j < array2.Length; j++)
			{
				if (array2[j] != null && array2[j].ViewCamera != null)
				{
					return array2[j].ViewCamera;
				}
			}
			if (array.Length == 0)
			{
				return null;
			}
			return array[0];
		}

		private static void ResolveSpectatorStartPose(out Vector3 position, out Quaternion rotation)
		{
			PhysicsPlayerController[] array = UnityEngine.Object.FindObjectsByType<PhysicsPlayerController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			foreach (PhysicsPlayerController physicsPlayerController in array)
			{
				if (!(physicsPlayerController == null) && physicsPlayerController.IsSpawned)
				{
					position = physicsPlayerController.transform.position + Vector3.up * 1.7f;
					rotation = physicsPlayerController.transform.rotation;
					return;
				}
			}
			position = new Vector3(0f, 2f, -5f);
			rotation = Quaternion.identity;
		}

		private void CacheAndDisableSpectatorSources()
		{
			Camera[] array = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			spectatorSourceCameras = Array.FindAll(array, (Camera candidate) => candidate != null && candidate != filmCamera);
			spectatorSourceCameraEnabled = new bool[spectatorSourceCameras.Length];
			for (int num = 0; num < spectatorSourceCameras.Length; num++)
			{
				spectatorSourceCameraEnabled[num] = spectatorSourceCameras[num].enabled;
				spectatorSourceCameras[num].enabled = false;
			}
			spectatorSourceListeners = UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			spectatorSourceListenerEnabled = new bool[spectatorSourceListeners.Length];
			for (int num2 = 0; num2 < spectatorSourceListeners.Length; num2++)
			{
				AudioListener audioListener = spectatorSourceListeners[num2];
				if (!(audioListener == null))
				{
					spectatorSourceListenerEnabled[num2] = audioListener.enabled;
					audioListener.enabled = false;
				}
			}
		}

		private void RestoreSpectatorSources()
		{
			for (int i = 0; i < spectatorSourceCameras.Length; i++)
			{
				Camera camera = spectatorSourceCameras[i];
				if (camera != null && i < spectatorSourceCameraEnabled.Length)
				{
					camera.enabled = spectatorSourceCameraEnabled[i];
				}
			}
			for (int j = 0; j < spectatorSourceListeners.Length; j++)
			{
				AudioListener audioListener = spectatorSourceListeners[j];
				if (audioListener != null && j < spectatorSourceListenerEnabled.Length)
				{
					audioListener.enabled = spectatorSourceListenerEnabled[j];
				}
			}
			spectatorSourceCameras = Array.Empty<Camera>();
			spectatorSourceCameraEnabled = Array.Empty<bool>();
			spectatorSourceListeners = Array.Empty<AudioListener>();
			spectatorSourceListenerEnabled = Array.Empty<bool>();
		}
	}
}
