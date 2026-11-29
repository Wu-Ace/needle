using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class PillEffectPolicy
	{
		public const double Delay = 4.0;

		public const double Duration = 40.0;

		public const double FadeSeconds = 3.0;

		public static float PresentationWeight(double now, double start)
		{
			if (!Active(now, start))
			{
				return 0f;
			}
			float num = Mathf.Clamp01((float)((start + 40.0 - now) / 3.0));
			return num * num * (3f - 2f * num);
		}

		public static bool Active(double now, double start)
		{
			if (now >= start)
			{
				return now < start + 40.0;
			}
			return false;
		}

		public static int ScaleWork(int budget, float speed, ref float remainder)
		{
			float num = (float)budget * speed + remainder;
			int num2 = Mathf.FloorToInt(num + 1E-05f);
			remainder = Mathf.Max(0f, num - (float)num2);
			return num2;
		}

		public static float Speed(bool active)
		{
			if (!active)
			{
				return 1f;
			}
			return 1.4f;
		}

		public static float Reach(bool active)
		{
			if (!active)
			{
				return 1f;
			}
			return 1.15f;
		}
	}
}
