using System;
using UnityEngine;

namespace NeedleInAHaystack
{
	[Serializable]
	public sealed class CampaignLevelDefinition
	{
		[SerializeField]
		private string levelId = "level-01";

		[SerializeField]
		private string displayName = "Tower 1";

		[SerializeField]
		private string sceneName = "";

		public string LevelId => levelId;

		public string DisplayName => displayName;

		public string SceneName => sceneName;

		internal void Normalize(int index)
		{
			levelId = (string.IsNullOrWhiteSpace(levelId) ? $"level-{index + 1:00}" : levelId.Trim());
			displayName = (string.IsNullOrWhiteSpace(displayName) ? $"Tower {index + 1}" : displayName.Trim());
			sceneName = sceneName?.Trim() ?? string.Empty;
		}
	}
}
