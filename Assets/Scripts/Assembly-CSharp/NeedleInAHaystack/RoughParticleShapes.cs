using System;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class RoughParticleShapes
	{
		private static Mesh chunk;

		private static Mesh splat;

		private static Mesh chip;

		private static Material material;

		private static Mesh circle;

		internal static Material Material
		{
			get
			{
				if (material != null)
				{
					return material;
				}
				material = global::RecoveryArt.LoadMaterial("NeedleInAHaystack/Materials/RoughParticles");
				if (material == null)
				{
					material = new Material(Shader.Find("Needle in a Haystack/Rough Particles"))
					{
						name = "Rough opaque particle color",
						hideFlags = HideFlags.HideAndDontSave
					};
				}
				return material;
			}
		}

		internal static Mesh Circle
		{
			get
			{
				if (!(circle != null))
				{
					return circle = BuildCircle();
				}
				return circle;
			}
		}

		internal static Mesh Chunk
		{
			get
			{
				if (!(chunk != null))
				{
					return chunk = BuildChunk();
				}
				return chunk;
			}
		}

		internal static Mesh Splat
		{
			get
			{
				if (!(splat != null))
				{
					return splat = BuildSplat();
				}
				return splat;
			}
		}

		internal static Mesh Chip
		{
			get
			{
				if (!(chip != null))
				{
					return chip = Build("Crooked paper chip", new Vector3[6]
					{
						new Vector3(-0.43f, -0.3f, 0f),
						new Vector3(0.27f, -0.45f, 0f),
						new Vector3(0.5f, 0.22f, 0.04f),
						new Vector3(-0.23f, 0.42f, 0.12f),
						new Vector3(0f, 0f, -0.09f),
						new Vector3(0f, 0f, 0.13f)
					}, new int[24]
					{
						4, 1, 0, 4, 2, 1, 4, 3, 2, 4,
						0, 3, 5, 0, 1, 5, 1, 2, 5, 2,
						3, 5, 3, 0
					});
				}
				return chip;
			}
		}

		private static Mesh BuildCircle()
		{
			Vector3[] array = new Vector3[49];
			int[] array2 = new int[144];
			for (int i = 0; i < 48; i++)
			{
				float f = (float)i * MathF.PI * 2f / 48f;
				array[i + 1] = new Vector3(Mathf.Cos(f), Mathf.Sin(f), 0f) * 0.56f;
				array2[i * 3] = 0;
				array2[i * 3 + 1] = i + 1;
				array2[i * 3 + 2] = (i + 1) % 48 + 1;
			}
			return Build("Smooth circular fire puff", array, array2);
		}

		internal static Mesh BuildChunk()
		{
			float num = (1f + Mathf.Sqrt(5f)) * 0.5f;
			Vector3[] array = new Vector3[12]
			{
				new Vector3(-1f, num, 0f),
				new Vector3(1f, num, 0f),
				new Vector3(-1f, 0f - num, 0f),
				new Vector3(1f, 0f - num, 0f),
				new Vector3(0f, -1f, num),
				new Vector3(0f, 1f, num),
				new Vector3(0f, -1f, 0f - num),
				new Vector3(0f, 1f, 0f - num),
				new Vector3(num, 0f, -1f),
				new Vector3(num, 0f, 1f),
				new Vector3(0f - num, 0f, -1f),
				new Vector3(0f - num, 0f, 1f)
			};
			for (int i = 0; i < array.Length; i++)
			{
				array[i] = array[i].normalized * 0.56f;
			}
			return Build("Twenty-face puff", array, new int[60]
			{
				0, 11, 5, 0, 5, 1, 0, 1, 7, 0,
				7, 10, 0, 10, 11, 1, 5, 9, 5, 11,
				4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
				3, 9, 4, 3, 4, 2, 3, 2, 6, 3,
				6, 8, 3, 8, 9, 4, 9, 5, 2, 4,
				11, 6, 2, 10, 8, 6, 7, 9, 8, 1
			});
		}

		private static Mesh BuildSplat()
		{
			Vector2[] array = new Vector2[30]
			{
				new Vector2(-0.49f, -0.08f),
				new Vector2(-0.44f, -0.2f),
				new Vector2(-0.48f, -0.27f),
				new Vector2(-0.32f, -0.3f),
				new Vector2(-0.27f, -0.43f),
				new Vector2(-0.15f, -0.43f),
				new Vector2(-0.08f, -0.37f),
				new Vector2(0.02f, -0.46f),
				new Vector2(0.15f, -0.43f),
				new Vector2(0.17f, -0.36f),
				new Vector2(0.3f, -0.4f),
				new Vector2(0.41f, -0.3f),
				new Vector2(0.38f, -0.2f),
				new Vector2(0.5f, -0.13f),
				new Vector2(0.46f, -0.01f),
				new Vector2(0.39f, 0.03f),
				new Vector2(0.44f, 0.14f),
				new Vector2(0.36f, 0.23f),
				new Vector2(0.37f, 0.38f),
				new Vector2(0.26f, 0.43f),
				new Vector2(0.17f, 0.36f),
				new Vector2(0.05f, 0.44f),
				new Vector2(-0.06f, 0.4f),
				new Vector2(-0.07f, 0.34f),
				new Vector2(-0.18f, 0.39f),
				new Vector2(-0.3f, 0.35f),
				new Vector2(-0.28f, 0.27f),
				new Vector2(-0.42f, 0.23f),
				new Vector2(-0.49f, 0.11f),
				new Vector2(-0.42f, 0.04f)
			};
			Vector3[] array2 = new Vector3[array.Length + 1];
			int[] array3 = new int[array.Length * 3];
			for (int i = 0; i < array.Length; i++)
			{
				array2[i + 1] = new Vector3(array[i].x, 0f, array[i].y);
				array3[i * 3] = 0;
				array3[i * 3 + 1] = (i + 1) % array.Length + 1;
				array3[i * 3 + 2] = i + 1;
			}
			return Build("Flat irregular blood splat", array2, array3);
		}

		private static Mesh Build(string name, Vector3[] corners, int[] indices)
		{
			Vector3[] array = new Vector3[indices.Length];
			int[] array2 = new int[indices.Length];
			for (int i = 0; i < indices.Length; i++)
			{
				array[i] = corners[indices[i]];
				array2[i] = i;
			}
			Mesh mesh = new Mesh();
			mesh.name = name;
			mesh.hideFlags = HideFlags.HideAndDontSave;
			mesh.vertices = array;
			mesh.triangles = array2;
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			return mesh;
		}
	}
}
