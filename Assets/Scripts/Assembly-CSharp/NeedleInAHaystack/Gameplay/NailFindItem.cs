namespace NeedleInAHaystack.Gameplay
{
	public sealed class NailFindItem : ChargedBuriedFindItem
	{
		protected override float ThrowWhooshPitch => 1.18f;

		protected override float ThrowWhooshVolume => 0.28f;

		protected override float AirborneWhooshThreshold => 9f;

		protected override GameplaySfxEvent? DropSoundEvent => GameplaySfxEvent.SmallMetalItemDrop;

		protected override void OnPickedUpServer(HandheldItemController holder, HandSide hand)
		{
			base.OnPickedUpServer(holder, hand);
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
			return "NailFindItem";
		}
	}
}
