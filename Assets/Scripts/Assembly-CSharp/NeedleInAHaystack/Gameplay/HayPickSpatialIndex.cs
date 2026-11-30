using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class HayPickSpatialIndex
	{
		private const float BinSize = 0.5f;

		private readonly HayStrandPose[] poses;

		private readonly Dictionary<Vector3Int, int> heads = new Dictionary<Vector3Int, int>();

		private readonly int[] next;

		[ThreadStatic]
		private static List<int> matchScratch;

		private readonly float maximumLength;

		internal float MaximumReach { get; private set; }

		internal Bounds MidpointBounds { get; }

		internal HayPickSpatialIndex(HayStrandPose[] poses)
		{
			this.poses = poses;
			next = new int[poses.Length];
			float num = 0.18f;
			Bounds bounds = ((poses.Length != 0) ? new Bounds(poses[0].Midpoint, Vector3.zero) : default(Bounds));
			for (int i = 0; i < poses.Length; i++)
			{
				Vector3 midpoint = poses[i].Midpoint;
				bounds.Encapsulate(midpoint);
				maximumLength = Mathf.Max(maximumLength, poses[i].Length);
				Vector3Int key = Key(midpoint);
				next[i] = (heads.TryGetValue(key, out var value) ? value : (-1));
				heads[key] = i;
				num = Mathf.Max(num, Mathf.Max(poses[i].Length * 0.85f, poses[i].Length * 0.5f + Mathf.Max(0.001f, poses[i].Width)));
			}
			MaximumReach = num + 0.0001f;
			MidpointBounds = bounds;
		}

		internal void IncludeMeshBounds(Mesh mesh)
		{
			if (mesh == null)
			{
				MaximumReach = float.PositiveInfinity;
				return;
			}
			Bounds bounds = mesh.bounds;
			float num = (bounds.center - Vector3.forward * 0.5f).magnitude + bounds.extents.magnitude;
			MaximumReach = Mathf.Max(MaximumReach, maximumLength * num + 0.0001f);
		}

		internal void Query(Bounds bounds, List<HayStrandPose> result)
		{
			QueryInternal(bounds, result, preserveOrdinalOrder: true);
		}

		internal void QueryUnordered(Bounds bounds, List<HayStrandPose> result)
		{
			QueryInternal(bounds, result, preserveOrdinalOrder: false);
		}

		private void QueryInternal(Bounds bounds, List<HayStrandPose> result, bool preserveOrdinalOrder)
		{
			result.Clear();
			List<int> list = matchScratch ?? (matchScratch = new List<int>(256));
			list.Clear();
			Vector3Int vector3Int = Key(bounds.min);
			Vector3Int vector3Int2 = Key(bounds.max);
			if ((long)(vector3Int2.x - vector3Int.x + 1) * (long)(vector3Int2.y - vector3Int.y + 1) * (vector3Int2.z - vector3Int.z + 1) <= heads.Count)
			{
				for (int i = vector3Int.z; i <= vector3Int2.z; i++)
				{
					for (int j = vector3Int.y; j <= vector3Int2.y; j++)
					{
						for (int k = vector3Int.x; k <= vector3Int2.x; k++)
						{
							if (heads.TryGetValue(new Vector3Int(k, j, i), out var value))
							{
								Append(value, bounds, list);
							}
						}
					}
				}
			}
			else
			{
				foreach (KeyValuePair<Vector3Int, int> head in heads)
				{
					if (head.Key.x >= vector3Int.x && head.Key.x <= vector3Int2.x && head.Key.y >= vector3Int.y && head.Key.y <= vector3Int2.y && head.Key.z >= vector3Int.z && head.Key.z <= vector3Int2.z)
					{
						Append(head.Value, bounds, list);
					}
				}
			}
			if (preserveOrdinalOrder)
			{
				list.Sort();
			}
			for (int l = 0; l < list.Count; l++)
			{
				result.Add(poses[list[l]]);
			}
		}

		private void Append(int first, Bounds bounds, List<int> matches)
		{
			for (int num = first; num >= 0; num = next[num])
			{
				if (bounds.Contains(poses[num].Midpoint))
				{
					matches.Add(num);
				}
			}
		}

		private static Vector3Int Key(Vector3 p)
		{
			return new Vector3Int(Mathf.FloorToInt(p.x / 0.5f), Mathf.FloorToInt(p.y / 0.5f), Mathf.FloorToInt(p.z / 0.5f));
		}
	}
}
