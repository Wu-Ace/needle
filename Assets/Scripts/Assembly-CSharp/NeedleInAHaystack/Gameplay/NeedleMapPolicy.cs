namespace NeedleInAHaystack.Gameplay
{
	public static class NeedleMapPolicy
	{
		public const int MultiHaystackCount = 8;

		public static bool FullGameOptions => true;

		public static bool MultiHaystacksAvailable => FullGameOptions;

		public static bool CanSelect(NeedleMap map, bool freePlay)
		{
			return map switch
			{
				NeedleMap.MultiHaystacks => MultiHaystacksAvailable, 
				NeedleMap.Haystack => true, 
				_ => false, 
			};
		}

		public static string Title(NeedleMap map)
		{
			if (map != NeedleMap.MultiHaystacks)
			{
				return "NEEDLE IN A HAYSTACK";
			}
			return "Multi-Haystacks";
		}

		public static bool CanLoad(CampaignSaveData save)
		{
			if (save != null)
			{
				if (save.needleMap != 0 || save.impossibleMode)
				{
					return FullGameOptions;
				}
				return true;
			}
			return false;
		}
	}
}
