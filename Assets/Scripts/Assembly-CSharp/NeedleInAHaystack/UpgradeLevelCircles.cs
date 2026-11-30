using System;
using UnityEngine;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	[RequireComponent(typeof(CanvasRenderer))]
	public sealed class UpgradeLevelCircles : MaskableGraphic
	{
		private int current = -1;

		private int maximum = -1;

		public void SetLevel(int level, int max)
		{
			max = Mathf.Clamp(max, 0, 16);
			level = Mathf.Clamp(level, 0, max);
			if (current != level || maximum != max)
			{
				current = level;
				maximum = max;
				SetVerticesDirty();
			}
		}

		protected override void OnPopulateMesh(VertexHelper mesh)
		{
			mesh.Clear();
			if (maximum <= 0)
			{
				return;
			}
			Rect rect = base.rectTransform.rect;
			float num = Mathf.Min(9f, rect.height * 0.5f);
			float num2 = Mathf.Min(30f, rect.width / (float)maximum);
			for (int i = 0; i < maximum; i++)
			{
				Vector2 vector = new Vector2(rect.xMin + num + (float)i * num2, rect.center.y);
				bool flag = i < current;
				float num3 = (flag ? 0f : (num - 2f));
				for (int j = 0; j < 32; j++)
				{
					float f = (float)j * MathF.PI * 2f / 32f;
					float f2 = (float)(j + 1) * MathF.PI * 2f / 32f;
					Vector2 vector2 = new Vector2(Mathf.Cos(f), Mathf.Sin(f));
					Vector2 vector3 = new Vector2(Mathf.Cos(f2), Mathf.Sin(f2));
					int currentVertCount = mesh.currentVertCount;
					mesh.AddVert(vector + vector2 * num, color, Vector2.zero);
					mesh.AddVert(vector + vector3 * num, color, Vector2.zero);
					mesh.AddVert(vector + vector3 * num3, color, Vector2.zero);
					mesh.AddVert(vector + vector2 * num3, color, Vector2.zero);
					mesh.AddTriangle(currentVertCount, currentVertCount + 1, currentVertCount + 2);
					if (!flag)
					{
						mesh.AddTriangle(currentVertCount, currentVertCount + 2, currentVertCount + 3);
					}
				}
			}
		}
	}
}
