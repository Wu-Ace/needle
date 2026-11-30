using NeedleInAHaystack.Gameplay;
using UnityEngine;

namespace NeedleInAHaystack
{
	public static class FootstepDust
	{
		public static void Emit(Vector3 groundPoint, Vector3 groundNormal, FootstepSurface surface, bool crouched, bool landing = false)
		{
			if (surface != FootstepSurface.RubberDuck && surface != FootstepSurface.Water)
			{
				GameplayVfxRouter.Play(ResolveEvent(surface), groundPoint, SafeNormal(groundNormal), ResolveIntensity(crouched, landing));
			}
		}

		public static void EmitLanding(Vector3 leftPoint, Vector3 leftNormal, FootstepSurface leftSurface, Vector3 rightPoint, Vector3 rightNormal, FootstepSurface rightSurface, bool crouched)
		{
			float intensity = ResolveIntensity(crouched, landing: true);
			if ((leftSurface != FootstepSurface.RubberDuck && leftSurface != FootstepSurface.Water) || (rightSurface != FootstepSurface.RubberDuck && rightSurface != FootstepSurface.Water))
			{
				if (leftSurface == rightSurface)
				{
					GameplayVfxRouter.PlayPair(ResolveEvent(leftSurface), leftPoint, rightPoint, SafeNormal(leftNormal + rightNormal), intensity);
					return;
				}
				Emit(leftPoint, leftNormal, leftSurface, crouched, landing: true);
				Emit(rightPoint, rightNormal, rightSurface, crouched, landing: true);
			}
		}

		private static GameplayVfxEvent ResolveEvent(FootstepSurface surface)
		{
			if (surface != FootstepSurface.Grass)
			{
				return GameplayVfxEvent.FootstepHardPuff;
			}
			return GameplayVfxEvent.FootstepSoftPuff;
		}

		internal static FootstepSurface ClassifySurface(Collider collider)
		{
			return ClassifySurface(collider, SearchPileModes.IsDuckLevel);
		}

		internal static FootstepSurface ClassifySurface(Collider collider, bool duckLevel)
		{
			if (duckLevel && collider != null && (collider.GetComponentInParent<HayExcavationCollider>() != null || collider.GetComponentInParent<HayPiecePickup>() != null))
			{
				return FootstepSurface.RubberDuck;
			}
			if (collider is TerrainCollider terrainCollider && terrainCollider.terrainData != null)
			{
				return FootstepSurface.Grass;
			}
			if (collider != null && collider.GetComponentInParent<HayExcavationCollider>() != null)
			{
				return FootstepSurface.Grass;
			}
			return FootstepSurface.Default;
		}

		private static float ResolveIntensity(bool crouched, bool landing)
		{
			if (!landing)
			{
				if (!crouched)
				{
					return 0.32f;
				}
				return 0.18f;
			}
			if (!crouched)
			{
				return 0.68f;
			}
			return 0.42f;
		}

		private static Vector3 SafeNormal(Vector3 normal)
		{
			if (!(normal.sqrMagnitude > 0.0001f))
			{
				return Vector3.up;
			}
			return normal.normalized;
		}
	}
}
