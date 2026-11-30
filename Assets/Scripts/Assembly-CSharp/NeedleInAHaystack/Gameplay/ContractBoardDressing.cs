using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	internal static class ContractBoardDressing
	{
		private readonly struct Sheet
		{
			public readonly Vector2 Size;

			public readonly Vector2 Offset;

			public readonly float Tilt;

			public readonly float PinShift;

			public Sheet(float width, float height, float x, float y, float tilt, float pinShift)
			{
				Size = new Vector2(width, height);
				Offset = new Vector2(x, y);
				Tilt = tilt;
				PinShift = pinShift;
			}
		}

		private const int PinType = 2;

		private const float CorkFront = -0.06f;

		private const float PaperDepth = 0.004f;

		private const float TileMetres = 0.6f;

		private const float PinLength = 0.11f;

		private static readonly Sheet[] Contracts = new Sheet[3]
		{
			new Sheet(0.58f, 0.7f, -0.012f, 0.022f, 3.2f, -0.035f),
			new Sheet(0.6f, 0.74f, 0f, -0.012f, -1.6f, 0.02f),
			new Sheet(0.56f, 0.71f, 0.016f, 0.03f, -3.1f, 0.03f)
		};

		private static readonly (Vector2 position, Vector2 size, float tilt, int tint)[] Notes = new (Vector2, Vector2, float, int)[4]
		{
			(new Vector2(-0.86f, 1.93f), new Vector2(0.23f, 0.17f), -7f, 1),
			(new Vector2(0.87f, 1.91f), new Vector2(0.19f, 0.23f), 6f, 2),
			(new Vector2(-0.34f, 1.03f), new Vector2(0.27f, 0.12f), 2.5f, 1),
			(new Vector2(0.52f, 1.05f), new Vector2(0.16f, 0.14f), -4f, 0)
		};

		private static Material cork;

		private static Material paper;

		private static Material agedPaper;

		private static Material blueNote;

		internal const float NightPaperGlow = 0.34f;

		private static float appliedNight = -1f;

		private static bool resolvedAxis;

		private static Vector3 cachedAxis = Vector3.forward;

		private static Vector3 cachedCentre;

		private static float cachedLength = 1f;

		internal static void Apply(Transform presentation, Collider[] targets, TMP_Text[] labels, TMP_Text title)
		{
			if (presentation == null || !EnsureMaterials())
			{
				return;
			}
			bool flag = Application.isPlaying && CampBoardModel.Attach(presentation, "contract_board") != null;
			if (flag)
			{
				CampBoardModel.HideFrame(presentation);
			}
			Transform transform = presentation.Find("Collection backing");
			if (!flag && transform != null && transform.TryGetComponent<Renderer>(out var component))
			{
				Material material = new Material(cork)
				{
					name = "Contract board cork",
					hideFlags = HideFlags.DontSave
				};
				Vector3 localScale = transform.localScale;
				material.SetTextureScale("_BaseMap", new Vector2(localScale.x / 0.6f, localScale.y / 0.6f));
				component.sharedMaterial = material;
			}
			AddHeaderPlaque(presentation, title, !flag);
			for (int i = 0; i < targets.Length && i < Contracts.Length; i++)
			{
				if (!(targets[i] == null))
				{
					Sheet sheet = Contracts[i];
					Transform transform2 = targets[i].transform;
					Vector3 localPosition = transform2.localPosition;
					Vector3 vector = new Vector3(localPosition.x + sheet.Offset.x, localPosition.y + sheet.Offset.y, -0.0655f);
					Quaternion quaternion = Quaternion.Euler(0f, 0f, sheet.Tilt);
					transform2.SetLocalPositionAndRotation(vector, quaternion);
					transform2.localScale = new Vector3(sheet.Size.x, sheet.Size.y, 0.004f);
					if (transform2.TryGetComponent<Renderer>(out var component2))
					{
						component2.sharedMaterial = paper;
					}
					if (i < labels.Length && labels[i] != null)
					{
						RectTransform rectTransform = labels[i].rectTransform;
						rectTransform.SetLocalPositionAndRotation(new Vector3(vector.x, vector.y - 0.015f, -0.06999999f), quaternion);
						rectTransform.sizeDelta = new Vector2(sheet.Size.x - 0.07f, sheet.Size.y - 0.1f);
					}
					Vector3 point = vector + quaternion * new Vector3(sheet.PinShift, sheet.Size.y * 0.5f - 0.055f, 0f);
					AddPin(presentation, "Contract pin " + (i + 1), point, sheet.Tilt * 3f);
				}
			}
			for (int j = 0; j < Notes.Length; j++)
			{
				(Vector2, Vector2, float, int) tuple = Notes[j];
				GameObject gameObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
				gameObject.name = "Pinned note " + (j + 1);
				Object.Destroy(gameObject.GetComponent<Collider>());
				gameObject.transform.SetParent(presentation, worldPositionStays: false);
				gameObject.transform.SetLocalPositionAndRotation(new Vector3(tuple.Item1.x, tuple.Item1.y, -0.063f), Quaternion.Euler(0f, 0f, tuple.Item3));
				gameObject.transform.localScale = new Vector3(tuple.Item2.x, tuple.Item2.y, 0.004f);
				Renderer component3 = gameObject.GetComponent<Renderer>();
				component3.sharedMaterial = ((tuple.Item4 == 2) ? blueNote : ((tuple.Item4 == 1) ? agedPaper : paper));
				component3.shadowCastingMode = ShadowCastingMode.Off;
				Vector3 vector2 = new Vector3(tuple.Item1.x, tuple.Item1.y, 0f) + Quaternion.Euler(0f, 0f, tuple.Item3) * new Vector3(0f, tuple.Item2.y * 0.5f - 0.035f, 0f);
				AddPin(presentation, "Note pin " + (j + 1), new Vector3(vector2.x, vector2.y, 0f), (0f - tuple.Item3) * 2f);
			}
		}

		private static void AddHeaderPlaque(Transform presentation, TMP_Text title, bool buildPlaque = true)
		{
			if (title == null)
			{
				return;
			}
			Vector3 localPosition = title.transform.localPosition;
			if (buildPlaque)
			{
				Material material = global::RecoveryArt.LoadMaterial("NeedleInAHaystack/Materials/PropTexturePass/Wood_Market_Dark_Wood_Textured");
				GameObject gameObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
				gameObject.name = "Contracts header plaque";
				Object.Destroy(gameObject.GetComponent<Collider>());
				gameObject.transform.SetParent(presentation, worldPositionStays: false);
				gameObject.transform.localPosition = new Vector3(localPosition.x, localPosition.y, -0.069f);
				gameObject.transform.localScale = new Vector3(0.94f, 0.18f, 0.018f);
				if (material != null)
				{
					gameObject.GetComponent<Renderer>().sharedMaterial = material;
				}
			}
			title.transform.localPosition = new Vector3(localPosition.x, localPosition.y, -0.0805f);
			title.color = new Color32(244, 233, 206, byte.MaxValue);
			AddPin(presentation, "Header pin left", new Vector3(localPosition.x - 0.41f, localPosition.y, 0f), 0f, -0.077999994f);
			AddPin(presentation, "Header pin right", new Vector3(localPosition.x + 0.41f, localPosition.y, 0f), 0f, -0.077999994f);
		}

		private static void AddPin(Transform presentation, string name, Vector3 point, float lean, float surface = -0.063999996f)
		{
			NeedleRarityVisual.ResolveTypeVisual(2, out var mesh, out var materials);
			if (!(mesh == null))
			{
				GameObject gameObject = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
				gameObject.transform.SetParent(presentation, worldPositionStays: false);
				gameObject.GetComponent<MeshFilter>().sharedMesh = mesh;
				MeshRenderer component = gameObject.GetComponent<MeshRenderer>();
				component.sharedMaterials = materials;
				component.shadowCastingMode = ShadowCastingMode.On;
				ResolvePinAxis(mesh, out var axis, out var length, out var centre);
				float num = 0.11f / Mathf.Max(0.0001f, length);
				Quaternion quaternion = Quaternion.Euler(8f, lean, 0f) * Quaternion.FromToRotation(-axis, Vector3.forward);
				gameObject.transform.localRotation = quaternion;
				gameObject.transform.localScale = Vector3.one * num;
				Vector3 vector = centre + axis * (length * 0.1f);
				gameObject.transform.localPosition = new Vector3(point.x, point.y, surface) - quaternion * (vector * num);
			}
		}

		private static void ResolvePinAxis(Mesh mesh, out Vector3 axis, out float length, out Vector3 centre)
		{
			if (!resolvedAxis)
			{
				resolvedAxis = true;
				Bounds bounds = mesh.bounds;
				cachedCentre = bounds.center;
				Vector3 size = bounds.size;
				int num = ((!(size.x >= size.y) || !(size.x >= size.z)) ? ((size.y >= size.z) ? 1 : 2) : 0);
				cachedAxis = num switch
				{
					1 => Vector3.up, 
					0 => Vector3.right, 
					_ => Vector3.forward, 
				};
				cachedLength = size[num];
				if (mesh.isReadable)
				{
					Vector3[] vertices = mesh.vertices;
					float num2 = 0f;
					float num3 = 0f;
					float num4 = bounds.center[num];
					Vector3[] array = vertices;
					for (int i = 0; i < array.Length; i++)
					{
						Vector3 vector = array[i];
						Vector3 vector2 = vector - bounds.center;
						vector2[num] = 0f;
						float sqrMagnitude = vector2.sqrMagnitude;
						if (vector[num] > num4)
						{
							num3 = Mathf.Max(num3, sqrMagnitude);
						}
						else
						{
							num2 = Mathf.Max(num2, sqrMagnitude);
						}
					}
					if (num2 > num3)
					{
						cachedAxis = -cachedAxis;
					}
				}
			}
			axis = cachedAxis;
			length = cachedLength;
			centre = cachedCentre;
		}

		private static bool EnsureMaterials()
		{
			if (cork != null && paper != null)
			{
				return true;
			}
			appliedNight = -1f;
			Material material = global::RecoveryArt.LoadMaterial("Tutorial/PaperBack");
			Texture2D texture2D = Resources.Load<Texture2D>("ContractBoard/CorkBoard");
			Texture2D texture2D2 = Resources.Load<Texture2D>("ContractBoard/NoticePaper");
			if (material == null || texture2D == null || texture2D2 == null)
			{
				return false;
			}
			cork = Surface(material, "Contract board cork", texture2D, Color.white);
			paper = Surface(material, "Contract paper", texture2D2, Color.white);
			agedPaper = Surface(material, "Pinned note aged", texture2D2, new Color(0.93f, 0.88f, 0.76f));
			blueNote = Surface(material, "Pinned note blue", texture2D2, new Color(0.8f, 0.87f, 0.93f));
			return true;
		}

		private static Material Surface(Material template, string name, Texture2D texture, Color tint)
		{
			Material material = new Material(template)
			{
				name = name,
				hideFlags = HideFlags.DontSave
			};
			material.SetTexture("_BaseMap", texture);
			material.SetColor("_BaseColor", tint);
			if (material.HasProperty("_Color"))
			{
				material.SetColor("_Color", tint);
			}
			if (material.HasProperty("_EmissionMap"))
			{
				material.SetTexture("_EmissionMap", texture);
			}
			if (material.HasProperty("_EmissionColor"))
			{
				material.SetColor("_EmissionColor", Color.black);
			}
			material.EnableKeyword("_EMISSION");
			return material;
		}

		internal static float PaperGlow(float night)
		{
			return 0.34f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(night));
		}

		internal static void ApplyNight(float night)
		{
			if (paper == null || Mathf.Abs(night - appliedNight) < 0.01f)
			{
				return;
			}
			appliedNight = night;
			float num = PaperGlow(night);
			Material[] array = new Material[3] { paper, agedPaper, blueNote };
			foreach (Material material in array)
			{
				if (material != null && material.HasProperty("_EmissionColor"))
				{
					material.SetColor("_EmissionColor", material.GetColor("_BaseColor") * num);
				}
			}
		}
	}
}
