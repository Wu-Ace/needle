using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class HayBucketSlotLayout
	{
		public const int Capacity = 48;

		public const float SettleDurationSeconds = 0.16f;

		public static HayBucketSlotPose Resolve(int index)
		{
			index = Mathf.Clamp(index, 0, 47);
			int num = index / 12;
			int num2 = index % 12;
			float num3 = (float)num2 * 2.3999631f + (float)num * 0.31f;
			float num4 = ((num2 == 0) ? 0f : Mathf.Min(0.235f, 0.058f * Mathf.Sqrt(num2)));
			Vector3 position = new Vector3(Mathf.Cos(num3) * num4, 0.105f + (float)num * 0.067f, Mathf.Sin(num3) * num4);
			Quaternion rotation = Quaternion.Euler((float)(index % 3 - 1) * 4f, num3 * 57.29578f, 90f + (float)(index % 5 - 2) * 3f);
			Vector3 scale = new Vector3(0.01f, 0.01f, 0.225f);
			return new HayBucketSlotPose(position, rotation, scale);
		}

		public static Vector3 ResolveRimStart(int index)
		{
			return new Vector3((((index & 1) == 0) ? 1f : (-1f)) * 0.285f, 0.735f, 0.06f);
		}

		public static float Settle01(float elapsedSeconds)
		{
			return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsedSeconds / 0.16f));
		}
	}
}
