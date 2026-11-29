using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class DuckPileAssets : ScriptableObject
	{
		public const float PickupModelLength = 0.64f;

		public Mesh closeMesh;

		public Mesh mediumMesh;

		public Mesh farMesh;

		public Texture2D texture;

		public Texture2D featureTexture;

		public string sourceHash;

		private static DuckPileAssets cached;

		private static Material material;

		private static Mesh pickMesh;

		private static Vector3[] pickVertices;

		private static int[] pickTriangles;

		public static Material Material
		{
			get
			{
				DuckPileAssets duckPileAssets = Load();
				if (material != null)
				{
					if (duckPileAssets != null && material.GetTexture("_BaseMap") != duckPileAssets.texture)
					{
						material.SetTexture("_BaseMap", duckPileAssets.texture);
					}
					if (duckPileAssets != null && material.GetTexture("_FeatureMap") != duckPileAssets.featureTexture)
					{
						material.SetTexture("_FeatureMap", duckPileAssets.featureTexture);
					}
					return material;
				}
				Shader shader = Resources.Load<Shader>("DuckPile");
				if (duckPileAssets == null || shader == null)
				{
					return null;
				}
				material = new Material(shader)
				{
					name = "Rubber duck",
					hideFlags = HideFlags.HideAndDontSave
				};
				material.SetTexture("_BaseMap", duckPileAssets.texture);
				material.SetTexture("_FeatureMap", duckPileAssets.featureTexture);
				return material;
			}
		}

		public static bool Raycast(Ray ray, HayStrandPose pose, float maximumDistance, out float distance)
		{
			distance = float.PositiveInfinity;
			DuckPileAssets duckPileAssets = Load();
			if (duckPileAssets == null || duckPileAssets.closeMesh == null)
			{
				return false;
			}
			Quaternion quaternion = Quaternion.Inverse(pose.Rotation);
			Ray ray2 = new Ray(quaternion * (ray.origin - pose.Root) / pose.Length, quaternion * ray.direction);
			if (!duckPileAssets.closeMesh.bounds.IntersectRay(ray2, out var distance2) || distance2 * pose.Length > maximumDistance)
			{
				return false;
			}
			if (pickMesh != duckPileAssets.closeMesh)
			{
				pickMesh = duckPileAssets.closeMesh;
				pickVertices = pickMesh.vertices;
				pickTriangles = pickMesh.triangles;
			}
			for (int i = 0; i < pickTriangles.Length; i += 3)
			{
				Vector3 vector = pickVertices[pickTriangles[i]];
				Vector3 vector2 = pickVertices[pickTriangles[i + 1]] - vector;
				Vector3 vector3 = pickVertices[pickTriangles[i + 2]] - vector;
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

		public static DuckPileAssets Load()
		{
			if (!(cached != null))
			{
				return cached = Resources.Load<DuckPileAssets>("DuckPile/DuckPileAssets");
			}
			return cached;
		}

		public static GameObject CreatePickupVisual(bool goose)
		{
			GameObject gameObject = CreateVisual(goose);
			if (gameObject == null)
			{
				return null;
			}
			GameObject gameObject2 = new GameObject(goose ? "White Goose Canonical Pivot" : "Rubber Duck Canonical Pivot");
			gameObject.transform.SetParent(gameObject2.transform, worldPositionStays: false);
			gameObject.transform.localScale = Vector3.one * 0.64f;
			gameObject.transform.localPosition = Vector3.back * 0.64f * 0.5f;
			return gameObject2;
		}

		public static GameObject CreateVisual(bool goose)
		{
			DuckPileAssets duckPileAssets = Load();
			if (duckPileAssets == null || Material == null)
			{
				return null;
			}
			GameObject gameObject = new GameObject(goose ? "White Goose" : "Yellow Duck", typeof(MeshFilter), typeof(MeshRenderer));
			gameObject.GetComponent<MeshFilter>().sharedMesh = duckPileAssets.closeMesh;
			MeshRenderer component = gameObject.GetComponent<MeshRenderer>();
			component.sharedMaterial = Material;
			component.shadowCastingMode = ShadowCastingMode.On;
			MaterialPropertyBlock materialPropertyBlock = new MaterialPropertyBlock();
			materialPropertyBlock.SetFloat("_Goose", goose ? 1 : 0);
			component.SetPropertyBlock(materialPropertyBlock);
			return gameObject;
		}
	}
}
