using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	internal sealed class WeatherElectricalContactRelay : MonoBehaviour
	{
		private WeatherElectricalHazard owner;

		private Collider contactSurface;

		public void Configure(WeatherElectricalHazard configuredOwner)
		{
			owner = configuredOwner;
			contactSurface = GetComponent<Collider>();
		}

		private void OnCollisionEnter(Collision collision)
		{
			TryContact(collision.collider, collision.rigidbody);
		}

		private void OnCollisionStay(Collision collision)
		{
			TryContact(collision.collider, collision.rigidbody);
		}

		private void OnTriggerEnter(Collider other)
		{
			TryContact(other, (other != null) ? other.attachedRigidbody : null);
		}

		private void OnTriggerStay(Collider other)
		{
			TryContact(other, (other != null) ? other.attachedRigidbody : null);
		}

		private void TryContact(Collider other, Rigidbody body)
		{
			if (!(owner == null) && owner.IsEnergized && WeatherElectricalHazard.IsLethalContactCollider(contactSurface))
			{
				PlayerVitals playerVitals = ((body != null) ? body.GetComponent<PlayerVitals>() : null);
				if (playerVitals == null && other != null)
				{
					playerVitals = other.GetComponentInParent<PlayerVitals>();
				}
				owner.TryElectrocuteServer(playerVitals);
			}
		}
	}
}
