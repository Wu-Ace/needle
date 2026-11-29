using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class ShredderPlacementVisualFactory
	{
		public const string ConveyorIntakeSocketName = "Conveyor Intake Socket";

		public const string ResourcePath = "NeedleInAHaystack/Prefabs/PlaceableHayShredder";

		public const float AuthoredWorldScale = 1.3163832f;

		private static bool hasCachedIntakePose;

		private static Pose cachedIntakePose;

		public static readonly Vector3 BlueprintColliderCenter = ConveyorBeltVisualFactory.FoldedBlueprintColliderCenter;

		public static readonly Vector3 BlueprintColliderSize = ConveyorBeltVisualFactory.FoldedBlueprintColliderSize;

		private static bool hasCachedPlacementBounds;

		private static Bounds placementBounds;

		public const float HaystackEdgeClearance = 0.35f;

		public static Vector3 PlacementColliderCenter
		{
			get
			{
				EnsurePlacementBounds();
				return placementBounds.center;
			}
		}

		public static Vector3 PlacementColliderSize
		{
			get
			{
				EnsurePlacementBounds();
				return placementBounds.size;
			}
		}

		public static float PlacementFootprintRadius => new Vector2(PlacementColliderSize.x, PlacementColliderSize.z).magnitude * 0.5f;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetIntakeCache()
		{
			hasCachedIntakePose = false;
			hasCachedPlacementBounds = false;
		}

		private static void EnsurePlacementBounds()
		{
			if (!hasCachedPlacementBounds)
			{
				GameObject gameObject = CreateMachineVisual(ghost: true);
				gameObject.SetActive(value: false);
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(gameObject);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(gameObject);
				}
			}
		}

		private static void CachePlacementBounds(Transform wrapper)
		{
			bool flag = false;
			MeshFilter[] componentsInChildren = wrapper.GetComponentsInChildren<MeshFilter>(includeInactive: true);
			foreach (MeshFilter meshFilter in componentsInChildren)
			{
				if (meshFilter.sharedMesh == null)
				{
					continue;
				}
				Bounds bounds = meshFilter.sharedMesh.bounds;
				for (int j = 0; j < 8; j++)
				{
					Vector3 vector = Vector3.Scale(bounds.extents, new Vector3(((j & 1) != 0) ? 1 : (-1), ((j & 2) != 0) ? 1 : (-1), ((j & 4) != 0) ? 1 : (-1)));
					Vector3 vector2 = wrapper.InverseTransformPoint(meshFilter.transform.TransformPoint(bounds.center + vector));
					if (!flag)
					{
						placementBounds = new Bounds(vector2, Vector3.zero);
						flag = true;
					}
					else
					{
						placementBounds.Encapsulate(vector2);
					}
				}
			}
			hasCachedPlacementBounds = true;
		}

		public static float EdgeClearanceForRadius(float radius)
		{
			return 0.35f;
		}

		public static GameObject CreateEquippedBlueprintVisual()
		{
			return ConveyorBeltVisualFactory.CreateEquippedBlueprintVisual();
		}

		public static GameObject CreateFoldedBlueprintVisual()
		{
			return ConveyorBeltVisualFactory.CreateFoldedBlueprintVisual();
		}

		public static bool HasHaystackClearance(Vector3 placementPosition, Vector3 haystackCenter, float haystackRadius)
		{
			Vector2 a = new Vector2(placementPosition.x, placementPosition.z);
			Vector2 b = new Vector2(haystackCenter.x, haystackCenter.z);
			float num = Mathf.Max(0f, haystackRadius) + PlacementFootprintRadius + EdgeClearanceForRadius(haystackRadius);
			return Vector2.Distance(a, b) >= num;
		}

		public static GameObject CreateMachineVisual(bool ghost = false)
		{
			GameObject gameObject = global::RecoveryArt.LoadModel("NeedleInAHaystack/Prefabs/PlaceableHayShredder");
			if (gameObject == null)
			{
				Debug.LogError("Placeable shredder resource 'NeedleInAHaystack/Prefabs/PlaceableHayShredder' is missing. Run the shredder blueprint authoring pass before building.");
				return CreateMissingMachineFallback(ghost);
			}
			GameObject gameObject2 = new GameObject(ghost ? "Shredder Placement Preview" : "Placed Hay Shredder");
			GameObject gameObject3 = UnityEngine.Object.Instantiate(gameObject);
			gameObject3.name = "Authored Hay Shredder";
			gameObject3.transform.SetParent(gameObject2.transform, worldPositionStays: false);
			gameObject3.transform.localPosition = Vector3.zero;
			gameObject3.transform.localRotation = Quaternion.identity;
			gameObject3.transform.localScale = Vector3.one * 1.3163832f;
			RecenterOnFootprint(gameObject2.transform, gameObject3.transform);
			CachePlacementBounds(gameObject2.transform);
			EnsureConveyorIntakeSocket(gameObject2.transform);
			if (TryGetConveyorIntakeSocket(gameObject2.transform, out var position, out var outward, out var up))
			{
				cachedIntakePose = new Pose(gameObject2.transform.InverseTransformPoint(position), Quaternion.Inverse(gameObject2.transform.rotation) * Quaternion.LookRotation(outward, up));
				hasCachedIntakePose = true;
			}
			MachineRemakes.Dress(HayTool.Shredder, gameObject2, !ghost);
			if (ghost)
			{
				Collider[] componentsInChildren = gameObject2.GetComponentsInChildren<Collider>(includeInactive: true);
				for (int i = 0; i < componentsInChildren.Length; i++)
				{
					componentsInChildren[i].enabled = false;
				}
				MonoBehaviour[] componentsInChildren2 = gameObject2.GetComponentsInChildren<MonoBehaviour>(includeInactive: true);
				for (int i = 0; i < componentsInChildren2.Length; i++)
				{
					componentsInChildren2[i].enabled = false;
				}
				SetGhostValidity(gameObject2, valid: true);
			}
			return gameObject2;
		}

		public static bool TryGetConveyorIntakeSocket(Transform root, out Vector3 position, out Vector3 outward, out Vector3 up)
		{
			Transform transform = FindNamedChild(root, "Conveyor Intake Socket");
			if (transform == null)
			{
				position = default;
				outward = default;
				up = default;
				return false;
			}
			position = transform.position;
			outward = transform.forward;
			up = transform.up;
			return true;
		}

		public static bool TryGetLocalConveyorIntakePose(out Pose pose)
		{
			if (!hasCachedIntakePose)
			{
				GameObject gameObject = CreateMachineVisual(ghost: true);
				gameObject.SetActive(value: false);
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(gameObject);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(gameObject);
				}
			}
			pose = cachedIntakePose;
			return hasCachedIntakePose;
		}

		public static void SetGhostValidity(GameObject root, bool valid)
		{
			if (!(root == null))
			{
				ShredderGhostMaterials shredderGhostMaterials = root.GetComponent<ShredderGhostMaterials>();
				if (shredderGhostMaterials == null)
				{
					shredderGhostMaterials = root.AddComponent<ShredderGhostMaterials>();
				}
				shredderGhostMaterials.Apply(ConveyorBeltVisualFactory.ResolveCornerGhostMaterial(valid));
			}
		}

		private static void RecenterOnFootprint(Transform wrapper, Transform machine)
		{
			Renderer[] componentsInChildren = machine.GetComponentsInChildren<Renderer>(includeInactive: true);
			if (componentsInChildren.Length != 0)
			{
				Bounds bounds = componentsInChildren[0].bounds;
				for (int i = 1; i < componentsInChildren.Length; i++)
				{
					bounds.Encapsulate(componentsInChildren[i].bounds);
				}
				Vector3 vector = wrapper.InverseTransformPoint(bounds.center);
				Vector3 vector2 = wrapper.InverseTransformPoint(new Vector3(bounds.center.x, bounds.min.y, bounds.center.z));
				machine.localPosition -= new Vector3(vector.x, vector2.y, vector.z);
			}
		}

		private static void EnsureConveyorIntakeSocket(Transform wrapper)
		{
			if (wrapper == null || FindNamedChild(wrapper, "Conveyor Intake Socket") != null)
			{
				return;
			}
			Transform transform = FindNamedChild(wrapper, "Bottom Intake Tray");
			GameObject gameObject = new GameObject("Conveyor Intake Socket");
			gameObject.transform.SetParent(wrapper, worldPositionStays: false);
			Vector3 vector;
			Vector3 forward;
			Vector3 up;
			if (transform != null)
			{
				vector = transform.TransformPoint(new Vector3(0f, 0.5f, 0.5f));
				forward = Vector3.ProjectOnPlane(wrapper.forward, transform.up).normalized;
				if (forward.sqrMagnitude < 0.001f)
				{
					forward = wrapper.forward;
				}
				up = transform.up;
			}
			else
			{
				vector = wrapper.position + wrapper.forward * (PlacementColliderSize.z * 0.5f);
				forward = wrapper.forward;
				up = wrapper.up;
			}
			Transform transform2 = gameObject.transform;
			transform2.position = vector - up * 0.44f;
			transform2.rotation = Quaternion.LookRotation(forward, up);
		}

		private static Transform FindNamedChild(Transform root, string childName)
		{
			if (root == null)
			{
				return null;
			}
			Transform[] componentsInChildren = root.GetComponentsInChildren<Transform>(includeInactive: true);
			foreach (Transform transform in componentsInChildren)
			{
				if (transform != null && transform.name.Equals(childName, StringComparison.OrdinalIgnoreCase))
				{
					return transform;
				}
			}
			return null;
		}

		private static GameObject CreateMissingMachineFallback(bool ghost)
		{
			GameObject gameObject = new GameObject(ghost ? "Missing Shredder Placement Preview" : "Missing Placed Hay Shredder");
			GameObject gameObject2 = GameObject.CreatePrimitive(PrimitiveType.Cube);
			gameObject2.name = "Fallback Body";
			gameObject2.transform.SetParent(gameObject.transform, worldPositionStays: false);
			gameObject2.transform.localPosition = new Vector3(0f, 1.1f, 0f);
			gameObject2.transform.localScale = new Vector3(3f, 2.2f, 2.4f);
			if (gameObject2.TryGetComponent<Collider>(out var component))
			{
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(component);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(component);
				}
			}
			CachePlacementBounds(gameObject.transform);
			EnsureConveyorIntakeSocket(gameObject.transform);
			if (ghost)
			{
				SetGhostValidity(gameObject, valid: false);
			}
			return gameObject;
		}
	}
}
