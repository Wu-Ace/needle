using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack.Gameplay
{
	public static class CrewBackpackShop
	{
		private static Material canvas;

		private static Material straps;

		private static Mesh bagMesh;

		public static HayGloveUpgradeStationMarker Ensure(Scene scene)
		{
			HayGloveUpgradeStationMarker hayGloveUpgradeStationMarker = null;
			GameObject[] rootGameObjects = scene.GetRootGameObjects();
			for (int i = 0; i < rootGameObjects.Length; i++)
			{
				HayGloveUpgradeStationMarker[] componentsInChildren = rootGameObjects[i].GetComponentsInChildren<HayGloveUpgradeStationMarker>(includeInactive: true);
				foreach (HayGloveUpgradeStationMarker hayGloveUpgradeStationMarker2 in componentsInChildren)
				{
					if (hayGloveUpgradeStationMarker2.IsBackpackUpgrade)
					{
						return hayGloveUpgradeStationMarker2;
					}
					if (hayGloveUpgradeStationMarker == null)
					{
						hayGloveUpgradeStationMarker = hayGloveUpgradeStationMarker2;
					}
				}
			}
			if (hayGloveUpgradeStationMarker == null)
			{
				return null;
			}
			GameObject gameObject = new GameObject("Backpack crew upgrade display");
			SceneManager.MoveGameObjectToScene(gameObject, scene);
			gameObject.transform.SetPositionAndRotation(hayGloveUpgradeStationMarker.transform.position + hayGloveUpgradeStationMarker.transform.right * 0.95f, hayGloveUpgradeStationMarker.transform.rotation);
			if (Physics.Raycast(gameObject.transform.position + Vector3.up * 0.2f, Vector3.down, out var hitInfo, 1.5f, -1, QueryTriggerInteraction.Ignore) && hitInfo.normal.y > 0.6f)
			{
				gameObject.transform.position = new Vector3(gameObject.transform.position.x, hitInfo.point.y + 0.02f, gameObject.transform.position.z);
			}
			GameObject gameObject2 = global::RecoveryArt.LoadModel("ShopModels/Mining Backpack");
			Transform transform;
			Collider configuredCollider;
			if (gameObject2 != null)
			{
				transform = Object.Instantiate(gameObject2, gameObject.transform, worldPositionStays: false).transform;
				configuredCollider = transform.GetComponentInChildren<Collider>();
			}
			else
			{
				if (canvas == null)
				{
					canvas = Material(new Color(0.64f, 0.39f, 0.15f));
				}
				if (straps == null)
				{
					straps = Material(new Color(0.12f, 0.16f, 0.16f));
				}
				transform = new GameObject("Backpack").transform;
				transform.SetParent(gameObject.transform, worldPositionStays: false);
				Part(transform, "Canvas body", new Vector3(0f, 0.23f, 0f), new Vector3(0.42f, 0.5f, 0.22f), canvas);
				Part(transform, "Front pocket", new Vector3(0f, 0.11f, -0.14f), new Vector3(0.32f, 0.21f, 0.1f), canvas);
				Part(transform, "Flap", new Vector3(0f, 0.46f, -0.025f), new Vector3(0.44f, 0.065f, 0.29f), canvas);
				for (int k = -1; k <= 1; k += 2)
				{
					Part(transform, "Shoulder strap", new Vector3((float)k * 0.13f, 0.24f, 0.13f), new Vector3(0.045f, 0.4f, 0.065f), straps);
					Part(transform, "Buckle", new Vector3((float)k * 0.13f, 0.35f, -0.135f), new Vector3(0.045f, 0.09f, 0.025f), straps);
				}
				Part(transform, "Carry handle", new Vector3(0f, 0.51f, 0f), new Vector3(0.16f, 0.045f, 0.04f), straps);
				BoxCollider boxCollider = gameObject.AddComponent<BoxCollider>();
				boxCollider.center = new Vector3(0f, 0.25f, 0f);
				boxCollider.size = new Vector3(0.48f, 0.58f, 0.39f);
				configuredCollider = boxCollider;
			}
			HayGloveUpgradeStationMarker hayGloveUpgradeStationMarker3 = gameObject.AddComponent<HayGloveUpgradeStationMarker>();
			hayGloveUpgradeStationMarker3.ConfigureBackpack();
			hayGloveUpgradeStationMarker3.Configure(configuredCollider, transform, null);
			return hayGloveUpgradeStationMarker3;
		}

		private static Mesh CreateBagMesh()
		{
			Vector2[] array = new Vector2[8]
			{
				new Vector2(-0.36f, -0.5f),
				new Vector2(0.36f, -0.5f),
				new Vector2(0.5f, -0.36f),
				new Vector2(0.5f, 0.26f),
				new Vector2(0.32f, 0.5f),
				new Vector2(-0.32f, 0.5f),
				new Vector2(-0.5f, 0.26f),
				new Vector2(-0.5f, -0.36f)
			};
			List<Vector3> vertices = new List<Vector3>();
			List<int> triangles = new List<int>();
			for (int i = 0; i < array.Length; i++)
			{
				Vector2 vector = array[i];
				Vector2 vector2 = array[(i + 1) % array.Length];
				Quad(new Vector3(vector.x, vector.y, -0.5f), new Vector3(vector2.x, vector2.y, -0.5f), new Vector3(vector2.x, vector2.y, 0.5f), new Vector3(vector.x, vector.y, 0.5f));
				Triangle(new Vector3(0f, 0f, -0.5f), new Vector3(vector2.x, vector2.y, -0.5f), new Vector3(vector.x, vector.y, -0.5f));
				Triangle(new Vector3(0f, 0f, 0.5f), new Vector3(vector.x, vector.y, 0.5f), new Vector3(vector2.x, vector2.y, 0.5f));
			}
			Mesh mesh = new Mesh();
			mesh.name = "Backpack chamfered canvas";
			mesh.SetVertices(vertices);
			mesh.SetTriangles(triangles, 0);
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			return mesh;
			void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
			{
				int count = vertices.Count;
				vertices.AddRange(new Vector3[4] { a, b, c, d });
				triangles.AddRange(new int[6]
				{
					count,
					count + 1,
					count + 2,
					count,
					count + 2,
					count + 3
				});
			}
			void Triangle(Vector3 a, Vector3 b, Vector3 c)
			{
				int count = vertices.Count;
				vertices.AddRange(new Vector3[3] { a, b, c });
				triangles.AddRange(new int[3]
				{
					count,
					count + 1,
					count + 2
				});
			}
		}

		private static Material Material(Color color)
		{
			Material material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
			material.SetColor("_BaseColor", color);
			material.SetFloat("_Smoothness", 0f);
			return material;
		}

		private static void Part(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
		{
			GameObject gameObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
			gameObject.name = name;
			gameObject.transform.SetParent(parent, worldPositionStays: false);
			gameObject.transform.localPosition = position;
			gameObject.transform.localScale = scale;
			gameObject.GetComponent<Renderer>().sharedMaterial = material;
			if (name == "Canvas body" || name == "Front pocket")
			{
				if (bagMesh == null)
				{
					bagMesh = CreateBagMesh();
				}
				gameObject.GetComponent<MeshFilter>().sharedMesh = bagMesh;
			}
			Collider component = gameObject.GetComponent<Collider>();
			component.enabled = false;
			if (Application.isPlaying)
			{
				Object.Destroy(component);
			}
			else
			{
				Object.DestroyImmediate(component);
			}
		}
	}
}
