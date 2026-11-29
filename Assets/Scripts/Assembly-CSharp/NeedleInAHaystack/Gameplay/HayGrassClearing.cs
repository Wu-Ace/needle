using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	internal sealed class HayGrassClearing : MonoBehaviour
	{
		internal const int MaximumClearings = 16;

		private const float CheckSeconds = 0.5f;

		private const float RestingSpeed = 0.2f;

		private static int active;

		private HayPiecePickup pickup;

		private GrassFootprintOccluder occluder;

		private float nextCheck;

		private bool clearing;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			active = 0;
		}

		private void Awake()
		{
			pickup = GetComponent<HayPiecePickup>();
			nextCheck = Time.unscaledTime + Random.Range(0f, 0.5f);
		}

		private void Update()
		{
			if (!(Time.unscaledTime < nextCheck))
			{
				nextCheck = Time.unscaledTime + 0.5f;
				Rigidbody rigidbody = ((pickup != null) ? pickup.Body : null);
				bool flag = rigidbody != null && pickup.IsSpawned && pickup.IsWorldPickup && !pickup.IsHeld && (pickup.IsNeedle || pickup.Rarity != HayRarity.Common) && !pickup.IsSecuredAsCargo && !ConveyorRider.IsRiding(rigidbody) && (rigidbody.isKinematic || rigidbody.linearVelocity.sqrMagnitude < 0.040000003f);
				SetClearing(flag);
			}
		}

		private void SetClearing(bool on)
		{
			if (on == clearing)
			{
				return;
			}
			if (on)
			{
				if (active >= 16)
				{
					return;
				}
				if (occluder == null)
				{
					occluder = base.gameObject.AddComponent<GrassFootprintOccluder>();
				}
				occluder.enabled = true;
				active++;
			}
			else
			{
				if (occluder != null)
				{
					occluder.enabled = false;
				}
				active = Mathf.Max(0, active - 1);
			}
			clearing = on;
		}

		private void OnDisable()
		{
			SetClearing(on: false);
		}
	}
}
