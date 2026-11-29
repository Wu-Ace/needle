using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class ConveyorDetectorSignal : MonoBehaviour
	{
		private static AudioClip alarm;

		private AudioSource source;

		private Light lamp;

		private HayInventoryWorldItem gate;

		private float needleAlertUntil;

		private float alarmUntil;

		public void Pulse(bool needle = false)
		{
			alarmUntil = Time.unscaledTime + 1f;
			if (needle)
			{
				needleAlertUntil = Time.unscaledTime + 8f;
			}
			if (source == null)
			{
				source = base.gameObject.AddComponent<AudioSource>();
				source.playOnAwake = false;
				GameplaySfxPlayback.ConfigureSpatialLoopSource(source, 2f, 22f);
				if ((object)alarm == null)
				{
					alarm = Resources.Load<AudioClip>("Audio/September2026/ConveyorDetectorAlarmLoop");
				}
				source.clip = global::RecoveryAudio.Resolve(alarm);
				source.volume = 0f;
			}
			if (lamp == null)
			{
				GameObject gameObject = new GameObject("Detector warning lamp");
				gameObject.transform.SetParent(base.transform, worldPositionStays: false);
				gameObject.transform.localPosition = new Vector3(0f, 1.5f, 0f);
				lamp = gameObject.AddComponent<Light>();
				lamp.type = LightType.Point;
				lamp.color = new Color(1f, 0.08f, 0.025f);
				lamp.range = 2f;
				lamp.shadows = LightShadows.None;
			}
		}

		private void Update()
		{
			if (gate == null)
			{
				gate = GetComponent<HayInventoryWorldItem>();
			}
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			int num;
			if (gate != null && gate.IsSpawned && gate.ToolActive && !gate.IsHeld && activeLocalDirector != null)
			{
				num = (activeLocalDirector.HasDetectorCargo(gate.DropId) ? 1 : 0);
				if (num != 0 && source == null)
				{
					Pulse();
				}
			}
			else
			{
				num = 0;
			}
			bool flag = num != 0 || Time.unscaledTime < alarmUntil;
			if (source != null)
			{
				bool flag2 = Time.unscaledTime < needleAlertUntil;
				source.pitch = (flag2 ? 1.35f : 1f);
				float target = (flag ? GameplaySfxPlayback.ResolveSfxVolume(flag2 ? 0.65f : 0.35f) : 0f);
				source.volume = Mathf.MoveTowards(source.volume, target, Time.unscaledDeltaTime * 2f);
				if (flag && source.clip != null && !source.isPlaying)
				{
					source.Play();
				}
				if (!flag && source.volume <= 0.001f)
				{
					source.Stop();
				}
			}
			if (lamp != null)
			{
				bool flag3 = Time.unscaledTime < needleAlertUntil;
				lamp.color = (flag3 ? new Color(1f, 0.8f, 0.05f) : new Color(1f, 0.08f, 0.025f));
				lamp.intensity = ((!flag) ? 0f : ((Mathf.Sin(Time.unscaledTime * 20f) > 0f) ? ((float)(flag3 ? 4 : 2)) : 0.15f));
			}
		}

		private void OnDisable()
		{
			alarmUntil = (needleAlertUntil = 0f);
			if (source != null)
			{
				source.Stop();
				source.volume = 0f;
			}
			if (lamp != null)
			{
				lamp.intensity = 0f;
			}
		}
	}
}
