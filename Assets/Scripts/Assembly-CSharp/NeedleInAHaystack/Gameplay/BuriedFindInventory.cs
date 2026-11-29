namespace NeedleInAHaystack.Gameplay
{
	public static class BuriedFindInventory
	{
		public static bool IsFindTool(HayTool tool)
		{
			if (((int)tool < 13 || (int)tool > 19) && tool != HayTool.Bomb && tool != HayTool.Dynamite && tool != HayTool.Rock && tool != HayTool.Carrot && tool != HayTool.Megaphone && tool != HayTool.Balloon && tool != HayTool.AirstrikeRemote && tool != HayTool.Basketball && tool != HayTool.UnlabeledPills && tool != HayTool.MrTidy && tool != HayTool.Dice && tool != HayTool.Bone)
			{
				return tool == HayTool.SoulOrb;
			}
			return true;
		}

		public static HayTool ToTool(BuriedFindType type, int variantStage = 0)
		{
			ClawPrizeRarity rarity;
			bool cash;
			return type switch
			{
				BuriedFindType.BeeNest => HayTool.BeeNest, 
				BuriedFindType.WrappedPackage => (variantStage == 24) ? HayTool.MrTidy : ((variantStage >= 32 || PigPlushFindItem.TryGetRedeemablePrize(variantStage, out rarity, out cash)) ? HayTool.PigPlush : HayTool.WrappedPackage), 
				BuriedFindType.GardenGnome => HayTool.GardenGnome, 
				BuriedFindType.BowlingBall => HayTool.BowlingBall, 
				BuriedFindType.Basketball => HayTool.Basketball, 
				BuriedFindType.UnlabeledPills => HayTool.UnlabeledPills, 
				BuriedFindType.Plunger => HayTool.Plunger, 
				BuriedFindType.Nail => HayTool.Nail, 
				BuriedFindType.Bomb => HayTool.Bomb, 
				BuriedFindType.Dynamite => HayTool.Dynamite, 
				BuriedFindType.Rock => HayTool.Rock, 
				BuriedFindType.Megaphone => HayTool.Megaphone, 
				BuriedFindType.Balloon => HayTool.Balloon, 
				BuriedFindType.AirstrikeRemote => HayTool.AirstrikeRemote, 
				BuriedFindType.Carrot => HayTool.Carrot, 
				BuriedFindType.Fan => HayTool.Fan, 
				BuriedFindType.Bazooka => HayTool.Bazooka, 
				BuriedFindType.Laser => HayTool.Laser, 
				BuriedFindType.Cannon => HayTool.Cannon, 
				BuriedFindType.Cannonball => HayTool.Cannonball, 
				BuriedFindType.Dice => HayTool.Dice, 
				BuriedFindType.SoulOrb => HayTool.SoulOrb, 
				BuriedFindType.Bone => HayTool.Bone, 
				_ => HayTool.None, 
			};
		}

		public static bool TryGetType(HayTool tool, out BuriedFindType type)
		{
			switch (tool)
			{
			case HayTool.BeeNest:
				type = BuriedFindType.BeeNest;
				return true;
			case HayTool.WrappedPackage:
			case HayTool.PigPlush:
			case HayTool.MrTidy:
				type = BuriedFindType.WrappedPackage;
				return true;
			case HayTool.GardenGnome:
				type = BuriedFindType.GardenGnome;
				return true;
			case HayTool.BowlingBall:
				type = BuriedFindType.BowlingBall;
				return true;
			case HayTool.Basketball:
				type = BuriedFindType.Basketball;
				return true;
			case HayTool.UnlabeledPills:
				type = BuriedFindType.UnlabeledPills;
				return true;
			case HayTool.Plunger:
				type = BuriedFindType.Plunger;
				return true;
			case HayTool.Nail:
				type = BuriedFindType.Nail;
				return true;
			case HayTool.Bomb:
				type = BuriedFindType.Bomb;
				return true;
			case HayTool.Dynamite:
				type = BuriedFindType.Dynamite;
				return true;
			case HayTool.Rock:
				type = BuriedFindType.Rock;
				return true;
			case HayTool.Megaphone:
				type = BuriedFindType.Megaphone;
				return true;
			case HayTool.Balloon:
				type = BuriedFindType.Balloon;
				return true;
			case HayTool.AirstrikeRemote:
				type = BuriedFindType.AirstrikeRemote;
				return true;
			case HayTool.Carrot:
				type = BuriedFindType.Carrot;
				return true;
			case HayTool.Dice:
				type = BuriedFindType.Dice;
				return true;
			case HayTool.SoulOrb:
				type = BuriedFindType.SoulOrb;
				return true;
			case HayTool.Bone:
				type = BuriedFindType.Bone;
				return true;
			default:
				type = BuriedFindType.BeeNest;
				return false;
			}
		}

		public static string ResourcePath(HayTool tool)
		{
			return tool switch
			{
				HayTool.BeeNest => "BuriedFinds/BeeNest", 
				HayTool.WrappedPackage => "BuriedFinds/WrappedPackage", 
				HayTool.GardenGnome => "BuriedFinds/GardenGnome", 
				HayTool.BowlingBall => "BuriedFinds/BowlingBall", 
				HayTool.Basketball => "FullGameTools/Basketball", 
				HayTool.UnlabeledPills => "FullGameTools/UnlabeledPills", 
				HayTool.Plunger => "BuriedFinds/Plunger", 
				HayTool.Nail => "BuriedFinds/Nail", 
				HayTool.PigPlush => "BuriedFinds/PigPlush", 
				HayTool.MrTidy => "BuriedFinds/PigPlush", 
				HayTool.Bomb => "BuriedFinds/Bomb", 
				HayTool.Dynamite => "BuriedFinds/Dynamite", 
				HayTool.Rock => "BuriedFinds/Rock", 
				HayTool.Megaphone => "FullGameTools/Megaphone", 
				HayTool.Balloon => "FullGameTools/Balloon", 
				HayTool.AirstrikeRemote => "FullGameTools/AirstrikeRemote", 
				HayTool.Carrot => "BuriedFinds/Carrot", 
				HayTool.Dice => "BuriedFinds/Dice", 
				HayTool.SoulOrb => "BuriedFinds/SoulOrb", 
				HayTool.Bone => "BuriedFinds/Bone", 
				_ => string.Empty, 
			};
		}
	}
}
