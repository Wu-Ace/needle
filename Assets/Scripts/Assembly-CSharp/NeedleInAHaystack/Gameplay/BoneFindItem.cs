using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class BoneFindItem : ChargedBuriedFindItem
	{
		private static readonly HashSet<BoneFindItem> Active = new HashSet<BoneFindItem>();

		protected override GameplaySfxEvent? DropSoundEvent => GameplaySfxEvent.TinyObjectDrop;

		protected override float ThrowWhooshPitch => 1.12f;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetRegistry()
		{
			Active.Clear();
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			Active.Add(this);
		}

		public override void OnNetworkDespawn()
		{
			Active.Remove(this);
			base.OnNetworkDespawn();
		}

		protected override void OnPickedUpServer(HandheldItemController holder, HandSide hand)
		{
			base.OnPickedUpServer(holder, hand);
			base.SourceDirector?.RecordContractBonePickedServer(base.FindId);
		}

		internal bool TryGetSelectedCarrier(out Vector3 point)
		{
			point = base.transform.position;
			if (!base.IsSpawned || !base.IsServer || !base.InventoryStowed || base.SourceDirector == null)
			{
				return false;
			}
			return base.SourceDirector.TryGetSelectedFindCarrier(base.FindId, out point);
		}

		internal static void CopyActive(List<BoneFindItem> destination)
		{
			if (destination == null)
			{
				return;
			}
			destination.Clear();
			foreach (BoneFindItem item in Active)
			{
				if (item != null && item.IsSpawned)
				{
					destination.Add(item);
				}
			}
		}

		internal static bool TryFindLure(Vector3 from, float range, out Vector3 point)
		{
			point = default;
			float num = range * range;
			bool result = false;
			foreach (BoneFindItem item in Active)
			{
				if (!(item == null) && item.TryGetSelectedCarrier(out var point2))
				{
					float sqrMagnitude = (point2 - from).sqrMagnitude;
					if (!(sqrMagnitude > num))
					{
						num = sqrMagnitude;
						point = point2;
						result = true;
					}
				}
			}
			return result;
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
			return "BoneFindItem";
		}
	}
}
