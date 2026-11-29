using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	[CreateAssetMenu(menuName = "Needle in a Haystack/Campaign Definition", fileName = "CampaignDefinition")]
	public sealed class CampaignDefinition : ScriptableObject
	{
		[SerializeField]
		private string campaignId = "main-campaign";

		[SerializeField]
		private CampaignLevelDefinition[] levels = Array.Empty<CampaignLevelDefinition>();

		public string CampaignId => campaignId;

		public int LevelCount
		{
			get
			{
				CampaignLevelDefinition[] array = levels;
				if (array == null)
				{
					return 0;
				}
				return array.Length;
			}
		}

		public CampaignLevelDefinition GetLevel(int index)
		{
			if (levels == null || index < 0 || index >= levels.Length)
			{
				throw new ArgumentOutOfRangeException("index");
			}
			return levels[index];
		}

		public bool TryGetLevel(int index, out CampaignLevelDefinition level)
		{
			if (levels != null && index >= 0 && index < levels.Length && levels[index] != null)
			{
				level = levels[index];
				return true;
			}
			level = null;
			return false;
		}

		public int FindLevelIndexById(string levelId)
		{
			if (string.IsNullOrWhiteSpace(levelId) || levels == null)
			{
				return -1;
			}
			for (int i = 0; i < levels.Length; i++)
			{
				if (levels[i] != null && string.Equals(levels[i].LevelId, levelId, StringComparison.Ordinal))
				{
					return i;
				}
			}
			return -1;
		}

		public int FindLevelIndexBySceneName(string sceneName)
		{
			if (string.IsNullOrWhiteSpace(sceneName) || levels == null)
			{
				return -1;
			}
			for (int i = 0; i < levels.Length; i++)
			{
				if (levels[i] != null && string.Equals(levels[i].SceneName, sceneName, StringComparison.OrdinalIgnoreCase))
				{
					return i;
				}
			}
			return -1;
		}

		public IReadOnlyList<string> GetOrderedLevelIds()
		{
			string[] array = new string[LevelCount];
			for (int i = 0; i < array.Length; i++)
			{
				array[i] = levels[i]?.LevelId ?? $"level-{i + 1:00}";
			}
			return array;
		}

		public bool Validate(out string error)
		{
			if (string.IsNullOrWhiteSpace(campaignId))
			{
				error = "Campaign ID is empty.";
				return false;
			}
			if (levels == null || levels.Length == 0)
			{
				error = "Campaign has no levels.";
				return false;
			}
			HashSet<string> hashSet = new HashSet<string>(StringComparer.Ordinal);
			HashSet<string> hashSet2 = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			for (int i = 0; i < levels.Length; i++)
			{
				CampaignLevelDefinition campaignLevelDefinition = levels[i];
				if (campaignLevelDefinition == null)
				{
					error = $"Campaign level {i} is null.";
					return false;
				}
				if (string.IsNullOrWhiteSpace(campaignLevelDefinition.LevelId))
				{
					error = $"Campaign level {i} has no stable level ID.";
					return false;
				}
				if (!hashSet.Add(campaignLevelDefinition.LevelId))
				{
					error = "Duplicate campaign level ID '" + campaignLevelDefinition.LevelId + "'.";
					return false;
				}
				if (string.IsNullOrWhiteSpace(campaignLevelDefinition.SceneName))
				{
					error = "Campaign level '" + campaignLevelDefinition.LevelId + "' has no scene name.";
					return false;
				}
				if (!hashSet2.Add(campaignLevelDefinition.SceneName))
				{
					error = "Duplicate campaign scene name '" + campaignLevelDefinition.SceneName + "'.";
					return false;
				}
			}
			error = string.Empty;
			return true;
		}

		private void OnValidate()
		{
			campaignId = (string.IsNullOrWhiteSpace(campaignId) ? "main-campaign" : campaignId.Trim());
			if (levels == null)
			{
				levels = Array.Empty<CampaignLevelDefinition>();
			}
			for (int i = 0; i < levels.Length; i++)
			{
				levels[i]?.Normalize(i);
			}
		}
	}
}
