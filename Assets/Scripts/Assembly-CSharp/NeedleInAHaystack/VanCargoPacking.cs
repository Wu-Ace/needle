using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal sealed class VanCargoPacking
	{
		private readonly Transform van;

		private readonly List<Bounds> occupied = new List<Bounds>();

		private readonly List<Bounds> surfaces = new List<Bounds>();

		private readonly Bounds interior;

		private const float Gap = 0.035f;

		internal VanCargoPacking(Transform root)
		{
			van = root;
			Bounds item = new Bounds(new Vector3(0f, 1.27f, 0f), new Vector3(3.4f, 0.4f, 6.5f));
			float num = 4.5f;
			BoxCollider[] componentsInChildren = root.GetComponentsInChildren<BoxCollider>(includeInactive: true);
			foreach (BoxCollider boxCollider in componentsInChildren)
			{
				if (boxCollider.enabled && !boxCollider.isTrigger && boxCollider.gameObject.activeInHierarchy)
				{
					Bounds bounds = TransformBounds(new Bounds(boxCollider.center, boxCollider.size), root.worldToLocalMatrix * boxCollider.transform.localToWorldMatrix);
					if (boxCollider.name == "Cargo Floor")
					{
						item = bounds;
					}
					if (boxCollider.name == "Cargo Roof")
					{
						num = bounds.min.y;
					}
					if (boxCollider.name.StartsWith("Shelf Surface"))
					{
						surfaces.Add(bounds);
					}
					occupied.Add(bounds);
				}
			}
			Vector3 vector = item.min + new Vector3(0.16f, item.size.y + 0.035f, 0.3f);
			Vector3 vector2 = item.max + new Vector3(-0.16f, num - item.max.y - 0.035f, -0.3f);
			interior = new Bounds((vector + vector2) * 0.5f, vector2 - vector);
			interior.Expand(0.002f);
			surfaces.Sort((Bounds a, Bounds b) => a.max.y.CompareTo(b.max.y));
			surfaces.Add(item);
		}

		internal bool TryReserve(Bounds model, out Pose pose)
		{
			pose = default;
			foreach (Bounds surface in surfaces)
			{
				for (int i = 0; i < 2; i++)
				{
					Quaternion quaternion = Quaternion.Euler(0f, i * 90, 0f);
					Bounds bounds = TransformBounds(model, Matrix4x4.Rotate(quaternion));
					Vector3 vector = surface.min + new Vector3(0.035f, 0f, 0.035f);
					Vector3 vector2 = surface.max - new Vector3(0.035f, 0f, 0.035f);
					float x = bounds.size.x;
					float z = bounds.size.z;
					if (x > vector2.x - vector.x || z > vector2.z - vector.z)
					{
						continue;
					}
					int num = Mathf.Max(1, Mathf.FloorToInt((vector2.x - vector.x - x) / 0.12f) + 1);
					int num2 = Mathf.Max(1, Mathf.FloorToInt((vector2.z - vector.z - z) / 0.12f) + 1);
					for (int j = 0; j < num2; j++)
					{
						for (int k = 0; k < num; k++)
						{
							Vector3 vector3 = new Vector3(vector2.x - x * 0.5f - (float)k * 0.12f, surface.max.y + 0.035f, vector.z + z * 0.5f + (float)j * 0.12f) - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
							Bounds bounds2 = new Bounds(bounds.center + vector3, bounds.size);
							if (!interior.Contains(bounds2.min) || !interior.Contains(bounds2.max))
							{
								continue;
							}
							Bounds bounds3 = bounds2;
							bounds3.Expand(0.035f);
							bool flag = false;
							foreach (Bounds item in occupied)
							{
								if (bounds3.Intersects(item))
								{
									flag = true;
									break;
								}
							}
							if (!flag)
							{
								occupied.Add(bounds2);
								pose = new Pose(van.TransformPoint(vector3), van.rotation * quaternion);
								return true;
							}
						}
					}
				}
			}
			return false;
		}

		internal static Bounds TransformBounds(Bounds source, Matrix4x4 matrix)
		{
			Bounds result = new Bounds(matrix.MultiplyPoint3x4(source.min), Vector3.zero);
			for (int i = 0; i < 8; i++)
			{
				result.Encapsulate(matrix.MultiplyPoint3x4(new Vector3(((i & 1) == 0) ? source.min.x : source.max.x, ((i & 2) == 0) ? source.min.y : source.max.y, ((i & 4) == 0) ? source.min.z : source.max.z)));
			}
			return result;
		}
	}
}
