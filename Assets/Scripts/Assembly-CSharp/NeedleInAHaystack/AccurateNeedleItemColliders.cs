using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	public static class AccurateNeedleItemColliders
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

		public const string CollisionRootName = "Accurate Needle Item Collision";

		private const int MaximumMeshParts = 32;

		private const int MaximumSafeConvexSourceVertices = 128;

		private const float MinimumWorldPartSize = 0.008f;

		public static int Rebuild(GameObject actor, Collider interactionEnvelope, Transform visibleRoot)
		{
			if (actor == null || interactionEnvelope == null || visibleRoot == null)
			{
				return 0;
			}
			Clear(actor, interactionEnvelope, restoreSolidEnvelope: false);
			GameObject gameObject = new GameObject("Accurate Needle Item Collision");
			gameObject.layer = actor.layer;
			Transform transform = gameObject.transform;
			transform.SetParent(actor.transform, worldPositionStays: false);
			MeshFilter[] componentsInChildren = visibleRoot.GetComponentsInChildren<MeshFilter>(includeInactive: true);
			List<MeshCandidate> list = new List<MeshCandidate>(Mathf.Min(componentsInChildren.Length, 32));
			foreach (MeshFilter meshFilter in componentsInChildren)
			{
				if (meshFilter == null || meshFilter.sharedMesh == null || !meshFilter.gameObject.activeInHierarchy)
				{
					continue;
				}
				Renderer component = meshFilter.GetComponent<Renderer>();
				if (!(component == null) && component.enabled && !component.forceRenderingOff)
				{
					Vector3 size = component.bounds.size;
					float num = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
					if (IsFinite(size) && !(num < 0.008f))
					{
						float volume = Mathf.Max(size.x, 0.008f) * Mathf.Max(size.y, 0.008f) * Mathf.Max(size.z, 0.008f);
						list.Add(new MeshCandidate(meshFilter, component, volume));
					}
				}
			}
			list.Sort((MeshCandidate left, MeshCandidate right) => right.Volume.CompareTo(left.Volume));
			int num2 = 0;
			int num3 = Mathf.Min(list.Count, 32);
			for (int num4 = 0; num4 < num3; num4++)
			{
				if (TryAddMeshPart(actor.transform, transform, interactionEnvelope, list[num4]))
				{
					num2++;
				}
			}
			if (num2 > 0)
			{
				interactionEnvelope.isTrigger = true;
				RefreshMassProperties(actor);
				return num2;
			}
			RetireRoot(transform);
			DestroyRuntimeObject(gameObject);
			interactionEnvelope.isTrigger = false;
			RefreshMassProperties(actor);
			return 0;
		}

		public static void Clear(GameObject actor, Collider interactionEnvelope, bool restoreSolidEnvelope = true)
		{
			if (!(actor == null))
			{
				Transform transform = actor.transform.Find("Accurate Needle Item Collision");
				if (transform != null)
				{
					RetireRoot(transform);
					DestroyRuntimeObject(transform.gameObject);
				}
				if (restoreSolidEnvelope && interactionEnvelope != null)
				{
					interactionEnvelope.isTrigger = false;
				}
				if (restoreSolidEnvelope)
				{
					RefreshMassProperties(actor);
				}
			}
		}

		private static bool TryAddMeshPart(Transform actor, Transform collisionRoot, Collider interactionEnvelope, MeshCandidate candidate)
		{
			Mesh sharedMesh = candidate.Filter.sharedMesh;
			if (sharedMesh == null)
			{
				return false;
			}
			Transform transform = MirrorTransformChain(actor, collisionRoot, candidate.Filter.transform);
			if (HasVolumetricBounds(sharedMesh) && sharedMesh.vertexCount <= 128)
			{
				MeshCollider meshCollider = transform.gameObject.AddComponent<MeshCollider>();
				meshCollider.sharedMesh = sharedMesh;
				meshCollider.convex = true;
				meshCollider.sharedMaterial = interactionEnvelope.sharedMaterial;
				meshCollider.isTrigger = false;
				Physics.SyncTransforms();
				if (IsUsable(meshCollider, candidate.Renderer))
				{
					return true;
				}
				meshCollider.enabled = false;
				DestroyRuntimeObject(meshCollider);
			}
			Bounds bounds = sharedMesh.bounds;
			if (!IsFinite(bounds.center) || !IsFinite(bounds.size))
			{
				transform.gameObject.SetActive(value: false);
				DestroyRuntimeObject(transform.gameObject);
				return false;
			}
			Vector3 vector = new Vector3(LocalDistanceForWorldSize(transform, Vector3.right, 0.008f), LocalDistanceForWorldSize(transform, Vector3.up, 0.008f), LocalDistanceForWorldSize(transform, Vector3.forward, 0.008f));
			BoxCollider boxCollider = transform.gameObject.AddComponent<BoxCollider>();
			boxCollider.center = bounds.center;
			boxCollider.size = new Vector3(Mathf.Max(Mathf.Abs(bounds.size.x), vector.x), Mathf.Max(Mathf.Abs(bounds.size.y), vector.y), Mathf.Max(Mathf.Abs(bounds.size.z), vector.z));
			boxCollider.sharedMaterial = interactionEnvelope.sharedMaterial;
			boxCollider.isTrigger = false;
			return true;
		}

		private static Transform MirrorTransformChain(Transform actor, Transform collisionRoot, Transform source)
		{
			List<Transform> list = new List<Transform>();
			Transform transform = source;
			while (transform != null && transform != actor)
			{
				list.Add(transform);
				transform = transform.parent;
			}
			Transform transform2 = collisionRoot;
			for (int num = list.Count - 1; num >= 0; num--)
			{
				Transform transform3 = list[num];
				GameObject gameObject = new GameObject((num == 0) ? (source.name + " Collision") : (transform3.name + " Collision Transform"));
				gameObject.layer = actor.gameObject.layer;
				gameObject.transform.SetParent(transform2, worldPositionStays: false);
				gameObject.transform.localPosition = transform3.localPosition;
				gameObject.transform.localRotation = transform3.localRotation;
				gameObject.transform.localScale = transform3.localScale;
				transform2 = gameObject.transform;
			}
			return transform2;
		}

		private static bool HasVolumetricBounds(Mesh mesh)
		{
			if (mesh == null || mesh.vertexCount < 4 || !IsFinite(mesh.bounds.center) || !IsFinite(mesh.bounds.size))
			{
				return false;
			}
			Vector3 size = mesh.bounds.size;
			float num = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
			if (num > 1E-05f)
			{
				return Mathf.Min(size.x, Mathf.Min(size.y, size.z)) > num * 1E-05f;
			}
			return false;
		}

		private static bool IsUsable(MeshCollider collider, Renderer renderer)
		{
			if (collider == null || !collider.enabled || !collider.convex || collider.sharedMesh == null)
			{
				return false;
			}
			Bounds bounds = collider.bounds;
			if (!IsFinite(bounds.center) || !IsFinite(bounds.size) || Mathf.Min(bounds.size.x, Mathf.Min(bounds.size.y, bounds.size.z)) <= 1E-05f)
			{
				return false;
			}
			if (renderer == null)
			{
				return true;
			}
			Bounds bounds2 = renderer.bounds;
			float num = Mathf.Max(0.008f, Mathf.Max(bounds2.size.x, Mathf.Max(bounds2.size.y, bounds2.size.z)) * 0.025f);
			if (bounds.min.x <= bounds2.min.x + num && bounds.min.y <= bounds2.min.y + num && bounds.min.z <= bounds2.min.z + num && bounds.max.x >= bounds2.max.x - num && bounds.max.y >= bounds2.max.y - num)
			{
				return bounds.max.z >= bounds2.max.z - num;
			}
			return false;
		}

		private static float LocalDistanceForWorldSize(Transform transform, Vector3 localAxis, float worldSize)
		{
			float magnitude = transform.TransformVector(localAxis).magnitude;
			return worldSize / Mathf.Max(1E-05f, magnitude);
		}

		private static void RetireRoot(Transform root)
		{
			Collider[] componentsInChildren = root.GetComponentsInChildren<Collider>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				if (componentsInChildren[i] != null)
				{
					componentsInChildren[i].enabled = false;
				}
			}
			root.name = "Accurate Needle Item Collision (Retired)";
			root.SetParent(null, worldPositionStays: true);
			root.gameObject.SetActive(value: false);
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

		private static void RefreshMassProperties(GameObject actor)
		{
			Rigidbody rigidbody = ((actor != null) ? actor.GetComponent<Rigidbody>() : null);
			if (!(rigidbody == null))
			{
				rigidbody.ResetCenterOfMass();
				rigidbody.ResetInertiaTensor();
			}
		}

		private static bool IsFinite(Vector3 value)
		{
			if (float.IsFinite(value.x) && float.IsFinite(value.y))
			{
				return float.IsFinite(value.z);
			}
			return false;
		}
	}
}
