using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack.Gameplay
{
	internal static class ConveyorPlacementDustEffect
	{
		public static void Play(Scene scene, Vector3 position, Quaternion rotation)
		{
			GameplayVfxRouter.Play(GameplayVfxEvent.PlacementDust, position + rotation * Vector3.up * 0.045f, rotation * Vector3.up, 0.72f);
		}
	}
}
