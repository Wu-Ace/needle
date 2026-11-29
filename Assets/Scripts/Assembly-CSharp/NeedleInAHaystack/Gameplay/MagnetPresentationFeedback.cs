using UnityEngine;
using UnityEngine.Audio;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	internal sealed class MagnetPresentationFeedback : MonoBehaviour
	{
		private const float FeedbackTimeoutSeconds = 0.26f;

		private static readonly Collider[] TargetOverlapBuffer = new Collider[12];

		private static GameplaySfxLibrary cachedLibrary;

		private AudioSource hum;

		private MagnetTargetTintFeedback tintedTarget;

		private int ownerToken;

		private MagnetPresentationSignal signal;

		private float appliedSignalUpdatedAt = float.NegativeInfinity;

		private byte appliedRecoilSequence;

		private float recoilOffset;

		private float recoilVelocity;

		private bool powered;

		private bool wasAccelerating;

		private void Awake()
		{
			ownerToken = GetInstanceID();
		}

		private void OnDisable()
		{
			ReleaseTint();
			powered = false;
			if (hum != null)
			{
				hum.volume = 0f;
				hum.Stop();
			}
			wasAccelerating = false;
		}

		public void SetPowered(bool value)
		{
			powered = value;
		}

		public void ApplySignal(MagnetPresentationSignal latest)
		{
			signal = latest;
			if (!Mathf.Approximately(latest.UpdatedAt, appliedSignalUpdatedAt))
			{
				appliedSignalUpdatedAt = latest.UpdatedAt;
				if (latest.Accelerating)
				{
					RefreshTintTarget(latest.TargetPosition, latest.Load01);
				}
			}
			if (latest.RecoilSequence != appliedRecoilSequence)
			{
				appliedRecoilSequence = latest.RecoilSequence;
				if ((latest.RecoilFlags & MagnetRecoilFlags.Arrival) != MagnetRecoilFlags.None)
				{
					recoilVelocity -= Mathf.Lerp(0.36f, 0.72f, latest.Load01);
					GameplayEventSfx.PlayWorld(GameplaySfxEvent.MagnetPulledImpact, latest.TargetPosition, Mathf.Lerp(0.96f, 1.04f, latest.Load01), Mathf.Lerp(0.34f, 0.74f, latest.Load01));
				}
				if ((latest.RecoilFlags & MagnetRecoilFlags.Release) != MagnetRecoilFlags.None)
				{
					recoilVelocity += Mathf.Lerp(0.24f, 0.48f, latest.Load01);
				}
			}
		}

		public void TickPose(ref Vector3 position, ref Quaternion rotation)
		{
			float num = Mathf.Min(0.05f, Time.unscaledDeltaTime);
			bool flag = signal.Accelerating && Time.unscaledTime - signal.UpdatedAt <= 0.26f;
			if (!flag && wasAccelerating)
			{
				ReleaseTint();
			}
			wasAccelerating = flag;
			TickHum(powered, signal.Load01, num);
			recoilVelocity += ((0f - recoilOffset) * 72f - recoilVelocity * 14f) * num;
			recoilOffset += recoilVelocity * num;
			recoilOffset = Mathf.Clamp(recoilOffset, -0.04f, 0.03f);
			position += rotation * new Vector3(0f, recoilOffset * 0.2f, recoilOffset);
			rotation *= Quaternion.Euler((0f - recoilOffset) * 92f, 0f, recoilOffset * 24f);
		}

		private void TickHum(bool isPowered, float load01, float dt)
		{
			if (isPowered)
			{
				EnsureHum();
			}
			if (!(hum == null))
			{
				load01 = Mathf.Clamp01(load01);
				float target = (isPowered ? GameplaySfxPlayback.ResolveSfxVolume(Mathf.Lerp(0.15f, 0.48f, load01)) : 0f);
				hum.volume = Mathf.MoveTowards(hum.volume, target, dt * 1.9f);
				hum.pitch = Mathf.Lerp(0.82f, 1.1f, load01);
				if (hum.volume > 0.001f && !hum.isPlaying)
				{
					hum.Play();
				}
				else if (!isPowered && hum.volume <= 0.001f && hum.isPlaying)
				{
					hum.Stop();
				}
			}
		}

		private void EnsureHum()
		{
			if (hum != null)
			{
				return;
			}
			GameplaySfxLibrary gameplaySfxLibrary = ResolveLibrary();
			AudioClip audioClip = FindFirstClip(gameplaySfxLibrary?.GetEventBank(GameplaySfxEvent.MagnetEngage));
			if (!(audioClip == null))
			{
				hum = base.gameObject.AddComponent<AudioSource>();
				hum.playOnAwake = false;
				hum.loop = true;
				hum.clip = global::RecoveryAudio.Resolve(audioClip);
				hum.volume = 0f;
				hum.spatialBlend = 1f;
				hum.minDistance = 1.4f;
				hum.maxDistance = 18f;
				hum.rolloffMode = AudioRolloffMode.Logarithmic;
				hum.dopplerLevel = 0f;
				AudioMixerGroup worldOutput = gameplaySfxLibrary.WorldOutput;
				if (worldOutput != null)
				{
					hum.outputAudioMixerGroup = worldOutput;
				}
			}
		}

		private static GameplaySfxLibrary ResolveLibrary()
		{
			if (cachedLibrary != null)
			{
				return cachedLibrary;
			}
			cachedLibrary = GameplaySfxLibrary.ResolveActiveLibrary();
			return cachedLibrary;
		}

		private static AudioClip FindFirstClip(AudioClip[] bank)
		{
			if (bank == null)
			{
				return null;
			}
			for (int i = 0; i < bank.Length; i++)
			{
				if (bank[i] != null)
				{
					return bank[i];
				}
			}
			return null;
		}

		private void RefreshTintTarget(Vector3 targetPosition, float load01)
		{
			int num = Physics.OverlapSphereNonAlloc(targetPosition, 0.72f, TargetOverlapBuffer, -1, QueryTriggerInteraction.Ignore);
			Rigidbody rigidbody = null;
			float num2 = float.MaxValue;
			for (int i = 0; i < num; i++)
			{
				Collider collider = TargetOverlapBuffer[i];
				TargetOverlapBuffer[i] = null;
				Rigidbody rigidbody2 = ((collider != null) ? collider.attachedRigidbody : null);
				if (!(rigidbody2 == null) && !(rigidbody2.GetComponentInParent<PhysicsPlayerController>() != null))
				{
					float sqrMagnitude = (rigidbody2.worldCenterOfMass - targetPosition).sqrMagnitude;
					if (!(sqrMagnitude >= num2))
					{
						num2 = sqrMagnitude;
						rigidbody = rigidbody2;
					}
				}
			}
			if (!(rigidbody == null))
			{
				MagnetTargetTintFeedback magnetTargetTintFeedback = rigidbody.GetComponent<MagnetTargetTintFeedback>() ?? rigidbody.gameObject.AddComponent<MagnetTargetTintFeedback>();
				if (magnetTargetTintFeedback != tintedTarget)
				{
					ReleaseTint();
				}
				tintedTarget = magnetTargetTintFeedback;
				tintedTarget.Touch(ownerToken, load01);
			}
		}

		private void ReleaseTint()
		{
			if (tintedTarget != null)
			{
				tintedTarget.Release(ownerToken);
			}
			tintedTarget = null;
		}
	}
}
