using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class BalloonFindItem : ChargedBuriedFindItem
	{
		private float floatStarted = -1f;

		private float nextPersist;

		public override bool UsesChargedThrowInput => false;

		protected override void OnServerFixedUpdate()
		{
			if (!base.IsServer || !base.IsSpawned)
			{
				return;
			}
			if (base.IsHeld || base.InventoryStowed || base.IsBuriedAnchored)
			{
				floatStarted = -1f;
				base.OnServerFixedUpdate();
				return;
			}
			if (floatStarted < 0f)
			{
				floatStarted = Time.time;
			}
			if (Time.time - floatStarted >= 20f)
			{
				ReportStateServer(BuriedFindLifecycle.Consumed, base.VariantStage, 0uL);
				RuntimeNetworkSpawner.DespawnServer(base.NetworkObject);
			}
			else if (!(base.Body == null))
			{
				base.Body.useGravity = false;
				base.Body.linearVelocity = Vector3.MoveTowards(base.Body.linearVelocity, Vector3.up * 2f, 3f * Time.fixedDeltaTime);
				base.Body.angularVelocity *= 0.95f;
				if (Time.time >= nextPersist)
				{
					nextPersist = Time.time + 1f;
					ReportStateServer(BuriedFindLifecycle.World, base.VariantStage, 0uL);
				}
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
			return "BalloonFindItem";
		}
	}
}
