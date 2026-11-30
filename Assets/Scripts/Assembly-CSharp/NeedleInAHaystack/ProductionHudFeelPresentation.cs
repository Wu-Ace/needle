using System.Collections.Generic;
using NeedleInAHaystack.IndependentMotion;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	internal sealed class ProductionHudFeelPresentation : MonoBehaviour
	{
		private const float InteractionPulseMinimumScale = 0.88f;

		private const float InteractionPulseMaximumScale = 1.14f;

		private const float InteractionPulseSafetyDuration = 0.35f;

		private const float InteractionSpringFrequency = 8f;

		private const float MaximumAuthoredInteractionScale = 4f;

		private const float MaximumAuthoredInteractionSize = 64f;

		private static readonly Vector2 DefaultInteractionSize = new Vector2(7f, 7f);

		private MotionPlayer interactionPlayer;

		private ScaleCue interactionScale;

		private Transform interactionScaleDriver;

		private Transform interactionTarget;

		private RectTransform interactionRect;

		private Vector3 interactionBaseScale = Vector3.one;

		private Vector2 interactionBaseSize = DefaultInteractionSize;

		private float interactionPulseExpiresAt = -1f;

		private bool interactionPulseActive;

		private MotionPlayer moneyPlayer;

		private ScaleCue moneyScale;

		private RotationCue moneyRotation;

		private Transform moneyTarget;

		private Vector3 moneyBaseScale = Vector3.one;

		private Quaternion moneyBaseRotation = Quaternion.identity;

		private MotionPlayer majorPlayer;

		private ScaleCue majorScale;

		private RotationCue majorRotation;

		private Transform majorTarget;

		private Vector3 majorBaseScale = Vector3.one;

		private Quaternion majorBaseRotation = Quaternion.identity;

		public void PlayInteraction(Transform target, bool accepted)
		{
			if (!(target == null))
			{
				EnsureInteraction(target);
				RestoreInteraction();
				if (!GameplayPresentationSettings.ReducedMotion)
				{
					float num = (accepted ? 8.5f : 4.5f);
					interactionScale.BumpScaleMin = Vector3.one * num;
					interactionScale.BumpScaleMax = Vector3.one * num;
					interactionPulseActive = true;
					interactionPulseExpiresAt = Time.unscaledTime + 0.35f;
					interactionPlayer.PlayFeedbacks();
					ApplyInteractionScale();
				}
			}
		}

		public void ResetInteraction()
		{
			RestoreInteraction();
		}

		public void PlayMoneyIncrease(Transform target, float strength = 1f)
		{
			if (!(target == null))
			{
				EnsureMoney(target);
				RestoreMoney();
				if (!GameplayPresentationSettings.ReducedMotion)
				{
					strength = Mathf.Clamp(strength, 0.25f, 3f);
					moneyScale.BumpScaleMin = Vector3.one * 11f * strength;
					moneyScale.BumpScaleMax = Vector3.one * 11f * strength;
					moneyRotation.BumpRotationMin = new Vector3(0f, 0f, -24f * strength);
					moneyRotation.BumpRotationMax = new Vector3(0f, 0f, 24f * strength);
					moneyPlayer.PlayFeedbacks();
				}
			}
		}

		public void PlayMoneyDecrease(Transform target)
		{
			if (!(target == null))
			{
				EnsureMoney(target);
				RestoreMoney();
				if (!GameplayPresentationSettings.ReducedMotion)
				{
					moneyScale.BumpScaleMin = Vector3.one * -11f;
					moneyScale.BumpScaleMax = Vector3.one * -11f;
					moneyRotation.BumpRotationMin = new Vector3(0f, 0f, -24f);
					moneyRotation.BumpRotationMax = new Vector3(0f, 0f, -24f);
					moneyPlayer.PlayFeedbacks();
				}
			}
		}

		public void PlayMajorPayoff(Transform target, float revealDelay)
		{
			if (!(target == null))
			{
				EnsureMajor(target, revealDelay);
				RestoreMajor();
				if (!GameplayPresentationSettings.ReducedMotion)
				{
					majorScale.BumpScaleMin = Vector3.one * 14f;
					majorScale.BumpScaleMax = Vector3.one * 14f;
					majorRotation.BumpRotationMin = new Vector3(0f, 0f, -7f);
					majorRotation.BumpRotationMax = new Vector3(0f, 0f, 7f);
					majorPlayer.PlayFeedbacks();
				}
			}
		}

		private void EnsureInteraction(Transform target)
		{
			if (interactionPlayer == null)
			{
				interactionPlayer = CreatePlayer("Feel Interaction Confirmation");
				interactionScale = new ScaleCue
				{
					Label = "Interaction confirm",
					Timing = UnscaledTiming(),
					DeclaredDuration = 0.16f,
					Mode = ScaleCue.Modes.Bump,
					DampingX = 0.8f,
					DampingY = 0.8f,
					DampingZ = 0.8f,
					FrequencyX = 8f,
					FrequencyY = 8f,
					FrequencyZ = 8f
				};
				interactionScaleDriver = interactionPlayer.transform;
				interactionScaleDriver.localScale = Vector3.one;
				interactionScale.AnimateScaleTarget = interactionScaleDriver;
				interactionPlayer.FeedbacksList.Add(interactionScale);
				interactionPlayer.Initialization(true);
			}
			if (!(interactionTarget == target))
			{
				if (interactionTarget != null)
				{
					RestoreInteraction();
				}
				interactionTarget = target;
				interactionRect = target as RectTransform;
				interactionBaseScale = SanitizeInteractionBaseScale(target.localScale);
				interactionBaseSize = ((interactionRect != null) ? SanitizeInteractionBaseSize(interactionRect.sizeDelta) : DefaultInteractionSize);
				ApplyInteractionBaseline();
			}
		}

		private void EnsureMoney(Transform target)
		{
			if (moneyPlayer != null && (moneyScale == null || moneyRotation == null))
			{
				foreach (MotionCue feedbacks in moneyPlayer.FeedbacksList)
				{
					if (feedbacks is ScaleCue mMF_ScaleSpring)
					{
						moneyScale = mMF_ScaleSpring;
					}
					if (feedbacks is RotationCue mMF_RotationSpring)
					{
						moneyRotation = mMF_RotationSpring;
					}
				}
			}
			if (moneyPlayer == null || moneyScale == null || moneyRotation == null)
			{
				RestoreMoney();
				if (moneyPlayer == null)
				{
					moneyPlayer = CreatePlayer("Feel Money Reward");
				}
				else
				{
					moneyPlayer.FeedbacksList.Clear();
				}
				moneyTarget = null;
				moneyScale = new ScaleCue
				{
					Label = "Money reward scale",
					Timing = UnscaledTiming(),
					DeclaredDuration = 0.32f,
					Mode = ScaleCue.Modes.Bump,
					DampingX = 0.72f,
					DampingY = 0.72f,
					DampingZ = 0.72f,
					FrequencyX = 8.5f,
					FrequencyY = 8.5f,
					FrequencyZ = 8.5f
				};
				moneyRotation = new RotationCue
				{
					Label = "Money reward shake",
					Timing = UnscaledTiming(),
					DeclaredDuration = 0.32f,
					RotationSpace = Space.Self,
					Mode = RotationCue.Modes.Bump,
					DampingX = 0.72f,
					DampingY = 0.72f,
					DampingZ = 0.72f,
					FrequencyX = 9f,
					FrequencyY = 9f,
					FrequencyZ = 9f
				};
				moneyPlayer.FeedbacksList.Add(moneyScale);
				moneyPlayer.FeedbacksList.Add(moneyRotation);
			}
			if (!(moneyTarget == target))
			{
				if (moneyTarget != null)
				{
					RestoreMoney();
				}
				moneyTarget = target;
				moneyBaseScale = target.localScale;
				moneyBaseRotation = target.localRotation;
				moneyScale.AnimateScaleTarget = target;
				moneyRotation.AnimateRotationTarget = target;
				moneyPlayer.Initialization(true);
			}
		}

		private void EnsureMajor(Transform target, float revealDelay)
		{
			revealDelay = Mathf.Max(0f, revealDelay);
			if (majorPlayer == null)
			{
				majorPlayer = CreatePlayer("Feel Major Payoff");
				majorScale = new ScaleCue
				{
					Label = "Major payoff title scale",
					Timing = UnscaledTiming(),
					DeclaredDuration = 0.44f,
					Mode = ScaleCue.Modes.Bump,
					DampingX = 0.68f,
					DampingY = 0.68f,
					DampingZ = 0.68f,
					FrequencyX = 7.2f,
					FrequencyY = 7.2f,
					FrequencyZ = 7.2f
				};
				majorRotation = new RotationCue
				{
					Label = "Major payoff title settle",
					Timing = UnscaledTiming(),
					DeclaredDuration = 0.44f,
					RotationSpace = Space.Self,
					Mode = RotationCue.Modes.Bump,
					DampingX = 0.7f,
					DampingY = 0.7f,
					DampingZ = 0.7f,
					FrequencyX = 7.5f,
					FrequencyY = 7.5f,
					FrequencyZ = 7.5f
				};
				majorPlayer.FeedbacksList.Add(majorScale);
				majorPlayer.FeedbacksList.Add(majorRotation);
			}
			majorScale.Timing.InitialDelay = revealDelay;
			majorRotation.Timing.InitialDelay = revealDelay;
			if (majorTarget == target)
			{
				majorPlayer.Initialization(true);
				return;
			}
			if (majorTarget != null)
			{
				RestoreMajor();
			}
			majorTarget = target;
			majorBaseScale = target.localScale;
			majorBaseRotation = target.localRotation;
			majorScale.AnimateScaleTarget = target;
			majorRotation.AnimateRotationTarget = target;
			majorPlayer.Initialization(true);
		}

		private MotionPlayer CreatePlayer(string playerName)
		{
			GameObject obj = new GameObject(playerName);
			obj.hideFlags = HideFlags.DontSave;
			obj.transform.SetParent(base.transform, worldPositionStays: false);
			MotionPlayer mMF_Player = obj.AddComponent<MotionPlayer>();
			mMF_Player.FeedbacksList = new List<MotionCue>(2);
			return mMF_Player;
		}

		private static MotionTiming UnscaledTiming()
		{
			return new MotionTiming
			{
				Unscaled = true
			};
		}

		private void LateUpdate()
		{
			if (!(interactionTarget == null))
			{
				if (!interactionPulseActive)
				{
					ApplyInteractionBaseline();
				}
				else if (GameplayPresentationSettings.ReducedMotion || !interactionTarget.gameObject.activeInHierarchy || Time.unscaledTime >= interactionPulseExpiresAt)
				{
					RestoreInteraction();
				}
				else
				{
					ApplyInteractionScale();
				}
			}
		}

		private void ApplyInteractionScale()
		{
			if (!(interactionTarget == null))
			{
				Vector3 vector = ((interactionScaleDriver != null) ? interactionScaleDriver.localScale : Vector3.one);
				float num = (vector.x + vector.y) * 0.5f;
				if (!IsFinite(num))
				{
					num = 1f;
				}
				num = Mathf.Clamp(Mathf.Abs(num), 0.88f, 1.14f);
				interactionTarget.localScale = new Vector3(interactionBaseScale.x * num, interactionBaseScale.y * num, interactionBaseScale.z);
				if (interactionRect != null)
				{
					interactionRect.sizeDelta = interactionBaseSize;
				}
			}
		}

		private void ApplyInteractionBaseline()
		{
			if (!(interactionTarget == null))
			{
				interactionTarget.localScale = interactionBaseScale;
				if (interactionRect != null)
				{
					interactionRect.sizeDelta = interactionBaseSize;
				}
			}
		}

		private static Vector3 SanitizeInteractionBaseScale(Vector3 observed)
		{
			if (!IsFinite(observed.x) || !IsFinite(observed.y) || !IsFinite(observed.z) || observed.x <= 0f || observed.y <= 0f || observed.z <= 0f || observed.x > 4f || observed.y > 4f || observed.z > 4f)
			{
				return Vector3.one;
			}
			return observed;
		}

		private static Vector2 SanitizeInteractionBaseSize(Vector2 observed)
		{
			if (!IsFinite(observed.x) || !IsFinite(observed.y) || observed.x <= 0f || observed.y <= 0f || observed.x > 64f || observed.y > 64f)
			{
				return DefaultInteractionSize;
			}
			return observed;
		}

		private static bool IsFinite(float value)
		{
			if (!float.IsNaN(value))
			{
				return !float.IsInfinity(value);
			}
			return false;
		}

		private void RestoreInteraction()
		{
			interactionPulseActive = false;
			interactionPulseExpiresAt = -1f;
			if (interactionPlayer != null && interactionTarget != null)
			{
				interactionPlayer.StopFeedbacks();
				interactionPlayer.RestoreInitialValues();
			}
			if (interactionScaleDriver != null)
			{
				interactionScaleDriver.localScale = Vector3.one;
			}
			ApplyInteractionBaseline();
		}

		private void RestoreMoney()
		{
			if (moneyPlayer != null && moneyTarget != null)
			{
				moneyPlayer.StopFeedbacks();
				moneyPlayer.RestoreInitialValues();
			}
			if (!(moneyTarget == null))
			{
				moneyTarget.localScale = moneyBaseScale;
				moneyTarget.localRotation = moneyBaseRotation;
			}
		}

		private void RestoreMajor()
		{
			if (majorPlayer != null && majorTarget != null)
			{
				majorPlayer.StopFeedbacks();
				majorPlayer.RestoreInitialValues();
			}
			if (!(majorTarget == null))
			{
				majorTarget.localScale = majorBaseScale;
				majorTarget.localRotation = majorBaseRotation;
			}
		}

		private void OnDisable()
		{
			RestoreInteraction();
			RestoreMoney();
			RestoreMajor();
		}
	}
}
