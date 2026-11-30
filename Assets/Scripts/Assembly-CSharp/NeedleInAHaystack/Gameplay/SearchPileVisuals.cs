using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	public static class SearchPileVisuals
	{
		private sealed class PickData
		{
			public Vector3[] vertices;

			public int[] triangles;
		}

		private sealed class MeshBuilder
		{
			private readonly List<Vector3> vertices = new List<Vector3>();

			private readonly List<int> triangles = new List<int>();

			private readonly List<Vector2> uvs = new List<Vector2>();

			public void OutwardFace(Vector3 outward, params Vector3[] points)
			{
				if (Vector3.Dot(Vector3.Cross(points[1] - points[0], points[2] - points[0]), outward) < 0f)
				{
					Array.Reverse(points);
				}
				Face(points);
			}

			public void Face(params Vector3[] points)
			{
				int count = vertices.Count;
				vertices.AddRange(points);
				for (int i = 0; i < points.Length; i++)
				{
					uvs.Add(new Vector2((i == 1 || i == 2) ? 1 : 0, (i >= 2) ? 1 : 0));
				}
				for (int j = 1; j < points.Length - 1; j++)
				{
					triangles.Add(count);
					triangles.Add(count + j);
					triangles.Add(count + j + 1);
				}
			}

			public Mesh Build(string name, Vector3 scale = default(Vector3), Vector3 offset = default(Vector3))
			{
				if (scale == default(Vector3))
				{
					scale = Vector3.one;
				}
				for (int i = 0; i < vertices.Count; i++)
				{
					vertices[i] = Vector3.Scale(vertices[i], scale) + offset;
				}
				Mesh mesh = new Mesh();
				mesh.name = name;
				mesh.hideFlags = HideFlags.HideAndDontSave;
				mesh.SetVertices(vertices);
				mesh.SetTriangles(triangles, 0);
				mesh.SetUVs(0, uvs);
				mesh.RecalculateNormals();
				mesh.RecalculateBounds();
				return mesh;
			}
		}

		private static Mesh needle;

		private static Mesh needleMedium;

		private static Mesh needleFar;

		private static Mesh hay;

		private static Mesh salt;

		private static Mesh saltFar;

		private static Mesh sugar;

		private static readonly Dictionary<int, Material> materials = new Dictionary<int, Material>();

		private static readonly Dictionary<Mesh, PickData> pickData = new Dictionary<Mesh, PickData>();

		public static Mesh MeshFor(SearchPileMode mode, bool goal, int lod = 0)
		{
			switch (mode)
			{
			case SearchPileMode.GooseInDucks:
			{
				DuckPileAssets duckPileAssets = DuckPileAssets.Load();
				if (!(duckPileAssets == null))
				{
					return lod switch
					{
						1 => duckPileAssets.mediumMesh, 
						0 => duckPileAssets.closeMesh, 
						_ => duckPileAssets.farMesh, 
					};
				}
				return null;
			}
			case SearchPileMode.HayInNeedles:
				if (goal)
				{
					if (!(hay != null))
					{
						return hay = CreateHay();
					}
					return hay;
				}
				switch (lod)
				{
				case 2:
					if (!(needleFar != null))
					{
						return needleFar = CreateNeedleRibbon();
					}
					return needleFar;
				case 1:
					if (!(needleMedium != null))
					{
						return needleMedium = CreateNeedle(4, eye: true);
					}
					return needleMedium;
				default:
					if (needle == null)
					{
						needle = UnityEngine.Object.Instantiate(HayStrandVisualResources.NeedlePlaceholder);
						needle.name = "Pile needle - original geometry";
						needle.hideFlags = HideFlags.HideAndDontSave;
						Vector3[] vertices = needle.vertices;
						for (int i = 0; i < vertices.Length; i++)
						{
							vertices[i] += Vector3.forward * 0.5f;
						}
						needle.vertices = vertices;
						EnsureUvs(needle);
						needle.RecalculateBounds();
					}
					return needle;
				}
			case SearchPileMode.SugarInSalt:
				if (goal)
				{
					if (!(sugar != null))
					{
						return sugar = CreateCrystal("Sugar cube", new Vector3(1f, 1f, 1f), 0.06f);
					}
					return sugar;
				}
				if (lod > 0)
				{
					if (!(saltFar != null))
					{
						return saltFar = CreateCrystal("Salt cube - distant", new Vector3(0.78f, 0.58f, 1f), 0f);
					}
					return saltFar;
				}
				if (!(salt != null))
				{
					return salt = CreateCrystal("Salt crystal", new Vector3(0.78f, 0.58f, 1f), 0.12f);
				}
				return salt;
			default:
				return null;
			}
		}

		public static Material MaterialFor(SearchPileMode mode, bool goal)
		{
			if (mode == SearchPileMode.GooseInDucks)
			{
				return DuckPileAssets.Material;
			}
			int key = (int)mode * 2 + (goal ? 1 : 0);
			if (materials.TryGetValue(key, out var value) && value != null)
			{
				return value;
			}
			Shader shader = Resources.Load<Shader>("DuckPile");
			if (shader == null)
			{
				return null;
			}
			Material material = new Material(shader)
			{
				name = (goal ? SearchPileModes.ObjectiveDisplayName(mode) : SearchPileModes.PieceDisplayName(mode)),
				hideFlags = HideFlags.HideAndDontSave
			};
			bool flag = mode == SearchPileMode.HayInNeedles;
			material.SetColor("_BaseColor", (!flag) ? (goal ? new Color(1f, 0.94f, 0.77f) : new Color(0.89f, 0.96f, 1f)) : (goal ? new Color(0.91f, 0.6f, 0.15f) : new Color(0.61f, 0.7f, 0.79f)));
			material.SetFloat("_Style", (!flag) ? (goal ? 3 : 2) : ((!goal) ? 1 : 4));
			materials[key] = material;
			return material;
		}

		public static GameObject CreateModel(SearchPileMode mode, bool goal)
		{
			if (mode == SearchPileMode.GooseInDucks)
			{
				return DuckPileAssets.CreateVisual(goal);
			}
			Mesh mesh = MeshFor(mode, goal);
			Material material = MaterialFor(mode, goal);
			if (mesh == null || material == null)
			{
				return null;
			}
			GameObject gameObject = new GameObject(goal ? SearchPileModes.ObjectiveDisplayName(mode) : SearchPileModes.PieceDisplayName(mode), typeof(MeshFilter), typeof(MeshRenderer));
			gameObject.GetComponent<MeshFilter>().sharedMesh = mesh;
			gameObject.GetComponent<MeshRenderer>().sharedMaterial = material;
			gameObject.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
			return gameObject;
		}

		public static GameObject CreatePickupVisual(SearchPileMode mode, bool goal)
		{
			if (mode == SearchPileMode.GooseInDucks)
			{
				return DuckPileAssets.CreatePickupVisual(goal);
			}
			GameObject gameObject = CreateModel(mode, goal);
			if (gameObject == null)
			{
				return null;
			}
			GameObject gameObject2 = new GameObject(gameObject.name + " Canonical Pivot");
			float num = SearchPileModes.PieceLength(mode, goal, 0.5f);
			gameObject.transform.SetParent(gameObject2.transform, worldPositionStays: false);
			gameObject.transform.localScale = Vector3.one * num;
			gameObject.transform.localPosition = Vector3.back * num * 0.5f;
			return gameObject2;
		}

		public static bool Raycast(SearchPileMode mode, bool goal, Ray ray, HayStrandPose pose, float maximumDistance, out float distance)
		{
			if (mode == SearchPileMode.GooseInDucks)
			{
				return DuckPileAssets.Raycast(ray, pose, maximumDistance, out distance);
			}
			distance = float.PositiveInfinity;
			Mesh mesh = MeshFor(mode, goal);
			if (mesh == null || pose.Length <= 0f)
			{
				return false;
			}
			Quaternion quaternion = Quaternion.Inverse(pose.Rotation);
			Ray ray2 = new Ray(quaternion * (ray.origin - pose.Root) / pose.Length, quaternion * ray.direction);
			if (!mesh.bounds.IntersectRay(ray2, out var distance2) || distance2 * pose.Length > maximumDistance)
			{
				return false;
			}
			if (!pickData.TryGetValue(mesh, out var value))
			{
				value = new PickData
				{
					vertices = mesh.vertices,
					triangles = mesh.triangles
				};
				pickData[mesh] = value;
			}
			for (int i = 0; i < value.triangles.Length; i += 3)
			{
				Vector3 vector = value.vertices[value.triangles[i]];
				Vector3 vector2 = value.vertices[value.triangles[i + 1]] - vector;
				Vector3 vector3 = value.vertices[value.triangles[i + 2]] - vector;
				Vector3 rhs = Vector3.Cross(ray2.direction, vector3);
				float num = Vector3.Dot(vector2, rhs);
				if (Mathf.Abs(num) < 1E-06f)
				{
					continue;
				}
				float num2 = 1f / num;
				Vector3 lhs = ray2.origin - vector;
				float num3 = Vector3.Dot(lhs, rhs) * num2;
				if (num3 < 0f || num3 > 1f)
				{
					continue;
				}
				Vector3 rhs2 = Vector3.Cross(lhs, vector2);
				float num4 = Vector3.Dot(ray2.direction, rhs2) * num2;
				if (!(num4 < 0f) && !(num3 + num4 > 1f))
				{
					float num5 = Vector3.Dot(vector3, rhs2) * num2 * pose.Length;
					if (num5 >= 0f && num5 <= maximumDistance)
					{
						distance = Mathf.Min(distance, num5);
					}
				}
			}
			return !float.IsPositiveInfinity(distance);
		}

		private static Mesh CreateHay()
		{
			Mesh mesh = UnityEngine.Object.Instantiate(HayStrandVisualResources.UnitStraw);
			mesh.name = "The hay piece";
			mesh.hideFlags = HideFlags.HideAndDontSave;
			Vector3[] vertices = mesh.vertices;
			for (int i = 0; i < vertices.Length; i++)
			{
				vertices[i] = Vector3.Scale(vertices[i], new Vector3(0.045f, 0.028f, 1f)) + Vector3.forward * 0.5f;
			}
			mesh.vertices = vertices;
			EnsureUvs(mesh);
			mesh.RecalculateBounds();
			mesh.RecalculateNormals();
			return mesh;
		}

		private static void EnsureUvs(Mesh mesh)
		{
			if (mesh.uv.Length != mesh.vertexCount)
			{
				Vector3[] vertices = mesh.vertices;
				Vector2[] array = new Vector2[vertices.Length];
				for (int i = 0; i < vertices.Length; i++)
				{
					array[i] = new Vector2(vertices[i].x + 0.5f, vertices[i].z);
				}
				mesh.uv = array;
			}
		}

		private static Mesh CreateNeedle(int sides, bool eye)
		{
			MeshBuilder meshBuilder = new MeshBuilder();
			for (int i = 0; i < sides; i++)
			{
				float f = (float)i * MathF.PI * 2f / (float)sides;
				float f2 = (float)(i + 1) * MathF.PI * 2f / (float)sides;
				Vector3 vector = new Vector3(Mathf.Cos(f), Mathf.Sin(f), 0f) * 0.009f;
				Vector3 vector2 = new Vector3(Mathf.Cos(f2), Mathf.Sin(f2), 0f) * 0.009f;
				meshBuilder.Face(vector + Vector3.forward * 0.13f, vector2 + Vector3.forward * 0.13f, vector2 + Vector3.forward * 0.87f, vector + Vector3.forward * 0.87f);
				meshBuilder.Face(Vector3.zero, vector2 + Vector3.forward * 0.13f, vector + Vector3.forward * 0.13f);
				meshBuilder.Face(vector + Vector3.forward * 0.87f, vector2 + Vector3.forward * 0.87f, Vector3.forward);
			}
			if (eye)
			{
				for (int j = 0; j < 6; j++)
				{
					float f3 = (float)j * MathF.PI / 3f;
					float f4 = (float)(j + 1) * MathF.PI / 3f;
					meshBuilder.Face(new Vector3(Mathf.Cos(f3) * 0.03f, 0f, 0.9f + Mathf.Sin(f3) * 0.085f), new Vector3(Mathf.Cos(f4) * 0.03f, 0f, 0.9f + Mathf.Sin(f4) * 0.085f), new Vector3(Mathf.Cos(f4) * 0.014f, 0f, 0.9f + Mathf.Sin(f4) * 0.06f), new Vector3(Mathf.Cos(f3) * 0.014f, 0f, 0.9f + Mathf.Sin(f3) * 0.06f));
				}
			}
			return meshBuilder.Build("Pile needle - " + sides + " sides");
		}

		private static Mesh CreateNeedleRibbon()
		{
			MeshBuilder meshBuilder = new MeshBuilder();
			meshBuilder.Face(new Vector3(-0.009f, 0f, 0f), new Vector3(0.009f, 0f, 0f), new Vector3(0.009f, 0f, 1f), new Vector3(-0.009f, 0f, 1f));
			return meshBuilder.Build("Pile needle - distant ribbon");
		}

		private static Mesh CreateCrystal(string name, Vector3 size, float bevel)
		{
			MeshBuilder meshBuilder = new MeshBuilder();
			float num = 0.5f - bevel;
			for (int i = 0; i < 3; i++)
			{
				for (int j = -1; j <= 1; j += 2)
				{
					Vector3 zero = Vector3.zero;
					zero[i] = j;
					Vector3 zero2 = Vector3.zero;
					zero2[(i + 1) % 3] = num;
					Vector3 zero3 = Vector3.zero;
					zero3[(i + 2) % 3] = num;
					Vector3 vector = zero * 0.5f;
					meshBuilder.OutwardFace(zero, vector - zero2 - zero3, vector + zero2 - zero3, vector + zero2 + zero3, vector - zero2 + zero3);
				}
			}
			if (bevel > 0f)
			{
				for (int k = 0; k < 3; k++)
				{
					for (int l = -1; l <= 1; l += 2)
					{
						for (int m = -1; m <= 1; m += 2)
						{
							int index = (k + 1) % 3;
							int index2 = (k + 2) % 3;
							Vector3 zero4 = Vector3.zero;
							Vector3 zero5 = Vector3.zero;
							Vector3 zero6 = Vector3.zero;
							zero4[index] = (float)l * 0.5f;
							zero4[index2] = (float)m * num;
							zero5[index] = (float)l * num;
							zero5[index2] = (float)m * 0.5f;
							zero6[k] = num;
							meshBuilder.OutwardFace(zero4 + zero5, zero4 - zero6, zero5 - zero6, zero5 + zero6, zero4 + zero6);
						}
					}
				}
				for (int n = -1; n <= 1; n += 2)
				{
					for (int num2 = -1; num2 <= 1; num2 += 2)
					{
						for (int num3 = -1; num3 <= 1; num3 += 2)
						{
							meshBuilder.OutwardFace(new Vector3(n, num2, num3), new Vector3((float)n * 0.5f, (float)num2 * num, (float)num3 * num), new Vector3((float)n * num, (float)num2 * 0.5f, (float)num3 * num), new Vector3((float)n * num, (float)num2 * num, (float)num3 * 0.5f));
						}
					}
				}
			}
			return meshBuilder.Build(name, size, Vector3.forward * 0.5f);
		}
	}
}
