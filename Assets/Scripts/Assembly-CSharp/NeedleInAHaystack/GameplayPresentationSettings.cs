using UnityEngine;

namespace NeedleInAHaystack
{
	public static class GameplayPresentationSettings
	{
		public static bool ReducedMotion { get; internal set; }

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			ReducedMotion = false;
		}
	}
}
