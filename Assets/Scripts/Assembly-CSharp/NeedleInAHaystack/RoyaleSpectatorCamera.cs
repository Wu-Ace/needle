using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class RoyaleSpectatorCamera : MonoBehaviour
	{
		private const float FlySpeed = 7f;

		private const float FastMultiplier = 3.6f;

		private const float LookSensitivity = 0.055f;

		private const float PadLookDegreesPerSecond = 140f;

		private Camera view;

		private PhysicsPlayerController local;

		private HaystackDirector director;

		private Vector3 velocity;

		private float yaw;

		private float pitch;

		private float nextReportAt;

		private bool watching;

		internal Transform View
		{
			get
			{
				if (!(view != null))
				{
					return null;
				}
				return view.transform;
			}
		}

		private static bool MenuOwnsInput
		{
			get
			{
				LocalPauseSettingsService instance = LocalPauseSettingsService.Instance;
				if (((object)instance == null || !instance.IsPauseMenuOpen) && !NeedleVictoryCinematic.BlocksGameplay && !ModalCanvasIsolation.IsActive)
				{
					return DevAdminPanel.IsLocalOpen;
				}
				return true;
			}
		}

		internal void SetWatching(bool active, HaystackDirector source, RoyaleMatchState match)
		{
			if (FilmCameraController.IsActive)
			{
				active = false;
			}
			director = source;
			if (active != watching)
			{
				watching = active;
				if (active)
				{
					Begin(match);
				}
				else
				{
					End();
				}
			}
		}

		private void Begin(RoyaleMatchState match)
		{
			local = ResolveLocalPlayer();
			Camera camera = ((local != null) ? local.ViewCamera : Camera.main);
			GameObject gameObject = new GameObject("Royale spectator camera")
			{
				hideFlags = HideFlags.DontSaveInEditor
			};
			gameObject.transform.SetParent(base.transform, worldPositionStays: false);
			view = gameObject.AddComponent<Camera>();
			if (camera != null)
			{
				view.CopyFrom(camera);
				string[] array = new string[3] { "OwnerViewmodel", "OwnerFirstPerson", "OwnerFirstPersonFeet" };
				for (int i = 0; i < array.Length; i++)
				{
					int num = LayerMask.NameToLayer(array[i]);
					if (num >= 0)
					{
						view.cullingMask &= ~(1 << num);
					}
				}
				UniversalAdditionalCameraData universalAdditionalCameraData = camera.GetUniversalAdditionalCameraData();
				UniversalAdditionalCameraData universalAdditionalCameraData2 = view.GetUniversalAdditionalCameraData();
				if (universalAdditionalCameraData != null && universalAdditionalCameraData2 != null)
				{
					universalAdditionalCameraData2.renderPostProcessing = universalAdditionalCameraData.renderPostProcessing;
					universalAdditionalCameraData2.antialiasing = universalAdditionalCameraData.antialiasing;
					universalAdditionalCameraData2.renderShadows = universalAdditionalCameraData.renderShadows;
				}
			}
			Vector3 vector = ((local != null) ? local.transform.position : (match.Centre + Vector3.back * (match.Radius + 12f)));
			Vector3 vector2 = match.Centre - vector;
			vector2.y = 0f;
			if (vector2.sqrMagnitude < 0.01f)
			{
				vector2 = Vector3.forward;
			}
			vector += Vector3.up * 6f - vector2.normalized * 4f;
			Quaternion rotation = Quaternion.LookRotation(match.Centre + Vector3.up * 2f - vector, Vector3.up);
			gameObject.transform.SetPositionAndRotation(vector, rotation);
			Vector3 eulerAngles = rotation.eulerAngles;
			yaw = eulerAngles.y;
			pitch = ((eulerAngles.x > 180f) ? (eulerAngles.x - 360f) : eulerAngles.x);
			velocity = Vector3.zero;
			gameObject.AddComponent<AudioListener>();
			if (local != null)
			{
				local.SetFilmModeLocal(active: true);
			}
			nextReportAt = 0f;
		}

		private void End()
		{
			if (view != null)
			{
				Object.Destroy(view.gameObject);
			}
			view = null;
			if (local != null && local.IsSpawned)
			{
				local.SetFilmModeLocal(active: false);
			}
			local = null;
		}

		private static PhysicsPlayerController ResolveLocalPlayer()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			NetworkObject networkObject = ((singleton != null && singleton.LocalClient != null) ? singleton.LocalClient.PlayerObject : null);
			if (!(networkObject != null))
			{
				return null;
			}
			return networkObject.GetComponent<PhysicsPlayerController>();
		}

		private void LateUpdate()
		{
			if (!watching || view == null)
			{
				return;
			}
			if (Time.unscaledTime >= nextReportAt && director != null)
			{
				nextReportAt = Time.unscaledTime + 0.5f;
				director.ReportRoyaleWatchOwner(view.transform.position);
			}
			if (MenuOwnsInput)
			{
				velocity = Vector3.zero;
				return;
			}
			Keyboard current = Keyboard.current;
			Mouse current2 = Mouse.current;
			Gamepad current3 = Gamepad.current;
			float unscaledDeltaTime = Time.unscaledDeltaTime;
			Vector2 vector = ((current2 != null && Cursor.lockState == CursorLockMode.Locked) ? (current2.delta.ReadValue() * 0.055f) : Vector2.zero);
			if (current3 != null)
			{
				vector += current3.rightStick.ReadValue() * 140f * unscaledDeltaTime;
			}
			yaw += vector.x;
			pitch = Mathf.Clamp(pitch - vector.y, -89f, 89f);
			Transform transform = view.transform;
			transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
			Vector3 zero = Vector3.zero;
			if (current != null)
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
				if (current.spaceKey.isPressed)
				{
					zero += Vector3.up;
				}
				if (current.leftCtrlKey.isPressed)
				{
					zero -= Vector3.up;
				}
			}
			bool flag = current?.leftShiftKey.isPressed ?? false;
			if (current3 != null)
			{
				Vector2 vector2 = current3.leftStick.ReadValue();
				zero += transform.forward * vector2.y + transform.right * vector2.x;
				zero += Vector3.up * (current3.rightTrigger.ReadValue() - current3.leftTrigger.ReadValue());
				flag |= current3.leftStickButton.isPressed;
			}
			if (zero.sqrMagnitude > 1f)
			{
				zero.Normalize();
			}
			float t = 1f - Mathf.Exp(-7.5f * unscaledDeltaTime);
			velocity = Vector3.Lerp(velocity, zero * 7f * (flag ? 3.6f : 1f), t);
			transform.position += velocity * unscaledDeltaTime;
		}

		private void OnDestroy()
		{
			End();
		}
	}
}
