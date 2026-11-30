using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class PhysicsCatchUpLimit
	{
		internal const float MaximumDeltaTime = 0.05f;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
		private static void Apply()
		{
			Time.maximumDeltaTime = 0.05f;
		}
	}
}
