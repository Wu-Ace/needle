using System;
using System.Threading;

namespace NeedleInAHaystack
{
	public sealed class SoulOrbVoiceDsp
	{
		private const int Size = 4096;

		private const int Mask = 4095;

		private const int Window = 2048;

		private readonly float[] history = new float[4096];

		private readonly double drift;

		private int requested;

		private int applied;

		private int write;

		private double phase;

		private bool active;

		private float requestedWeight;

		private float weight;

		public float RequestedWeight => Volatile.Read(ref requestedWeight);

		public SoulOrbVoiceDsp(float pitch = 0.74f)
		{
			drift = Math.Max(0.0, Math.Min(0.9, 1.0 - (double)pitch)) / 2048.0;
		}

		public void SetWeight(float value)
		{
			value = (float.IsNaN(value) ? 0f : Math.Max(0f, Math.Min(1f, value)));
			int num = Volatile.Read(ref requested);
			int num2 = ((value > 0f) ? 1 : 0);
			if ((num & 1) != num2)
			{
				Interlocked.Exchange(ref requested, ((num + 2) & -2) | num2);
			}
			Volatile.Write(ref requestedWeight, value);
		}

		public void Process(float[] samples)
		{
			int num = Volatile.Read(ref requested);
			if (num != applied)
			{
				Array.Clear(history, 0, history.Length);
				write = 0;
				phase = 0.0;
				weight = (((num & 1) != 0) ? 0f : Volatile.Read(ref requestedWeight));
				applied = num;
				active = (num & 1) != 0;
			}
			if (!active || samples == null)
			{
				return;
			}
			for (int i = 0; i < samples.Length; i++)
			{
				float num2 = samples[i];
				history[write] = ((float.IsNaN(num2) || float.IsInfinity(num2)) ? 0f : Math.Max(-1f, Math.Min(1f, num2)));
				double num3 = phase + 0.5;
				if (num3 >= 1.0)
				{
					num3--;
				}
				double num4 = 0.5 - 0.5 * Math.Cos(Math.PI * 2.0 * phase);
				float num5 = (float)((double)Read(2.0 + 2048.0 * phase) * num4 + (double)Read(2.0 + 2048.0 * num3) * (1.0 - num4));
				weight += (Volatile.Read(ref requestedWeight) - weight) * 0.002f;
				samples[i] = history[write] * (1f - weight) + num5 * weight;
				write = (write + 1) & 0xFFF;
				phase += drift;
				if (phase >= 1.0)
				{
					phase--;
				}
			}
		}

		private float Read(double delay)
		{
			double num = (double)write - delay;
			int num2 = (int)Math.Floor(num);
			float num3 = (float)(num - (double)num2);
			return history[num2 & 0xFFF] * (1f - num3) + history[(num2 + 1) & 0xFFF] * num3;
		}
	}
}
