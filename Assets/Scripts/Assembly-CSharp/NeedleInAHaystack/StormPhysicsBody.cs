using NeedleInAHaystack.Gameplay;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal readonly struct StormPhysicsBody
	{
		internal readonly Rigidbody Body;

		internal readonly PhysicsPlayerController Player;

		internal readonly CrewRagdoll Ragdoll;

		internal readonly HayPiecePickup Hay;

		internal readonly HandheldItem Item;

		internal readonly HayWheelbarrowVehicle Wheelbarrow;

		internal readonly GrabbableBody Grabbable;

		internal StormPhysicsBody(Rigidbody body)
		{
			Body = body;
			Player = ((body != null) ? body.GetComponent<PhysicsPlayerController>() : null);
			Ragdoll = ((body != null) ? body.GetComponentInParent<CrewRagdoll>() : null);
			Hay = ((body != null) ? body.GetComponent<HayPiecePickup>() : null);
			Item = ((Hay != null) ? Hay : ((body != null) ? body.GetComponent<HandheldItem>() : null));
			Wheelbarrow = ((body != null) ? body.GetComponent<HayWheelbarrowVehicle>() : null);
			Grabbable = ((body != null) ? body.GetComponent<GrabbableBody>() : null);
		}
	}
}
