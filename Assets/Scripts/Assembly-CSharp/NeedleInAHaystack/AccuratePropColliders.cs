using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class AccuratePropColliders : MonoBehaviour
	{
		private readonly struct MeshCandidate
		{
			public readonly MeshFilter Filter;

			public readonly Renderer Renderer;

			public readonly float Volume;

			public MeshCandidate(MeshFilter filter, Renderer renderer, float volume)
			{
				Filter = filter;
				Renderer = renderer;
				Volume = volume;
			}
		}

		public const string CollisionRootName = "Accurate Collision";

		private const int MaximumAutomaticParts = 32;

		private const float MinimumWorldPartSize = 0.018f;

		[SerializeField]
		[HideInInspector]
		private BoxCollider envelopeCollider;

		private readonly List<Collider> generatedColliders = new List<Collider>(32);

		private bool built;

		private bool runtimeVisualRebuildCompleted;

		private Transform generatedCollisionRoot;

		private BoxCollider bounceSurface;

		public BoxCollider EnvelopeCollider => envelopeCollider;

		public BoxCollider BounceSurface => bounceSurface;

		public int GeneratedSolidCount => generatedColliders.Count;

		public bool RuntimeVisualRebuildCompleted => runtimeVisualRebuildCompleted;

		private void Awake()
		{
			RebuildCollision();
		}

		public static AccuratePropColliders EnsureInstalled(GrabbableBody grabbable)
		{
			if (grabbable == null)
			{
				return null;
			}
			AccuratePropColliders accuratePropColliders = grabbable.GetComponent<AccuratePropColliders>();
			if (accuratePropColliders == null)
			{
				CampaignVanStockItem component = grabbable.GetComponent<CampaignVanStockItem>();
				if (component == null || !component.IsAutomaticRoundProp)
				{
					return null;
				}
				accuratePropColliders = grabbable.gameObject.AddComponent<AccuratePropColliders>();
			}
			accuratePropColliders.RebuildCollision();
			return accuratePropColliders;
		}

		[ContextMenu("Rebuild Accurate Collision")]
		public void RebuildCollision()
		{
			if (built)
			{
				return;
			}
			envelopeCollider = ((envelopeCollider != null) ? envelopeCollider : GetComponent<BoxCollider>());
			Rigidbody component = GetComponent<Rigidbody>();
			GrabbableBody component2 = GetComponent<GrabbableBody>();
			if (envelopeCollider == null || component == null || component2 == null)
			{
				return;
			}
			string propName = NormalizePropName(base.gameObject.name);
			if (KeepsSolidEnvelope(propName))
			{
				envelopeCollider.isTrigger = false;
				built = true;
				return;
			}
			Transform transform = CreateCollisionRoot();
			bool num = PrefersVisualMeshCompound(propName);
			List<Collider> list = (num ? CaptureExistingChildColliders() : null);
			bool flag = num && BuildAutomaticMeshPartCompound(transform, list);
			bool flag2 = num && (((list?.Count ?? 0) > 0) | flag);
			if (!flag2)
			{
				flag2 = TryBuildAuthoredCompound(propName, transform);
			}
			if (!flag2)
			{
				if (list == null)
				{
					list = CaptureExistingChildColliders();
				}
				bool flag3 = BuildAutomaticMeshPartCompound(transform, list);
				flag2 = (list.Count > 0) | flag3;
			}
			if (!flag2 || generatedColliders.Count == 0)
			{
				RetireCollisionRoot(transform);
				DestroyRuntimeObject(transform.gameObject);
				generatedCollisionRoot = null;
				generatedColliders.Clear();
				envelopeCollider.isTrigger = false;
				return;
			}
			envelopeCollider.isTrigger = true;
			if (bounceSurface != null)
			{
				SpringyMattress springyMattress = GetComponent<SpringyMattress>();
				if (springyMattress == null)
				{
					springyMattress = base.gameObject.AddComponent<SpringyMattress>();
				}
				springyMattress.ConfigureReferences(component, bounceSurface, component2);
				springyMattress.ConfigureCircularTopSurface(enabled: true);
				springyMattress.ConfigureTuning(8.25f, 0.35f, 0.75f, 0.6f);
			}
			GetComponent<StackLoadTransfer>()?.RefreshContactSurfaces();
			built = true;
		}

		private static bool PrefersVisualMeshCompound(string propName)
		{
			return Contains(propName, "coffee table", "piano");
		}

		public bool RebuildAfterRuntimeVisualsInstalled()
		{
			if (runtimeVisualRebuildCompleted)
			{
				return false;
			}
			runtimeVisualRebuildCompleted = true;
			ClearGeneratedCollisionForRebuild();
			RebuildCollision();
			return true;
		}

		private void ClearGeneratedCollisionForRebuild()
		{
			Transform transform = ((generatedCollisionRoot != null) ? generatedCollisionRoot : base.transform.Find("Accurate Collision"));
			if (transform != null)
			{
				RetireCollisionRoot(transform);
				DestroyRuntimeObject(transform.gameObject);
			}
			generatedCollisionRoot = null;
			generatedColliders.Clear();
			bounceSurface = null;
			if (envelopeCollider != null)
			{
				envelopeCollider.isTrigger = false;
			}
			built = false;
		}

		private bool TryBuildAuthoredCompound(string propName, Transform collisionRoot)
		{
			if (Contains(propName, "bathtub", "bath tub"))
			{
				BuildBathtub(collisionRoot);
				return true;
			}
			if (Contains(propName, "piano"))
			{
				BuildPiano(collisionRoot);
				return true;
			}
			if (IsStandaloneBarrel(propName))
			{
				BuildBarrel(collisionRoot);
				return true;
			}
			if (Contains(propName, "trampoline"))
			{
				BuildTrampoline(collisionRoot);
				return true;
			}
			if (Contains(propName, "coffee table"))
			{
				BuildCoffeeTable(collisionRoot);
				return true;
			}
			if (Contains(propName, "table", "desk", "workbench", "worktop", "island"))
			{
				BuildTable(collisionRoot);
				return true;
			}
			if (Contains(propName, "sofa", "couch", "loveseat", "chaise"))
			{
				BuildSofa(collisionRoot);
				return true;
			}
			if (Contains(propName, "chair", "stool"))
			{
				BuildChair(collisionRoot);
				return true;
			}
			if (Contains(propName, " bed", "bed ", "bunk", "four poster", "canopy bed"))
			{
				BuildBed(collisionRoot);
				return true;
			}
			return false;
		}

		private void BuildBathtub(Transform root)
		{
			AddBox(root, "Tub Floor", new Vector3(0f, -0.4f, 0f), new Vector3(0.9f, 0.2f, 0.72f));
			AddBox(root, "Tub Left Wall", new Vector3(0f, 0.02f, -0.43f), new Vector3(0.92f, 0.72f, 0.14f));
			AddBox(root, "Tub Right Wall", new Vector3(0f, 0.02f, 0.43f), new Vector3(0.92f, 0.72f, 0.14f));
			AddBox(root, "Tub Front Wall", new Vector3(-0.45f, 0.02f, 0f), new Vector3(0.1f, 0.72f, 0.72f));
			AddBox(root, "Tub Back Wall", new Vector3(0.45f, 0.02f, 0f), new Vector3(0.1f, 0.72f, 0.72f));
		}

		private void BuildPiano(Transform root)
		{
			AddBox(root, "Piano Cabinet", new Vector3(0f, 0.22f, 0.08f), new Vector3(0.94f, 0.56f, 0.76f));
			AddBox(root, "Piano Keyboard", new Vector3(0f, -0.04f, -0.37f), new Vector3(0.96f, 0.16f, 0.24f));
			AddBox(root, "Piano Lower Rail", new Vector3(0f, -0.22f, 0.2f), new Vector3(0.7f, 0.12f, 0.16f));
			AddBox(root, "Piano Leg LF", new Vector3(-0.37f, -0.34f, -0.27f), new Vector3(0.12f, 0.32f, 0.13f));
			AddBox(root, "Piano Leg RF", new Vector3(0.37f, -0.34f, -0.27f), new Vector3(0.12f, 0.32f, 0.13f));
			AddBox(root, "Piano Leg LB", new Vector3(-0.37f, -0.34f, 0.28f), new Vector3(0.12f, 0.32f, 0.13f));
			AddBox(root, "Piano Leg RB", new Vector3(0.37f, -0.34f, 0.28f), new Vector3(0.12f, 0.32f, 0.13f));
			AddBox(root, "Piano Pedal", new Vector3(0f, -0.4f, -0.18f), new Vector3(0.18f, 0.08f, 0.26f));
		}

		private void BuildBarrel(Transform root)
		{
			Vector3 value = new Vector3(envelopeCollider.transform.TransformVector(Vector3.right * envelopeCollider.size.x).magnitude, envelopeCollider.transform.TransformVector(Vector3.up * envelopeCollider.size.y).magnitude, envelopeCollider.transform.TransformVector(Vector3.forward * envelopeCollider.size.z).magnitude);
			int num = LongestAxis(value);
			float axis = GetAxis(envelopeCollider.size, num);
			int axis2 = ((num == 0) ? 1 : 0);
			int axis3 = ((num == 2) ? 1 : 2);
			float num2 = Mathf.Min(GetAxis(value, axis2), GetAxis(value, axis3)) * 0.5f;
			Vector3 value2 = Abs(envelopeCollider.transform.lossyScale);
			float b = Mathf.Max(GetAxis(value2, axis2), GetAxis(value2, axis3));
			float b2 = num2 / Mathf.Max(1E-05f, b);
			GameObject obj = new GameObject("Barrel Capsule");
			obj.layer = base.gameObject.layer;
			obj.transform.SetParent(root, worldPositionStays: false);
			obj.transform.localPosition = envelopeCollider.center;
			CapsuleCollider capsuleCollider = obj.AddComponent<CapsuleCollider>();
			capsuleCollider.direction = num;
			capsuleCollider.center = Vector3.zero;
			capsuleCollider.radius = Mathf.Max(0.001f, b2);
			capsuleCollider.height = Mathf.Max(Mathf.Abs(axis), capsuleCollider.radius * 2f);
			capsuleCollider.sharedMaterial = envelopeCollider.sharedMaterial;
			capsuleCollider.isTrigger = false;
			generatedColliders.Add(capsuleCollider);
		}

		private void BuildTrampoline(Transform root)
		{
			bounceSurface = AddBox(root, "Bouncy Black Mat", new Vector3(0f, 0.31f, 0f), new Vector3(0.72f, 0.1f, 0.72f));
			for (int i = 0; i < 12; i++)
			{
				float num = (float)i * 30f;
				float f = num * (MathF.PI / 180f);
				AddBox(root, $"Trampoline Ring {i + 1:00}", new Vector3(Mathf.Cos(f) * 0.43f, 0.31f, Mathf.Sin(f) * 0.43f), new Vector3(0.12f, 0.13f, 0.28f), Quaternion.Euler(0f, 0f - num, 0f));
			}
			for (int j = 0; j < 6; j++)
			{
				float f2 = (float)j * 60f * (MathF.PI / 180f);
				AddBox(root, $"Trampoline Leg {j + 1:00}", new Vector3(Mathf.Cos(f2) * 0.38f, -0.1f, Mathf.Sin(f2) * 0.38f), new Vector3(0.1f, 0.72f, 0.1f));
			}
		}

		private void BuildTable(Transform root)
		{
			AddBox(root, "Table Top", new Vector3(0f, 0.34f, 0f), new Vector3(0.96f, 0.14f, 0.92f));
			AddFourLegs(root, "Table", 0.39f, 0.35f, -0.1f, 0.74f, 0.1f);
		}

		private void BuildCoffeeTable(Transform root)
		{
			AddBox(root, "Coffee Table Top", new Vector3(0f, 0.45f, 0f), new Vector3(0.98f, 0.1f, 0.96f));
			AddFourLegs(root, "Coffee Table", 0.4f, 0.37f, -0.05f, 0.9f, 0.1f);
		}

		private void BuildChair(Transform root)
		{
			AddBox(root, "Chair Seat", new Vector3(0f, -0.02f, -0.03f), new Vector3(0.78f, 0.16f, 0.72f));
			AddBox(root, "Chair Back", new Vector3(0f, 0.28f, 0.34f), new Vector3(0.78f, 0.54f, 0.12f));
			AddFourLegs(root, "Chair", 0.29f, 0.25f, -0.27f, 0.48f, 0.09f);
		}

		private void BuildSofa(Transform root)
		{
			AddBox(root, "Sofa Base", new Vector3(0f, -0.24f, -0.04f), new Vector3(0.92f, 0.3f, 0.8f));
			AddBox(root, "Sofa Seat", new Vector3(0f, -0.02f, -0.1f), new Vector3(0.72f, 0.18f, 0.62f));
			AddBox(root, "Sofa Back", new Vector3(0f, 0.23f, 0.34f), new Vector3(0.9f, 0.56f, 0.16f));
			AddBox(root, "Sofa Left Arm", new Vector3(-0.43f, 0.05f, -0.02f), new Vector3(0.14f, 0.42f, 0.7f));
			AddBox(root, "Sofa Right Arm", new Vector3(0.43f, 0.05f, -0.02f), new Vector3(0.14f, 0.42f, 0.7f));
		}

		private void BuildBed(Transform root)
		{
			AddBox(root, "Bed Mattress", new Vector3(0f, 0.16f, 0f), new Vector3(0.96f, 0.4f, 0.92f));
			AddBox(root, "Bed Frame", new Vector3(0f, -0.1f, 0f), new Vector3(0.98f, 0.14f, 0.94f));
			AddFourLegs(root, "Bed", 0.41f, 0.38f, -0.34f, 0.36f, 0.1f);
		}

		private void AddFourLegs(Transform root, string prefix, float x, float z, float centerY, float height, float width)
		{
			AddBox(root, prefix + " Leg LF", new Vector3(0f - x, centerY, 0f - z), new Vector3(width, height, width));
			AddBox(root, prefix + " Leg RF", new Vector3(x, centerY, 0f - z), new Vector3(width, height, width));
			AddBox(root, prefix + " Leg LB", new Vector3(0f - x, centerY, z), new Vector3(width, height, width));
			AddBox(root, prefix + " Leg RB", new Vector3(x, centerY, z), new Vector3(width, height, width));
		}

		private List<Collider> CaptureExistingChildColliders()
		{
			List<Collider> list = new List<Collider>();
			Rigidbody component = GetComponent<Rigidbody>();
			Collider[] componentsInChildren = GetComponentsInChildren<Collider>(includeInactive: true);
			foreach (Collider collider in componentsInChildren)
			{
				if (!(collider == null) && !(collider == envelopeCollider) && collider.enabled && collider.gameObject.activeInHierarchy && !collider.isTrigger && !(collider.attachedRigidbody != component) && !collider.transform.IsChildOf(generatedCollisionRoot))
				{
					if (collider.sharedMaterial == null)
					{
						collider.sharedMaterial = envelopeCollider.sharedMaterial;
					}
					list.Add(collider);
					generatedColliders.Add(collider);
				}
			}
			return list;
		}

		private bool BuildAutomaticMeshPartCompound(Transform collisionRoot, IReadOnlyList<Collider> existingSolids)
		{
			Rigidbody component = GetComponent<Rigidbody>();
			MeshFilter[] componentsInChildren = GetComponentsInChildren<MeshFilter>(includeInactive: true);
			List<MeshCandidate> list = new List<MeshCandidate>(componentsInChildren.Length);
			foreach (MeshFilter meshFilter in componentsInChildren)
			{
				if (meshFilter == null || meshFilter.sharedMesh == null || meshFilter.transform.IsChildOf(collisionRoot) || meshFilter.GetComponentInParent<Rigidbody>() != component)
				{
					continue;
				}
				Renderer component2 = meshFilter.GetComponent<Renderer>();
				if (!(component2 == null) && component2.enabled && !component2.forceRenderingOff && component2.gameObject.activeInHierarchy && !IsCoveredByExistingSolid(component2.bounds, existingSolids))
				{
					Vector3 size = component2.bounds.size;
					if (!(Mathf.Max(size.x, Mathf.Max(size.y, size.z)) < 0.018f))
					{
						float volume = Mathf.Max(0.018f, size.x) * Mathf.Max(0.018f, size.y) * Mathf.Max(0.018f, size.z);
						list.Add(new MeshCandidate(meshFilter, component2, volume));
					}
				}
			}
			list.Sort((MeshCandidate left, MeshCandidate right) => right.Volume.CompareTo(left.Volume));
			int num = Mathf.Min(32, list.Count);
			bool result = false;
			for (int num2 = 0; num2 < num; num2++)
			{
				if (BuildAutomaticPart(collisionRoot, list[num2]))
				{
					result = true;
				}
			}
			return result;
		}

		private bool BuildAutomaticPart(Transform collisionRoot, MeshCandidate candidate)
		{
			Mesh sharedMesh = candidate.Filter.sharedMesh;
			if (sharedMesh == null)
			{
				return false;
			}
			Transform transform = CreateMeshCollisionProxy(collisionRoot, candidate.Filter.transform);
			if (HasUsableConvexSource(sharedMesh))
			{
				MeshCollider meshCollider = transform.gameObject.AddComponent<MeshCollider>();
				meshCollider.sharedMesh = sharedMesh;
				meshCollider.convex = true;
				meshCollider.sharedMaterial = envelopeCollider.sharedMaterial;
				meshCollider.isTrigger = false;
				Physics.SyncTransforms();
				if (IsUsableGeneratedConvex(meshCollider, sharedMesh, candidate.Renderer))
				{
					generatedColliders.Add(meshCollider);
					return true;
				}
				meshCollider.enabled = false;
				DestroyRuntimeObject(meshCollider);
			}
			BoxCollider boxCollider = AddLocalMeshBoundsFallback(transform, sharedMesh, candidate.Renderer);
			if (boxCollider != null)
			{
				generatedColliders.Add(boxCollider);
				return true;
			}
			transform.gameObject.SetActive(value: false);
			DestroyRuntimeObject(transform.gameObject);
			return false;
		}

		private Transform CreateMeshCollisionProxy(Transform collisionRoot, Transform source)
		{
			List<Transform> list = new List<Transform>();
			Transform transform = source;
			while (transform != null && transform != base.transform)
			{
				list.Add(transform);
				transform = transform.parent;
			}
			Transform transform2 = collisionRoot;
			for (int num = list.Count - 1; num >= 0; num--)
			{
				Transform transform3 = list[num];
				GameObject obj = new GameObject((num == 0) ? (source.name + " Collision") : (transform3.name + " Collision Transform"));
				obj.layer = base.gameObject.layer;
				obj.transform.SetParent(transform2, worldPositionStays: false);
				obj.transform.localPosition = transform3.localPosition;
				obj.transform.localRotation = transform3.localRotation;
				obj.transform.localScale = transform3.localScale;
				transform2 = obj.transform;
			}
			if (list.Count > 0)
			{
				return transform2;
			}
			GameObject obj2 = new GameObject(source.name + " Collision");
			obj2.layer = base.gameObject.layer;
			obj2.transform.SetParent(collisionRoot, worldPositionStays: false);
			return obj2.transform;
		}

		private BoxCollider AddLocalMeshBoundsFallback(Transform proxy, Mesh mesh, Renderer renderer)
		{
			if (!TryResolveLocalBounds(proxy, mesh, renderer, out var localBounds))
			{
				return null;
			}
			Vector3 vector = new Vector3(LocalDistanceForWorldSize(proxy, Vector3.right, 0.018f), LocalDistanceForWorldSize(proxy, Vector3.up, 0.018f), LocalDistanceForWorldSize(proxy, Vector3.forward, 0.018f));
			Vector3 vector2 = new Vector3(Mathf.Max(Mathf.Abs(localBounds.size.x), vector.x), Mathf.Max(Mathf.Abs(localBounds.size.y), vector.y), Mathf.Max(Mathf.Abs(localBounds.size.z), vector.z));
			if (!IsFinite(localBounds.center) || !IsFinite(vector2))
			{
				return null;
			}
			BoxCollider boxCollider = proxy.gameObject.AddComponent<BoxCollider>();
			boxCollider.center = localBounds.center;
			boxCollider.size = vector2;
			boxCollider.sharedMaterial = envelopeCollider.sharedMaterial;
			boxCollider.isTrigger = false;
			return boxCollider;
		}

		private static bool TryResolveLocalBounds(Transform proxy, Mesh mesh, Renderer renderer, out Bounds localBounds)
		{
			localBounds = mesh.bounds;
			if (IsFinite(localBounds.center) && IsFinite(localBounds.size))
			{
				return true;
			}
			if (renderer == null || !IsFinite(renderer.bounds.center) || !IsFinite(renderer.bounds.size))
			{
				return false;
			}
			Bounds bounds = renderer.bounds;
			bool flag = false;
			for (int i = 0; i < 8; i++)
			{
				Vector3 position = new Vector3(((i & 1) == 0) ? bounds.min.x : bounds.max.x, ((i & 2) == 0) ? bounds.min.y : bounds.max.y, ((i & 4) == 0) ? bounds.min.z : bounds.max.z);
				Vector3 vector = proxy.InverseTransformPoint(position);
				if (!flag)
				{
					localBounds = new Bounds(vector, Vector3.zero);
					flag = true;
				}
				else
				{
					localBounds.Encapsulate(vector);
				}
			}
			return flag;
		}

		private static bool HasUsableConvexSource(Mesh mesh)
		{
			if (mesh == null || mesh.vertexCount < 4 || !IsFinite(mesh.bounds.center) || !IsFinite(mesh.bounds.size))
			{
				return false;
			}
			Vector3 size = mesh.bounds.size;
			float num = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
			if (num <= 1E-05f || Mathf.Min(size.x, Mathf.Min(size.y, size.z)) <= num * 1E-05f)
			{
				return false;
			}
			if (!mesh.isReadable)
			{
				return true;
			}
			Vector3[] vertices = mesh.vertices;
			Vector3 vector = vertices[0];
			Vector3 vector2 = vector;
			float num2 = 0f;
			for (int i = 1; i < vertices.Length; i++)
			{
				float sqrMagnitude = (vertices[i] - vector).sqrMagnitude;
				if (!(sqrMagnitude <= num2))
				{
					num2 = sqrMagnitude;
					vector2 = vertices[i];
				}
			}
			if (num2 <= num * num * 1E-08f)
			{
				return false;
			}
			Vector3 lhs = vector2 - vector;
			Vector3 lhs2 = Vector3.zero;
			float num3 = 0f;
			for (int j = 1; j < vertices.Length; j++)
			{
				Vector3 vector3 = Vector3.Cross(lhs, vertices[j] - vector);
				if (!(vector3.sqrMagnitude <= num3))
				{
					num3 = vector3.sqrMagnitude;
					lhs2 = vector3;
				}
			}
			if (num3 <= num * num * num * num * 1E-08f)
			{
				return false;
			}
			float num4 = 0f;
			for (int k = 1; k < vertices.Length; k++)
			{
				num4 = Mathf.Max(num4, Mathf.Abs(Vector3.Dot(lhs2, vertices[k] - vector)));
			}
			return num4 > num * num * num * 1E-05f;
		}

		private static bool IsUsableGeneratedConvex(MeshCollider collider, Mesh expectedMesh, Renderer sourceRenderer)
		{
			if (collider == null || !collider.enabled || !collider.convex || collider.sharedMesh == null || collider.sharedMesh != expectedMesh)
			{
				return false;
			}
			Bounds bounds = collider.bounds;
			if (!IsFinite(bounds.center) || !IsFinite(bounds.size) || Mathf.Min(bounds.size.x, Mathf.Min(bounds.size.y, bounds.size.z)) <= 1E-05f)
			{
				return false;
			}
			if (sourceRenderer == null)
			{
				return true;
			}
			Bounds bounds2 = sourceRenderer.bounds;
			if (!IsFinite(bounds2.center) || !IsFinite(bounds2.size))
			{
				return false;
			}
			float num = Mathf.Max(0.018f, Mathf.Max(bounds2.size.x, Mathf.Max(bounds2.size.y, bounds2.size.z)) * 0.02f);
			if (bounds.min.x <= bounds2.min.x + num && bounds.min.y <= bounds2.min.y + num && bounds.min.z <= bounds2.min.z + num && bounds.max.x >= bounds2.max.x - num && bounds.max.y >= bounds2.max.y - num)
			{
				return bounds.max.z >= bounds2.max.z - num;
			}
			return false;
		}

		private static bool IsCoveredByExistingSolid(Bounds visibleBounds, IReadOnlyList<Collider> existingSolids)
		{
			for (int i = 0; i < existingSolids.Count; i++)
			{
				Collider collider = existingSolids[i];
				if (!(collider == null) && collider.enabled)
				{
					Bounds bounds = collider.bounds;
					if (bounds.min.x <= visibleBounds.min.x + 0.009f && bounds.min.y <= visibleBounds.min.y + 0.009f && bounds.min.z <= visibleBounds.min.z + 0.009f && bounds.max.x >= visibleBounds.max.x - 0.009f && bounds.max.y >= visibleBounds.max.y - 0.009f && bounds.max.z >= visibleBounds.max.z - 0.009f)
					{
						return true;
					}
				}
			}
			return false;
		}

		private Transform CreateCollisionRoot()
		{
			Transform transform = base.transform.Find("Accurate Collision");
			if (transform != null)
			{
				RetireCollisionRoot(transform);
				DestroyRuntimeObject(transform.gameObject);
			}
			GameObject gameObject = new GameObject("Accurate Collision");
			gameObject.layer = base.gameObject.layer;
			gameObject.transform.SetParent(base.transform, worldPositionStays: false);
			generatedCollisionRoot = gameObject.transform;
			return generatedCollisionRoot;
		}

		private static void RetireCollisionRoot(Transform collisionRoot)
		{
			if (collisionRoot == null)
			{
				return;
			}
			Collider[] componentsInChildren = collisionRoot.GetComponentsInChildren<Collider>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				if (componentsInChildren[i] != null)
				{
					componentsInChildren[i].enabled = false;
				}
			}
			collisionRoot.name = "Accurate Collision (Retired)";
			collisionRoot.SetParent(null, worldPositionStays: true);
			collisionRoot.gameObject.SetActive(value: false);
		}

		private BoxCollider AddBox(Transform root, string partName, Vector3 normalizedCenter, Vector3 normalizedSize, Quaternion rotation = default(Quaternion))
		{
			GameObject obj = new GameObject(partName);
			obj.layer = base.gameObject.layer;
			obj.transform.SetParent(root, worldPositionStays: false);
			obj.transform.localPosition = envelopeCollider.center + Vector3.Scale(normalizedCenter, envelopeCollider.size);
			obj.transform.localRotation = ((rotation == default(Quaternion)) ? Quaternion.identity : rotation);
			BoxCollider boxCollider = obj.AddComponent<BoxCollider>();
			boxCollider.size = Vector3.Scale(normalizedSize, envelopeCollider.size);
			boxCollider.sharedMaterial = envelopeCollider.sharedMaterial;
			boxCollider.isTrigger = false;
			generatedColliders.Add(boxCollider);
			return boxCollider;
		}

		private static bool KeepsSolidEnvelope(string propName)
		{
			return Contains(propName, "mattress", "crate", "carton", "cardboard", "box", "trunk", "chest", "cabinet", "wardrobe", "dresser", "locker", "refrigerator", "fridge", "vending", "aquarium", "television", " led tv", "module", "sandbag", "bin", "storage tote", "appliance", "table top", "table leaf", "desk top", "console table top", "worktop", "countertop", "plywood", "sheet", "panel", "board", "beam", "rail", "slat", "crossbar", "bedside");
		}

		private static bool IsStandaloneBarrel(string propName)
		{
			if (!Contains(propName, "barrel", "drum"))
			{
				return false;
			}
			return !Contains(propName, "pallet", "stack", "rack", "bundle", "pile", "group");
		}

		private static bool Contains(string value, params string[] tokens)
		{
			for (int i = 0; i < tokens.Length; i++)
			{
				if (value.IndexOf(tokens[i], StringComparison.OrdinalIgnoreCase) >= 0)
				{
					return true;
				}
			}
			return false;
		}

		private static string NormalizePropName(string value)
		{
			if (!string.IsNullOrEmpty(value))
			{
				return value.Replace('_', ' ').Replace('-', ' ');
			}
			return string.Empty;
		}

		private static Vector3 Abs(Vector3 value)
		{
			return new Vector3(Mathf.Abs(value.x), Mathf.Abs(value.y), Mathf.Abs(value.z));
		}

		private static int LongestAxis(Vector3 value)
		{
			if (value.y >= value.x && value.y >= value.z)
			{
				return 1;
			}
			if (!(value.z >= value.x))
			{
				return 0;
			}
			return 2;
		}

		private static float GetAxis(Vector3 value, int axis)
		{
			return axis switch
			{
				1 => value.y, 
				0 => value.x, 
				_ => value.z, 
			};
		}

		private static float LocalDistanceForWorldSize(Transform transform, Vector3 localAxis, float worldSize)
		{
			float magnitude = transform.TransformVector(localAxis).magnitude;
			return worldSize / Mathf.Max(1E-05f, magnitude);
		}

		private static bool IsFinite(Vector3 value)
		{
			if (float.IsFinite(value.x) && float.IsFinite(value.y))
			{
				return float.IsFinite(value.z);
			}
			return false;
		}

		private static void DestroyRuntimeObject(UnityEngine.Object target)
		{
			if (!(target == null))
			{
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(target);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(target);
				}
			}
		}
	}
}
