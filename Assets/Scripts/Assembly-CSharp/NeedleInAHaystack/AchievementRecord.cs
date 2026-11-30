using System;

namespace NeedleInAHaystack
{
	[Serializable]
	public sealed class AchievementRecord
	{
		public string apiName;

		public long unlockedAt;

		public bool pendingUpload;
	}
}
