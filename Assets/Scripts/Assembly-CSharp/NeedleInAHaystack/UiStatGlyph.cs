using System;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	[RequireComponent(typeof(CanvasRenderer))]
	public sealed class UiStatGlyph : MaskableGraphic
	{
		private UpgradeStat stat;

		public void SetStat(UpgradeStat value)
		{
			if (stat != value)
			{
				stat = value;
				SetVerticesDirty();
			}
		}

		protected override void OnPopulateMesh(VertexHelper vh)
		{
			vh.Clear();
			Rect r = GetPixelAdjustedRect();
			switch (stat)
			{
			case UpgradeStat.Speed:
				Chevron(0.06f);
				Chevron(0.46f);
				break;
			case UpgradeStat.Haul:
			case UpgradeStat.Capacity:
				Box(0.12f, 0.1f, 0.76f, 0.2f);
				Box(0.2f, 0.4f, 0.6f, 0.2f);
				Box(0.28f, 0.7f, 0.44f, 0.2f);
				break;
			case UpgradeStat.Reach:
				Ring(0.5f, 0.5f, 0.44f, 0.3f);
				Box(0.44f, 0.44f, 0.12f, 0.12f);
				break;
			case UpgradeStat.Value:
				Ring(0.5f, 0.5f, 0.44f, 0.33f);
				Box(0.42f, 0.24f, 0.16f, 0.52f);
				break;
			case UpgradeStat.Batch:
				Box(0.14f, 0.14f, 0.72f, 0.72f);
				Box(0.14f, 0.44f, 0.72f, 0.1f);
				break;
			case UpgradeStat.Fuel:
				Ring(0.5f, 0.38f, 0.3f, 0f);
				Quad(new Vector2(0.2f, 0.42f), new Vector2(0.5f, 0.94f), new Vector2(0.5f, 0.94f), new Vector2(0.8f, 0.42f));
				break;
			case UpgradeStat.Battery:
				Box(0.12f, 0.24f, 0.68f, 0.52f);
				Box(0.8f, 0.4f, 0.1f, 0.2f);
				break;
			default:
				Ring(0.5f, 0.5f, 0.36f, 0f);
				break;
			}
			void Box(float x, float y, float w, float h)
			{
				Quad(new Vector2(x, y), new Vector2(x, y + h), new Vector2(x + w, y + h), new Vector2(x + w, y));
			}
			void Chevron(float x)
			{
				Quad(new Vector2(x, 0.82f), new Vector2(x + 0.16f, 0.82f), new Vector2(x + 0.44f, 0.5f), new Vector2(x + 0.28f, 0.5f));
				Quad(new Vector2(x + 0.28f, 0.5f), new Vector2(x + 0.44f, 0.5f), new Vector2(x + 0.16f, 0.18f), new Vector2(x, 0.18f));
			}
			Vector3 P(float x, float y)
			{
				return new Vector3(r.x + x * r.width, r.y + y * r.height);
			}
			void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
			{
				int currentVertCount = vh.currentVertCount;
				vh.AddVert(P(a.x, a.y), color, Vector2.zero);
				vh.AddVert(P(b.x, b.y), color, Vector2.zero);
				vh.AddVert(P(c.x, c.y), color, Vector2.zero);
				vh.AddVert(P(d.x, d.y), color, Vector2.zero);
				vh.AddTriangle(currentVertCount, currentVertCount + 1, currentVertCount + 2);
				vh.AddTriangle(currentVertCount, currentVertCount + 2, currentVertCount + 3);
			}
			void Ring(float cx, float cy, float outer, float inner, int segments = 20)
			{
				for (int i = 0; i < segments; i++)
				{
					float f = (float)i * MathF.PI * 2f / (float)segments;
					float f2 = (float)(i + 1) * MathF.PI * 2f / (float)segments;
					Vector2 b = new Vector2(cx + Mathf.Cos(f) * outer, cy + Mathf.Sin(f) * outer);
					Vector2 c = new Vector2(cx + Mathf.Cos(f2) * outer, cy + Mathf.Sin(f2) * outer);
					Vector2 a = new Vector2(cx + Mathf.Cos(f) * inner, cy + Mathf.Sin(f) * inner);
					Vector2 d = new Vector2(cx + Mathf.Cos(f2) * inner, cy + Mathf.Sin(f2) * inner);
					Quad(a, b, c, d);
				}
			}
		}
	}
}
