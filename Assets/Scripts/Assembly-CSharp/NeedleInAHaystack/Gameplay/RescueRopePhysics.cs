using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class RescueRopePhysics
	{
		public const int Nodes = 33;

		public readonly Vector3[] Points = new Vector3[33];

		private readonly Vector3[] previous = new Vector3[33];

		private float accumulator;

		private bool initialized;

		public float MaximumSway = 0.2f;

		public float WindAcceleration = 0.1f;

		public void Reset(Vector3 anchor, float length)
		{
			for (int i = 0; i < 33; i++)
			{
				Points[i] = (previous[i] = anchor + Vector3.down * (length * (float)i / 32f));
			}
			accumulator = 0f;
			initialized = true;
		}

		public void Step(Vector3 anchor, float length, float delta, double time)
		{
			if (!initialized || (Points[0] - anchor).sqrMagnitude > 4f)
			{
				Reset(anchor, length);
			}
			accumulator = Mathf.Min(accumulator + Mathf.Max(0f, delta), 1f / 15f);
			float num = Mathf.Max(0.03f, length / 32f);
			while (accumulator >= 1f / 60f)
			{
				accumulator -= 1f / 60f;
				float num2 = Mathf.Clamp(WindAcceleration, 0f, 8f);
				Vector3 vector = new Vector3(num2 * (0.8f * Mathf.Sin((float)time * 0.61f) + 0.22f * Mathf.Sin((float)time * 1.73f)), -9.81f, num2 * (0.6f * Mathf.Cos((float)time * 0.47f) + 0.18f * Mathf.Sin((float)time * 1.29f)));
				Points[0] = (previous[0] = anchor);
				for (int i = 1; i < 33; i++)
				{
					Vector3 vector2 = Points[i];
					Points[i] += (Points[i] - previous[i]) * 0.985f + vector * 0.0002777778f;
					previous[i] = vector2;
				}
				for (int j = 0; j < 24; j++)
				{
					Points[0] = anchor;
					for (int k = 1; k < 33; k++)
					{
						Vector3 vector3 = Points[k] - Points[k - 1];
						float magnitude = vector3.magnitude;
						if (!(magnitude < 1E-05f))
						{
							Vector3 vector4 = vector3 * (1f - num / magnitude);
							if (k == 1)
							{
								Points[k] -= vector4;
								continue;
							}
							Points[k - 1] += vector4 * 0.5f;
							Points[k] -= vector4 * 0.5f;
						}
					}
				}
				for (int l = 1; l < 33; l++)
				{
					Vector3 vector5 = Points[l] - anchor;
					Vector3 vector6 = Vector3.ClampMagnitude(new Vector3(vector5.x, 0f, vector5.z), Mathf.Clamp(MaximumSway, 0f, Mathf.Min(5f, length * 0.35f)) * (float)l / 32f);
					Points[l] = anchor + vector6 + Vector3.up * Mathf.Clamp(vector5.y, (0f - length) * 1.025f, 0f);
				}
			}
		}

		public Vector3 At(float fraction)
		{
			float num = Mathf.Clamp01(fraction) * 32f;
			int num2 = Mathf.FloorToInt(num);
			return Vector3.Lerp(Points[num2], Points[Mathf.Min(num2 + 1, 32)], num - (float)num2);
		}

		public Vector3 UpAt(float fraction)
		{
			return (At(fraction - 0.04f) - At(fraction + 0.04f)).normalized;
		}
	}
}
