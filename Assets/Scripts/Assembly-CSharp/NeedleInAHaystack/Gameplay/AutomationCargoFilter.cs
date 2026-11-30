using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class AutomationCargoFilter
	{
		public const int Hay = 0;

		public const int Needles = 4;

		public const int Compost = 5;

		public const int Paste = 6;

		public const int Heavy = 7;

		public const int KindCount = 8;

		public const byte AllExcluded = byte.MaxValue;

		public static bool IsConfigurable(HayTool tool)
		{
			if (tool != HayTool.Drone && tool != HayTool.RobotArm)
			{
				return tool == HayTool.RobotVacuum;
			}
			return true;
		}

		public static byte Normalize(int excluded)
		{
			return (byte)(excluded & 0xFF);
		}

		public static bool Allows(byte excluded, int kind)
		{
			return (excluded & (1 << kind)) == 0;
		}

		public static int Kind(bool needle, HayRarity rarity)
		{
			if (!needle)
			{
				return Mathf.Clamp((int)rarity, 0, 3);
			}
			return 4;
		}

		public static string Name(int kind)
		{
			return kind switch
			{
				1 => "Gold hay", 
				2 => "Lapis hay", 
				3 => "Diamond hay", 
				4 => HayKindCatalog.Presented ? "Special hay" : "Needles", 
				5 => "Compost bale", 
				6 => "Hay paste", 
				7 => "Heavy hay", 
				_ => HayKindCatalog.Presented ? "Needles" : "Hay", 
			};
		}
	}
}
