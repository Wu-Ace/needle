using System;

namespace NeedleInAHaystack
{
	[Serializable]
	public sealed class AchievementProgressSave
	{
		public int version = 1;

		public string accountId;

		public AchievementRecord[] achievements = Array.Empty<AchievementRecord>();
	}
}
