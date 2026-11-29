using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class HayCutFaceChaff
	{
		public static void Play(Vector3 worldPosition, Vector3 outwardNormal)
		{
			GameplayVfxRouter.Play(GameplayVfxEvent.PickupChaff, worldPosition, outwardNormal, 0.24f);
		}
	}
}
