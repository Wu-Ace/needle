using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class FarmPropCollisionFitter : MonoBehaviour
	{
		private readonly struct PartBounds
		{
			public readonly Bounds Bounds;

			public readonly float Score;

			public PartBounds(Renderer renderer, Bounds bounds)
			{
				string text = ((renderer != null) ? renderer.name : string.Empty);
				if ((text.Contains("Cylinder", StringComparison.OrdinalIgnoreCase) || text.Contains("Torus", StringComparison.OrdinalIgnoreCase)) && bounds.size.x > 0.001f && bounds.size.z > 0.001f)
				{
					Vector3 size = bounds.size;
					size.x *= 0.72f;
					size.z *= 0.72f;
					bounds.size = size;
				}
				Bounds = bounds;
				Vector3 size2 = bounds.size;
				Score = Mathf.Max(size2.x * size2.y, Mathf.Max(size2.x * size2.z, size2.y * size2.z));
			}
		}

		public const string CollisionRootName = "Fitted Farm Prop Collision";

		public const int MaximumSolidBoxes = 12;

		private const float MinimumRelativePartSpan = 0.055f;

		private const float ColliderPadding = 0.012f;

		private readonly List<Collider> generated = new List<Collider>(12);

		public int GeneratedSolidCount => generated.Count;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
		private static void RegisterSceneDiscovery()
		{
			SceneManager.sceneLoaded -= HandleSceneLoaded;
			SceneManager.sceneLoaded += HandleSceneLoaded;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void FitInitialScene()
		{
			FitLoadedSceneInstances();
		}

		private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
		{
			FitLoadedSceneInstances();
		}

		public static int FitLoadedSceneInstances()
		{
			Transform[] array = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
			int num = 0;
			foreach (Transform transform in array)
			{
				if (IsRelevantFarmPropRoot(transform))
				{
					FarmPropCollisionFitter farmPropCollisionFitter = transform.GetComponent<FarmPropCollisionFitter>();
					if (farmPropCollisionFitter == null)
					{
						farmPropCollisionFitter = transform.gameObject.AddComponent<FarmPropCollisionFitter>();
					}
					farmPropCollisionFitter.RebuildCollision();
					num++;
				}
			}
			return num;
		}

		public static bool IsRelevantFarmPropRoot(Transform candidate)
		{
			if (candidate == null || !candidate.gameObject.activeInHierarchy || IsProtectedHierarchy(candidate))
			{
				return false;
			}
			string text = StripCloneSuffix(candidate.name);
			if (!text.Equals("Chicken Coop", StringComparison.OrdinalIgnoreCase) && !text.Equals("Barn and Silos", StringComparison.OrdinalIgnoreCase) && !text.Equals("Low Poly Barn", StringComparison.OrdinalIgnoreCase) && !text.Equals("Raised Water Tank", StringComparison.OrdinalIgnoreCase))
			{
				return false;
			}
			Transform parent = candidate.parent;
			while (parent != null)
			{
				string text2 = StripCloneSuffix(parent.name);
				if (text2.Equals("Chicken Coop", StringComparison.OrdinalIgnoreCase) || text2.Equals("Barn and Silos", StringComparison.OrdinalIgnoreCase) || text2.Equals("Low Poly Barn", StringComparison.OrdinalIgnoreCase) || text2.Equals("Raised Water Tank", StringComparison.OrdinalIgnoreCase))
				{
					return false;
				}
				parent = parent.parent;
			}
			return candidate.GetComponentInChildren<Renderer>(includeInactive: true) != null;
		}

		private void Awake()
		{
			RebuildCollision();
		}

		[ContextMenu("Rebuild Fitted Farm Collision")]
		public void RebuildCollision()
		{
			ClearGeneratedCollision();
			Renderer[] componentsInChildren = GetComponentsInChildren<Renderer>(includeInactive: true);
			if (IsRaisedWaterTankRoot(base.transform))
			{
				DisableLegacyBlockers();
				RebuildRaisedWaterTankCollision(componentsInChildren);
				return;
			}
			List<PartBounds> list = new List<PartBounds>(componentsInChildren.Length);
			bool flag = false;
			Bounds bounds = default;
			foreach (Renderer renderer in componentsInChildren)
			{
				if (!IsUsableRenderer(renderer))
				{
					continue;
				}
				Bounds bounds2 = TransformBounds(renderer.transform, renderer.localBounds, base.transform);
				if (!(bounds2.size.sqrMagnitude <= 1E-06f))
				{
					list.Add(new PartBounds(renderer, bounds2));
					if (!flag)
					{
						bounds = bounds2;
						flag = true;
					}
					else
					{
						bounds.Encapsulate(bounds2.min);
						bounds.Encapsulate(bounds2.max);
					}
				}
			}
			if (!flag)
			{
				return;
			}
			DisableLegacyBlockers();
			list.Sort((PartBounds left, PartBounds right) => right.Score.CompareTo(left.Score));
			Transform transform = new GameObject("Fitted Farm Prop Collision")
			{
				layer = base.gameObject.layer
			}.transform;
			transform.SetParent(base.transform, worldPositionStays: false);
			float num = Mathf.Max(0.025f, MaxComponent(bounds.size) * 0.055f);
			List<Bounds> list2 = new List<Bounds>(12);
			for (int num2 = 0; num2 < list.Count; num2++)
			{
				if (generated.Count >= 12)
				{
					break;
				}
				Bounds bounds3 = list[num2].Bounds;
				if (!(MaxComponent(bounds3.size) < num) && !IsRedundant(bounds3, list2))
				{
					list2.Add(bounds3);
					AddBox(transform, bounds3, generated.Count + 1);
				}
			}
			if (generated.Count != 0)
			{
				return;
			}
			for (int num3 = 0; num3 < list.Count; num3++)
			{
				if (generated.Count >= 12)
				{
					break;
				}
				Bounds bounds4 = list[num3].Bounds;
				if (!IsRedundant(bounds4, list2))
				{
					list2.Add(bounds4);
					AddBox(transform, bounds4, generated.Count + 1);
				}
			}
		}

		private void RebuildRaisedWaterTankCollision(Renderer[] renderers)
		{
			Transform transform = new GameObject("Fitted Farm Prop Collision")
			{
				layer = base.gameObject.layer
			}.transform;
			transform.SetParent(base.transform, worldPositionStays: true);
			for (int i = 0; i < renderers.Length; i++)
			{
				if (generated.Count >= 12)
				{
					break;
				}
				Renderer renderer = renderers[i];
				if (IsRaisedWaterTankRenderer(renderer))
				{
					GameObject obj = new GameObject($"Tank Surface {generated.Count + 1:00}")
					{
						layer = base.gameObject.layer
					};
					Transform obj2 = obj.transform;
					obj2.SetParent(transform, worldPositionStays: false);
					obj2.position = renderer.bounds.center;
					BoxCollider boxCollider = obj.AddComponent<BoxCollider>();
					boxCollider.center = Vector3.zero;
					boxCollider.size = Vector3.Max(renderer.bounds.size + Vector3.one * 0.024f, Vector3.one * 0.02f);
					boxCollider.isTrigger = false;
					generated.Add(boxCollider);
				}
			}
		}

		private void DisableLegacyBlockers()
		{
			Transform transform = base.transform.Find("Fitted Farm Prop Collision");
			Collider[] componentsInChildren = GetComponentsInChildren<Collider>(includeInactive: true);
			foreach (Collider collider in componentsInChildren)
			{
				if (!(collider == null) && !collider.isTrigger && (!(transform != null) || !collider.transform.IsChildOf(transform)) && !IsProtectedHierarchy(collider.transform) && (collider is MeshCollider || collider is BoxCollider))
				{
					collider.enabled = false;
				}
			}
		}

		private void ClearGeneratedCollision()
		{
			generated.Clear();
			Transform transform = base.transform.Find("Fitted Farm Prop Collision");
			if (!(transform == null))
			{
				transform.gameObject.SetActive(value: false);
				DestroyRuntimeObject(transform.gameObject);
			}
		}

		private void AddBox(Transform root, Bounds bounds, int index)
		{
			GameObject obj = new GameObject($"Major Form {index:00}");
			obj.layer = base.gameObject.layer;
			obj.transform.SetParent(root, worldPositionStays: false);
			BoxCollider boxCollider = obj.AddComponent<BoxCollider>();
			boxCollider.center = bounds.center;
			boxCollider.size = Vector3.Max(bounds.size + Vector3.one * 0.024f, Vector3.one * 0.02f);
			boxCollider.isTrigger = false;
			generated.Add(boxCollider);
		}

		private static bool IsUsableRenderer(Renderer renderer)
		{
			if (renderer != null && renderer.enabled && renderer.gameObject.activeInHierarchy && !renderer.forceRenderingOff && !(renderer is ParticleSystemRenderer) && !(renderer is TrailRenderer) && !(renderer is LineRenderer))
			{
				return !IsProtectedHierarchy(renderer.transform);
			}
			return false;
		}

		private bool IsRaisedWaterTankRenderer(Renderer renderer)
		{
			if (!IsUsableRenderer(renderer) || !(renderer is MeshRenderer))
			{
				return false;
			}
			Transform parent = renderer.transform;
			while (parent != null && parent != base.transform)
			{
				if (StripCloneSuffix(parent.name).Equals("Cube.003", StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
				parent = parent.parent;
			}
			return false;
		}

		private static bool IsRaisedWaterTankRoot(Transform candidate)
		{
			if (candidate != null)
			{
				return StripCloneSuffix(candidate.name).Equals("Raised Water Tank", StringComparison.OrdinalIgnoreCase);
			}
			return false;
		}

		private static bool IsProtectedHierarchy(Transform value)
		{
			Transform transform = value;
			while (transform != null)
			{
				string text = transform.name;
				if (text.Contains("Fence", StringComparison.OrdinalIgnoreCase) || text.Contains("Boundary", StringComparison.OrdinalIgnoreCase) || text.Contains("World Border", StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
				transform = transform.parent;
			}
			return false;
		}

		private static Bounds TransformBounds(Transform source, Bounds sourceBounds, Transform target)
		{
			bool flag = false;
			Bounds result = default;
			for (int i = 0; i < 8; i++)
			{
				Vector3 position = sourceBounds.center + Vector3.Scale(sourceBounds.extents, new Vector3(((i & 1) == 0) ? (-1f) : 1f, ((i & 2) == 0) ? (-1f) : 1f, ((i & 4) == 0) ? (-1f) : 1f));
				position = target.InverseTransformPoint(source.TransformPoint(position));
				if (!flag)
				{
					result = new Bounds(position, Vector3.zero);
					flag = true;
				}
				else
				{
					result.Encapsulate(position);
				}
			}
			return result;
		}

		private static bool IsRedundant(Bounds candidate, IReadOnlyList<Bounds> accepted)
		{
			Vector3 lhs = candidate.size * 0.08f;
			Bounds bounds = candidate;
			bounds.Expand(-Vector3.Min(lhs, candidate.size * 0.45f));
			for (int i = 0; i < accepted.Count; i++)
			{
				Bounds bounds2 = accepted[i];
				if (bounds2.Contains(bounds.min) && bounds2.Contains(bounds.max))
				{
					return true;
				}
				Vector3 vector = Vector3.Min(candidate.max, bounds2.max) - Vector3.Max(candidate.min, bounds2.min);
				if (!(vector.x <= 0f) && !(vector.y <= 0f) && !(vector.z <= 0f))
				{
					float num = vector.x * vector.y * vector.z;
					float a = candidate.size.x * candidate.size.y * candidate.size.z;
					float b = bounds2.size.x * bounds2.size.y * bounds2.size.z;
					if (num >= Mathf.Min(a, b) * 0.58f)
					{
						return true;
					}
				}
			}
			return false;
		}

		private static float MaxComponent(Vector3 value)
		{
			return Mathf.Max(Mathf.Abs(value.x), Mathf.Max(Mathf.Abs(value.y), Mathf.Abs(value.z)));
		}

		private static string StripCloneSuffix(string value)
		{
			if (string.IsNullOrWhiteSpace(value))
			{
				return string.Empty;
			}
			int num = value.LastIndexOf(" (", StringComparison.Ordinal);
			if (num < 0 || !value.EndsWith(")", StringComparison.Ordinal))
			{
				return value.Trim();
			}
			if (!int.TryParse(value.Substring(num + 2, value.Length - num - 3), out var _))
			{
				return value.Trim();
			}
			return value.Substring(0, num).Trim();
		}

		private static void DestroyRuntimeObject(UnityEngine.Object value)
		{
			if (!(value == null))
			{
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(value);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(value);
				}
			}
		}
	}
}
