using UnityEngine;

namespace NeedleInAHaystack
{
	public sealed class AlphaPolyline
	{
		public readonly Vector3[] Points;

		public readonly float[] Distance;

		public readonly float[] PieceHeading;

		public readonly float[] Heading;

		public readonly Vector3 EntryStep;

		public readonly Vector3 ExitStep;

		public float Length => Distance[Distance.Length - 1];

		public static AlphaPolyline Create(Vector3[] flowOrderedPoints)
		{
			if (flowOrderedPoints == null || flowOrderedPoints.Length < 2)
			{
				return null;
			}
			AlphaPolyline alphaPolyline = new AlphaPolyline(flowOrderedPoints);
			if (!(alphaPolyline.Length > 0.0001f))
			{
				return null;
			}
			return alphaPolyline;
		}

		public static AlphaPolyline FromLocal(Matrix4x4 localToWorld, Vector3[] local, bool ascending)
		{
			if (local == null || local.Length < 2)
			{
				return null;
			}
			Vector3[] array = new Vector3[local.Length];
			for (int i = 0; i < local.Length; i++)
			{
				array[ascending ? i : (local.Length - 1 - i)] = localToWorld.MultiplyPoint3x4(local[i]);
			}
			return Create(array);
		}

		private AlphaPolyline(Vector3[] points)
		{
			int num = points.Length;
			Points = (Vector3[])points.Clone();
			Distance = new float[num];
			Heading = new float[num];
			float[] array = (PieceHeading = new float[num - 1]);
			bool flag = false;
			float num2 = 0f;
			int num3 = -1;
			for (int i = 0; i < num - 1; i++)
			{
				float num4 = Points[i + 1].x - Points[i].x;
				float num5 = Points[i + 1].z - Points[i].z;
				float num6 = Mathf.Sqrt(num4 * num4 + num5 * num5);
				Distance[i + 1] = Distance[i] + num6;
				if (num6 > 1E-05f)
				{
					float num7 = Mathf.Atan2(num4, num5) * 57.29578f;
					num2 = (flag ? (num2 + Mathf.DeltaAngle(num2, num7)) : num7);
					if (!flag)
					{
						num3 = i;
					}
					flag = true;
				}
				array[i] = num2;
			}
			for (int j = 0; j < num3; j++)
			{
				array[j] = array[num3];
			}
			Heading[0] = array[0];
			Heading[num - 1] = array[num - 2];
			for (int k = 1; k < num - 1; k++)
			{
				Heading[k] = (array[k - 1] + array[k]) * 0.5f;
			}
			EntryStep = Step(0, 1);
			ExitStep = Step(num - 2, -1);
		}

		private Vector3 Step(int from, int direction)
		{
			for (int i = from; i >= 0 && i < Points.Length - 1; i += direction)
			{
				float num = Distance[i + 1] - Distance[i];
				if (num > 1E-05f)
				{
					return (Points[i + 1] - Points[i]) / num;
				}
			}
			return Vector3.forward;
		}

		internal int PieceAt(float s)
		{
			int num = 0;
			int num2 = Distance.Length - 1;
			while (num2 - num > 1)
			{
				int num3 = num + num2 >> 1;
				if (Distance[num3] <= s)
				{
					num = num3;
				}
				else
				{
					num2 = num3;
				}
			}
			return num;
		}
	}
}
