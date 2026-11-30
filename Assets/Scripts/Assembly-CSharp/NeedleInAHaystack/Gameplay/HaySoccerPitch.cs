using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class HaySoccerPitch : MonoBehaviour
	{
		internal const float RegulationCourtLength = 28f;

		internal const float RegulationCircleRadius = 1.8f;

		internal const float RegulationThreePointTop = 8.325f;

		internal const float RegulationCornerRatio = 0.88f;

		internal const float RimOffsetFromPole = 0.45f;

		private Mesh mesh;

		private Material material;

		public static void Create(Transform a, Transform b, bool basketball = false)
		{
			if (!(a.parent == null) && !(a.parent.Find("Pitch markings") != null))
			{
				GameObject obj = new GameObject("Pitch markings");
				obj.transform.SetParent(a.parent, worldPositionStays: false);
				obj.AddComponent<HaySoccerPitch>().Build(a.position, b.position, basketball);
			}
		}

		private void Build(Vector3 a, Vector3 b, bool basketball)
		{
			Vector3 normalized = Vector3.ProjectOnPlane(b - a, Vector3.up).normalized;
			if (normalized.sqrMagnitude < 0.5f)
			{
				return;
			}
			Vector3 vector = Vector3.Cross(Vector3.up, normalized);
			float num = Mathf.Clamp(Vector3.Distance(a, b) * 0.3f, 4f, 10f);
			List<Vector3> vertices = new List<Vector3>();
			List<int> triangles = new List<int>();
			Segment(a - vector * num, a + vector * num);
			Segment(b + vector * num, b - vector * num);
			Segment(a + vector * num, b + vector * num);
			Segment(b - vector * num, a - vector * num);
			Vector3 vector2 = (a + b) * 0.5f;
			if (basketball)
			{
				float num2 = Vector3.Distance(a, b) / 28f;
				Segment(vector2 - vector * num, vector2 + vector * num);
				for (int i = 0; i < 2; i++)
				{
					Vector3 vector3 = ((i == 0) ? a : b);
					Vector3 vector4 = ((i == 0) ? normalized : (-normalized));
					Vector3 vector5 = vector3 + vector4 * 0.45f;
					float num3 = 8.325f * num2 - 0.45f;
					float num4 = Mathf.Min(num * 0.88f, num3 * 0.995f);
					float num5 = Mathf.Asin(num4 / num3);
					Vector3 vector6 = vector5 + vector4 * (num3 * Mathf.Cos(num5));
					Segment(vector3 + vector * num4, vector6 + vector * num4);
					Segment(vector3 - vector * num4, vector6 - vector * num4);
					float num6 = MathF.PI / 2f - num5;
					Arc(vector5, vector, vector4, num3, num6, MathF.PI - num6, 48, dashed: false);
				}
			}
			float num7 = (basketball ? (1.8f * Vector3.Distance(a, b) / 28f) : Mathf.Min(2f, num * 0.4f));
			for (int j = 0; j < 64; j++)
			{
				float f = (float)j * MathF.PI * 2f / 64f;
				float f2 = (float)(j + 1) * MathF.PI * 2f / 64f;
				Segment(vector2 + (vector * Mathf.Cos(f) + normalized * Mathf.Sin(f)) * num7, vector2 + (vector * Mathf.Cos(f2) + normalized * Mathf.Sin(f2)) * num7);
			}
			mesh = new Mesh
			{
				name = (basketball ? "Basketball court lines" : "Hay soccer pitch lines")
			};
			mesh.SetVertices(vertices);
			mesh.SetTriangles(triangles, 0);
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			material = new Material(Shader.Find("Universal Render Pipeline/Lit"))
			{
				name = "Court line paint"
			};
			material.SetColor("_BaseColor", new Color(0.9f, 0.9f, 0.82f));
			material.SetFloat("_Smoothness", 0f);
			base.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
			MeshRenderer meshRenderer = base.gameObject.AddComponent<MeshRenderer>();
			meshRenderer.sharedMaterial = material;
			meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
			void Arc(Vector3 centre, Vector3 x, Vector3 y, float r, float from, float to, int steps, bool dashed)
			{
				for (int k = 0; k < steps; k++)
				{
					if (!dashed || (k & 1) != 1)
					{
						float f3 = Mathf.Lerp(from, to, (float)k / (float)steps);
						float f4 = Mathf.Lerp(from, to, (float)(k + 1) / (float)steps);
						Segment(centre + (x * Mathf.Cos(f3) + y * Mathf.Sin(f3)) * r, centre + (x * Mathf.Cos(f4) + y * Mathf.Sin(f4)) * r);
					}
				}
			}
			void Segment(Vector3 start, Vector3 end)
			{
				int num8 = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(start, end) / 0.5f));
				Vector3 vector7 = Vector3.Cross(Vector3.up, end - start).normalized * 0.045f;
				for (int k = 0; k < num8; k++)
				{
					Vector3 vector8 = Vector3.Lerp(start, end, (float)k / (float)num8);
					Vector3 vector9 = Vector3.Lerp(start, end, (float)(k + 1) / (float)num8);
					int count = vertices.Count;
					Vector3[] array = new Vector3[4]
					{
						vector8 - vector7,
						vector8 + vector7,
						vector9 + vector7,
						vector9 - vector7
					};
					for (int l = 0; l < array.Length; l++)
					{
						Vector3 vector10;
						if (HaystackDirector.TrySampleRescueTerrain(vector10 = array[l], out var ground, requireFlat: false))
						{
							vector10 = ground;
						}
						vertices.Add(base.transform.InverseTransformPoint(vector10 + Vector3.up * 0.035f));
					}
					triangles.AddRange(new int[6]
					{
						count,
						count + 2,
						count + 1,
						count,
						count + 3,
						count + 2
					});
				}
			}
		}

		private void OnDestroy()
		{
			if (mesh != null)
			{
				UnityEngine.Object.Destroy(mesh);
			}
			if (material != null)
			{
				UnityEngine.Object.Destroy(material);
			}
		}
	}
}
