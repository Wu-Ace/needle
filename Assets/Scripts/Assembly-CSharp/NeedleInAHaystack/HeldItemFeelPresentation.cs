using System.Collections.Generic;
using NeedleInAHaystack.IndependentMotion;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class HeldItemFeelPresentation : MonoBehaviour
	{
		private MotionPlayer equipPlayer;

		private PositionCue positionSpring;

		private RotationCue rotationSpring;

		private bool configured;

		private int lastCueFrame = -1;

		private float cueRecoveryAt = float.NegativeInfinity;

		public MotionPlayer EquipPlayer => equipPlayer;

		public bool IsConfigured => configured;

		public bool PlayedCueThisFrame => lastCueFrame == Time.frameCount;

		public void Configure()
		{
			if (!configured || !(equipPlayer != null))
			{
				RestoreIdentityTransform();
				equipPlayer = GetComponent<MotionPlayer>();
				if (equipPlayer == null)
				{
					equipPlayer = base.gameObject.AddComponent<MotionPlayer>();
				}
				equipPlayer.FeedbacksList = new List<MotionCue>(2);
				positionSpring = new PositionCue
				{
					Label = "Pose-safe equip position settle",
					Timing = new MotionTiming
					{
						Unscaled = true
					},
					AnimatePositionTarget = base.transform,
					DeclaredDuration = 0.24f,
					Space = PositionCue.Spaces.Local,
					Mode = PositionCue.Modes.Bump,
					BumpPositionMin = new Vector3(0f, -0.38f, -0.24f),
					BumpPositionMax = new Vector3(0f, -0.38f, -0.24f),
					DampingX = 0.82f,
					DampingY = 0.82f,
					DampingZ = 0.82f,
					FrequencyX = 6f,
					FrequencyY = 6f,
					FrequencyZ = 6f
				};
				rotationSpring = new RotationCue
				{
					Label = "Pose-safe equip rotation settle",
					Timing = new MotionTiming
					{
						Unscaled = true
					},
					AnimateRotationTarget = base.transform,
					DeclaredDuration = 0.24f,
					RotationSpace = Space.Self,
					Mode = RotationCue.Modes.Bump,
					BumpRotationMin = new Vector3(34f, -15f, 18f),
					BumpRotationMax = new Vector3(34f, -15f, 18f),
					DampingX = 0.82f,
					DampingY = 0.82f,
					DampingZ = 0.82f,
					FrequencyX = 6f,
					FrequencyY = 6f,
					FrequencyZ = 6f
				};
				equipPlayer.AddFeedback(positionSpring);
				equipPlayer.AddFeedback(rotationSpring);
				equipPlayer.Initialization(true);
				configured = true;
			}
		}

		public void PlayEquip(float intensity = 1f)
		{
			PlayCue(new Vector3(0f, -0.38f, -0.24f), new Vector3(34f, -15f, 18f), intensity);
		}

		public void PlayCollection(float intensity = 1f)
		{
			float num = Mathf.Lerp(0.55f, 1.15f, Mathf.Clamp01(intensity));
			PlayCue(new Vector3(0f, -0.08f, 0.18f) * num, new Vector3(-11f, 0f, 4f) * num, 1f);
		}

		public void PlayHarvestAnticipation(HayTool tool, float intensity = 1f)
		{
			float num = ResolveHarvestStrength(intensity);
			switch (tool)
			{
			case HayTool.Shovel:
				PlayHarvestCue(new Vector3(0f, 0.025f, -0.09f) * num, new Vector3(7f, 0f, -2.5f) * num, 1f, 0.16f, 0.88f, 9f);
				break;
			case HayTool.Pitchfork:
				PlayHarvestCue(new Vector3(0f, 0.012f, -0.075f) * num, new Vector3(5f, 0f, 1.5f) * num, 1f, 0.16f, 0.88f, 9f);
				break;
			}
		}

		public void PlayHarvestContact(HayTool tool, float intensity = 1f)
		{
			float num = ResolveHarvestStrength(intensity);
			switch (tool)
			{
			case HayTool.Shovel:
				PlayHarvestCue(new Vector3(0f, -0.06f, 0.2f) * num, new Vector3(-13f, 0f, 4.5f) * num, 1f, 0.22f, 0.8f, 8.5f);
				break;
			case HayTool.Pitchfork:
				PlayHarvestCue(new Vector3(0f, -0.025f, 0.145f) * num, new Vector3(-8.5f, 0f, -2.25f) * num, 1f, 0.22f, 0.8f, 8.5f);
				break;
			}
		}

		public void PlayHarvestUnload(HayTool tool, float intensity = 1f)
		{
			float num = ResolveHarvestStrength(intensity);
			switch (tool)
			{
			case HayTool.Shovel:
				PlayHarvestCue(new Vector3(0f, 0.045f, -0.19f) * num, new Vector3(13f, 0f, -4f) * num, 1f, 0.28f, 0.78f, 7f);
				break;
			case HayTool.Pitchfork:
				PlayHarvestCue(new Vector3(0f, 0.03f, -0.23f) * num, new Vector3(9.5f, 0f, 3f) * num, 1f, 0.28f, 0.78f, 7f);
				break;
			}
		}

		private void PlayHarvestCue(Vector3 position, Vector3 rotation, float intensity, float duration, float damping, float frequency)
		{
			PlayCue(position * 20f, rotation * 32f, intensity, duration, damping, frequency);
		}

		public void PlayMagnetToggle()
		{
			PlayCue(new Vector3(0.035f, 0.015f, -0.12f), new Vector3(12f, -7f, 18f), 1f, 0.22f, 0.55f, 9f);
		}

		private void PlayCue(Vector3 positionVelocity, Vector3 rotationVelocity, float intensity, float duration = 0.24f, float damping = 0.82f, float frequency = 7.5f)
		{
			Configure();
			if (GameplayPresentationSettings.ReducedMotion)
			{
				RestoreNeutral();
				return;
			}
			equipPlayer.StopFeedbacks();
			equipPlayer.RestoreInitialValues();
			RestoreIdentityTransform();
			positionSpring.BumpPositionMin = positionVelocity;
			positionSpring.BumpPositionMax = positionVelocity;
			rotationSpring.BumpRotationMin = rotationVelocity;
			rotationSpring.BumpRotationMax = rotationVelocity;
			positionSpring.DeclaredDuration = duration;
			rotationSpring.DeclaredDuration = duration;
			positionSpring.DampingX = damping;
			positionSpring.DampingY = damping;
			positionSpring.DampingZ = damping;
			rotationSpring.DampingX = damping;
			rotationSpring.DampingY = damping;
			rotationSpring.DampingZ = damping;
			frequency = Mathf.Clamp(frequency, 0.1f, 6f);
			positionSpring.FrequencyX = frequency;
			positionSpring.FrequencyY = frequency;
			positionSpring.FrequencyZ = frequency;
			rotationSpring.FrequencyX = frequency;
			rotationSpring.FrequencyY = frequency;
			rotationSpring.FrequencyZ = frequency;
			lastCueFrame = Time.frameCount;
			cueRecoveryAt = Time.unscaledTime + Mathf.Max(0.08f, duration) + 0.35f;
			equipPlayer.PlayFeedbacks(base.transform.position, Mathf.Clamp01(intensity));
		}

		private static float ResolveHarvestStrength(float intensity)
		{
			return Mathf.Lerp(0.6f, 1.1f, Mathf.Clamp01(intensity));
		}

		public void RestoreNeutral()
		{
			if (equipPlayer != null)
			{
				equipPlayer.StopFeedbacks();
				equipPlayer.RestoreInitialValues();
			}
			lastCueFrame = -1;
			cueRecoveryAt = float.NegativeInfinity;
			RestoreIdentityTransform();
		}

		private void LateUpdate()
		{
			if (configured)
			{
				Vector3 localPosition = base.transform.localPosition;
				Quaternion localRotation = base.transform.localRotation;
				if (!float.IsFinite(localPosition.x) || !float.IsFinite(localPosition.y) || !float.IsFinite(localPosition.z) || localPosition.sqrMagnitude > 1.25f || !float.IsFinite(localRotation.x) || !float.IsFinite(localRotation.y) || !float.IsFinite(localRotation.z) || !float.IsFinite(localRotation.w) || (float.IsFinite(cueRecoveryAt) && Time.unscaledTime >= cueRecoveryAt))
				{
					RestoreNeutral();
				}
			}
		}

		private void OnDisable()
		{
			RestoreNeutral();
		}

		private void RestoreIdentityTransform()
		{
			base.transform.localPosition = Vector3.zero;
			base.transform.localRotation = Quaternion.identity;
			base.transform.localScale = Vector3.one;
		}
	}
}
