using System;
using System.Threading;

namespace NeedleInAHaystack
{
	public sealed class MegaphoneVoiceDsp
	{
		private int requested;

		private bool active;

		private int applied;

		private float previousInput;

		private float highPass;

		private float lowPass;

		private const float HighPassCoefficient = 0.9622f;

		private const float LowPassCoefficient = 0.282f;

		public void SetEnabled(bool enabled)
		{
			int num = Volatile.Read(ref requested);
			int num2 = (enabled ? 1 : 0);
			if ((num & 1) != num2)
			{
				Interlocked.Exchange(ref requested, ((num + 2) & -2) | num2);
			}
		}

		public void Process(float[] samples)
		{
			int num = Volatile.Read(ref requested);
			if (applied != num)
			{
				previousInput = (highPass = (lowPass = 0f));
				applied = num;
				active = (num & 1) != 0;
			}
			if (active && samples != null)
			{
				for (int i = 0; i < samples.Length; i++)
				{
					float num2 = (float.IsFinite(samples[i]) ? Math.Max(-1f, Math.Min(1f, samples[i])) : 0f);
					highPass = 0.9622f * (highPass + num2 - previousInput);
					previousInput = num2;
					lowPass += 0.282f * (highPass - lowPass);
					samples[i] = (float)(0.95 * Math.Tanh((double)lowPass * 8.4));
				}
			}
		}

		public static float Rms(float[] samples)
		{
			if (samples == null || samples.Length == 0)
			{
				return 0f;
			}
			double num = 0.0;
			foreach (float num2 in samples)
			{
				double num3 = (float.IsFinite(num2) ? Math.Max(-1f, Math.Min(1f, num2)) : 0f);
				num += num3 * num3;
			}
			return (float)Math.Sqrt(num / (double)samples.Length);
		}
	}
}
