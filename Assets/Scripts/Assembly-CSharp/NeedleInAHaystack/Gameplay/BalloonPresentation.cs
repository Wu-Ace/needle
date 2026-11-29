using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class BalloonPresentation : MonoBehaviour
	{
		private Transform envelope;

		private AudioSource sound;

		private bool equipped;

		private float started;

		public void Equip()
		{
			if (!equipped && FullGameToolPolicy.Allows(HayTool.Balloon))
			{
				equipped = true;
				started = Time.time;
				envelope = base.transform.Find("Envelope");
				if (sound == null)
				{
					sound = base.gameObject.AddComponent<AudioSource>();
				}
				GameplaySfxPlayback.ConfigureSpatialLoopSource(sound, 1f, 12f);
				sound.loop = false;
				sound.clip = global::RecoveryAudio.Resolve(Resources.Load<AudioClip>("FullGameTools/Audio/BalloonInflate/BalloonInflate"));
				GameplaySfxPlayback.ApplyLoopVolume(sound, 0.65f);
				if (sound.clip != null)
				{
					sound.Play();
				}
				ApplyScale();
			}
		}

		private void ApplyScale()
		{
			if (envelope != null)
			{
				envelope.localScale = Vector3.one * Mathf.Lerp(0.15f, 1f, Mathf.SmoothStep(0f, 1f, (Time.time - started) / 0.65f));
			}
		}

		private void Update()
		{
			if (equipped)
			{
				ApplyScale();
				GameplaySfxPlayback.ApplyLoopVolume(sound, 0.65f);
			}
		}

		private void OnDisable()
		{
			equipped = false;
			if (sound != null)
			{
				sound.Stop();
			}
		}
	}
}
