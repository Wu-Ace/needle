using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class NeedleDisplayCabinet : MonoBehaviour
	{
		private sealed class Compartment
		{
			public Vector3 NeedleCenter;

			public Vector2 NeedleArea;

			public GameObject Needle;

			public GameObject Outline;

			public TMP_Text Label;

			public int Shown = -1;
		}

		private sealed class CabinetMeshBuilder
		{
			private readonly List<Vector3> vertices = new List<Vector3>();

			private readonly List<Vector3> normals = new List<Vector3>();

			private readonly List<Vector2> uvs = new List<Vector2>();

			private readonly List<int>[] triangles = new List<int>[4]
			{
				new List<int>(),
				new List<int>(),
				new List<int>(),
				new List<int>()
			};

			public void Box(int submesh, Vector3 min, Vector3 max)
			{
				Face(submesh, Vector3.right, new Vector3(max.x, min.y, min.z), new Vector3(max.x, max.y, min.z), new Vector3(max.x, max.y, max.z), new Vector3(max.x, min.y, max.z));
				Face(submesh, Vector3.left, new Vector3(min.x, min.y, min.z), new Vector3(min.x, max.y, min.z), new Vector3(min.x, max.y, max.z), new Vector3(min.x, min.y, max.z));
				Face(submesh, Vector3.up, new Vector3(min.x, max.y, min.z), new Vector3(min.x, max.y, max.z), new Vector3(max.x, max.y, max.z), new Vector3(max.x, max.y, min.z));
				Face(submesh, Vector3.down, new Vector3(min.x, min.y, min.z), new Vector3(min.x, min.y, max.z), new Vector3(max.x, min.y, max.z), new Vector3(max.x, min.y, min.z));
				Face(submesh, Vector3.forward, new Vector3(min.x, min.y, max.z), new Vector3(max.x, min.y, max.z), new Vector3(max.x, max.y, max.z), new Vector3(min.x, max.y, max.z));
				Face(submesh, Vector3.back, new Vector3(min.x, min.y, min.z), new Vector3(max.x, min.y, min.z), new Vector3(max.x, max.y, min.z), new Vector3(min.x, max.y, min.z));
			}

			private void Face(int submesh, Vector3 normal, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
			{
				int count = vertices.Count;
				vertices.Add(a);
				vertices.Add(b);
				vertices.Add(c);
				vertices.Add(d);
				for (int i = 0; i < 4; i++)
				{
					normals.Add(normal);
					Vector3 vector = vertices[count + i];
					uvs.Add((normal.x != 0f) ? new Vector2(vector.z, vector.y) : ((normal.y != 0f) ? new Vector2(vector.x, vector.z) : new Vector2(vector.x, vector.y)));
				}
				bool num = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) > 0f;
				List<int> list = triangles[submesh];
				if (num)
				{
					list.AddRange(new int[6]
					{
						count,
						count + 1,
						count + 2,
						count,
						count + 2,
						count + 3
					});
				}
				else
				{
					list.AddRange(new int[6]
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

			public Mesh Create(string name)
			{
				Mesh mesh = new Mesh
				{
					name = name,
					hideFlags = HideFlags.DontSave
				};
				if (vertices.Count > 65535)
				{
					mesh.indexFormat = IndexFormat.UInt32;
				}
				mesh.SetVertices(vertices);
				mesh.SetNormals(normals);
				mesh.SetUVs(0, uvs);
				int num = 0;
				List<int>[] array = triangles;
				for (int i = 0; i < array.Length; i++)
				{
					if (array[i].Count > 0)
					{
						num++;
					}
				}
				mesh.subMeshCount = num;
				int num2 = 0;
				array = triangles;
				foreach (List<int> list in array)
				{
					if (list.Count > 0)
					{
						mesh.SetTriangles(list, num2++);
					}
				}
				mesh.RecalculateBounds();
				mesh.RecalculateTangents();
				return mesh;
			}

			public Material[] Materials(Material[] bySubmesh)
			{
				List<Material> list = new List<Material>();
				for (int i = 0; i < triangles.Length; i++)
				{
					if (triangles[i].Count > 0)
					{
						list.Add(bySubmesh[i]);
					}
				}
				return list.ToArray();
			}
		}

		public const int MinimumCompartments = 24;

		public const float HalfWidth = 1.12f;

		public const float Height = 2.24f;

		public const float FrontZ = -0.24f;

		public const float BackZ = 0.14f;

		private const float InnerHalfWidth = 1.05f;

		private const float TopY = 2.16f;

		private const float BaseY = 0.14f;

		private const float GridBottom = 0.24f;

		private const float GridTop = 1.86f;

		private const float HeaderBottom = 1.9f;

		public const int FirstBoardCapacity = 54;

		public const int FirstBoardRows = 6;

		public const int ExpandedColumns = 10;

		private const float BoxPitchY = 0.27f;

		private const float BoxFrontZ = -0.22f;

		private const float BoxBackZ = -0.04f;

		private const float Divider = 0.022f;

		private const float PlateDepth = 0.012f;

		private const float DetailDistance = 40f;

		private const int WarmWood = 0;

		private const int DarkWood = 1;

		private const int Paper = 2;

		private const int Felt = 3;

		private static readonly Quaternion DisplayRoll = Quaternion.AngleAxis(130f, Vector3.forward);

		private static readonly Quaternion NeedlePose = DisplayRoll * Quaternion.Euler(-90f, 0f, -15f);

		private const float OutlineCaptureScale = 1.4f;

		private static readonly Color Ink = new Color(0.12f, 0.1f, 0.07f);

		private static readonly Color Chalk = new Color(230f / 255f, 223f / 255f, 201f / 255f);

		private static readonly Color FeltColor = new Color(0.24f, 0.4f, 0.31f);

		private Compartment[] compartments = Array.Empty<Compartment>();

		private Mesh bodyMesh;

		private Transform details;

		private TMP_Text title;

		private string languageCode;

		private int shownFound = -1;

		private float gridTop = 1.86f;

		private float headerBottom = 1.9f;

		private float topY = 2.16f;

		private float cabinetHeight = 2.24f;

		private Material feltMaterial;

		public int ShownTypes { get; private set; }

		public bool ShowsHay { get; private set; }

		public int Columns { get; private set; }

		public int Rows { get; private set; }

		public int CompartmentCount => compartments.Length;

		public BoxCollider Body { get; private set; }

		public Renderer BodyRenderer { get; private set; }

		internal TMP_Text Title => title;

		public static NeedleDisplayCabinet Build(Transform board)
		{
			return BuildFor(board, NeedleTypeCatalog.Count);
		}

		public static NeedleDisplayCabinet BuildFor(Transform board, int shownTypes)
		{
			GameObject gameObject = new GameObject("Needle display cabinet");
			if (!Application.isPlaying)
			{
				gameObject.hideFlags = HideFlags.DontSaveInEditor;
			}
			gameObject.transform.SetParent(board, worldPositionStays: false);
			NeedleDisplayCabinet needleDisplayCabinet = gameObject.AddComponent<NeedleDisplayCabinet>();
			needleDisplayCabinet.Construct(Mathf.Clamp(shownTypes, 1, NeedleTypeCatalog.Count));
			return needleDisplayCabinet;
		}

		public static void LayoutFor(int typeCount, out int columns, out int rows, out float top)
		{
			if (typeCount <= 54)
			{
				Layout(typeCount, out columns, out rows);
				top = 1.86f;
			}
			else
			{
				columns = 10;
				rows = Mathf.CeilToInt((float)typeCount / (float)columns);
				top = 0.24f + (float)rows * 0.27f;
			}
		}

		public static void Layout(int typeCount, out int columns, out int rows)
		{
			int num = Mathf.Max(24, typeCount);
			float num2 = 1.2962962f;
			columns = Mathf.Clamp(Mathf.RoundToInt(Mathf.Sqrt((float)num * num2 / 0.78f)), 4, 10);
			rows = Mathf.CeilToInt((float)num / (float)columns);
		}

		public void Refresh(int[] deposited)
		{
			string currentCode = GameLocalization.CurrentCode;
			bool flag = languageCode != currentCode;
			languageCode = currentCode;
			int num = 0;
			for (int i = 0; i < ShownTypes && i < compartments.Length; i++)
			{
				int num2 = ((deposited != null && i < deposited.Length) ? Mathf.Max(0, deposited[i]) : 0);
				if (num2 > 0)
				{
					num++;
				}
				Compartment compartment = compartments[i];
				if (flag || compartment.Shown != num2)
				{
					compartment.Shown = num2;
					if (compartment.Label != null)
					{
						compartment.Label.text = ((num2 > 0) ? (NeedleTypeCatalog.Name(i) + "\n" + num2) : GameLocalization.Text("???"));
					}
					if (compartment.Needle != null && compartment.Needle.activeSelf != num2 > 0)
					{
						compartment.Needle.SetActive(num2 > 0);
					}
					if (compartment.Outline != null && compartment.Outline.activeSelf != (num2 == 0))
					{
						compartment.Outline.SetActive(num2 == 0);
					}
				}
			}
			if (title != null && (flag || shownFound != num))
			{
				shownFound = num;
				title.text = GameLocalization.Text("Needle collection") + "  " + num + "/" + ShownTypes;
			}
			UpdateDetailDistance();
		}

		public Vector3 CompartmentWorldPoint(int type)
		{
			if ((uint)type >= (uint)compartments.Length)
			{
				return base.transform.TransformPoint(0f, 1.2f, -0.24f);
			}
			Vector3 needleCenter = compartments[type].NeedleCenter;
			return base.transform.TransformPoint(needleCenter.x, needleCenter.y, -0.24f);
		}

		internal GameObject NeedleVisual(int type)
		{
			if ((uint)type >= (uint)compartments.Length)
			{
				return null;
			}
			return compartments[type].Needle;
		}

		internal GameObject OutlineVisual(int type)
		{
			if ((uint)type >= (uint)compartments.Length)
			{
				return null;
			}
			return compartments[type].Outline;
		}

		internal TMP_Text LabelOf(int type)
		{
			if ((uint)type >= (uint)compartments.Length)
			{
				return null;
			}
			return compartments[type].Label;
		}

		internal Vector3 NeedleCenter(int type)
		{
			return compartments[type].NeedleCenter;
		}

		internal Vector2 NeedleArea(int type)
		{
			return compartments[type].NeedleArea;
		}

		private void UpdateDetailDistance()
		{
			if (!(details == null))
			{
				Camera main = Camera.main;
				bool flag = main == null || (main.transform.position - base.transform.TransformPoint(0f, 1.1f, 0f)).sqrMagnitude < 1600f;
				if (details.gameObject.activeSelf != flag)
				{
					details.gameObject.SetActive(flag);
				}
			}
		}

		private void Construct(int shownTypes)
		{
			ShownTypes = shownTypes;
			ShowsHay = HayKindCatalog.Presented;
			LayoutFor(shownTypes, out var columns, out var rows, out gridTop);
			headerBottom = gridTop + 0.03999996f;
			topY = headerBottom + 0.2600001f;
			cabinetHeight = topY + 0.07999992f;
			Columns = columns;
			Rows = rows;
			bool flag = Application.isPlaying && columns == 9 && rows == 6 && global::RecoveryArt.LoadModel("CampBoards/needle_collection_cabinet") != null;
			CabinetMeshBuilder cabinetMeshBuilder = new CabinetMeshBuilder();
			if (!flag)
			{
				BuildCarcass(cabinetMeshBuilder);
			}
			details = new GameObject("Cabinet details").transform;
			details.SetParent(base.transform, worldPositionStays: false);
			title = NeedleCollectionBoard.CreateLabel(details, "Cabinet title", new Vector3(0f, (headerBottom + topY) * 0.5f, -0.24399999f), new Vector2(2f, 0.2f), 0.11f);
			float num = 2.1f / (float)columns;
			float num2 = (gridTop - 0.24f) / (float)rows;
			float num3 = num - 0.022f;
			float num4 = num2 - 0.022f;
			float num5 = Mathf.Clamp(num2 * 0.25f, 0.045f, 0.1f);
			float fontSize = Mathf.Clamp(num2 * 0.1f, 0.018f, 0.04f);
			int num6 = 1;
			while (!flag && num6 < columns)
			{
				float num7 = -1.05f + num * (float)num6;
				cabinetMeshBuilder.Box(0, new Vector3(num7 - 0.011f, 0.24f, -0.22f), new Vector3(num7 + 0.011f, gridTop, -0.04f));
				num6++;
			}
			int num8 = 1;
			while (!flag && num8 < rows)
			{
				float num9 = gridTop - num2 * (float)num8;
				cabinetMeshBuilder.Box(0, new Vector3(-1.05f, num9 - 0.011f, -0.22f), new Vector3(1.05f, num9 + 0.011f, -0.04f));
				num8++;
			}
			compartments = new Compartment[columns * rows];
			for (int i = 0; i < compartments.Length; i++)
			{
				int num10 = i % columns;
				int num11 = i / columns;
				float num12 = -1.05f + num * ((float)num10 + 0.5f);
				float num13 = gridTop - num2 * ((float)num11 + 0.5f);
				float num14 = num13 - num4 * 0.5f;
				float num15 = num13 + num4 * 0.5f;
				float num16 = num3 * 0.45f;
				if (!flag)
				{
					cabinetMeshBuilder.Box(2, new Vector3(num12 - num16, num14, -0.232f), new Vector3(num12 + num16, num14 + num5, -0.22f));
				}
				float num17 = num14 + num5 + 0.018f;
				float num18 = num15 - 0.02f;
				Compartment compartment = (compartments[i] = new Compartment
				{
					NeedleCenter = new Vector3(num12, (num17 + num18) * 0.5f, -0.052f),
					NeedleArea = new Vector2(num3 - 0.05f, num18 - num17)
				});
				if (i < ShownTypes)
				{
					compartment.Label = NeedleCollectionBoard.CreateLabel(details, "Compartment label " + i, new Vector3(num12, num14 + num5 * 0.5f, -0.23349999f), new Vector2(num16 * 2f - 0.02f, num5 - 0.008f), fontSize);
					compartment.Label.color = Ink;
					float needleScale = BuildNeedle(compartment, i);
					compartment.Outline = BuildOutline(compartment, i, needleScale);
				}
			}
			GameObject gameObject = new GameObject("Cabinet body");
			gameObject.transform.SetParent(base.transform, worldPositionStays: false);
			if (flag)
			{
				GameObject gameObject2 = CampBoardModel.Attach(base.transform, "needle_collection_cabinet");
				BodyRenderer = ((gameObject2 != null) ? gameObject2.GetComponentInChildren<MeshRenderer>() : null);
			}
			else
			{
				bodyMesh = cabinetMeshBuilder.Create("Needle display cabinet");
				gameObject.AddComponent<MeshFilter>().sharedMesh = bodyMesh;
				MeshRenderer meshRenderer = gameObject.AddComponent<MeshRenderer>();
				meshRenderer.sharedMaterials = cabinetMeshBuilder.Materials(LoadMaterials());
				meshRenderer.shadowCastingMode = ShadowCastingMode.On;
				meshRenderer.receiveShadows = true;
				BodyRenderer = meshRenderer;
			}
			Body = gameObject.AddComponent<BoxCollider>();
			Body.center = new Vector3(0f, cabinetHeight * 0.5f, -0.049999997f);
			Body.size = new Vector3(2.24f, cabinetHeight, 0.38f);
		}

		private void BuildCarcass(CabinetMeshBuilder mesh)
		{
			mesh.Box(0, new Vector3(-1.12f, 0f, -0.24f), new Vector3(-1.05f, topY, 0.14f));
			mesh.Box(0, new Vector3(1.05f, 0f, -0.24f), new Vector3(1.12f, topY, 0.14f));
			mesh.Box(0, new Vector3(-1.17f, topY, -0.29f), new Vector3(1.17f, cabinetHeight, 0.17f));
			mesh.Box(0, new Vector3(-1.05f, 0.14f, -0.24f), new Vector3(1.05f, 0.24f, -0.04f));
			mesh.Box(0, new Vector3(-1.05f, gridTop, -0.24f), new Vector3(1.05f, headerBottom, -0.04f));
			mesh.Box(3, new Vector3(-1.05f, 0.14f, -0.04f), new Vector3(1.05f, topY, 0.14f));
			mesh.Box(1, new Vector3(-1.05f, 0f, -0.21f), new Vector3(1.05f, 0.14f, -0.04f));
			mesh.Box(1, new Vector3(-1.05f, headerBottom, -0.24f), new Vector3(1.05f, topY, -0.04f));
		}

		private float BuildNeedle(Compartment box, int type)
		{
			GameObject gameObject = HayInventoryWorldItem.CreateNeedleModelVisual();
			gameObject.name = "Compartment needle " + type;
			NeedleRarityVisual.ResolveCollectionVisual(type, out var mesh, out var materials);
			MeshFilter[] componentsInChildren = gameObject.GetComponentsInChildren<MeshFilter>(includeInactive: true);
			foreach (MeshFilter obj in componentsInChildren)
			{
				obj.sharedMesh = mesh;
				MeshRenderer component = obj.GetComponent<MeshRenderer>();
				if (!(component == null))
				{
					component.sharedMaterials = materials;
					component.shadowCastingMode = ShadowCastingMode.Off;
				}
			}
			gameObject.transform.SetParent(details, worldPositionStays: false);
			gameObject.transform.localPosition = Vector3.zero;
			gameObject.transform.localRotation = NeedlePose;
			gameObject.transform.localScale = Vector3.one;
			Bounds bounds = MeasureInParent(gameObject);
			float num = Mathf.Min(1.4f, box.NeedleArea.y / Mathf.Max(0.001f, bounds.size.y), box.NeedleArea.x / Mathf.Max(0.001f, bounds.size.x), (box.NeedleCenter.z - -0.24f) / Mathf.Max(0.001f, bounds.size.z));
			gameObject.transform.localScale = Vector3.one * num;
			gameObject.transform.localPosition = new Vector3(box.NeedleCenter.x - bounds.center.x * num, box.NeedleCenter.y - bounds.center.y * num, box.NeedleCenter.z - bounds.max.z * num);
			box.Needle = gameObject;
			gameObject.SetActive(value: false);
			return num;
		}

		private GameObject BuildOutline(Compartment box, int type, float needleScale)
		{
			NeedleTypeDefinition needleTypeDefinition = NeedleTypeCatalog.Definition(type);
			bool flag = ShowsHay && type < 47;
			Sprite sprite = global::RecoveryArt.LoadSprite(flag ? "NeedleTypes/HayCollectionOutline" : NeedleTypeCatalog.OutlineResource(type));
			if (sprite == null && !flag && needleTypeDefinition.UsesStandardModel)
			{
				sprite = global::RecoveryArt.LoadSprite(NeedleTypeCatalog.OutlineResource(0));
			}
			Vector3 localPosition = box.Needle.transform.localPosition;
			if (sprite != null)
			{
				GameObject obj = new GameObject("Locked needle outline " + type);
				obj.transform.SetParent(details, worldPositionStays: false);
				obj.transform.localPosition = new Vector3(localPosition.x, localPosition.y, -0.042999998f);
				obj.transform.localRotation = DisplayRoll;
				obj.transform.localScale = Vector3.one * (needleScale / 1.4f);
				obj.AddComponent<SpriteRenderer>().sprite = sprite;
				return obj;
			}
			TMP_Text tMP_Text = NeedleCollectionBoard.CreateLabel(details, "Locked needle mark " + type, new Vector3(box.NeedleCenter.x, box.NeedleCenter.y, -0.042999998f), new Vector2(box.NeedleArea.x, box.NeedleArea.y), 0.14f);
			tMP_Text.text = "?";
			tMP_Text.color = Chalk;
			return tMP_Text.gameObject;
		}

		internal static Bounds MeasureInParent(GameObject visual)
		{
			Transform parent = visual.transform.parent;
			Matrix4x4 matrix4x = ((parent != null) ? parent.worldToLocalMatrix : Matrix4x4.identity);
			Bounds result = default;
			bool flag = false;
			List<Vector3> list = new List<Vector3>();
			MeshFilter[] componentsInChildren = visual.GetComponentsInChildren<MeshFilter>(includeInactive: true);
			foreach (MeshFilter meshFilter in componentsInChildren)
			{
				Mesh sharedMesh = meshFilter.sharedMesh;
				if (sharedMesh == null)
				{
					continue;
				}
				Matrix4x4 matrix4x2 = matrix4x * meshFilter.transform.localToWorldMatrix;
				list.Clear();
				if (sharedMesh.isReadable)
				{
					sharedMesh.GetVertices(list);
				}
				else
				{
					Bounds bounds = sharedMesh.bounds;
					for (int j = 0; j < 8; j++)
					{
						list.Add(bounds.center + Vector3.Scale(bounds.extents, new Vector3(((j & 1) == 0) ? (-1f) : 1f, ((j & 2) == 0) ? (-1f) : 1f, ((j & 4) == 0) ? (-1f) : 1f)));
					}
				}
				foreach (Vector3 item in list)
				{
					Vector3 vector = matrix4x2.MultiplyPoint3x4(item);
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

		private Material[] LoadMaterials()
		{
			Material material = global::RecoveryArt.LoadMaterial("Tutorial/PaperBack");
			if (feltMaterial == null && material != null)
			{
				feltMaterial = new Material(material)
				{
					name = "Needle cabinet felt",
					hideFlags = HideFlags.DontSave
				};
				feltMaterial.SetColor("_BaseColor", FeltColor);
			}
			return new Material[4]
			{
				global::RecoveryArt.LoadMaterial("NeedleInAHaystack/Materials/PropTexturePass/Wood_Market_Warm_Wood_Textured"),
				global::RecoveryArt.LoadMaterial("NeedleInAHaystack/Materials/PropTexturePass/Wood_Market_Dark_Wood_Textured"),
				material,
				feltMaterial
			};
		}

		private void OnDestroy()
		{
			Release(bodyMesh);
			Release(feltMaterial);
		}

		private static void Release(UnityEngine.Object runtimeAsset)
		{
			if (!(runtimeAsset == null))
			{
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(runtimeAsset);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(runtimeAsset);
				}
			}
		}
	}
}
