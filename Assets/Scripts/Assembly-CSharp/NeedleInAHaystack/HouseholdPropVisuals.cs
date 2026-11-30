using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class HouseholdPropVisuals : MonoBehaviour
	{
		private sealed class MeshBuilder
		{
			private readonly List<Vector3> vertices = new List<Vector3>();

			private readonly List<Vector3> normals = new List<Vector3>();

			private readonly List<Vector2> uvs = new List<Vector2>();

			private readonly List<int>[] triangles = new List<int>[3]
			{
				new List<int>(),
				new List<int>(),
				new List<int>()
			};

			public void Box(Vector3 center, Vector3 size, int materialSlot)
			{
				Vector3 vector = Vector3.Min(Vector3.one * 0.49f, size * 0.5f);
				Vector3 vector2 = Vector3.Max(Vector3.one * -0.49f, center - vector);
				Vector3 vector3 = Vector3.Min(Vector3.one * 0.49f, center + vector);
				AddFace(new Vector3(vector2.x, vector2.y, vector2.z), new Vector3(vector2.x, vector3.y, vector2.z), new Vector3(vector3.x, vector3.y, vector2.z), new Vector3(vector3.x, vector2.y, vector2.z), Vector3.back, materialSlot);
				AddFace(new Vector3(vector3.x, vector2.y, vector3.z), new Vector3(vector3.x, vector3.y, vector3.z), new Vector3(vector2.x, vector3.y, vector3.z), new Vector3(vector2.x, vector2.y, vector3.z), Vector3.forward, materialSlot);
				AddFace(new Vector3(vector2.x, vector2.y, vector3.z), new Vector3(vector2.x, vector3.y, vector3.z), new Vector3(vector2.x, vector3.y, vector2.z), new Vector3(vector2.x, vector2.y, vector2.z), Vector3.left, materialSlot);
				AddFace(new Vector3(vector3.x, vector2.y, vector2.z), new Vector3(vector3.x, vector3.y, vector2.z), new Vector3(vector3.x, vector3.y, vector3.z), new Vector3(vector3.x, vector2.y, vector3.z), Vector3.right, materialSlot);
				AddFace(new Vector3(vector2.x, vector3.y, vector2.z), new Vector3(vector2.x, vector3.y, vector3.z), new Vector3(vector3.x, vector3.y, vector3.z), new Vector3(vector3.x, vector3.y, vector2.z), Vector3.up, materialSlot);
				AddFace(new Vector3(vector2.x, vector2.y, vector3.z), new Vector3(vector2.x, vector2.y, vector2.z), new Vector3(vector3.x, vector2.y, vector2.z), new Vector3(vector3.x, vector2.y, vector3.z), Vector3.down, materialSlot);
			}

			private void AddFace(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, int materialSlot)
			{
				int count = vertices.Count;
				vertices.Add(a);
				vertices.Add(b);
				vertices.Add(c);
				vertices.Add(d);
				normals.Add(normal);
				normals.Add(normal);
				normals.Add(normal);
				normals.Add(normal);
				uvs.Add(new Vector2(0f, 0f));
				uvs.Add(new Vector2(0f, 1f));
				uvs.Add(new Vector2(1f, 1f));
				uvs.Add(new Vector2(1f, 0f));
				List<int> obj = triangles[Mathf.Clamp(materialSlot, 0, triangles.Length - 1)];
				obj.Add(count);
				obj.Add(count + 1);
				obj.Add(count + 2);
				obj.Add(count);
				obj.Add(count + 2);
				obj.Add(count + 3);
			}

			public Mesh CreateMesh(string meshName)
			{
				if (vertices.Count == 0)
				{
					return null;
				}
				Mesh mesh = new Mesh
				{
					name = meshName
				};
				mesh.SetVertices(vertices);
				mesh.SetNormals(normals);
				mesh.SetUVs(0, uvs);
				mesh.subMeshCount = triangles.Length;
				for (int i = 0; i < triangles.Length; i++)
				{
					mesh.SetTriangles(triangles[i], i, calculateBounds: false);
				}
				mesh.RecalculateBounds();
				mesh.UploadMeshData(markNoLongerReadable: false);
				return mesh;
			}
		}

		private const string VisualRootName = "Household Prop Visuals";

		[SerializeField]
		private HouseholdPropKind kind;

		[SerializeField]
		private Material primaryMaterial;

		[SerializeField]
		private Material accentMaterial;

		[SerializeField]
		private Material darkMaterial;

		private Mesh runtimeMesh;

		private Renderer sourceRenderer;

		private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

		private static readonly int LegacyColorId = Shader.PropertyToID("_Color");

		public HouseholdPropKind ResolvedKind { get; private set; }

		private void Awake()
		{
			if (runtimeMesh == null)
			{
				RebuildVisuals();
			}
		}

		private void OnDestroy()
		{
			if (sourceRenderer != null)
			{
				sourceRenderer.forceRenderingOff = false;
			}
			DestroyRuntimeMesh();
		}

		public static HouseholdPropVisuals EnsureInstalled(GrabbableBody body)
		{
			if (body == null)
			{
				return null;
			}
			HouseholdPropVisuals householdPropVisuals = body.GetComponent<HouseholdPropVisuals>();
			if (householdPropVisuals == null)
			{
				householdPropVisuals = body.gameObject.AddComponent<HouseholdPropVisuals>();
			}
			if (householdPropVisuals.runtimeMesh == null)
			{
				householdPropVisuals.RebuildVisuals();
			}
			return householdPropVisuals;
		}

		public void Configure(HouseholdPropKind configuredKind, Material primary, Material accent, Material dark)
		{
			kind = configuredKind;
			primaryMaterial = primary;
			accentMaterial = accent;
			darkMaterial = dark;
			if (Application.isPlaying)
			{
				RebuildVisuals();
			}
		}

		public void RebuildVisuals()
		{
			BoxCollider component = GetComponent<BoxCollider>();
			sourceRenderer = GetComponent<Renderer>();
			if (component == null || sourceRenderer == null)
			{
				return;
			}
			sourceRenderer.forceRenderingOff = false;
			Material material = ((primaryMaterial != null) ? primaryMaterial : sourceRenderer.sharedMaterial);
			if (material == null)
			{
				return;
			}
			Material material2 = ((accentMaterial != null) ? accentMaterial : material);
			Material material3 = ((darkMaterial != null) ? darkMaterial : material2);
			HouseholdPropKind householdPropKind = ((kind == HouseholdPropKind.Auto) ? ResolveAutomaticKind(base.gameObject.name, GetWorldColliderSize(component)) : kind);
			Transform transform = FindOrCreateVisualRoot();
			ClearVisualRoot(transform);
			DestroyRuntimeMesh();
			MeshBuilder meshBuilder = new MeshBuilder();
			BuildArchetype(meshBuilder, householdPropKind);
			Mesh mesh = meshBuilder.CreateMesh($"{householdPropKind} Household Prop Mesh");
			if (mesh == null || mesh.vertexCount <= 24)
			{
				if (mesh != null)
				{
					DestroyRuntimeObject(mesh);
				}
				return;
			}
			GameObject obj = new GameObject($"{householdPropKind} Household Prop Visuals");
			obj.transform.SetParent(transform, worldPositionStays: false);
			obj.layer = base.gameObject.layer;
			MeshFilter meshFilter = obj.AddComponent<MeshFilter>();
			MeshRenderer meshRenderer = obj.AddComponent<MeshRenderer>();
			meshFilter.sharedMesh = mesh;
			meshRenderer.sharedMaterials = new Material[3] { material, material2, material3 };
			ApplyMaterialContrast(meshRenderer, material, material2, material3);
			meshRenderer.shadowCastingMode = ShadowCastingMode.On;
			meshRenderer.receiveShadows = true;
			runtimeMesh = mesh;
			ResolvedKind = householdPropKind;
			sourceRenderer.forceRenderingOff = true;
		}

		public static HouseholdPropKind ResolveAutomaticKind(string objectName, Vector3 dimensions)
		{
			string text = (objectName ?? string.Empty).ToLowerInvariant();
			if (text.Contains("mattress"))
			{
				return HouseholdPropKind.Mattress;
			}
			if (text.Contains("tutorial carry") || text.Contains("laundry"))
			{
				return HouseholdPropKind.LaundryBasket;
			}
			if (text.Contains("repair module") || text.Contains("tower module"))
			{
				return HouseholdPropKind.Toolbox;
			}
			if (Approximately(dimensions, new Vector3(3.8f, 1f, 1.35f)))
			{
				return HouseholdPropKind.TelevisionConsole;
			}
			if (Approximately(dimensions, new Vector3(2f, 2f, 2f)))
			{
				return HouseholdPropKind.MovingCarton;
			}
			if (Approximately(dimensions, new Vector3(2.8f, 1.4f, 1.5f)))
			{
				return HouseholdPropKind.StorageTrunk;
			}
			if (Approximately(dimensions, new Vector3(4.4f, 0.75f, 1.2f)))
			{
				return HouseholdPropKind.UnderBedStorageTote;
			}
			if (Approximately(dimensions, new Vector3(1.45f, 2.8f, 1.45f)))
			{
				return HouseholdPropKind.Refrigerator;
			}
			if (Approximately(dimensions, new Vector3(3.2f, 1.15f, 2.1f)))
			{
				return HouseholdPropKind.Sofa;
			}
			if (Approximately(dimensions, new Vector3(2.2f, 2.4f, 1.25f)))
			{
				return HouseholdPropKind.Bookcase;
			}
			if (text.Contains("locker") || text.Contains("cabinet") || text.Contains("refrigerator"))
			{
				return HouseholdPropKind.Refrigerator;
			}
			if (text.Contains("bookcase") || text.Contains("shelf"))
			{
				return HouseholdPropKind.Bookcase;
			}
			if (text.Contains("sofa") || text.Contains("couch"))
			{
				return HouseholdPropKind.Sofa;
			}
			if (text.Contains("case") || text.Contains("chest"))
			{
				return HouseholdPropKind.StorageTrunk;
			}
			if (text.Contains("crate") || text.Contains("carton") || text.Contains("box"))
			{
				if (!(dimensions.y > Mathf.Max(dimensions.x, dimensions.z) * 1.15f))
				{
					return HouseholdPropKind.MovingCarton;
				}
				return HouseholdPropKind.Refrigerator;
			}
			float num = Mathf.Max(dimensions.x, dimensions.z);
			float num2 = Mathf.Max(0.01f, Mathf.Min(dimensions.x, dimensions.z));
			if (dimensions.y > num * 1.25f)
			{
				if (!(dimensions.x / num2 > 1.45f))
				{
					return HouseholdPropKind.Refrigerator;
				}
				return HouseholdPropKind.Bookcase;
			}
			if (dimensions.y < num * 0.28f)
			{
				return HouseholdPropKind.UnderBedStorageTote;
			}
			if (num > dimensions.y * 2.3f)
			{
				return HouseholdPropKind.TelevisionConsole;
			}
			if (dimensions.x > dimensions.y * 1.65f && dimensions.z > dimensions.y * 1.15f)
			{
				return HouseholdPropKind.Sofa;
			}
			if (num > dimensions.y * 1.45f)
			{
				return HouseholdPropKind.StorageTrunk;
			}
			return HouseholdPropKind.MovingCarton;
		}

		private static bool Approximately(Vector3 actual, Vector3 expected)
		{
			if (Mathf.Abs(actual.x - expected.x) <= 0.025f && Mathf.Abs(actual.y - expected.y) <= 0.025f)
			{
				return Mathf.Abs(actual.z - expected.z) <= 0.025f;
			}
			return false;
		}

		private static void ApplyMaterialContrast(Renderer renderer, Material primary, Material accent, Material dark)
		{
			Color color = ReadMaterialColor(primary);
			Color color2 = ((accent == primary) ? Color.Lerp(color, Color.white, 0.28f) : ReadMaterialColor(accent));
			Color color3 = ((dark == primary || dark == accent) ? Color.Lerp(color, Color.black, 0.42f) : ReadMaterialColor(dark));
			color2.a = color.a;
			color3.a = color.a;
			SetSlotColor(renderer, 0, color);
			SetSlotColor(renderer, 1, color2);
			SetSlotColor(renderer, 2, color3);
		}

		private static Color ReadMaterialColor(Material material)
		{
			if (material != null && material.HasProperty(BaseColorId))
			{
				return material.GetColor(BaseColorId);
			}
			if (material != null && material.HasProperty(LegacyColorId))
			{
				return material.GetColor(LegacyColorId);
			}
			return Color.white;
		}

		private static void SetSlotColor(Renderer renderer, int slot, Color color)
		{
			MaterialPropertyBlock materialPropertyBlock = new MaterialPropertyBlock();
			materialPropertyBlock.SetColor(BaseColorId, color);
			materialPropertyBlock.SetColor(LegacyColorId, color);
			renderer.SetPropertyBlock(materialPropertyBlock, slot);
		}

		private static Vector3 GetWorldColliderSize(BoxCollider box)
		{
			Vector3 lossyScale = box.transform.lossyScale;
			return Vector3.Scale(box.size, new Vector3(Mathf.Abs(lossyScale.x), Mathf.Abs(lossyScale.y), Mathf.Abs(lossyScale.z)));
		}

		private Transform FindOrCreateVisualRoot()
		{
			Transform transform = base.transform.Find("Household Prop Visuals");
			if (transform != null)
			{
				return transform;
			}
			GameObject obj = new GameObject("Household Prop Visuals");
			obj.transform.SetParent(base.transform, worldPositionStays: false);
			obj.layer = base.gameObject.layer;
			return obj.transform;
		}

		private static void ClearVisualRoot(Transform root)
		{
			for (int num = root.childCount - 1; num >= 0; num--)
			{
				GameObject obj = root.GetChild(num).gameObject;
				obj.SetActive(value: false);
				DestroyRuntimeObject(obj);
			}
		}

		private void DestroyRuntimeMesh()
		{
			if (!(runtimeMesh == null))
			{
				DestroyRuntimeObject(runtimeMesh);
				runtimeMesh = null;
			}
		}

		private static void DestroyRuntimeObject(Object target)
		{
			if (!(target == null))
			{
				if (Application.isPlaying)
				{
					Object.Destroy(target);
				}
				else
				{
					Object.DestroyImmediate(target);
				}
			}
		}

		private static void BuildArchetype(MeshBuilder mesh, HouseholdPropKind archetype)
		{
			switch (archetype)
			{
			case HouseholdPropKind.TelevisionConsole:
				mesh.Box(new Vector3(0f, 0f, 0f), new Vector3(0.92f, 0.84f, 0.82f), 0);
				mesh.Box(new Vector3(0f, 0.445f, 0f), new Vector3(0.98f, 0.09f, 0.88f), 1);
				mesh.Box(new Vector3(-0.34f, -0.4f, -0.28f), new Vector3(0.1f, 0.2f, 0.1f), 2);
				mesh.Box(new Vector3(0.34f, -0.4f, -0.28f), new Vector3(0.1f, 0.2f, 0.1f), 2);
				mesh.Box(new Vector3(-0.23f, 0.02f, -0.43f), new Vector3(0.03f, 0.42f, 0.03f), 2);
				mesh.Box(new Vector3(0.23f, 0.02f, -0.43f), new Vector3(0.03f, 0.42f, 0.03f), 2);
				break;
			case HouseholdPropKind.MovingCarton:
				mesh.Box(Vector3.zero, new Vector3(0.94f, 0.94f, 0.94f), 0);
				mesh.Box(new Vector3(0f, 0.475f, 0f), new Vector3(0.14f, 0.025f, 0.9f), 1);
				mesh.Box(new Vector3(0f, 0.05f, -0.475f), new Vector3(0.14f, 0.78f, 0.025f), 1);
				mesh.Box(new Vector3(-0.27f, 0.05f, -0.48f), new Vector3(0.22f, 0.13f, 0.02f), 2);
				break;
			case HouseholdPropKind.StorageTrunk:
				mesh.Box(new Vector3(0f, -0.1f, 0f), new Vector3(0.94f, 0.7f, 0.88f), 0);
				mesh.Box(new Vector3(0f, 0.35f, 0f), new Vector3(0.98f, 0.18f, 0.92f), 1);
				mesh.Box(new Vector3(0f, 0.13f, -0.455f), new Vector3(0.13f, 0.25f, 0.04f), 2);
				mesh.Box(new Vector3(-0.42f, 0f, 0f), new Vector3(0.05f, 0.78f, 0.92f), 2);
				mesh.Box(new Vector3(0.42f, 0f, 0f), new Vector3(0.05f, 0.78f, 0.92f), 2);
				break;
			case HouseholdPropKind.UnderBedStorageTote:
				mesh.Box(new Vector3(0f, -0.04f, 0f), new Vector3(0.96f, 0.88f, 0.9f), 0);
				mesh.Box(new Vector3(0f, 0.445f, 0f), new Vector3(0.99f, 0.09f, 0.94f), 1);
				mesh.Box(new Vector3(-0.38f, 0.02f, -0.47f), new Vector3(0.18f, 0.1f, 0.03f), 2);
				mesh.Box(new Vector3(0.38f, 0.02f, -0.47f), new Vector3(0.18f, 0.1f, 0.03f), 2);
				break;
			case HouseholdPropKind.Refrigerator:
				mesh.Box(Vector3.zero, new Vector3(0.9f, 0.96f, 0.88f), 0);
				mesh.Box(new Vector3(0f, 0.17f, -0.455f), new Vector3(0.84f, 0.025f, 0.03f), 2);
				mesh.Box(new Vector3(0.33f, 0.28f, -0.47f), new Vector3(0.04f, 0.27f, 0.04f), 1);
				mesh.Box(new Vector3(0.33f, -0.18f, -0.47f), new Vector3(0.04f, 0.36f, 0.04f), 1);
				mesh.Box(new Vector3(0f, -0.46f, 0f), new Vector3(0.76f, 0.05f, 0.74f), 2);
				break;
			case HouseholdPropKind.Sofa:
				mesh.Box(new Vector3(0f, -0.115f, 0f), new Vector3(0.94f, 0.75f, 0.88f), 2);
				mesh.Box(new Vector3(0f, 0.15f, 0.35f), new Vector3(0.9f, 0.66f, 0.18f), 0);
				mesh.Box(new Vector3(-0.42f, 0.12f, -0.04f), new Vector3(0.15f, 0.72f, 0.78f), 0);
				mesh.Box(new Vector3(0.42f, 0.12f, -0.04f), new Vector3(0.15f, 0.72f, 0.78f), 0);
				mesh.Box(new Vector3(-0.2f, 0.375f, -0.14f), new Vector3(0.37f, 0.21f, 0.56f), 1);
				mesh.Box(new Vector3(0.2f, 0.375f, -0.14f), new Vector3(0.37f, 0.21f, 0.56f), 1);
				break;
			case HouseholdPropKind.Bookcase:
				mesh.Box(new Vector3(-0.43f, 0f, 0f), new Vector3(0.1f, 0.96f, 0.88f), 0);
				mesh.Box(new Vector3(0.43f, 0f, 0f), new Vector3(0.1f, 0.96f, 0.88f), 0);
				mesh.Box(new Vector3(0f, -0.45f, 0f), new Vector3(0.86f, 0.08f, 0.88f), 2);
				mesh.Box(new Vector3(0f, 0.45f, 0f), new Vector3(0.86f, 0.08f, 0.88f), 2);
				mesh.Box(new Vector3(0f, -0.15f, 0f), new Vector3(0.86f, 0.06f, 0.88f), 1);
				mesh.Box(new Vector3(0f, 0.15f, 0f), new Vector3(0.86f, 0.06f, 0.88f), 1);
				mesh.Box(new Vector3(0f, 0f, 0.43f), new Vector3(0.84f, 0.88f, 0.04f), 2);
				break;
			case HouseholdPropKind.LaundryBasket:
				mesh.Box(new Vector3(0f, -0.42f, 0f), new Vector3(0.82f, 0.08f, 0.72f), 2);
				mesh.Box(new Vector3(-0.43f, 0f, 0f), new Vector3(0.08f, 0.88f, 0.76f), 0);
				mesh.Box(new Vector3(0.43f, 0f, 0f), new Vector3(0.08f, 0.88f, 0.76f), 0);
				mesh.Box(new Vector3(0f, 0f, -0.39f), new Vector3(0.8f, 0.88f, 0.07f), 0);
				mesh.Box(new Vector3(0f, 0f, 0.39f), new Vector3(0.8f, 0.88f, 0.07f), 0);
				mesh.Box(new Vector3(0f, 0.43f, 0f), new Vector3(0.96f, 0.08f, 0.86f), 1);
				mesh.Box(new Vector3(0f, 0.22f, -0.43f), new Vector3(0.28f, 0.1f, 0.04f), 2);
				break;
			case HouseholdPropKind.Mattress:
			{
				mesh.Box(Vector3.zero, new Vector3(0.96f, 0.78f, 0.92f), 0);
				for (int i = -2; i <= 2; i++)
				{
					mesh.Box(new Vector3((float)i * 0.18f, 0.405f, 0f), new Vector3(0.025f, 0.025f, 0.84f), 1);
				}
				for (int j = -1; j <= 1; j++)
				{
					mesh.Box(new Vector3(0f, 0.42f, (float)j * 0.25f), new Vector3(0.84f, 0.025f, 0.025f), 1);
				}
				for (int k = -1; k <= 1; k++)
				{
					for (int l = -1; l <= 1; l++)
					{
						mesh.Box(new Vector3((float)k * 0.25f, 0.44f, (float)l * 0.25f), new Vector3(0.05f, 0.035f, 0.05f), 2);
					}
				}
				break;
			}
			case HouseholdPropKind.Toolbox:
				mesh.Box(new Vector3(0f, -0.12f, 0f), new Vector3(0.94f, 0.64f, 0.88f), 0);
				mesh.Box(new Vector3(0f, 0.25f, 0f), new Vector3(0.98f, 0.16f, 0.92f), 1);
				mesh.Box(new Vector3(-0.2f, 0.39f, 0f), new Vector3(0.07f, 0.2f, 0.08f), 2);
				mesh.Box(new Vector3(0.2f, 0.39f, 0f), new Vector3(0.07f, 0.2f, 0.08f), 2);
				mesh.Box(new Vector3(0f, 0.47f, 0f), new Vector3(0.46f, 0.06f, 0.08f), 2);
				mesh.Box(new Vector3(0f, 0.08f, -0.46f), new Vector3(0.12f, 0.18f, 0.04f), 2);
				break;
			default:
				mesh.Box(Vector3.zero, new Vector3(0.94f, 0.94f, 0.94f), 0);
				mesh.Box(new Vector3(0f, 0.46f, 0f), new Vector3(0.72f, 0.04f, 0.72f), 1);
				break;
			}
		}
	}
}
