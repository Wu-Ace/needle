using MetaVoiceChat.Output;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class MetaVoiceChatPresentationFilter : VcOutputFilter
	{
		[SerializeField]
		private ProximityVoiceChat bridge;

		private readonly MegaphoneVoiceDsp megaphone = new MegaphoneVoiceDsp();

		private readonly PillsVoiceDsp pills = new PillsVoiceDsp();

		private readonly SoulOrbVoiceDsp soulOrb = new SoulOrbVoiceDsp();

		internal const float PlaybackGain = 1.35f;

		private const float LimiterKnee = 0.8f;

		internal float SoulOrbWeight => soulOrb.RequestedWeight;

		private void Awake()
		{
			if (bridge == null)
			{
				bridge = GetComponentInParent<ProximityVoiceChat>();
			}
		}

		internal void SetMegaphone(bool enabled)
		{
			megaphone.SetEnabled(enabled);
		}

		internal void SetPillsWeight(float weight)
		{
			pills.SetWeight(weight);
		}

		internal void SetPills(bool enabled)
		{
			pills.SetEnabled(enabled);
		}

		internal void SetSoulOrbWeight(float weight)
		{
			soulOrb.SetWeight(weight);
		}

		protected override void Filter(int index, float[] samples, float targetLatency)
		{
			if (samples != null)
			{
				if ((object)bridge != null)
				{
					bridge.QueueDecodedFrame(MegaphoneVoiceDsp.Rms(samples));
				}
				soulOrb.Process(samples);
				pills.Process(samples);
				megaphone.Process(samples);
				ApplyPlaybackGain(samples);
			}
		}

		internal static void ApplyPlaybackGain(float[] samples)
		{
			for (int i = 0; i < samples.Length; i++)
			{
				float num = samples[i] * 1.35f;
				float num2 = ((num < 0f) ? (0f - num) : num);
				if (num2 > 0.8f)
				{
					float num3 = (num2 - 0.8f) / 0.19999999f;
					num2 = 0.8f + 0.19999999f * (num3 / (1f + num3));
					num = ((num < 0f) ? (0f - num2) : num2);
				}
				samples[i] = num;
			}
		}
	}
}
