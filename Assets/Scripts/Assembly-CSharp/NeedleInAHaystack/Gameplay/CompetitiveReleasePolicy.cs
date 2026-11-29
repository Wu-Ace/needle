using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class CompetitiveReleasePolicy
	{
		public const string SceneName = "Competitive Mode";

		public const string ScenePath = "Assets/NeedleInAHaystack/Scenes/Competitive Mode.unity";

		public const bool ApprovedForBuilds = false;

		public static bool Available
		{
			get
			{
				if (NeedleMapPolicy.FullGameOptions)
				{
					return Application.isEditor;
				}
				return false;
			}
		}
	}
}
