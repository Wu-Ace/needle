using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class LooseHayClearControl : MonoBehaviour
	{
		private static readonly RaycastHit[] Hits = new RaycastHit[128];

		private static readonly Color ButtonColor = new Color(0.95f, 0.72f, 0.08f, 1f);

		public HaystackDirector Director { get; private set; }

		public string Action => "Clear hay";

		public void Configure(HaystackDirector director)
		{
			Director = director;
		}

		internal void ApplyButtonTint()
		{
			ApplyButtonTint(base.transform, ButtonColor);
		}

		internal static void ApplyButtonTint(Transform root, Color color)
		{
			MaterialPropertyBlock materialPropertyBlock = new MaterialPropertyBlock();
			Renderer[] componentsInChildren = root.GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer in componentsInChildren)
			{
				Material[] sharedMaterials = renderer.sharedMaterials;
				for (int j = 0; j < sharedMaterials.Length; j++)
				{
					Material material = sharedMaterials[j];
					if (!(material == null) && material.name.IndexOf("button", StringComparison.OrdinalIgnoreCase) >= 0 && material.name.IndexOf("base", StringComparison.OrdinalIgnoreCase) < 0)
					{
						renderer.GetPropertyBlock(materialPropertyBlock, j);
						materialPropertyBlock.SetColor("_BaseColor", color);
						materialPropertyBlock.SetColor("_Color", color);
						renderer.SetPropertyBlock(materialPropertyBlock, j);
					}
				}
			}
		}

		public static bool TryGetAimed(PhysicsPlayerController player, out LooseHayClearControl control)
		{
			control = null;
			if (player == null || !player.AcceptGameplayInput || player.ViewCamera == null)
			{
				return false;
			}
			Transform transform = player.ViewCamera.transform;
			if (TryGetAimed(new Ray(transform.position, transform.forward), player.transform, 3.5f, out control))
			{
				return control.Director != null;
			}
			return false;
		}

		internal static bool TryGetAimed(Ray ray, Transform playerRoot, float distance, out LooseHayClearControl control)
		{
			control = null;
			int a = Physics.RaycastNonAlloc(ray, Hits, distance, -1, QueryTriggerInteraction.Ignore);
			a = Mathf.Min(a, Hits.Length);
			float num = float.PositiveInfinity;
			for (int i = 0; i < a; i++)
			{
				RaycastHit raycastHit = Hits[i];
				if (!(raycastHit.collider == null) && (!(playerRoot != null) || !raycastHit.collider.transform.IsChildOf(playerRoot)) && !(raycastHit.distance >= num))
				{
					num = raycastHit.distance;
					control = raycastHit.collider.GetComponentInParent<LooseHayClearControl>();
				}
			}
			return control != null;
		}
	}
}
