using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	public sealed class RockFindItem : ChargedBuriedFindItem
	{
		private bool strikeSpent;

		protected override ThrownDamageKind DamageClassification => ThrownDamageKind.Rock;

		protected override float ThrowWhooshPitch => 0.82f;

		protected override float ThrowWhooshVolume => 0.48f;

		protected override float ThrownImpactMultiplier => 0.7f;

		internal static bool CanKnockOut(float charge, float impactSpeed)
		{
			if (charge >= 0.98f)
			{
				return impactSpeed >= 3f;
			}
			return false;
		}

		protected override void OnThrownServer(HandheldItemController holder, Vector3 direction, float impulse)
		{
			base.OnThrownServer(holder, direction, impulse);
			strikeSpent = false;
		}

		protected override void OnCollisionEnter(Collision collision)
		{
			bool num = base.IsServer && !strikeSpent && WasRecentlyThrown(2.5f) && !base.IsHeld && !base.InventoryStowed && base.Body != null && collision != null;
			base.OnCollisionEnter(collision);
			if (!num)
			{
				return;
			}
			strikeSpent = true;
			float impactSpeed = Mathf.Max(base.Body.linearVelocity.magnitude, collision.relativeVelocity.magnitude);
			if (!CanKnockOut(base.LastThrowChargeServer, impactSpeed))
			{
				return;
			}
			PlayerVitals componentInParent = collision.collider.GetComponentInParent<PlayerVitals>();
			if (!(componentInParent == null) && componentInParent.OwnerClientId != base.LastThrowerClientIdServer)
			{
				Vector3 vector = Vector3.ProjectOnPlane(collision.relativeVelocity, Vector3.up);
				if (vector.sqrMagnitude < 0.01f)
				{
					vector = base.transform.forward;
				}
				componentInParent.TryBowlingStrikeServer(2.25f, vector.normalized * 3.2f + Vector3.up * 0.5f);
			}
		}

		protected override void __initializeVariables()
		{
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			base.__initializeRpcs();
		}

		protected override string __getTypeName()
		{
			return "RockFindItem";
		}
	}
}
