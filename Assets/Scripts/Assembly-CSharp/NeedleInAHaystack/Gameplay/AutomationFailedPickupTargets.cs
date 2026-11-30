using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class AutomationFailedPickupTargets
	{
		private readonly Vector3[] points = new Vector3[8];

		private readonly double[] expires = new double[8];

		private int cursor;

		internal void Record(Vector3 point, double now)
		{
			points[cursor] = point;
			expires[cursor] = now + 20.0;
			cursor = (cursor + 1) % points.Length;
		}

		internal bool Contains(Vector3 point, double now)
		{
			for (int i = 0; i < points.Length; i++)
			{
				if (expires[i] > now && (points[i] - point).sqrMagnitude < 0.36f)
				{
					return true;
				}
			}
			return false;
		}
	}
}
