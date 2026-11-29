using UnityEngine;

namespace NeedleInAHaystack
{
	internal sealed class ClawMovementAudio
	{
		internal const float FadeOutSeconds = 0.12f;

		private const float MotionGraceSeconds = 0.09f;

		private readonly AudioSource entry;

		private readonly AudioSource loop;

		private Vector3 previousPosition;

		private float previousClosure;

		private float lastMotionAt = float.NegativeInfinity;

		private float gain;

		private bool running;

		internal ClawMovementAudio(Transform claw, Vector3 position, float closure)
		{
			previousPosition = position;
			previousClosure = closure;
			GameObject gameObject = new GameObject("Claw motor audio");
			gameObject.transform.SetParent(claw, worldPositionStays: false);
			entry = gameObject.AddComponent<AudioSource>();
			loop = gameObject.AddComponent<AudioSource>();
			GameplaySfxPlayback.ConfigureSpatialSource(entry, 1.2f, 24f);
			GameplaySfxPlayback.ConfigureSpatialLoopSource(loop, 1.2f, 24f);
			GameplaySfxLibrary gameplaySfxLibrary = GameplaySfxLibrary.ResolveActiveLibrary();
			entry.outputAudioMixerGroup = (loop.outputAudioMixerGroup = ((gameplaySfxLibrary != null) ? gameplaySfxLibrary.WorldOutput : null));
			entry.clip = global::RecoveryAudio.Resolve(Resources.Load<AudioClip>("Audio/ClawMachine/Movement/ClawMoveEntry"));
			loop.clip = global::RecoveryAudio.Resolve(Resources.Load<AudioClip>("Audio/ClawMachine/Movement/ClawMovingLoop"));
		}

		internal void Tick(Vector3 position, float closure, bool active, float now, float deltaTime)
		{
			Vector3 vector = position - previousPosition;
			vector.y = 0f;
			bool flag = vector.sqrMagnitude > 1E-06f;
			previousPosition = position;
			previousClosure = closure;
			if (active & flag)
			{
				lastMotionAt = now;
			}
			bool flag2 = active && now - lastMotionAt <= 0.09f;
			if (!flag2 && !running && gain <= 0f)
			{
				return;
			}
			if (flag2 && !running)
			{
				running = true;
				gain = 1f;
				double num = AudioSettings.dspTime + 0.015;
				if (entry.clip != null)
				{
					entry.PlayScheduled(num);
				}
				if (loop.clip != null)
				{
					loop.PlayScheduled(num + (double)((entry.clip != null) ? entry.clip.length : 0f));
				}
			}
			gain = Mathf.MoveTowards(gain, flag2 ? 1f : 0f, Mathf.Max(0f, deltaTime) / (flag2 ? 0.035f : 0.12f));
			GameplaySfxPlayback.ApplyLoopVolume(entry, 0.21f * gain);
			GameplaySfxPlayback.ApplyLoopVolume(loop, 0.195f * gain);
			if (!flag2 && gain <= 0f)
			{
				Stop();
			}
		}

		internal void Stop()
		{
			entry.Stop();
			loop.Stop();
			gain = 0f;
			running = false;
			lastMotionAt = float.NegativeInfinity;
		}

		internal void Dispose()
		{
			Stop();
			Object.Destroy(entry.gameObject);
		}
	}
}
