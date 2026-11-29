using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class FinalTornadoPolicy
	{
		internal const double ForcedWipeSeconds = 75.0;

		internal static Vector3 StripPoint(Vector3 center, float radius, float height, int step)
		{
			float num = Mathf.Max(0.12f, 0.96f - (float)(step / 18) * 0.16f);
			float f = (float)step * 2.399963f;
			float y = height * Mathf.Sqrt(Mathf.Max(0f, 1f - num * num));
			return center + new Vector3(Mathf.Cos(f) * radius * num, y, Mathf.Sin(f) * radius * num);
		}
	}
}
