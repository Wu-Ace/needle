using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class ClawPrizeImpactSfx : MonoBehaviour
	{
		private ClawMachineStation station;

		private float nextImpactAt;

		internal void Initialize(ClawMachineStation owner)
		{
			station = owner;
			nextImpactAt = Time.time + 1f;
		}

		private void OnCollisionEnter(Collision collision)
		{
			if (!(station == null) && !(Time.time < nextImpactAt) && !(collision.relativeVelocity.sqrMagnitude < 0.122499995f))
			{
				nextImpactAt = Time.time + 0.4f;
				station.PlayPrizeImpactServer((collision.contactCount > 0) ? collision.GetContact(0).point : base.transform.position);
			}
		}
	}
}
