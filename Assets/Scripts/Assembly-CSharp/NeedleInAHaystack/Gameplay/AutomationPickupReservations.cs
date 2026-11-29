using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class AutomationPickupReservations
	{
		internal const float Spacing = 1.5f;

		private readonly Dictionary<uint, Vector3> points = new Dictionary<uint, Vector3>();

		private readonly Dictionary<Vector3Int, List<uint>> buckets = new Dictionary<Vector3Int, List<uint>>();

		private readonly Stack<List<uint>> recycled = new Stack<List<uint>>();

		private readonly Dictionary<int, uint> targetOwners = new Dictionary<int, uint>();

		private readonly Dictionary<uint, int> ownerTargets = new Dictionary<uint, int>();

		private readonly float spacing;

		internal int Count => points.Count;

		public AutomationPickupReservations()
			: this(1.5f)
		{
		}

		internal AutomationPickupReservations(float separation)
		{
			spacing = Mathf.Max(0.1f, separation);
		}

		private Vector3Int Cell(Vector3 point)
		{
			return Vector3Int.FloorToInt(point / spacing);
		}

		internal bool IsAvailable(uint owner, Vector3 point)
		{
			Vector3Int vector3Int = Cell(point);
			for (int i = -1; i <= 1; i++)
			{
				for (int j = -1; j <= 1; j++)
				{
					for (int k = -1; k <= 1; k++)
					{
						if (!buckets.TryGetValue(vector3Int + new Vector3Int(i, j, k), out var value))
						{
							continue;
						}
						foreach (uint item in value)
						{
							if (item != owner && (points[item] - point).sqrMagnitude < spacing * spacing)
							{
								return false;
							}
						}
					}
				}
			}
			return true;
		}

		internal bool TryReserve(uint owner, Vector3 point)
		{
			if (!IsAvailable(owner, point))
			{
				return false;
			}
			ReservePoint(owner, point);
			return true;
		}

		internal bool IsTargetAvailable(uint owner, int logical)
		{
			if (targetOwners.TryGetValue(logical, out var value))
			{
				return value == owner;
			}
			return true;
		}

		internal bool TryReserveTarget(uint owner, Vector3 point, int logical, bool exactOnly)
		{
			if (!IsTargetAvailable(owner, logical) || (!exactOnly && !IsAvailable(owner, point)))
			{
				return false;
			}
			ReservePoint(owner, point);
			targetOwners[logical] = owner;
			ownerTargets[owner] = logical;
			return true;
		}

		private void ReservePoint(uint owner, Vector3 point)
		{
			Release(owner);
			Vector3Int key = Cell(point);
			if (!buckets.TryGetValue(key, out var value))
			{
				buckets.Add(key, value = ((recycled.Count > 0) ? recycled.Pop() : new List<uint>(2)));
			}
			value.Add(owner);
			points.Add(owner, point);
		}

		internal void Release(uint owner)
		{
			if (ownerTargets.Remove(owner, out var value))
			{
				targetOwners.Remove(value);
			}
			if (points.Remove(owner, out var value2))
			{
				Vector3Int key = Cell(value2);
				List<uint> list = buckets[key];
				list.Remove(owner);
				if (list.Count == 0)
				{
					buckets.Remove(key);
					recycled.Push(list);
				}
			}
		}

		internal void Clear()
		{
			foreach (List<uint> value in buckets.Values)
			{
				value.Clear();
				recycled.Push(value);
			}
			buckets.Clear();
			points.Clear();
			targetOwners.Clear();
			ownerTargets.Clear();
		}
	}
}
