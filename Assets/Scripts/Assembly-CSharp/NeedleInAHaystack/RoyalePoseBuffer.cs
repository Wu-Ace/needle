using System;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal sealed class RoyalePoseBuffer
	{
		private const int Capacity = 8;

		private const double MinimumDelay = 0.02;

		private const double MaximumDelay = 1.0;

		private const double DelayMargin = 0.02;

		private const double MaximumExtrapolation = 0.1;

		internal const float SnapDistance = 6f;

		private readonly RoyalePoseSample[] samples = new RoyalePoseSample[8];

		private int count;

		private double delay = 0.1;

		private double interval = 1.0 / 30.0;

		public bool HasSample => count > 0;

		public RoyalePoseSample Newest => samples[count - 1];

		public double Delay => delay;

		public void Clear()
		{
			count = 0;
			delay = 0.1;
			interval = 1.0 / 30.0;
		}

		public bool Add(in RoyalePoseSample sample, double now)
		{
			if (!IsFinite(sample.Position) || !float.IsFinite(sample.Yaw) || !float.IsFinite(sample.Pitch) || double.IsNaN(sample.Time) || double.IsInfinity(sample.Time))
			{
				return false;
			}
			if (count > 0 && sample.Time <= samples[count - 1].Time)
			{
				return false;
			}
			if (count > 0)
			{
				double num = Math.Min(0.5, Math.Max(1.0 / 60.0, sample.Time - samples[count - 1].Time));
				interval += (num - interval) * 0.25;
			}
			if (count == 8)
			{
				Array.Copy(samples, 1, samples, 0, 7);
				count--;
			}
			samples[count++] = sample;
			double num2 = Math.Max(0.0, now - sample.Time) + interval + 0.02;
			delay += (num2 - delay) * ((num2 > delay) ? 0.3 : 0.03);
			delay = Math.Min(1.0, Math.Max(0.02, delay));
			return true;
		}

		public bool TrySample(double now, out Vector3 position, out float yaw, out float pitch)
		{
			position = default;
			yaw = (pitch = 0f);
			if (count == 0)
			{
				return false;
			}
			double num = now - delay;
			int i;
			for (i = 0; i < count && samples[i].Time <= num; i++)
			{
			}
			if (i == 0)
			{
				Set(in samples[0], out position, out yaw, out pitch);
				return true;
			}
			RoyalePoseSample sample = samples[i - 1];
			if (i == count)
			{
				Set(in sample, out position, out yaw, out pitch);
				if (count < 2)
				{
					return true;
				}
				RoyalePoseSample royalePoseSample = samples[count - 2];
				double num2 = sample.Time - royalePoseSample.Time;
				if (num2 <= 0.0 || sample.Teleports != royalePoseSample.Teleports || (sample.Position - royalePoseSample.Position).sqrMagnitude > 36f)
				{
					return true;
				}
				double num3 = Math.Min(0.1, num - sample.Time);
				position += (sample.Position - royalePoseSample.Position) * (float)(num3 / num2);
				return true;
			}
			RoyalePoseSample royalePoseSample2 = samples[i];
			if (sample.Teleports != royalePoseSample2.Teleports || (royalePoseSample2.Position - sample.Position).sqrMagnitude > 36f)
			{
				Set(in sample, out position, out yaw, out pitch);
				return true;
			}
			float num4 = (float)((num - sample.Time) / Math.Max(1E-06, royalePoseSample2.Time - sample.Time));
			position = Vector3.LerpUnclamped(sample.Position, royalePoseSample2.Position, num4);
			yaw = Mathf.Repeat(sample.Yaw + Mathf.DeltaAngle(sample.Yaw, royalePoseSample2.Yaw) * num4, 360f);
			pitch = Mathf.LerpUnclamped(sample.Pitch, royalePoseSample2.Pitch, num4);
			return true;
		}

		private static void Set(in RoyalePoseSample sample, out Vector3 position, out float yaw, out float pitch)
		{
			position = sample.Position;
			yaw = sample.Yaw;
			pitch = sample.Pitch;
		}

		private static bool IsFinite(Vector3 value)
		{
			if (float.IsFinite(value.x) && float.IsFinite(value.y))
			{
				return float.IsFinite(value.z);
			}
			return false;
		}
	}
}
