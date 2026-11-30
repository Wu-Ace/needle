using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class CrewLongHairShape
	{
		internal const int Columns = 28;

		internal const int CapRows = 7;

		internal const int CurtainRows = 6;

		internal const float SideReachDegrees = 122f;

		internal const float FrontCrownDegrees = 42f;

		internal const float CapEndDegrees = 90f;

		internal const float Inflate = 1.08f;

		internal const float TuckedInflate = 0.97f;

		internal const float BackHemDrop = 2.65f;

		internal const float SideHemDrop = 1.05f;

		internal static readonly Color32 HairCode = new Color32(77, 128, byte.MaxValue, 0);

		public static Mesh Build(Vector3 center, Vector3 radii, Matrix4x4 modelToHead)
		{
			Vector3[,] array = new Vector3[29, 14];
			bool[,] array2 = new bool[29, 14];
			for (int i = 0; i <= 28; i++)
			{
				float num = ((float)i / 28f * 2f - 1f) * 180f;
				float num2 = Mathf.Abs(num);
				bool flag = num2 <= 122f;
				bool flag2 = (i & 1) == 0;
				float num3 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(55f, 110f, num2));
				float num4 = Mathf.Lerp(2.65f, 1.05f, num3) + (flag2 ? 0.14f : 0f);
				Vector3 vector = new Vector3(Mathf.Sin(num * (MathF.PI / 180f)), 0f, 0f - Mathf.Cos(num * (MathF.PI / 180f)));
				float num5 = 12.857142f;
				bool flag3 = flag && Mathf.Abs(num2 - 122f) < 12.857142f;
				for (int j = 0; j <= 7; j++)
				{
					float num6 = (float)j / 7f * 90f;
					bool flag4 = flag || num6 <= 42.01f;
					bool flag5 = !flag && !flag4 && num6 <= 42f + num5 + 0.01f;
					array2[i, j] = flag4 | flag5;
					float num7 = Mathf.Sin(num6 * (MathF.PI / 180f));
					float num8 = Mathf.Cos(num6 * (MathF.PI / 180f));
					float num9 = ((flag5 || (flag3 && num6 > 42f)) ? 0.97f : (1.08f + ((flag2 && j > 2) ? 0.02f : 0f)));
					array[i, j] = center + new Vector3(vector.x * radii.x * num7 * num9, num8 * radii.y * 1.12f, vector.z * radii.z * num7 * num9);
				}
				Vector3 vector2 = array[i, 7];
				for (int k = 1; k <= 6; k++)
				{
					float num10 = (float)k / 6f;
					array2[i, 7 + k] = flag;
					float num11 = Mathf.Lerp(0.015f, 0.07f, 1f - num3) * Mathf.Pow(num10, 1.25f) + (flag2 ? 0.012f : 0f);
					Vector3 vector3 = new Vector3(vector.x, 0f, vector.z) * num11;
					float y = vector2.y - (vector2.y - (center.y - radii.y * num4)) * num10;
					array[i, 7 + k] = new Vector3(vector2.x, y, vector2.z) + vector3;
				}
			}
			List<Vector3> vertices = new List<Vector3>();
			List<Vector3> normals = new List<Vector3>();
			List<Color32> colors = new List<Color32>();
			List<Vector2> uvs = new List<Vector2>();
			List<int> triangles = new List<int>();
			int num12 = 13;
			for (int l = 0; l < 28; l++)
			{
				for (int m = 0; m < num12; m++)
				{
					Vector3 a = array[l, m];
					Vector3 b = array[l + 1, m];
					Vector3 vector4 = array[l + 1, m + 1];
					Vector3 c = array[l, m + 1];
					Vector2 uv = new Vector2((float)l / 28f, (float)m / (float)num12);
					bool num13 = array2[l, m] && array2[l + 1, m] && array2[l + 1, m + 1];
					bool flag6 = array2[l, m] && array2[l + 1, m + 1] && array2[l, m + 1];
					bool flag7 = m >= 6;
					if (num13)
					{
						Face(a, b, vector4, uv, inner: false);
						if (flag7)
						{
							Face(a, b, vector4, uv, inner: true);
						}
					}
					if (flag6)
					{
						Face(a, vector4, c, uv, inner: false);
						if (flag7)
						{
							Face(a, vector4, c, uv, inner: true);
						}
					}
				}
			}
			Mesh mesh = new Mesh();
			mesh.SetVertices(vertices);
			mesh.SetNormals(normals);
			mesh.SetColors(colors);
			mesh.SetUVs(0, uvs);
			mesh.SetTriangles(triangles, 0);
			mesh.RecalculateBounds();
			mesh.RecalculateTangents();
			return mesh;
			void Face(Vector3 vector7, Vector3 vector6, Vector3 vector8, Vector2 item, bool inner)
			{
				Vector3 vector5 = Vector3.Cross(vector6 - vector7, vector8 - vector7);
				if (!(vector5.sqrMagnitude < 1E-12f))
				{
					vector5.Normalize();
					if (inner)
					{
						Vector3 vector9 = vector8;
						Vector3 vector10 = vector6;
						vector6 = vector9;
						vector8 = vector10;
						vector5 = -vector5;
					}
					int count = vertices.Count;
					Vector3[] array3 = new Vector3[3] { vector7, vector6, vector8 };
					foreach (Vector3 point in array3)
					{
						vertices.Add(modelToHead.MultiplyPoint3x4(point));
						normals.Add(modelToHead.MultiplyVector(vector5).normalized);
						colors.Add(HairCode);
						uvs.Add(item);
					}
					triangles.Add(count);
					triangles.Add(count + 1);
					triangles.Add(count + 2);
				}
			}
		}
	}
}
