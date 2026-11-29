using UnityEngine;

namespace NeedleInAHaystack
{
	internal struct SteppedSpeechMouth
	{
		internal const float FramesPerSecond = 8f;

		private bool active;

		private float nextFrameAt;

		private float peak;

		private float heldShape;

		internal float Sample(float amplitude, bool speaking, float now)
		{
			if (!speaking)
			{
				this = default;
				return 0f;
			}
			amplitude = Mathf.Clamp01(amplitude);
			peak = Mathf.Max(peak, amplitude);
			if (!active || now >= nextFrameAt)
			{
				active = true;
				heldShape = Quantize(peak);
				peak = 0f;
				nextFrameAt = now + 0.125f;
			}
			return heldShape;
		}

		internal static float Quantize(float amplitude)
		{
			if (amplitude < 0.12f)
			{
				return 0f;
			}
			if (amplitude < 0.34f)
			{
				return 0.22f;
			}
			if (amplitude < 0.58f)
			{
				return 0.46f;
			}
			if (amplitude < 0.82f)
			{
				return 0.7f;
			}
			return 1f;
		}
	}
}
