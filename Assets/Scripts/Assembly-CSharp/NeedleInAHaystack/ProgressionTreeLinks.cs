using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	[RequireComponent(typeof(CanvasRenderer))]
	public sealed class ProgressionTreeLinks : MaskableGraphic
	{
		internal struct Link
		{
			public Vector2 From;

			public Vector2 To;

			public float TrunkX;

			public Color Color;

			public float Width;
		}

		private const float CornerRadius = 12f;

		private const int ArcSegments = 6;

		private const int DotSegments = 12;

		private readonly List<Link> links = new List<Link>();

		private readonly List<Vector2> points = new List<Vector2>();

		internal void SetLinks(List<Link> next)
		{
			links.Clear();
			links.AddRange(next);
			SetVerticesDirty();
		}

		internal static void Path(Link link, List<Vector2> path)
		{
			path.Clear();
			Vector2 item = link.From;
			Vector2 to = link.To;
			float f = to.y - item.y;
			float num = Mathf.Clamp(link.TrunkX, item.x, to.x);
			path.Add(item);
			if (Mathf.Abs(f) < 1f)
			{
				path.Add(to);
				return;
			}
			float num2 = Mathf.Sign(f);
			float num3 = Mathf.Max(0f, Mathf.Min(12f, Mathf.Abs(f) * 0.5f, num - item.x, to.x - num));
			Vector2 vector = new Vector2(num - num3, item.y + num2 * num3);
			for (int i = 0; i <= 6; i++)
			{
				float f2 = (float)i * MathF.PI * 0.5f / 6f;
				path.Add(vector + new Vector2(num3 * Mathf.Sin(f2), (0f - num2) * num3 * Mathf.Cos(f2)));
			}
			Vector2 vector2 = new Vector2(num + num3, to.y - num2 * num3);
			for (int j = 0; j <= 6; j++)
			{
				float f3 = (float)j * MathF.PI * 0.5f / 6f;
				path.Add(vector2 + new Vector2((0f - num3) * Mathf.Cos(f3), num2 * num3 * Mathf.Sin(f3)));
			}
			path.Add(to);
		}

		protected override void OnPopulateMesh(VertexHelper mesh)
		{
			mesh.Clear();
			foreach (Link link in links)
			{
				Path(link, points);
				float num = link.Width * 0.5f;
				int currentVertCount = mesh.currentVertCount;
				int count = points.Count;
				for (int i = 0; i < count; i++)
				{
					Vector2 vector = ((i > 0) ? (points[i] - points[i - 1]) : Vector2.zero);
					Vector2 vector2 = ((i + 1 < count) ? (points[i + 1] - points[i]) : Vector2.zero);
					Vector2 vector3 = ((vector.sqrMagnitude > 1E-06f) ? vector.normalized : Vector2.zero) + ((vector2.sqrMagnitude > 1E-06f) ? vector2.normalized : Vector2.zero);
					vector3 = ((vector3.sqrMagnitude > 1E-06f) ? vector3.normalized : Vector2.right);
					Vector2 vector4 = new Vector2(0f - vector3.y, vector3.x) * num;
					mesh.AddVert(points[i] + vector4, link.Color, Vector2.zero);
					mesh.AddVert(points[i] - vector4, link.Color, Vector2.zero);
				}
				for (int j = 0; j + 1 < count; j++)
				{
					int num2 = currentVertCount + j * 2;
					mesh.AddTriangle(num2, num2 + 1, num2 + 3);
					mesh.AddTriangle(num2, num2 + 3, num2 + 2);
				}
				Dot(mesh, link.From, num * 1.9f, link.Color);
				Dot(mesh, link.To, num * 2.4f, link.Color);
			}
		}

		private static void Dot(VertexHelper mesh, Vector2 centre, float radius, Color color)
		{
			int currentVertCount = mesh.currentVertCount;
			mesh.AddVert(centre, color, Vector2.zero);
			for (int i = 0; i <= 12; i++)
			{
				float f = (float)i * MathF.PI * 2f / 12f;
				mesh.AddVert(centre + new Vector2(Mathf.Cos(f), Mathf.Sin(f)) * radius, color, Vector2.zero);
				if (i > 0)
				{
					mesh.AddTriangle(currentVertCount, currentVertCount + i, currentVertCount + i + 1);
				}
			}
		}
	}
}
