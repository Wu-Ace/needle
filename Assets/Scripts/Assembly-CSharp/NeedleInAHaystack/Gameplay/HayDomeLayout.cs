using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[Serializable]
	public struct HayDomeLayout
	{
		public Vector3[] pileCenters;

		public const float DefaultRadius = 15f;

		public const float DefaultHeight = 11.5f;

		public const int DefaultStrandCount = 3000000;

		public const int DefaultSeed = 13337;

		public Vector3 center;

		public float radius;

		public float height;

		public int strandCount;

		public int seed;

		public Vector3Int cellGrid;

		public int distributionVersion;

		public bool HasMultiplePiles
		{
			get
			{
				Vector3[] array = pileCenters;
				if (array != null)
				{
					return array.Length > 1;
				}
				return false;
			}
		}

		public int PileCount
		{
			get
			{
				if (!HasMultiplePiles)
				{
					return 1;
				}
				return pileCenters.Length;
			}
		}

		public int AnglesPerPile => cellGrid.x / PileCount;

		public float DepthExponent
		{
			get
			{
				if (distributionVersion != 1)
				{
					return 0.72f;
				}
				return 1f;
			}
		}

		public static HayDomeLayout Default => new HayDomeLayout
		{
			center = Vector3.zero,
			radius = 15f,
			height = 11.5f,
			strandCount = 3000000,
			seed = 13337,
			cellGrid = new Vector3Int(128, 32, 1)
		};

		public Vector3 CenterForCell(int cell)
		{
			if (!HasMultiplePiles)
			{
				return center;
			}
			return pileCenters[Mathf.Clamp(cell % cellGrid.x / AnglesPerPile, 0, PileCount - 1)];
		}

		public int LocalAngular(int cell)
		{
			return cell % cellGrid.x % AnglesPerPile;
		}

		public int AdjacentAngular(int angular, int direction)
		{
			return angular / AnglesPerPile * AnglesPerPile + (angular % AnglesPerPile + direction + AnglesPerPile) % AnglesPerPile;
		}

		public Vector3 NearestCenter(Vector3 point)
		{
			if (!HasMultiplePiles)
			{
				return center;
			}
			Vector3 result = pileCenters[0];
			float num = float.PositiveInfinity;
			Vector3[] array = pileCenters;
			for (int i = 0; i < array.Length; i++)
			{
				Vector3 vector = array[i];
				float sqrMagnitude = new Vector2(point.x - vector.x, point.z - vector.z).sqrMagnitude;
				if (sqrMagnitude < num)
				{
					num = sqrMagnitude;
					result = vector;
				}
			}
			return result;
		}

		public int CellAt(Vector3 world)
		{
			Vector3 vector = NearestCenter(world);
			Vector3 vector2 = world - vector;
			int num = (HasMultiplePiles ? Array.IndexOf(pileCenters, vector) : 0);
			float num2 = Mathf.Repeat(Mathf.Atan2(vector2.z, vector2.x) / (MathF.PI * 2f), 1f);
			int num3 = Mathf.Min(AnglesPerPile - 1, Mathf.FloorToInt(num2 * (float)AnglesPerPile));
			float radius = Mathf.Clamp01(new Vector2(vector2.x, vector2.z).magnitude / Mathf.Max(0.01f, this.radius));
			return Mathf.Min(cellGrid.y - 1, Mathf.FloorToInt(RingAtRadius(radius) * (float)cellGrid.y)) * cellGrid.x + num * AnglesPerPile + num3;
		}

		public Bounds CombinedBounds()
		{
			Bounds result = new Bounds(center + Vector3.up * height * 0.5f, new Vector3(radius * 2f, height, radius * 2f));
			if (!HasMultiplePiles)
			{
				return result;
			}
			result = new Bounds(pileCenters[0] + Vector3.up * height * 0.5f, new Vector3(radius * 2f, height, radius * 2f));
			for (int i = 1; i < pileCenters.Length; i++)
			{
				result.Encapsulate(new Bounds(pileCenters[i] + Vector3.up * height * 0.5f, new Vector3(radius * 2f, height, radius * 2f)));
			}
			return result;
		}

		public bool SamePiles(HayDomeLayout other)
		{
			if (PileCount != other.PileCount)
			{
				return false;
			}
			if (!HasMultiplePiles)
			{
				return true;
			}
			for (int i = 0; i < PileCount; i++)
			{
				if (pileCenters[i] != other.pileCenters[i])
				{
					return false;
				}
			}
			return true;
		}

		public float RadiusAtRing(float ring01)
		{
			return RadiusAtRing(ring01, distributionVersion);
		}

		public static float RadiusAtRing(float ring01, int version)
		{
			if (version != 1)
			{
				return 1f - Mathf.Clamp01(ring01);
			}
			return Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Clamp01(ring01), 2f / 3f)));
		}

		public float RingAtRadius(float radius01)
		{
			if (distributionVersion != 1)
			{
				return 1f - radius01;
			}
			return Mathf.Pow(Mathf.Max(0f, 1f - radius01 * radius01), 1.5f);
		}

		public float SampleRadius(int ring, float random)
		{
			float num = (float)ring / (float)cellGrid.y;
			float num2 = ((float)ring + 1f) / (float)cellGrid.y;
			if (distributionVersion == 1)
			{
				return RadiusAtRing(Mathf.Lerp(num2, num, random));
			}
			float num3 = 1f - num;
			float num4 = 1f - num2;
			return Mathf.Sqrt(Mathf.Lerp(num4 * num4, num3 * num3, random));
		}

		public HayDomeLayout Validated()
		{
			HayDomeLayout result = this;
			result.radius = (IsFinitePositive(result.radius) ? Mathf.Clamp(result.radius, 1f, 500f) : 15f);
			result.height = (IsFinitePositive(result.height) ? Mathf.Clamp(result.height, 1f, 500f) : 11.5f);
			result.strandCount = ((result.strandCount > 0) ? Mathf.Clamp(result.strandCount, 1, HayDomeRenderer.AbsoluteMaximumStrandCount) : 3000000);
			result.seed = ((result.seed == 0) ? 13337 : result.seed);
			result.cellGrid = new Vector3Int((result.cellGrid.x > 0) ? Mathf.Clamp(result.cellGrid.x, 1, 256) : 128, (result.cellGrid.y > 0) ? Mathf.Clamp(result.cellGrid.y, 1, 64) : 32, 1);
			if (!IsFinite(result.center.x) || !IsFinite(result.center.y) || !IsFinite(result.center.z))
			{
				result.center = Vector3.zero;
			}
			return result;
		}

		private static bool IsFinitePositive(float value)
		{
			if (IsFinite(value))
			{
				return value > 0f;
			}
			return false;
		}

		private static bool IsFinite(float value)
		{
			if (!float.IsNaN(value))
			{
				return !float.IsInfinity(value);
			}
			return false;
		}
	}
}
