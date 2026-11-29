using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	public sealed class SoulOrbFindItem : BowlingBallFindItemBase
	{
		protected override float ThrowWhooshPitch => 0.55f;

		protected override float ThrowWhooshVolume => 0.5f;

		protected override float ResolveThrowImpulse(float baseImpulse)
		{
			return Mathf.Max(0f, baseImpulse) * 0.45f;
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
			return "SoulOrbFindItem";
		}
	}
}
