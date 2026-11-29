using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	internal static class HayFallenChunkVisual
	{
		private const int MinimumStraws = 400;

		private const int MaximumStraws = 4000;

		private const float StrawsPerSquareMetre = 700f;

		private static Material coreMaterial;

		private static readonly Dictionary<int, (List<Vector3> vertices, List<int> triangles)> spheres = new Dictionary<int, (List<Vector3>, List<int>)>();

		internal static Material CoreMaterial
		{
			get
			{
				if (coreMaterial != null)
				{
					return coreMaterial;
				}
				coreMaterial = new Material(HayStrandVisualResources.HayMaterial)
				{
					name = "Fallen chunk core",
					hideFlags = HideFlags.DontSave
				};
				Color value = new Color(0.66f, 0.38f, 0.07f, 1f);
				if (coreMaterial.HasProperty("_BaseColor"))
				{
					coreMaterial.SetColor("_BaseColor", value);
				}
				if (coreMaterial.HasProperty("_Color"))
				{
					coreMaterial.SetColor("_Color", value);
				}
				return coreMaterial;
			}
		}

		internal static Vector4[] LumpNoise(int seed)
		{
			System.Random random = new System.Random(seed);
			Vector4[] array = new Vector4[4];
			for (int i = 0; i < array.Length; i++)
			{
				Vector3 normalized = new Vector3((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f).normalized;
				array[i] = new Vector4(normalized.x, normalized.y, normalized.z, (float)random.NextDouble() * 6.283f);
			}
			return array;
		}

		internal static float Lumpiness(Vector3 direction, Vector4[] waves)
		{
			float num = 0f;
			for (int i = 0; i < waves.Length; i++)
			{
				num += Mathf.Sin(Vector3.Dot(direction, waves[i]) * (2.2f + (float)i * 1.9f) + waves[i].w) / (1f + (float)i);
			}
			return 1f + num * 0.15f;
		}

		internal static GameObject Build(Transform parent, List<Vector4> shape, int seed, out Mesh[] hulls)
		{
			GameObject gameObject = new GameObject("Fallen chunk visual");
			gameObject.transform.SetParent(parent, worldPositionStays: false);
			gameObject.layer = parent.gameObject.layer;
			List<Vector3> list = new List<Vector3>();
			List<int> list2 = new List<int>();
			List<Vector3> list3 = new List<Vector3>();
			List<Vector3> list4 = new List<Vector3>();
			List<Color> list5 = new List<Color>();
			List<int> list6 = new List<int>();
			List<Mesh> list7 = new List<Mesh>();
			System.Random random = new System.Random(seed);
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			(List<Vector3>, List<int>) tuple = Sphere(3);
			(List<Vector3>, List<int>) tuple2 = Sphere(1);
			for (int i = 0; i + 1 < shape.Count; i += 2)
			{
				Vector3 centre = shape[i];
				Vector3 half = Vector3.Max((Vector3)shape[i + 1] * 0.5f, Vector3.one * 0.1f);
				Quaternion yaw = Quaternion.Euler(0f, shape[i].w, 0f);
				int num = seed * 92821 + i;
				Vector4[] waves = LumpNoise(num);
				int count = list.Count;
				foreach (Vector3 item in tuple.Item1)
				{
					list.Add(Surface(item));
				}
				foreach (int item2 in tuple.Item2)
				{
					list2.Add(count + item2);
				}
				Vector3[] array = new Vector3[tuple2.Item1.Count];
				for (int j = 0; j < array.Length; j++)
				{
					array[j] = centre + (Surface(tuple2.Item1[j]) - centre) * 0.92f;
				}
				Mesh mesh = new Mesh
				{
					name = "Fallen chunk hull"
				};
				mesh.SetVertices(array);
				mesh.SetTriangles(tuple2.Item2, 0);
				mesh.RecalculateBounds();
				list7.Add(mesh);
				float x = half.x;
				float y = half.y;
				float z = half.z;
				float num2 = 1.6075f;
				int num3 = Mathf.Clamp(Mathf.RoundToInt(MathF.PI * 4f * Mathf.Pow((Mathf.Pow(x * y, num2) + Mathf.Pow(x * z, num2) + Mathf.Pow(y * z, num2)) / 3f, 1f / num2) * 700f), 400, 4000);
				for (int k = 0; k < num3; k++)
				{
					Vector3 direction = new Vector3(Next(-1f, 1f), Next(-1f, 1f), Next(-1f, 1f));
					if (direction.sqrMagnitude < 0.0001f)
					{
						direction = Vector3.up;
					}
					direction.Normalize();
					Vector3 normalized = (yaw * new Vector3(direction.x / x, direction.y / y, direction.z / z)).normalized;
					Vector3 vector = Surface(direction) + normalized * Next(-0.03f, 0.02f);
					Vector3 vector2 = Vector3.ProjectOnPlane(new Vector3(Next(-1f, 1f), Next(-1f, 1f), Next(-1f, 1f)), normalized);
					if (vector2.sqrMagnitude < 0.0001f)
					{
						vector2 = Vector3.Cross(normalized, Vector3.right);
					}
					vector2 = (vector2.normalized + normalized * Next(-0.15f, 0.7f)).normalized;
					Color color = new Color(0.88f, 0.5f, 0.08f, 1f);
					float num4 = Next(0.14f, 0.26f);
					float num5 = 0.007f;
					if (activeLocalDirector != null && activeLocalDirector.TrySampleStrandAppearance(num * 7919 + k, out var pose))
					{
						color = pose.Color;
						num4 = Mathf.Clamp(pose.Length * 1.15f, 0.1f, 0.32f);
						num5 = Mathf.Clamp(pose.Width, 0.004f, 0.013f);
					}
					Vector3 root = vector - vector2 * (num4 * 0.35f);
					Vector3 tip = vector + vector2 * (num4 * 0.65f);
					Vector3 side = Vector3.Cross(vector2, normalized).normalized * num5;
					AddBlade(list3, list4, list5, list6, root, tip, side, color);
					AddBlade(list3, list4, list5, list6, root, tip, normalized * num5, color);
				}
				Vector3 Surface(Vector3 vector3)
				{
					return centre + yaw * Vector3.Scale(vector3 * Lumpiness(vector3, waves), half);
				}
			}
			Mesh mesh2 = new Mesh
			{
				name = "Fallen chunk core",
				indexFormat = IndexFormat.UInt32
			};
			mesh2.SetVertices(list);
			mesh2.SetTriangles(list2, 0);
			mesh2.RecalculateNormals();
			mesh2.RecalculateBounds();
			GameObject gameObject2 = new GameObject("Core", typeof(MeshFilter), typeof(MeshRenderer));
			gameObject2.transform.SetParent(gameObject.transform, worldPositionStays: false);
			gameObject2.layer = gameObject.layer;
			gameObject2.GetComponent<MeshFilter>().sharedMesh = mesh2;
			MeshRenderer component = gameObject2.GetComponent<MeshRenderer>();
			component.sharedMaterial = CoreMaterial;
			component.shadowCastingMode = ShadowCastingMode.On;
			GameObject gameObject3 = new GameObject("Straws", typeof(MeshFilter), typeof(MeshRenderer));
			gameObject3.transform.SetParent(gameObject.transform, worldPositionStays: false);
			gameObject3.layer = gameObject.layer;
			Mesh mesh3 = new Mesh
			{
				name = "Fallen chunk straws",
				indexFormat = IndexFormat.UInt32
			};
			mesh3.SetVertices(list3);
			mesh3.SetNormals(list4);
			mesh3.SetColors(list5);
			mesh3.SetTriangles(list6, 0);
			mesh3.RecalculateBounds();
			gameObject3.GetComponent<MeshFilter>().sharedMesh = mesh3;
			MeshRenderer component2 = gameObject3.GetComponent<MeshRenderer>();
			component2.sharedMaterial = HayStrandHeap.SharedStrandMaterial;
			component2.shadowCastingMode = ShadowCastingMode.On;
			component2.receiveShadows = false;
			hulls = list7.ToArray();
			List<Mesh> list8 = new List<Mesh> { mesh2, mesh3 };
			list8.AddRange(list7);
			gameObject.AddComponent<FallenChunkMeshes>().Meshes = list8.ToArray();
			return gameObject;
			float Next(float low, float high)
			{
				return low + (float)random.NextDouble() * (high - low);
			}
		}

		private static (List<Vector3> vertices, List<int> triangles) Sphere(int level)
		{
			if (spheres.TryGetValue(level, out (List<Vector3>, List<int>) value))
			{
				return value;
			}
			List<Vector3> vertices = new List<Vector3>
			{
				Vector3.up,
				Vector3.forward,
				Vector3.left,
				Vector3.back,
				Vector3.right,
				Vector3.down
			};
			List<int> list = new List<int>
			{
				0, 1, 2, 0, 2, 3, 0, 3, 4, 0,
				4, 1, 5, 2, 1, 5, 3, 2, 5, 4,
				3, 5, 1, 4
			};
			for (int i = 0; i < level; i++)
			{
				Dictionary<long, int> midpoints = new Dictionary<long, int>();
				List<int> list2 = new List<int>(list.Count * 4);
				for (int j = 0; j < list.Count; j += 3)
				{
					int num = list[j];
					int num2 = list[j + 1];
					int num3 = list[j + 2];
					int num4 = Midpoint(num, num2);
					int num5 = Midpoint(num2, num3);
					int num6 = Midpoint(num3, num);
					list2.AddRange(new int[12]
					{
						num, num4, num6, num4, num2, num5, num6, num5, num3, num4,
						num5, num6
					});
				}
				list = list2;
				int Midpoint(int x, int y)
				{
					long key = ((x < y) ? (((long)x << 32) | (uint)y) : (((long)y << 32) | (uint)x));
					if (midpoints.TryGetValue(key, out var value2))
					{
						return value2;
					}
					vertices.Add(((vertices[x] + vertices[y]) * 0.5f).normalized);
					midpoints[key] = vertices.Count - 1;
					return vertices.Count - 1;
				}
			}
			return spheres[level] = (vertices, list);
		}

		private static void AddBlade(List<Vector3> v, List<Vector3> nrm, List<Color> col, List<int> t, Vector3 root, Vector3 tip, Vector3 side, Color color)
		{
			int count = v.Count;
			Vector3 normalized = Vector3.Cross(side, tip - root).normalized;
			if (QualitySettings.activeColorSpace == ColorSpace.Linear)
			{
				color = color.linear;
			}
			Color item = color * 0.76f;
			item.a = 1f;
			v.Add(root - side);
			v.Add(root + side);
			v.Add(tip + side);
			v.Add(tip - side);
			nrm.Add(normalized);
			nrm.Add(normalized);
			nrm.Add(normalized);
			nrm.Add(normalized);
			col.Add(item);
			col.Add(item);
			col.Add(color);
			col.Add(color);
			t.Add(count);
			t.Add(count + 1);
			t.Add(count + 2);
			t.Add(count);
			t.Add(count + 2);
			t.Add(count + 3);
		}
	}
}
