using UnityEngine;

namespace NeedleInAHaystack
{
	public static class ImpactDust
	{
		public static void EmitImpact(Vector3 point, float strength01)
		{
			GameplayVfxRouter.Play(GameplayVfxEvent.ContactPuff, point + Vector3.up * 0.025f, Vector3.up, Mathf.Clamp01(strength01));
		}

		public static void EmitScrape(Vector3 point, Vector3 slideDirection, float strength01)
		{
			Vector3 normal = ((slideDirection.sqrMagnitude > 0.0001f) ? Vector3.Slerp(Vector3.up, slideDirection.normalized, 0.22f) : Vector3.up);
			GameplayVfxRouter.Play(GameplayVfxEvent.ContactPuff, point + Vector3.up * 0.02f, normal, Mathf.Clamp01(strength01) * 0.72f);
		}

		public static void EmitLanding(Vector3 feetPoint, float strength01)
		{
			GameplayVfxRouter.Play(GameplayVfxEvent.PigLandingWave, feetPoint + Vector3.up * 0.025f, Vector3.up, Mathf.Clamp01(strength01));
		}
	}
}
