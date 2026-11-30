using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class PaintingVisuals
	{
		internal const string ModelResource = "Painting/Easel";

		internal const string BoardNode = "White board_0";

		internal const string CanvasMountName = "Easel canvas";

		internal const string FaceName = "Painting face";

		internal const string BoardName = "Canvas board";

		private const string WoodMaterial = "NeedleInAHaystack/Materials/PropTexturePass/Wood_Market_Warm_Wood_Textured";

		private const string DarkWoodMaterial = "NeedleInAHaystack/Materials/PropTexturePass/Wood_Market_Dark_Wood_Textured";

		private const string CanvasMaterial = "Tutorial/PaperBack";

		private static Mesh boardMesh;

		private static bool boardMeshSearched;

		internal static GameObject CreateEasel()
		{
			GameObject gameObject = new GameObject("Easel visual");
			GameObject gameObject2 = global::RecoveryArt.LoadModel("Painting/Easel");
			if (gameObject2 != null)
			{
				GameObject gameObject3 = new GameObject("Easel model");
				gameObject3.transform.SetParent(gameObject.transform, worldPositionStays: false);
				gameObject3.transform.localPosition = Vector3.down * 0.011083333f;
				gameObject3.transform.localScale = Vector3.one * (7f / 48f);
				UnityEngine.Object.Instantiate(gameObject2, gameObject3.transform, worldPositionStays: false);
				DressStand(gameObject3.transform);
			}
			else
			{
				BuildFallbackStand(gameObject.transform);
			}
			GameObject gameObject4 = new GameObject("Easel body");
			gameObject4.transform.SetParent(gameObject.transform, worldPositionStays: false);
			BoxCollider boxCollider = gameObject4.AddComponent<BoxCollider>();
			boxCollider.center = PaintingPolicy.EaselColliderCenter;
			boxCollider.size = PaintingPolicy.EaselColliderSize;
			GameObject gameObject5 = CreateCanvas();
			gameObject5.name = "Easel canvas";
			gameObject5.transform.SetParent(gameObject.transform, worldPositionStays: false);
			gameObject5.transform.localPosition = PaintingPolicy.EaselCanvasCenter;
			gameObject5.transform.localRotation = PaintingPolicy.EaselCanvasRotation;
			gameObject5.SetActive(value: false);
			gameObject.AddComponent<PaintingEaselView>().Configure(gameObject5);
			return gameObject;
		}

		internal static GameObject CreateCanvas()
		{
			GameObject gameObject = new GameObject("Canvas");
			Vector3 canvasSize = PaintingPolicy.CanvasSize;
			Material material = global::RecoveryArt.LoadMaterial("Tutorial/PaperBack");
			Mesh mesh = BoardMesh();
			GameObject gameObject2;
			if (mesh != null)
			{
				gameObject2 = new GameObject("Canvas board", typeof(MeshFilter), typeof(MeshRenderer));
				gameObject2.GetComponent<MeshFilter>().sharedMesh = mesh;
				gameObject2.transform.SetParent(gameObject.transform, worldPositionStays: false);
				gameObject2.transform.localScale = canvasSize * 0.5f;
			}
			else
			{
				gameObject2 = Primitive(PrimitiveType.Cube, "Canvas board", gameObject.transform);
				gameObject2.transform.localScale = canvasSize;
			}
			if (material != null)
			{
				gameObject2.GetComponent<Renderer>().sharedMaterial = material;
			}
			GameObject gameObject3 = Primitive(PrimitiveType.Quad, "Painting face", gameObject.transform);
			gameObject3.transform.localPosition = new Vector3(0f, 0f, (0f - canvasSize.z) * 0.5f - 0.0015f);
			gameObject3.transform.localScale = new Vector3(canvasSize.x, canvasSize.y, 1f);
			Renderer component = gameObject3.GetComponent<Renderer>();
			if (material != null)
			{
				component.sharedMaterial = material;
			}
			gameObject.AddComponent<PaintingSurfaceView>().Configure(component);
			return gameObject;
		}

		internal static GameObject CreateIconSubject(HayTool tool)
		{
			if (tool != HayTool.Easel)
			{
				GameObject gameObject = CreateCanvas();
				gameObject.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
				return gameObject;
			}
			GameObject gameObject2 = CreateEasel();
			Transform transform = gameObject2.transform.Find("Easel canvas");
			if (transform != null)
			{
				transform.gameObject.SetActive(value: true);
			}
			return gameObject2;
		}

		private static void DressStand(Transform model)
		{
			Material material = global::RecoveryArt.LoadMaterial("NeedleInAHaystack/Materials/PropTexturePass/Wood_Market_Warm_Wood_Textured");
			Material material2 = global::RecoveryArt.LoadMaterial("NeedleInAHaystack/Materials/PropTexturePass/Wood_Market_Dark_Wood_Textured");
			Renderer[] componentsInChildren = model.GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer in componentsInChildren)
			{
				if (IsBoard(renderer.transform, model))
				{
					renderer.enabled = false;
					continue;
				}
				Material material3 = (Below(renderer.transform, model, "Support") ? (material2 ?? material) : material);
				if (!(material3 == null))
				{
					Material[] sharedMaterials = renderer.sharedMaterials;
					for (int j = 0; j < sharedMaterials.Length; j++)
					{
						sharedMaterials[j] = material3;
					}
					renderer.sharedMaterials = sharedMaterials;
				}
			}
		}

		private static bool IsBoard(Transform part, Transform model)
		{
			return Below(part, model, "board");
		}

		private static bool Below(Transform part, Transform model, string name)
		{
			Transform transform = part;
			while (transform != null && transform != model.parent)
			{
				if (transform.name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0)
				{
					return true;
				}
				transform = transform.parent;
			}
			return false;
		}

		private static Mesh BoardMesh()
		{
			if (boardMeshSearched)
			{
				return boardMesh;
			}
			boardMeshSearched = true;
			GameObject gameObject = global::RecoveryArt.LoadModel("Painting/Easel");
			if (gameObject == null)
			{
				return null;
			}
			MeshFilter[] componentsInChildren = gameObject.GetComponentsInChildren<MeshFilter>(includeInactive: true);
			foreach (MeshFilter meshFilter in componentsInChildren)
			{
				if (Below(meshFilter.transform, gameObject.transform, "board"))
				{
					boardMesh = meshFilter.sharedMesh;
					break;
				}
			}
			return boardMesh;
		}

		private static void BuildFallbackStand(Transform root)
		{
			Material wood = global::RecoveryArt.LoadMaterial("NeedleInAHaystack/Materials/PropTexturePass/Wood_Market_Warm_Wood_Textured");
			Leg(new Vector3(-0.33f, 0f, 0.33f), new Vector3(-0.12f, 1.6f, 0.1f));
			Leg(new Vector3(0.33f, 0f, 0.33f), new Vector3(0.12f, 1.6f, 0.1f));
			Leg(new Vector3(0f, 0f, -0.32f), new Vector3(0f, 1.45f, 0.08f));
			Leg(new Vector3(0f, 0f, 0.35f), new Vector3(0f, 1.78f, 0f));
			GameObject gameObject = Primitive(PrimitiveType.Cube, "Easel ledge", root);
			gameObject.transform.localPosition = new Vector3(0f, 0.67f, 0.27f);
			gameObject.transform.localScale = new Vector3(0.56f, 0.03f, 0.07f);
			if (wood != null)
			{
				gameObject.GetComponent<Renderer>().sharedMaterial = wood;
			}
			void Leg(Vector3 bottom, Vector3 top)
			{
				GameObject gameObject2 = Primitive(PrimitiveType.Cube, "Easel leg", root);
				gameObject2.transform.localPosition = (bottom + top) * 0.5f;
				gameObject2.transform.localRotation = Quaternion.FromToRotation(Vector3.up, top - bottom);
				gameObject2.transform.localScale = new Vector3(0.04f, (top - bottom).magnitude, 0.04f);
				if (wood != null)
				{
					gameObject2.GetComponent<Renderer>().sharedMaterial = wood;
				}
			}
		}

		private static GameObject Primitive(PrimitiveType type, string name, Transform parent)
		{
			GameObject gameObject = GameObject.CreatePrimitive(type);
			gameObject.name = name;
			gameObject.transform.SetParent(parent, worldPositionStays: false);
			Collider component = gameObject.GetComponent<Collider>();
			if (component != null)
			{
				component.enabled = false;
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(component);
					return gameObject;
				}
				UnityEngine.Object.DestroyImmediate(component);
			}
			return gameObject;
		}
	}
}
