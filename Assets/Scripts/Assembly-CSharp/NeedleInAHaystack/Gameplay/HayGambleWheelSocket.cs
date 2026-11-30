using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(Collider))]
	public sealed class HayGambleWheelSocket : MonoBehaviour
	{
		public void Configure(HayGambleWheelMarker configuredMarker)
		{
			Collider component = GetComponent<Collider>();
			if (component != null)
			{
				component.isTrigger = true;
			}
			DisablePhysicalDeposits();
		}

		public void DisablePhysicalDeposits()
		{
			base.enabled = false;
		}
	}
}
