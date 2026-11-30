using System;
using UnityEngine;

namespace NeedleInAHaystack
{
	public static class AuthoredFenceBoundary
	{
		public static int RetireInteriorWalls(Transform edge)
		{
			if (edge == null)
			{
				return 0;
			}
			int num = 0;
			GameObject[] rootGameObjects = edge.gameObject.scene.GetRootGameObjects();
			Collider[] componentsInChildren;
			for (int i = 0; i < rootGameObjects.Length; i++)
			{
				componentsInChildren = rootGameObjects[i].GetComponentsInChildren<Collider>(includeInactive: true);
				foreach (Collider collider in componentsInChildren)
				{
					if (collider.enabled && collider.gameObject.activeInHierarchy && !collider.isTrigger && collider.name.StartsWith("Fence Safety Wall", StringComparison.Ordinal))
					{
						num++;
					}
				}
			}
			if (num < 8)
			{
				return 0;
			}
			int num2 = 0;
			componentsInChildren = edge.GetComponentsInChildren<Collider>(includeInactive: true);
			foreach (Collider collider2 in componentsInChildren)
			{
				if (collider2.enabled && collider2.name.StartsWith("Edge Wall", StringComparison.Ordinal))
				{
					collider2.enabled = false;
					num2++;
				}
			}
			return num2;
		}
	}
}
