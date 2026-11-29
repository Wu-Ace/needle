using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	internal sealed class DroneCargoPassThrough : MonoBehaviour
	{
		private Collider[] own;

		private void Awake()
		{
			own = GetComponentsInChildren<Collider>(includeInactive: true);
		}

		private void OnCollisionEnter(Collision collision)
		{
			PassThrough(collision);
		}

		private void OnCollisionStay(Collision collision)
		{
			PassThrough(collision);
		}

		private void PassThrough(Collision collision)
		{
			Rigidbody rigidbody = collision.rigidbody;
			if (rigidbody == null || collision.collider == null || (!(rigidbody.GetComponentInParent<HayPiecePickup>() != null) && !ConveyorRider.IsRiding(rigidbody)))
			{
				return;
			}
			if (own == null || own.Length == 0)
			{
				own = GetComponentsInChildren<Collider>(includeInactive: true);
			}
			Collider[] array = own;
			foreach (Collider collider in array)
			{
				if (collider != null)
				{
					Physics.IgnoreCollision(collider, collision.collider, ignore: true);
				}
			}
		}
	}
}
