using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	internal sealed class ShredderGhostMaterials : MonoBehaviour
	{
		private Renderer[] renderers;

		private Material[][] slots;

		private Material appliedMaterial;

		public void Apply(Material material)
		{
			Renderer[] componentsInChildren = GetComponentsInChildren<Renderer>(includeInactive: true);
			bool flag = renderers == null || renderers.Length != componentsInChildren.Length;
			if (!flag)
			{
				for (int i = 0; i < componentsInChildren.Length; i++)
				{
					if (renderers[i] != componentsInChildren[i])
					{
						flag = true;
						break;
					}
				}
			}
			if (flag)
			{
				renderers = componentsInChildren;
				slots = new Material[renderers.Length][];
				for (int j = 0; j < renderers.Length; j++)
				{
					slots[j] = renderers[j].sharedMaterials;
				}
				appliedMaterial = null;
			}
			if (appliedMaterial == material)
			{
				return;
			}
			for (int k = 0; k < renderers.Length; k++)
			{
				Renderer renderer = renderers[k];
				if (!(renderer == null))
				{
					Material[] array = slots[k];
					for (int l = 0; l < array.Length; l++)
					{
						array[l] = material;
					}
					renderer.sharedMaterials = array;
				}
			}
			appliedMaterial = material;
		}
	}
}
