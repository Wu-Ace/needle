using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack
{
	public static class PlayAreaCeiling
	{
		public const string ObjectName = "Play Area Ceiling";

		internal const float Thickness = 4f;

		internal const float HorizontalMargin = 8f;

		private static readonly List<BoxCollider> Scratch = new List<BoxCollider>();

		private static Collider active;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			active = null;
			Scratch.Clear();
		}

		public static bool Is(Collider collider)
		{
			if (collider != null)
			{
				AuthoredPlayAreaCeiling component;
				if (!(collider == active))
				{
					return collider.TryGetComponent<AuthoredPlayAreaCeiling>(out component);
				}
				return true;
			}
			return false;
		}

		public static BoxCollider Ensure(Scene scene)
		{
			if (!scene.IsValid() || !scene.isLoaded)
			{
				return null;
			}
			GameObject gameObject = null;
			GameObject[] rootGameObjects = scene.GetRootGameObjects();
			foreach (GameObject gameObject2 in rootGameObjects)
			{
				if (gameObject2.name == "Play Area Ceiling")
				{
					gameObject = gameObject2;
					break;
				}
			}
			if (gameObject != null && gameObject.TryGetComponent<AuthoredPlayAreaCeiling>(out var _) && gameObject.TryGetComponent<BoxCollider>(out var component2))
			{
				component2.isTrigger = false;
				active = component2;
				return component2;
			}
			if (!TryMeasure(scene, out var ceiling))
			{
				return null;
			}
			if (gameObject == null)
			{
				gameObject = new GameObject("Play Area Ceiling");
				SceneManager.MoveGameObjectToScene(gameObject, scene);
			}
			gameObject.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
			gameObject.transform.localScale = Vector3.one;
			if (!gameObject.TryGetComponent<BoxCollider>(out var component3))
			{
				component3 = gameObject.AddComponent<BoxCollider>();
			}
			component3.isTrigger = false;
			component3.center = ceiling.center;
			component3.size = ceiling.size;
			active = component3;
			return component3;
		}

		internal static bool TryMeasure(Scene scene, out Bounds ceiling)
		{
			ceiling = default;
			Scratch.Clear();
			List<BoxCollider> list = new List<BoxCollider>();
			GameObject[] rootGameObjects = scene.GetRootGameObjects();
			for (int i = 0; i < rootGameObjects.Length; i++)
			{
				BoxCollider[] componentsInChildren = rootGameObjects[i].GetComponentsInChildren<BoxCollider>(includeInactive: false);
				foreach (BoxCollider boxCollider in componentsInChildren)
				{
					if (boxCollider.enabled && !boxCollider.isTrigger)
					{
						if (boxCollider.name.StartsWith("Fence Safety Wall", StringComparison.Ordinal))
						{
							Scratch.Add(boxCollider);
						}
						else if (boxCollider.name.StartsWith("Edge Wall", StringComparison.Ordinal))
						{
							list.Add(boxCollider);
						}
					}
				}
			}
			return TryMeasure((Scratch.Count >= 8) ? Scratch : list, out ceiling);
		}

		internal static bool TryMeasure(IReadOnlyList<BoxCollider> walls, out Bounds ceiling)
		{
			ceiling = default;
			if (walls == null || walls.Count < 3)
			{
				return false;
			}
			bool flag = false;
			Bounds bounds = default;
			float num = float.PositiveInfinity;
			foreach (BoxCollider wall in walls)
			{
				if (!(wall == null))
				{
					Bounds bounds2 = WorldBounds(wall);
					if (!flag)
					{
						bounds = bounds2;
						flag = true;
					}
					else
					{
						bounds.Encapsulate(bounds2);
					}
					num = Mathf.Min(num, bounds2.max.y);
				}
			}
			if (!flag || !float.IsFinite(num))
			{
				return false;
			}
			ceiling = new Bounds(new Vector3(bounds.center.x, num + 2f, bounds.center.z), new Vector3(bounds.size.x + 16f, 4f, bounds.size.z + 16f));
			return true;
		}

		private static Bounds WorldBounds(BoxCollider box)
		{
			Transform transform = box.transform;
			Vector3 a = box.size * 0.5f;
			Bounds result = new Bounds(transform.TransformPoint(box.center), Vector3.zero);
			for (int i = 0; i < 8; i++)
			{
				result.Encapsulate(transform.TransformPoint(box.center + Vector3.Scale(a, new Vector3(((i & 1) != 0) ? 1 : (-1), ((i & 2) != 0) ? 1 : (-1), ((i & 4) != 0) ? 1 : (-1)))));
			}
			return result;
		}
	}
}
