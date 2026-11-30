using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class TerrainTreeRemoval
	{
		internal static int CollisionFreePrototype(TreePrototype[] prototypes)
		{
			if (prototypes == null)
			{
				return -1;
			}
			for (int i = 0; i < prototypes.Length; i++)
			{
				GameObject gameObject = prototypes[i]?.prefab;
				if (gameObject == null)
				{
					continue;
				}
				bool flag = false;
				Collider[] componentsInChildren = gameObject.GetComponentsInChildren<Collider>(includeInactive: true);
				for (int j = 0; j < componentsInChildren.Length; j++)
				{
					if (!componentsInChildren[j].isTrigger)
					{
						flag = true;
						break;
					}
				}
				if (!flag)
				{
					return i;
				}
			}
			return -1;
		}

		internal static TreeInstance Removed(TreeInstance tree, int collisionFreePrototype)
		{
			tree.widthScale = (tree.heightScale = 0f);
			if (collisionFreePrototype >= 0)
			{
				tree.prototypeIndex = collisionFreePrototype;
			}
			return tree;
		}

		internal static void Apply(Terrain terrain, TerrainData runtime, TreeInstance[] instances, int collisionFreePrototype, int changedIndex = -1)
		{
			if (!(runtime == null) && instances != null)
			{
				if (collisionFreePrototype < 0 && changedIndex >= 0)
				{
					runtime.SetTreeInstance(changedIndex, instances[changedIndex]);
				}
				else
				{
					runtime.SetTreeInstances(instances, snapToHeightmap: false);
				}
				if (terrain != null && terrain.TryGetComponent<TerrainCollider>(out var component) && component.terrainData == runtime)
				{
					component.terrainData = null;
					component.terrainData = runtime;
				}
			}
		}
	}
}
