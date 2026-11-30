using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class FogExemptPresentation
	{
		internal const int AfterCozyFogQueue = 2950;

		private static readonly int FogExempt = Shader.PropertyToID("_FogExempt");

		private static readonly Dictionary<Material, Material> exemptCopies = new Dictionary<Material, Material>();

		private static readonly List<Material> scratch = new List<Material>();

		internal static void Apply(GameObject root)
		{
			if (root == null)
			{
				return;
			}
			Renderer[] componentsInChildren = root.GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer in componentsInChildren)
			{
				if (renderer is ParticleSystemRenderer || renderer is LineRenderer || renderer is TrailRenderer)
				{
					continue;
				}
				renderer.GetSharedMaterials(scratch);
				bool flag = false;
				for (int j = 0; j < scratch.Count; j++)
				{
					Material material = Resolve(scratch[j]);
					if (!(material == scratch[j]))
					{
						scratch[j] = material;
						flag = true;
					}
				}
				if (flag)
				{
					renderer.SetSharedMaterials(scratch);
				}
				scratch.Clear();
			}
		}

		internal static Material Resolve(Material source)
		{
			if (source == null || !source.HasProperty(FogExempt))
			{
				return source;
			}
			if (source.GetFloat(FogExempt) > 0.5f && source.renderQueue == 2950)
			{
				return source;
			}
			if (exemptCopies.TryGetValue(source, out var value) && value != null)
			{
				return value;
			}
			value = new Material(source)
			{
				name = source.name + " (Fog Exempt)"
			};
			value.SetFloat(FogExempt, 1f);
			value.renderQueue = 2950;
			exemptCopies[source] = value;
			return value;
		}
	}
}
