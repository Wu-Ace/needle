using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class RareHayRevealFeedbackPolicy
	{
		internal const float CueThreshold = 0.52f;

		internal const float NeedlePitch = 1.26f;

		internal static float Reveal01(float cameraDistance)
		{
			return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(7f, 3f, cameraDistance));
		}

		internal static float ResolvePitch(HayRarity rarity)
		{
			return rarity switch
			{
				HayRarity.Gold => 0.92f, 
				HayRarity.Lapis => 1.08f, 
				HayRarity.Diamond => 1.26f, 
				_ => 1f, 
			};
		}
	}
}
