using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	public static class HayBucketVisualResources
	{
		public const string ImportedBucketResourcePath = "NeedleInAHaystack/Models/hay_bucket";

		public const string BucketMaterialResourcePath = "NeedleInAHaystack/Materials/HayBucketWarmBrown";

		private static Mesh openBucket;

		private static Material bucketMaterial;

		private static GameObject importedBucket;

		public static Mesh OpenBucket
		{
			get
			{
				if (!(openBucket != null))
				{
					return openBucket = CreateOpenBucket();
				}
				return openBucket;
			}
		}

		public static Material BucketMaterial
		{
			get
			{
				if (!(bucketMaterial != null))
				{
					return bucketMaterial = CreateBucketMaterial();
				}
				return bucketMaterial;
			}
		}

		public static GameObject InstantiateVisual(Transform parent = null)
		{
			GameObject gameObject = new GameObject("Open Bucket Visual");
			if (parent != null)
			{
				gameObject.transform.SetParent(parent, worldPositionStays: false);
			}
			Transform transform = HayBucketDepositDip.ResolvePivot(gameObject.transform);
			if ((object)importedBucket == null)
			{
				importedBucket = global::RecoveryArt.LoadModel("NeedleInAHaystack/Models/hay_bucket");
			}
			if (importedBucket != null)
			{
				GameObject gameObject2 = UnityEngine.Object.Instantiate(importedBucket, transform);
				gameObject2.name = "Supplied Bucket Model";
				Collider[] componentsInChildren = gameObject2.GetComponentsInChildren<Collider>(includeInactive: true);
				for (int i = 0; i < componentsInChildren.Length; i++)
				{
					componentsInChildren[i].enabled = false;
				}
				Rigidbody[] componentsInChildren2 = gameObject2.GetComponentsInChildren<Rigidbody>(includeInactive: true);
				foreach (Rigidbody obj in componentsInChildren2)
				{
					obj.isKinematic = true;
					obj.detectCollisions = false;
				}
				Animator[] componentsInChildren3 = gameObject2.GetComponentsInChildren<Animator>(includeInactive: true);
				for (int i = 0; i < componentsInChildren3.Length; i++)
				{
					componentsInChildren3[i].enabled = false;
				}
				if (TryFitImportedModel(transform, gameObject2))
				{
					ApplyCanonicalBucketMaterial(gameObject2);
					return gameObject;
				}
				UnityEngine.Object.Destroy(gameObject2);
			}
			transform.gameObject.AddComponent<MeshFilter>().sharedMesh = OpenBucket;
			MeshRenderer meshRenderer = transform.gameObject.AddComponent<MeshRenderer>();
			meshRenderer.sharedMaterial = BucketMaterial;
			meshRenderer.shadowCastingMode = ShadowCastingMode.On;
			meshRenderer.receiveShadows = true;
			return gameObject;
		}

		private static void ApplyCanonicalBucketMaterial(GameObject model)
		{
			Material material = BucketMaterial;
			Renderer[] componentsInChildren = model.GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer in componentsInChildren)
			{
				Material[] array = new Material[Mathf.Max(1, renderer.sharedMaterials.Length)];
				for (int j = 0; j < array.Length; j++)
				{
					array[j] = material;
				}
				renderer.sharedMaterials = array;
				renderer.shadowCastingMode = ShadowCastingMode.On;
				renderer.receiveShadows = true;
			}
		}

		private static bool TryFitImportedModel(Transform reference, GameObject model)
		{
			Renderer[] componentsInChildren = model.GetComponentsInChildren<Renderer>(includeInactive: true);
			if (componentsInChildren.Length == 0)
			{
				return false;
			}
			Bounds bounds = CalculateLocalRendererBounds(reference, componentsInChildren);
			Vector3 vector = new Vector3(0.84f, 0.68f, 0.84f);
			float num = Mathf.Min(vector.x / Mathf.Max(0.001f, bounds.size.x), Mathf.Min(vector.y / Mathf.Max(0.001f, bounds.size.y), vector.z / Mathf.Max(0.001f, bounds.size.z)));
			model.transform.localScale *= num;
			bounds = CalculateLocalRendererBounds(reference, componentsInChildren);
			model.transform.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
			Renderer[] array = componentsInChildren;
			foreach (Renderer obj in array)
			{
				obj.shadowCastingMode = ShadowCastingMode.On;
				obj.receiveShadows = true;
			}
			return true;
		}

		private static Bounds CalculateLocalRendererBounds(Transform reference, Renderer[] renderers)
		{
			bool flag = false;
			Bounds result = default;
			foreach (Renderer renderer in renderers)
			{
				if (renderer == null)
				{
					continue;
				}
				Bounds bounds = renderer.bounds;
				Vector3 min = bounds.min;
				Vector3 max = bounds.max;
				for (int j = 0; j < 8; j++)
				{
					Vector3 vector = new Vector3(((j & 1) == 0) ? min.x : max.x, ((j & 2) == 0) ? min.y : max.y, ((j & 4) == 0) ? min.z : max.z);
					vector = reference.InverseTransformPoint(vector);
					if (!flag)
					{
						result = new Bounds(vector, Vector3.zero);
						flag = true;
					}
					else
					{
						result.Encapsulate(vector);
					}
				}
			}
			return result;
		}

		private static Mesh CreateOpenBucket()
		{
			float num = 0.36499998f;
			float num2 = 0.305f;
			Vector3[] array = new Vector3[66];
			int[] array2 = new int[480];
			for (int i = 0; i < 16; i++)
			{
				float f = (float)i / 16f * MathF.PI * 2f;
				Vector3 vector = new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f));
				array[i] = vector * 0.36f;
				array[16 + i] = vector * 0.42f + Vector3.up * 0.68f;
				array[32 + i] = vector * num + Vector3.up * 0.68f;
				array[48 + i] = vector * num2 + Vector3.up * 0.055f;
			}
			int num3 = 64;
			array[num3] = Vector3.up * 0.055f;
			int num4 = num3 + 1;
			array[num4] = Vector3.zero;
			int cursor = 0;
			for (int j = 0; j < 16; j++)
			{
				int num5 = (j + 1) % 16;
				int num6 = j;
				int num7 = num5;
				int num8 = 16 + j;
				int num9 = 16 + num5;
				int num10 = 32 + j;
				int num11 = 32 + num5;
				int num12 = 48 + j;
				int num13 = 48 + num5;
				AddQuad(array2, ref cursor, num6, num8, num9, num7);
				AddQuad(array2, ref cursor, num8, num10, num11, num9);
				AddQuad(array2, ref cursor, num10, num12, num13, num11);
				AddQuad(array2, ref cursor, num7, num13, num12, num6);
				array2[cursor++] = num3;
				array2[cursor++] = num13;
				array2[cursor++] = num12;
				array2[cursor++] = num4;
				array2[cursor++] = num6;
				array2[cursor++] = num7;
			}
			Mesh mesh = new Mesh();
			mesh.name = "Runtime Open Low Poly Hay Bucket";
			mesh.vertices = array;
			mesh.triangles = array2;
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			return mesh;
		}

		private static void AddQuad(int[] triangles, ref int cursor, int bottomLeft, int topLeft, int topRight, int bottomRight)
		{
			triangles[cursor++] = bottomLeft;
			triangles[cursor++] = topLeft;
			triangles[cursor++] = topRight;
			triangles[cursor++] = bottomLeft;
			triangles[cursor++] = topRight;
			triangles[cursor++] = bottomRight;
		}

		private static Material CreateBucketMaterial()
		{
			Material material = global::RecoveryArt.LoadMaterial("NeedleInAHaystack/Materials/HayBucketWarmBrown");
			if (material != null)
			{
				return material;
			}
			Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
			Color color = new Color(0.4f, 0.21f, 0.075f, 1f);
			Material material2 = new Material(shader)
			{
				name = "Runtime Low Poly Hay Bucket",
				color = color,
				hideFlags = HideFlags.HideAndDontSave
			};
			if (material2.HasProperty("_BaseColor"))
			{
				material2.SetColor("_BaseColor", color);
			}
			if (material2.HasProperty("_Smoothness"))
			{
				material2.SetFloat("_Smoothness", 0.08f);
			}
			if (material2.HasProperty("_Metallic"))
			{
				material2.SetFloat("_Metallic", 0f);
			}
			return material2;
		}
	}
}
