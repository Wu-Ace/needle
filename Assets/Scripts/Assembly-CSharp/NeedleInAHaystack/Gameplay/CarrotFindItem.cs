using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class CarrotFindItem : ChargedBuriedFindItem
	{
		internal const float HeldRange = 18f;

		internal const float GroundRange = 300f;

		internal const float FeedingSeconds = 12f;

		private static readonly HashSet<CarrotFindItem> Active = new HashSet<CarrotFindItem>();

		private bool soilReady;

		private float feedingStarted = -1f;

		private float nextNibble;

		public bool IsPlanted
		{
			get
			{
				if (CarrotPatch.IsPatchId(base.FindId))
				{
					return base.VariantStage == 0;
				}
				return false;
			}
		}

		internal void RelocateBuriedCarrotServer(Pose pose)
		{
			if (base.IsServer && !base.IsHeld && !base.InventoryStowed)
			{
				SetServerPose(pose.position, pose.rotation, dynamic: false);
				ReportStateServer(BuriedFindLifecycle.World, base.VariantStage, 0uL);
			}
		}

		internal void RelocatePlantServer(Pose pose)
		{
			if (base.IsServer && IsPlanted && !base.IsHeld && !base.InventoryStowed)
			{
				SetServerPose(pose.position, pose.rotation, dynamic: false);
				ReportStateServer(BuriedFindLifecycle.World, base.VariantStage, 0uL);
				Transform transform = ((base.SourceDirector != null) ? base.SourceDirector.transform.Find("Carrot patch soil") : null);
				if (transform != null)
				{
					transform.name = "Retired carrot soil";
					transform.gameObject.SetActive(value: false);
					Object.Destroy(transform.gameObject);
				}
				soilReady = false;
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetRegistry()
		{
			Active.Clear();
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			Active.Add(this);
			soilReady = CarrotPatchGround.Ensure(this);
		}

		public override void OnNetworkDespawn()
		{
			Active.Remove(this);
			base.OnNetworkDespawn();
		}

		protected override void UpdateItemPresentation()
		{
			base.UpdateItemPresentation();
			if (!soilReady && base.IsSpawned)
			{
				soilReady = CarrotPatchGround.Ensure(this);
			}
		}

		protected override void OnPickedUpServer(HandheldItemController holder, HandSide hand)
		{
			base.OnPickedUpServer(holder, hand);
			feedingStarted = -1f;
			SetVariantStageServer(1);
			ReportStateServer(BuriedFindLifecycle.World, 1, 0uL);
		}

		internal bool TryLurePosition(out Vector3 point, out bool carried)
		{
			point = base.transform.position;
			carried = false;
			if (!base.IsSpawned || !base.IsServer || IsPlanted)
			{
				return false;
			}
			if (base.InventoryStowed)
			{
				carried = true;
				if (base.SourceDirector != null)
				{
					return base.SourceDirector.TryGetSelectedFindCarrier(base.FindId, out point);
				}
				return false;
			}
			if (base.IsHeld)
			{
				carried = true;
				if (!TryGetCurrentHolderServer(out var holder))
				{
					return false;
				}
				point = holder.transform.position + Vector3.up * 0.6f;
				return true;
			}
			if (base.VariantStage > 0)
			{
				return !base.IsBuriedAnchored;
			}
			return false;
		}

		internal static bool TryFindLure(Vector3 from, ref CarrotFindItem cached, ref float nextScan, out Vector3 point, out bool carried)
		{
			if (Time.unscaledTime >= nextScan)
			{
				nextScan = Time.unscaledTime + 0.4f;
				cached = null;
				float num = float.PositiveInfinity;
				foreach (CarrotFindItem item in Active)
				{
					if (!(item == null) && item.TryLurePosition(out var point2, out var carried2))
					{
						float sqrMagnitude = (point2 - from).sqrMagnitude;
						float num2 = (carried2 ? 18f : 300f);
						if (!(sqrMagnitude > num2 * num2) && !(sqrMagnitude >= num))
						{
							cached = item;
							num = sqrMagnitude;
						}
					}
				}
			}
			point = default;
			carried = false;
			if (cached != null && cached.TryLurePosition(out point, out carried))
			{
				return (point - from).sqrMagnitude <= (carried ? 324f : 90000f);
			}
			return false;
		}

		internal void AnimalArrivedServer(Vector3 animalPosition, bool eatsHay = true)
		{
			if (!(!TryLurePosition(out var point, out var carried) | carried) && !((point - animalPosition).sqrMagnitude > 6.25f))
			{
				if (feedingStarted < 0f)
				{
					feedingStarted = Time.unscaledTime;
				}
				if (eatsHay && Time.unscaledTime >= nextNibble)
				{
					nextNibble = Time.unscaledTime + 0.8f;
					base.SourceDirector?.ConsumeHayNearCarrotServer(animalPosition);
				}
				if (!(Time.unscaledTime - feedingStarted < 12f))
				{
					ReportStateServer(BuriedFindLifecycle.Consumed, base.VariantStage, 0uL);
					RuntimeNetworkSpawner.DespawnServer(base.NetworkObject);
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
			return "CarrotFindItem";
		}
	}
}
