using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class HayPhysicalColumnQuery
	{
		[ThreadStatic]
		private static List<int> multiCells;

		public static Vector3 NearestColumnPoint(HayDomeLayout layout, int cell, Vector3 point)
		{
			int num = Mathf.Max(1, layout.cellGrid.x);
			int num2 = Mathf.Max(1, layout.cellGrid.y);
			int num3 = cell / num;
			int num4 = layout.LocalAngular(cell);
			point -= layout.CenterForCell(cell) - layout.center;
			num = layout.AnglesPerPile;
			float num5 = MathF.PI / (float)num;
			float num6 = ((float)num4 + 0.5f) * num5 * 2f;
			float num7 = Mathf.Atan2(point.z, point.x);
			float value = Mathf.DeltaAngle(num6 * 57.29578f, num7 * 57.29578f) * (MathF.PI / 180f);
			float f = num6 + Mathf.Clamp(value, 0f - num5, num5);
			Vector3 vector = new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f));
			float min = layout.RadiusAtRing(((float)num3 + 1f) / (float)num2) * layout.radius;
			float max = layout.RadiusAtRing((float)num3 / (float)num2) * layout.radius;
			float num8 = Mathf.Clamp(Vector3.Dot(point, vector), min, max);
			return vector * num8 + layout.CenterForCell(cell) - layout.center;
		}

		public static void Collect(HayDomeLayout layout, Vector3 localPoint, float reach, List<int> result)
		{
			result.Clear();
			if (layout.HasMultiplePiles)
			{
				HayDomeLayout layout2 = layout;
				layout2.pileCenters = null;
				layout2.cellGrid.x = layout.AnglesPerPile;
				List<int> list = multiCells ?? (multiCells = new List<int>(512));
				for (int i = 0; i < layout.PileCount; i++)
				{
					Collect(layout2, localPoint - (layout.pileCenters[i] - layout.center), reach, list);
					foreach (int item in list)
					{
						result.Add(item / layout2.cellGrid.x * layout.cellGrid.x + i * layout2.cellGrid.x + item % layout2.cellGrid.x);
					}
				}
				return;
			}
			int num = Mathf.Max(1, layout.cellGrid.x);
			int num2 = Mathf.Max(1, layout.cellGrid.y);
			float num3 = Mathf.Max(0.01f, layout.radius);
			reach = Mathf.Max(0.01f, reach);
			float magnitude = new Vector2(localPoint.x, localPoint.z).magnitude;
			if (magnitude - reach > num3)
			{
				return;
			}
			int num4 = Mathf.Clamp(Mathf.FloorToInt(layout.RingAtRadius(Mathf.Clamp01((magnitude + reach) / num3)) * (float)num2), 0, num2 - 1);
			int num5 = Mathf.Clamp(Mathf.FloorToInt(layout.RingAtRadius(Mathf.Clamp01((magnitude - reach) / num3)) * (float)num2), 0, num2 - 1);
			float num6 = Mathf.Repeat(Mathf.Atan2(localPoint.z, localPoint.x) / (MathF.PI * 2f), 1f);
			int num7 = Mathf.Min(num - 1, Mathf.FloorToInt(num6 * (float)num));
			int num8 = ((magnitude <= reach) ? (num / 2 + 1) : (Mathf.CeilToInt(Mathf.Asin(Mathf.Clamp01(reach / magnitude)) * (float)num / (MathF.PI * 2f)) + 1));
			int num9 = Mathf.Min(num, num8 * 2 + 1);
			int num10 = Mathf.Clamp(Mathf.FloorToInt(layout.RingAtRadius(Mathf.Clamp01(magnitude / num3)) * (float)num2), num4, num5);
			for (int j = 0; j <= (num5 - num4) * 2; j++)
			{
				int num11 = num10 + ((j % 2 == 0) ? (-j / 2) : ((j + 1) / 2));
				if (num11 >= num4 && num11 <= num5)
				{
					for (int k = 0; k < num9; k++)
					{
						int num12 = ((k % 2 == 0) ? (-k / 2) : ((k + 1) / 2));
						int num13 = (num7 + num12 + num) % num;
						result.Add(num11 * num + num13);
					}
				}
			}
		}
	}
}
