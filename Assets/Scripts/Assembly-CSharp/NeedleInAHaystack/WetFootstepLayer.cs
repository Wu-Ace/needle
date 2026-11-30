using System;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal sealed class WetFootstepLayer : MonoBehaviour
	{
		private static readonly RaycastHit[] GroundHits = new RaycastHit[10];

		private ProceduralCrewLocomotion locomotion;

		private WorldAtmospherePolish coordinator;

		private void Awake()
		{
			locomotion = GetComponent<ProceduralCrewLocomotion>();
		}

		private void OnEnable()
		{
			if (locomotion == null)
			{
				locomotion = GetComponent<ProceduralCrewLocomotion>();
			}
			if (locomotion != null)
			{
				locomotion.FootPlanted += HandleFootPlanted;
			}
		}

		private void OnDisable()
		{
			if (locomotion != null)
			{
				locomotion.FootPlanted -= HandleFootPlanted;
			}
		}

		public void SetCoordinator(WorldAtmospherePolish value)
		{
			coordinator = value;
		}

		private void HandleFootPlanted(HandSide side, Vector3 footPosition)
		{
			if (coordinator == null || coordinator.CurrentRainStrength < 0.08f)
			{
				return;
			}
			int num = Physics.RaycastNonAlloc(footPosition + Vector3.up * 0.28f, Vector3.down, GroundHits, 0.78f, -1, QueryTriggerInteraction.Collide);
			RaycastHit raycastHit = default;
			bool flag = false;
			bool flag2 = false;
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit2 = GroundHits[i];
				if (!(raycastHit2.collider == null) && !raycastHit2.collider.transform.IsChildOf(base.transform))
				{
					flag2 |= raycastHit2.collider.GetComponentInParent<RainPuddleSlipTrigger>() != null || raycastHit2.collider.name.IndexOf("puddle", StringComparison.OrdinalIgnoreCase) >= 0;
					if (RainSurfaceWetness.IsEligibleWetSurface(raycastHit2.collider) && (!flag || raycastHit2.distance < raycastHit.distance))
					{
						raycastHit = raycastHit2;
						flag = true;
					}
				}
			}
			if (flag)
			{
				float num2 = Mathf.Clamp01(coordinator.CurrentRainStrength);
				GameplayEventSfx.PlayWorld(GameplaySfxEvent.RainWetStep, raycastHit.point, UnityEngine.Random.Range(0.95f, 1.05f), 0.2f * num2);
				if (flag2)
				{
					GameplayEventSfx.PlayWorld(GameplaySfxEvent.RainSplash, raycastHit.point, UnityEngine.Random.Range(0.96f, 1.04f), 0.24f * num2);
					GameplayVfxRouter.Play(GameplayVfxEvent.RainSplash, raycastHit.point + Vector3.up * 0.025f, raycastHit.normal, num2);
				}
			}
		}
	}
}
