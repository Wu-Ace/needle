using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class NeedleFactoryClearance
	{
		private readonly List<Bounds> spaces = new List<Bounds>();

		public readonly ushort[] Occupancy;

		public NeedleFactoryClearance(HayDomeLayout layout, IReadOnlyList<Bounds> machines)
		{
			int x = layout.cellGrid.x;
			int y = layout.cellGrid.y;
			Occupancy = new ushort[x * y];
			Array.Fill(Occupancy, ushort.MaxValue);
			foreach (Bounds machine in machines)
			{
				Vector3 vector = layout.NearestCenter(machine.center);
				if (new Bounds(vector + Vector3.up * layout.height * 0.5f, new Vector3(layout.radius * 2f + 3f, layout.height + 5f, layout.radius * 2f + 3f)).Intersects(machine))
				{
					Bounds item = machine;
					item.SetMinMax(machine.min - new Vector3(1.1f, 0.15f, 1.1f), machine.max + new Vector3(1.1f, 2.3f, 1.1f));
					spaces.Add(item);
					Vector3 vector2 = Vector3.ProjectOnPlane(machine.center - vector, Vector3.up);
					if (vector2.sqrMagnitude < 0.01f)
					{
						vector2 = Vector3.forward;
					}
					vector2.Normalize();
					Vector3 b = vector + vector2 * (layout.radius + 2f);
					b.y = item.center.y;
					Vector3 center = item.center;
					int num = Mathf.CeilToInt(Vector3.Distance(center, b) / 0.75f);
					for (int i = 0; i <= num; i++)
					{
						spaces.Add(new Bounds(Vector3.Lerp(center, b, (float)i / (float)Mathf.Max(1, num)), new Vector3(2.4f, item.size.y, 2.4f)));
					}
				}
			}
			if (spaces.Count == 0)
			{
				return;
			}
			for (int j = 0; j < y; j++)
			{
				for (int k = 0; k < x; k++)
				{
					for (int l = 0; l < 16; l++)
					{
						Bounds bounds = SliceBounds(layout, k, j, l);
						foreach (Bounds space in spaces)
						{
							if (space.Intersects(bounds))
							{
								Occupancy[j * x + k] &= (ushort)(~(1 << l));
								break;
							}
						}
					}
				}
			}
		}

		public static Bounds SliceBounds(HayDomeLayout layout, int angular, int ring, int slice)
		{
			Vector3 vector = layout.CenterForCell(angular);
			angular %= layout.AnglesPerPile;
			float num = layout.RadiusAtRing((float)ring / (float)layout.cellGrid.y);
			float num2 = layout.RadiusAtRing(((float)ring + 1f) / (float)layout.cellGrid.y);
			float num3 = (float)angular * MathF.PI * 2f / (float)layout.AnglesPerPile;
			float b = ((float)angular + 1f) * MathF.PI * 2f / (float)layout.AnglesPerPile;
			Bounds result = new Bounds(vector + new Vector3(Mathf.Cos(num3) * num * layout.radius, 0f, Mathf.Sin(num3) * num * layout.radius), Vector3.zero);
			for (int i = 0; i < 2; i++)
			{
				float num4 = ((i == 0) ? num2 : num);
				for (int j = 0; j <= 8; j++)
				{
					float f = Mathf.Lerp(num3, b, (float)j / 8f);
					result.Encapsulate(vector + new Vector3(Mathf.Cos(f) * num4 * layout.radius, 0f, Mathf.Sin(f) * num4 * layout.radius));
				}
			}
			Vector3 min = result.min;
			Vector3 max = result.max;
			min.y = vector.y + layout.height * Mathf.Sqrt(Mathf.Max(0f, 1f - num * num)) * (float)slice / 16f;
			max.y = vector.y + layout.height * Mathf.Sqrt(Mathf.Max(0f, 1f - num2 * num2)) * ((float)slice + 1f) / 16f;
			result.SetMinMax(min - Vector3.one * 0.4f, max + Vector3.one * 0.4f);
			return result;
		}

		public static bool IsGrounded(ushort occupancy, int slice)
		{
			if (slice < 0 || slice >= 16)
			{
				return false;
			}
			int num = (1 << slice + 1) - 1;
			return (occupancy & num) == num;
		}

		public bool Contains(Bounds actor)
		{
			foreach (Bounds space in spaces)
			{
				if (space.Contains(actor.min) && space.Contains(actor.max))
				{
					return true;
				}
			}
			return false;
		}
	}
}
