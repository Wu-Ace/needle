using MetaVoiceChat.Input;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class MetaVoiceChatInputFilter : VcInputFilter
	{
		[SerializeField]
		private ProximityVoiceChat bridge;

		private int voiceActivityHangoverFrames;

		protected override void Filter(int index, ref float[] samples)
		{
			if (bridge == null)
			{
				bridge = GetComponentInParent<ProximityVoiceChat>();
			}
			if (samples == null || bridge == null)
			{
				return;
			}
			if (!bridge.ShouldCaptureVoice())
			{
				voiceActivityHangoverFrames = 0;
				bridge.ReportCapturedFrame(0f, transmitting: false);
				samples = null;
				return;
			}
			float inputGain = bridge.InputGain;
			for (int i = 0; i < samples.Length; i++)
			{
				samples[i] = Mathf.Clamp(samples[i] * inputGain, -1f, 1f);
			}
			float num = ProximityVoiceChat.CalculateRms(samples, samples.Length);
			bool flag;
			if (num >= bridge.VoiceActivityThreshold)
			{
				voiceActivityHangoverFrames = 40;
				flag = true;
			}
			else if (voiceActivityHangoverFrames > 0)
			{
				voiceActivityHangoverFrames--;
				flag = true;
			}
			else
			{
				flag = false;
			}
			bridge.ReportCapturedFrame(num, flag);
			if (!flag)
			{
				samples = null;
			}
		}
	}
}
