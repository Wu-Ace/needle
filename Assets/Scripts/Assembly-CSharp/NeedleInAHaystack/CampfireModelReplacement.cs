using UnityEngine;

namespace NeedleInAHaystack
{
	public static class CampfireModelReplacement
	{
		public static void Apply(Transform fire)
		{
			if (fire == null || fire.Find("Stylized campfire") != null)
			{
				return;
			}
			GameObject gameObject = global::RecoveryArt.LoadModel("Automation/Campfire");
			if (gameObject == null)
			{
				return;
			}
			Transform transform = ((fire.parent != null) ? fire.parent.Find("Campfire Model") : null);
			if (transform != null)
			{
				Renderer[] componentsInChildren = transform.GetComponentsInChildren<Renderer>(includeInactive: true);
				for (int i = 0; i < componentsInChildren.Length; i++)
				{
					componentsInChildren[i].enabled = false;
				}
			}
			MeshRenderer[] componentsInChildren2 = fire.GetComponentsInChildren<MeshRenderer>(includeInactive: true);
			foreach (MeshRenderer meshRenderer in componentsInChildren2)
			{
				if (meshRenderer.GetComponentInParent<CampfireParticleRig>() == null && meshRenderer.GetComponentInParent<AuthoredParticleBurst>() == null)
				{
					meshRenderer.enabled = false;
				}
			}
			GameObject gameObject2 = Object.Instantiate(gameObject, fire, worldPositionStays: false);
			gameObject2.name = "Stylized campfire";
			Collider[] componentsInChildren3 = gameObject2.GetComponentsInChildren<Collider>();
			for (int i = 0; i < componentsInChildren3.Length; i++)
			{
				Object.Destroy(componentsInChildren3[i]);
			}
		}
	}
}
