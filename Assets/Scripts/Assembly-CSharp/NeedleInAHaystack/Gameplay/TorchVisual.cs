using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	internal static class TorchVisual
	{
		private sealed class MeshParts
		{
			private readonly List<Vector3> vertices = new List<Vector3>();

			private readonly List<Vector3> normals = new List<Vector3>();

			private readonly List<Vector2> uvs = new List<Vector2>();

			private readonly List<int> triangles = new List<int>();

			private void Quad(Matrix4x4 pose, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
			{
				int count = vertices.Count;
				vertices.Add(pose.MultiplyPoint3x4(a));
				vertices.Add(pose.MultiplyPoint3x4(b));
				vertices.Add(pose.MultiplyPoint3x4(c));
				vertices.Add(pose.MultiplyPoint3x4(d));
				normals.Add(pose.MultiplyVector(na).normalized);
				normals.Add(pose.MultiplyVector(nb).normalized);
				normals.Add(pose.MultiplyVector(nc).normalized);
				normals.Add(pose.MultiplyVector(nd).normalized);
				uvs.Add(ua);
				uvs.Add(ub);
				uvs.Add(uc);
				uvs.Add(ud);
				triangles.Add(count);
				triangles.Add(count + 1);
				triangles.Add(count + 2);
				triangles.Add(count);
				triangles.Add(count + 2);
				triangles.Add(count + 3);
			}

			internal void Prism(Matrix4x4 pose, int sides, float bottomRadius, float topRadius, float height, bool smooth)
			{
				float num = (bottomRadius - topRadius) / Mathf.Max(0.0001f, height);
				for (int i = 0; i < sides; i++)
				{
					float f = (float)i * MathF.PI * 2f / (float)sides;
					float f2 = (float)(i + 1) * MathF.PI * 2f / (float)sides;
					Vector3 vector = new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f));
					Vector3 vector2 = new Vector3(Mathf.Cos(f2), 0f, Mathf.Sin(f2));
					Vector3 vector3 = (vector + Vector3.up * num).normalized;
					Vector3 normalized = (vector2 + Vector3.up * num).normalized;
					if (!smooth)
					{
						vector3 = (normalized = ((vector + vector2).normalized + Vector3.up * num).normalized);
					}
					float x = (float)i / (float)sides;
					float x2 = (float)(i + 1) / (float)sides;
					Quad(pose, vector * bottomRadius, vector * topRadius + Vector3.up * height, vector2 * topRadius + Vector3.up * height, vector2 * bottomRadius, vector3, vector3, normalized, normalized, new Vector2(x, 0f), new Vector2(x, height), new Vector2(x2, height), new Vector2(x2, 0f));
				}
				Cap(pose, sides, topRadius, height, top: true);
				Cap(pose, sides, bottomRadius, 0f, top: false);
			}

			private void Cap(Matrix4x4 pose, int sides, float radius, float height, bool top)
			{
				Vector3 normalized = pose.MultiplyVector(top ? Vector3.up : Vector3.down).normalized;
				int count = vertices.Count;
				vertices.Add(pose.MultiplyPoint3x4(Vector3.up * height));
				normals.Add(normalized);
				uvs.Add(new Vector2(0.5f, 0.5f));
				for (int i = 0; i < sides; i++)
				{
					float f = (float)i * MathF.PI * 2f / (float)sides;
					vertices.Add(pose.MultiplyPoint3x4(new Vector3(Mathf.Cos(f) * radius, height, Mathf.Sin(f) * radius)));
					normals.Add(normalized);
					uvs.Add(new Vector2(0.5f + Mathf.Cos(f) * 0.5f, 0.5f + Mathf.Sin(f) * 0.5f));
				}
				for (int j = 0; j < sides; j++)
				{
					int num = count + 1 + j;
					int num2 = count + 1 + (j + 1) % sides;
					triangles.Add(count);
					triangles.Add(top ? num2 : num);
					triangles.Add(top ? num : num2);
				}
			}

			internal void Box(Matrix4x4 pose, Vector3 size)
			{
				Vector3 half = size * 0.5f;
				Face(pose, Vector3.right, Vector3.up, half);
				Face(pose, Vector3.left, Vector3.up, half);
				Face(pose, Vector3.forward, Vector3.up, half);
				Face(pose, Vector3.back, Vector3.up, half);
				Face(pose, Vector3.up, Vector3.forward, half);
				Face(pose, Vector3.down, Vector3.forward, half);
			}

			private void Face(Matrix4x4 pose, Vector3 normal, Vector3 up, Vector3 half)
			{
				Vector3 vector = Vector3.Cross(normal, up);
				float num = Mathf.Abs(Vector3.Dot(normal, half));
				float num2 = Mathf.Abs(Vector3.Dot(vector, half));
				float num3 = Mathf.Abs(Vector3.Dot(up, half));
				Vector3 vector2 = normal * num;
				Vector3 vector3 = vector * num2;
				Vector3 vector4 = up * num3;
				Quad(pose, vector2 - vector3 - vector4, vector2 - vector3 + vector4, vector2 + vector3 + vector4, vector2 + vector3 - vector4, normal, normal, normal, normal, Vector2.zero, new Vector2(0f, num3 * 2f), new Vector2(num2 * 2f, num3 * 2f), new Vector2(num2 * 2f, 0f));
			}

			internal void Append(Matrix4x4 pose, Mesh source)
			{
				if (!(source == null))
				{
					Vector3[] array = source.vertices;
					Vector3[] array2 = source.normals;
					int[] array3 = source.triangles;
					int count = vertices.Count;
					for (int i = 0; i < array.Length; i++)
					{
						vertices.Add(pose.MultiplyPoint3x4(array[i]));
						normals.Add((i < array2.Length) ? pose.MultiplyVector(array2[i]).normalized : Vector3.up);
						uvs.Add(Vector2.zero);
					}
					for (int j = 0; j < array3.Length; j++)
					{
						triangles.Add(count + array3[j]);
					}
				}
			}

			internal Mesh Build(string name)
			{
				Mesh mesh = new Mesh();
				mesh.name = name;
				mesh.hideFlags = HideFlags.DontSave;
				mesh.SetVertices(vertices);
				mesh.SetNormals(normals);
				mesh.SetUVs(0, uvs);
				mesh.SetTriangles(triangles, 0);
				mesh.RecalculateBounds();
				return mesh;
			}
		}

		internal const string FlameAnchorName = "Torch flame";

		internal const string CollisionName = "Torch collision";

		private const string WoodMaterialPath = "NeedleInAHaystack/Materials/PropTexturePass/Wood_Market_Dark_Wood_Textured";

		private const string IronMaterialPath = "NeedleInAHaystack/Materials/PropTexturePass/Wheelbarrow_Wheelbarrow_Charcoal_Textured";

		private const string GlowMaterialPath = "MachineRemakes/Materials/MachineLampLit";

		private static readonly Color FallbackWood = new Color(0.396f, 0.294f, 0.22f);

		private static readonly Color FallbackIron = new Color(0.16f, 0.15f, 0.16f);

		private static readonly Color CoalColor = new Color(0.86f, 0.3f, 0.06f);

		private static readonly Color CoalGlow = new Color(1f, 0.42f, 0.1f);

		private const float CoalGlowIntensity = 2.4f;

		private const float BowlHeight = 0.06f;

		private const float BarThickness = 0.018f;

		private const float RingHeight = 0.022f;

		private const float BowlTop = 1.53f;

		private const float PoleColliderWidth = 0.14f;

		private static Mesh woodMesh;

		private static Mesh ironMesh;

		private static Mesh coalMesh;

		private static Material wood;

		private static Material iron;

		private static Material coals;

		private const float BarFoot = 1.51f;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			woodMesh = (ironMesh = (coalMesh = null));
			wood = (iron = (coals = null));
		}

		internal static GameObject Create()
		{
			GameObject gameObject = new GameObject("Torch visual");
			Part(gameObject.transform, "Torch pole", WoodMesh(), WoodMaterial(), shadows: true);
			Part(gameObject.transform, "Torch iron", IronMesh(), IronMaterial(), shadows: true);
			Part(gameObject.transform, "Torch coals", CoalMesh(), CoalMaterial(), shadows: false);
			BuildCollision(gameObject.transform);
			Transform transform = new GameObject("Torch flame").transform;
			transform.SetParent(gameObject.transform, worldPositionStays: false);
			transform.localPosition = Vector3.up * 1.58f;
			gameObject.AddComponent<TorchFlame>();
			return gameObject;
		}

		private static void Part(Transform parent, string name, Mesh mesh, Material material, bool shadows)
		{
			GameObject gameObject = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
			gameObject.transform.SetParent(parent, worldPositionStays: false);
			gameObject.GetComponent<MeshFilter>().sharedMesh = mesh;
			MeshRenderer component = gameObject.GetComponent<MeshRenderer>();
			if (material != null)
			{
				component.sharedMaterial = material;
			}
			component.shadowCastingMode = (shadows ? ShadowCastingMode.On : ShadowCastingMode.Off);
			component.receiveShadows = shadows;
		}

		private static void BuildCollision(Transform root)
		{
			Transform transform = new GameObject("Torch collision").transform;
			transform.SetParent(root, worldPositionStays: false);
			float num = 0.288f;
			float num2 = 0.3f;
			Box(transform, "Torch foot", new Vector3(0f, 0.025f, 0f), new Vector3(num, 0.05f, num));
			Box(transform, "Torch pole", new Vector3(0f, 0.76f, 0f), new Vector3(0.14f, 1.4200001f, 0.14f));
			Box(transform, "Torch basket", new Vector3(0f, 1.635f, 0f), new Vector3(num2, 0.32999992f, num2));
		}

		private static void Box(Transform parent, string name, Vector3 center, Vector3 size)
		{
			Transform transform = new GameObject(name).transform;
			transform.SetParent(parent, worldPositionStays: false);
			transform.localPosition = center;
			transform.gameObject.AddComponent<BoxCollider>().size = size;
		}

		private static Mesh WoodMesh()
		{
			if (woodMesh != null)
			{
				return woodMesh;
			}
			MeshParts meshParts = new MeshParts();
			float num = 0.04f;
			meshParts.Prism(Matrix4x4.Translate(Vector3.up * num), 10, 0.045f, 0.0396f, 1.5f - num, smooth: true);
			for (int i = 0; i < 3; i++)
			{
				Matrix4x4 pose = Matrix4x4.TRS(new Vector3(0f, 1.605f, 0f), Quaternion.Euler(0f, (float)i * 60f + 15f, 72f), Vector3.one) * Matrix4x4.Translate(Vector3.down * 0.105f);
				meshParts.Prism(pose, 6, 0.016f, 0.014f, 0.21f, smooth: false);
			}
			return woodMesh = meshParts.Build("Torch wood");
		}

		private static Mesh IronMesh()
		{
			if (ironMesh != null)
			{
				return ironMesh;
			}
			MeshParts meshParts = new MeshParts();
			meshParts.Prism(Matrix4x4.identity, 8, 0.16f, 0.1376f, 0.05f, smooth: false);
			meshParts.Prism(Matrix4x4.Translate(Vector3.up * 0.05f), 8, 0.062f, 0.0558f, 0.16f, smooth: false);
			meshParts.Prism(Matrix4x4.Translate(Vector3.up * 1.36f), 8, 0.056f, 0.056f, 0.045f, smooth: false);
			meshParts.Prism(Matrix4x4.Translate(Vector3.up * 1.47f), 8, 0.055f, 0.1f, 0.06f, smooth: false);
			for (int i = 0; i < 8; i++)
			{
				Vector3 vector = Radial((float)i * 360f / 8f);
				Vector3 vector2 = vector * BarRadius(1.51f) + Vector3.up * 1.51f;
				Vector3 vector3 = vector * 0.15f + Vector3.up * 1.8f;
				Vector3 toDirection = vector3 - vector2;
				meshParts.Box(Matrix4x4.TRS((vector2 + vector3) * 0.5f, Quaternion.FromToRotation(Vector3.up, toDirection), Vector3.one), new Vector3(0.018f, toDirection.magnitude, 0.018f));
			}
			Ring(meshParts, 1.63f);
			Ring(meshParts, 1.7879f);
			return ironMesh = meshParts.Build("Torch iron");
		}

		private static float BarRadius(float height)
		{
			return Mathf.Lerp(0.092f, 0.15f, Mathf.InverseLerp(1.51f, 1.8f, height));
		}

		private static Vector3 Radial(float degrees)
		{
			return new Vector3(Mathf.Cos(degrees * (MathF.PI / 180f)), 0f, Mathf.Sin(degrees * (MathF.PI / 180f)));
		}

		private static void Ring(MeshParts parts, float height)
		{
			float num = BarRadius(height);
			float num2 = 22.5f;
			float x = 2f * num * Mathf.Sin(num2 * (MathF.PI / 180f)) + 0.018f;
			float num3 = num * Mathf.Cos(num2 * (MathF.PI / 180f));
			for (int i = 0; i < 8; i++)
			{
				Vector3 vector = Radial((float)i * 360f / 8f + num2);
				parts.Box(Matrix4x4.TRS(vector * num3 + Vector3.up * height, Quaternion.LookRotation(vector, Vector3.up), Vector3.one), new Vector3(x, 0.022f, 0.018f));
			}
		}

		private static Mesh CoalMesh()
		{
			if (coalMesh != null)
			{
				return coalMesh;
			}
			MeshParts meshParts = new MeshParts();
			Mesh chunk = RoughParticleShapes.Chunk;
			float num = 1.545f;
			meshParts.Append(Matrix4x4.TRS(new Vector3(0f, num + 0.03f, 0f), Quaternion.Euler(17f, 40f, 9f), Vector3.one * 0.13f), chunk);
			for (int i = 0; i < 5; i++)
			{
				Vector3 vector = Radial((float)i * 72f + 10f);
				meshParts.Append(Matrix4x4.TRS(vector * 0.06f + Vector3.up * (num + (float)(i % 2) * 0.012f), Quaternion.Euler((float)i * 37f, (float)i * 71f, (float)i * 23f), Vector3.one * (0.095f + (float)(i % 3) * 0.012f)), chunk);
			}
			return coalMesh = meshParts.Build("Torch coals");
		}

		private static Material WoodMaterial()
		{
			if (wood == null)
			{
				wood = global::RecoveryArt.LoadMaterial("NeedleInAHaystack/Materials/PropTexturePass/Wood_Market_Dark_Wood_Textured");
			}
			if (wood == null)
			{
				wood = Plain("Torch wood (fallback)", FallbackWood);
			}
			return wood;
		}

		private static Material IronMaterial()
		{
			if (iron == null)
			{
				iron = global::RecoveryArt.LoadMaterial("NeedleInAHaystack/Materials/PropTexturePass/Wheelbarrow_Wheelbarrow_Charcoal_Textured");
			}
			if (iron == null)
			{
				iron = Plain("Torch iron (fallback)", FallbackIron);
			}
			return iron;
		}

		private static Material CoalMaterial()
		{
			if (coals != null)
			{
				return coals;
			}
			Material material = global::RecoveryArt.LoadMaterial("MachineRemakes/Materials/MachineLampLit");
			coals = ((material != null) ? new Material(material) : new Material(Shader.Find("Universal Render Pipeline/Lit")));
			coals.name = "Torch coals (runtime)";
			coals.hideFlags = HideFlags.DontSave;
			coals.SetColor("_BaseColor", CoalColor);
			coals.EnableKeyword("_EMISSION");
			coals.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
			coals.SetColor("_EmissionColor", CoalGlow.linear * 2.4f);
			return coals;
		}

		private static Material Plain(string name, Color color)
		{
			Material material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
			material.name = name;
			material.hideFlags = HideFlags.DontSave;
			material.SetColor("_BaseColor", color);
			material.SetFloat("_Smoothness", 0.08f);
			return material;
		}
	}
}
