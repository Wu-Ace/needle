using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class HaystackBalance
	{
		public const int HandPickupPiecesPerAction = 1;

		public const float HandPickupInputIntervalSeconds = 0.04f;

		public const int HayUnitsPerCredit = 1;

		public const int BalerBatchUnits = 25000;

		public const float BalerCooldownSeconds = 0.45f;

		public const int MagnetProcessedHayRequirementPercent = 55;

		public const int MetalDetectorBatteryMaximumCharge = 10000;

		public const int MetalDetectorBatteryDrainPerTick = 4;

		public static double PrimaryInputIntervalSeconds(HayTool tool)
		{
			return tool switch
			{
				HayTool.Needle => 0.03999999910593033, 
				HayTool.Vacuum => 0.28, 
				_ => Math.Max(0.2, GetTool(tool).CooldownSeconds), 
			};
		}

		public static int MetalDetectorBatteryPercent(int charge)
		{
			return Mathf.Clamp(Mathf.RoundToInt((float)Mathf.Clamp(charge, 0, 10000) * 100f / 10000f), 0, 100);
		}

		public static HayToolDefinition GetTool(HayTool tool)
		{
			HayToolDefinition hayToolDefinition;
			switch (tool)
			{
			case HayTool.Cannon:
				hayToolDefinition = new HayToolDefinition(140000, 0, 0, 0.25f, constructable: true);
				break;
			case HayTool.Cannonball:
				hayToolDefinition = new HayToolDefinition(12000, 0, 0, 0.25f);
				break;
			case HayTool.Bazooka:
				hayToolDefinition = new HayToolDefinition(180000, 0, 0, 2f);
				break;
			case HayTool.Fan:
				hayToolDefinition = new HayToolDefinition(30000, 0, 0, 0.25f);
				break;
			case HayTool.Laser:
				hayToolDefinition = new HayToolDefinition(350000, 0, 0, 0.1f);
				break;
			case HayTool.Jetpack:
				hayToolDefinition = new HayToolDefinition(150000, 0, 0, 0.1f);
				break;
			case HayTool.Phone:
				hayToolDefinition = new HayToolDefinition(3000, 0, 0, 0.25f);
				break;
			case HayTool.Pitchfork:
				hayToolDefinition = new HayToolDefinition(18000, FullGameFeatures.Enabled ? 4375 : 2500, 4, 0.3f);
				break;
			case HayTool.Shovel:
				hayToolDefinition = new HayToolDefinition(2000, 1000, 3, 0.35f);
				break;
			case HayTool.Blower:
				hayToolDefinition = new HayToolDefinition(5000, 60, 2, 0.9f);
				break;
			case HayTool.Vacuum:
				hayToolDefinition = new HayToolDefinition(125000, 30000, 1, 0.12f);
				break;
			case HayTool.Wheelbarrow:
				hayToolDefinition = new HayToolDefinition(4000, 30000, 5, 1.3f);
				break;
			case HayTool.MetalDetector:
				hayToolDefinition = new HayToolDefinition(45000, 1, 0, 0.4f);
				break;
			case HayTool.Magnet:
				hayToolDefinition = new HayToolDefinition(60000, 0, 0, 0.25f);
				break;
			case HayTool.Bucket:
				hayToolDefinition = new HayToolDefinition(100, 0, 0, 0.2f);
				break;
			case HayTool.Radio:
				hayToolDefinition = new HayToolDefinition(0, 0, 0, 0.2f);
				break;
			case HayTool.Tutorial:
				hayToolDefinition = new HayToolDefinition(0, 0, 0, 0.2f);
				break;
			case HayTool.WalkieTalkie:
				hayToolDefinition = new HayToolDefinition(0, 0, 0, 0.2f);
				break;
			case HayTool.Conveyor:
				hayToolDefinition = new HayToolDefinition(3000, 0, 0, 0.25f, constructable: true);
				break;
			case HayTool.Shredder:
				hayToolDefinition = new HayToolDefinition(500, 0, 0, 0.25f, constructable: true);
				break;
			case HayTool.Drone:
				hayToolDefinition = new HayToolDefinition(65000, 4000, 0, 0.25f, constructable: true);
				break;
			case HayTool.RobotArm:
				hayToolDefinition = new HayToolDefinition(18000, 1000, 0, 0.25f, constructable: true);
				break;
			case HayTool.ConveyorDetector:
				hayToolDefinition = new HayToolDefinition(12000, 0, 0, 0.25f, constructable: true);
				break;
			case HayTool.Ladder:
				hayToolDefinition = new HayToolDefinition(750, 0, 0, 0.25f, constructable: true);
				break;
			case HayTool.Splitter:
				hayToolDefinition = new HayToolDefinition(4500, 0, 0, 0.25f, constructable: true);
				break;
			case HayTool.Sorter:
				hayToolDefinition = new HayToolDefinition(9000, 0, 0, 0.25f, constructable: true);
				break;
			case HayTool.FilterConveyor:
				hayToolDefinition = new HayToolDefinition(12000, 0, 0, 0.25f, constructable: true);
				break;
			case HayTool.Joiner:
				hayToolDefinition = new HayToolDefinition(4500, 0, 0, 0.25f, constructable: true);
				break;
			case HayTool.Hopper:
				hayToolDefinition = new HayToolDefinition(6500, 30000, 0, 0.25f, constructable: true);
				break;
			case HayTool.BalePress:
				hayToolDefinition = new HayToolDefinition(16000, 12000, 0, 0.25f, constructable: true);
				break;
			case HayTool.HayPackager:
				hayToolDefinition = new HayToolDefinition(32000, 0, 0, 0.25f, constructable: true);
				break;
			case HayTool.Platform:
				hayToolDefinition = new HayToolDefinition(1500, 0, 0, 0.25f, constructable: true);
				break;
			case HayTool.Floor:
				hayToolDefinition = new HayToolDefinition(800, 0, 0, 0.25f, constructable: true);
				break;
			case HayTool.Bridge:
				hayToolDefinition = new HayToolDefinition(1000, 0, 0, 0.25f, constructable: true);
				break;
			case HayTool.WaterPump:
				hayToolDefinition = new HayToolDefinition(150000, 0, 0, 0.25f, constructable: true);
				break;
			case HayTool.Composter:
				hayToolDefinition = new HayToolDefinition(350000, 0, 0, 0.25f, constructable: true);
				break;
			case HayTool.HorizontalPipe:
				hayToolDefinition = new HayToolDefinition(500, 0, 0, 0.25f, constructable: true);
				break;
			case HayTool.VerticalPipe:
				hayToolDefinition = new HayToolDefinition(500, 0, 0, 0.25f, constructable: true);
				break;
			case HayTool.PipeJunction:
				hayToolDefinition = new HayToolDefinition(1000, 0, 0, 0.25f, constructable: true);
				break;
			case HayTool.HayMixer:
				hayToolDefinition = new HayToolDefinition(450000, 0, 0, 0.25f, constructable: true);
				break;
			case HayTool.HayMolder:
				hayToolDefinition = new HayToolDefinition(800000, 0, 0, 0.25f, constructable: true);
				break;
			case HayTool.FlexiblePipe:
				hayToolDefinition = new HayToolDefinition(1500, 0, 0, 0.25f, constructable: true);
				break;
			case HayTool.LootLocker:
				hayToolDefinition = new HayToolDefinition(6000, 0, 0, 0.25f, constructable: true);
				break;
			case HayTool.OilPump:
				hayToolDefinition = new HayToolDefinition(900000, 0, 0, 0.25f, constructable: true);
				break;
			case HayTool.Sprinkler:
				hayToolDefinition = new HayToolDefinition(600000, 0, 0, 0.25f, constructable: true);
				break;
			case HayTool.Bench:
				hayToolDefinition = new HayToolDefinition(2000, 0, 0, 0.25f, constructable: true);
				break;
			case HayTool.Easel:
				hayToolDefinition = new HayToolDefinition(2500, 0, 0, 0.25f, constructable: true);
				break;
			case HayTool.PaintingCanvas:
				hayToolDefinition = new HayToolDefinition(0, 0, 0, 0.25f);
				break;
			case HayTool.Torch:
				hayToolDefinition = new HayToolDefinition(1000, 0, 0, 0.25f, constructable: true);
				break;
			case HayTool.BlueprintShelf:
				hayToolDefinition = new HayToolDefinition(4000, 0, 0, 0.25f, constructable: true);
				break;
			case HayTool.IndustrialLight:
				hayToolDefinition = new HayToolDefinition(6000, 0, 0, 0.25f, constructable: true);
				break;
			case HayTool.Crane:
				hayToolDefinition = new HayToolDefinition(300000, 0, 0, 0.25f, constructable: true);
				break;
			case HayTool.CranePickupMarker:
			case HayTool.CraneDropMarker:
				hayToolDefinition = new HayToolDefinition(0, 0, 0, 0.25f, constructable: true);
				break;
			case HayTool.Fence:
				hayToolDefinition = new HayToolDefinition(100, 0, 0, 0.25f, constructable: true);
				break;
			case HayTool.Generator:
				hayToolDefinition = new HayToolDefinition(2500, 0, 0, 0.25f, constructable: true);
				break;
			case HayTool.PowerPole:
				hayToolDefinition = new HayToolDefinition(200, 0, 0, 0.25f, constructable: true);
				break;
			case HayTool.StorageSilo:
				hayToolDefinition = new HayToolDefinition(12000, SiloStorageUpgrade.Capacity(0), 0, 0.25f, constructable: true);
				break;
			case HayTool.BeltLift:
				hayToolDefinition = new HayToolDefinition(6500, 0, 0, 0.25f, constructable: true);
				break;
			case HayTool.Clutcher:
				hayToolDefinition = new HayToolDefinition(40000, 3000, 0, 0.25f, constructable: true);
				break;
			case HayTool.RobotVacuum:
				hayToolDefinition = new HayToolDefinition(25000, 3000, 0, 0.25f, constructable: true);
				break;
			case HayTool.AutomationSwitch:
				hayToolDefinition = new HayToolDefinition(500, 0, 0, 0.25f, constructable: true);
				break;
			case HayTool.ConveyorTJunction:
				hayToolDefinition = new HayToolDefinition(4500, 0, 0, 0.25f, constructable: true);
				break;
			case HayTool.Dynamite:
				hayToolDefinition = new HayToolDefinition(3500, 0, 0, 0.25f);
				break;
			case HayTool.Bomb:
				hayToolDefinition = new HayToolDefinition(35000, 0, 0, 0.25f);
				break;
			default:
				hayToolDefinition = new HayToolDefinition(0, 1, 0, 0.45f);
				break;
			}
			HayToolDefinition hayToolDefinition2 = hayToolDefinition;
			return new HayToolDefinition(WorkTimeEconomy.ToolPrice(tool, hayToolDefinition2.Cost), SearchPileCollection.Capacity(SearchPileModes.ActiveMode, tool, hayToolDefinition2.UnitsPerAction), hayToolDefinition2.CellRadius, hayToolDefinition2.CooldownSeconds, hayToolDefinition2.Constructable);
		}

		public static int GetToolPrice(HayTool tool)
		{
			return WorkTimeEconomy.RoundPurchasePrice(GetTool(tool).Cost);
		}

		public static bool IsConstructableTool(HayTool tool)
		{
			if (IsValidTool(tool))
			{
				return GetTool(tool).Constructable;
			}
			return false;
		}

		public static bool IsConstructedWorldObject(HayTool tool, bool active)
		{
			if (IsValidTool(tool))
			{
				return GetTool(tool).IsConstructedWorldObject(active);
			}
			return false;
		}

		public static int GetToolPrice(HayTool tool, int targetPlayerCount)
		{
			if (!RoyaleEconomy.Active)
			{
				if (!FullGameEconomy.Active)
				{
					return NeedleHaystackPlayerScale.ScaleShopPrice(GetTool(tool).Cost, targetPlayerCount);
				}
				return FullGameToolPrice(tool, targetPlayerCount, FullGameEconomy.CopiesForPrice(tool));
			}
			return RoyaleEconomy.Price(FullGameEconomy.Active ? FullGameToolPrice(tool, targetPlayerCount, 0) : NeedleHaystackPlayerScale.ScaleShopPrice(GetTool(tool).Cost, targetPlayerCount));
		}

		public static int FullGameToolPrice(HayTool tool, int targetPlayerCount, int owned)
		{
			return FullGameToolPrice(tool, targetPlayerCount, owned, recycle: false);
		}

		internal static int FullGameToolPrice(HayTool tool, int targetPlayerCount, int owned, bool recycle)
		{
			float crewFactor = FullGameEconomy.CrewFactor;
			double num = (recycle ? FullGameEconomy.RecycleEscalation(tool, owned, FullGameEconomy.FreePlay) : FullGameEconomy.Escalation(tool, owned, FullGameEconomy.FreePlay));
			double num2 = FullGameEconomy.CrewMultiplier(tool, crewFactor) * FullGameEconomy.CopyFactor(tool, owned);
			if (FullGameEconomy.TryGetShopTablePrice(tool, out var smallCredits, out var sizeScaled))
			{
				return FullGameEconomy.Price(smallCredits * num, targetPlayerCount, num2, sizeScaled);
			}
			int num3 = NeedleHaystackPlayerScale.ScaleShopPrice(GetTool(tool).Cost, targetPlayerCount);
			double num4 = num2 * num;
			if (!(Math.Abs(num4 - 1.0) < 1E-09))
			{
				return WorkTimeEconomy.RoundPurchasePrice((double)num3 * num4);
			}
			return num3;
		}

		public static long GetToolPriceTotal(HayTool tool, int targetPlayerCount, int quantity)
		{
			quantity = Math.Max(0, quantity);
			if (RoyaleEconomy.Active || !FullGameEconomy.Active || !AutomationBalance.IsHarvester(tool))
			{
				return (long)GetToolPrice(tool, targetPlayerCount) * (long)quantity;
			}
			int num = FullGameEconomy.Owned(tool);
			long num2 = 0L;
			for (int i = 0; i < quantity; i++)
			{
				num2 += FullGameToolPrice(tool, targetPlayerCount, num + i);
			}
			return num2;
		}

		public static int GetRecyclePrice(HayTool tool, int targetPlayerCount)
		{
			return (int)Math.Min(2147483647L, GetRecyclePriceTotal(tool, targetPlayerCount, FullGameEconomy.CopiesForPrice(tool), 1));
		}

		public static long GetRecyclePriceTotal(HayTool tool, int targetPlayerCount, int owned, int copies)
		{
			copies = Math.Max(0, copies);
			if (copies == 0)
			{
				return 0L;
			}
			if (RoyaleEconomy.Active || !FullGameEconomy.Active || (!AutomationBalance.IsHarvester(tool) && !FullGameEconomy.HasCopyDiscount(tool)))
			{
				return (long)GetToolPrice(tool, targetPlayerCount) * (long)copies;
			}
			owned = Math.Max(Math.Max(0, owned), copies);
			int val = 49;
			long num = 0L;
			for (int i = 1; i <= copies; i++)
			{
				num += FullGameToolPrice(tool, targetPlayerCount, Math.Min(owned - i, val), recycle: true);
			}
			return num;
		}

		public static bool TryGetPurchasePrerequisite(HayTool tool, out HayTool prerequisite)
		{
			prerequisite = HayTool.Hands;
			return false;
		}

		public static int GetMinimumProcessedHay(HayTool tool, int totalHayUnits)
		{
			return 0;
		}

		public static float ResolvePartyWorkMultiplier(int connectedPlayers)
		{
			return 4f / (float)Math.Clamp(connectedPlayers, 1, 4);
		}

		public static int ResolveScaledWorkUnits(HayTool tool, int connectedPlayers)
		{
			if (tool == HayTool.Hands)
			{
				return 1;
			}
			return Math.Max(1, (int)Math.Round((float)GetTool(tool).UnitsPerAction * ResolvePartyWorkMultiplier(connectedPlayers), MidpointRounding.AwayFromZero));
		}

		public static int CreditsForProcessedHay(int hayUnits)
		{
			return Math.Max(0, hayUnits) / 1;
		}

		public static bool IsValidTool(HayTool tool)
		{
			if (tool != HayTool.Jetpack && tool != HayTool.Phone && tool != HayTool.Balloon && tool != HayTool.Laser && tool != HayTool.Fan && tool != HayTool.Megaphone && tool != HayTool.Cannon && tool != HayTool.Cannonball && tool != HayTool.Bazooka && tool != HayTool.Hands && tool != HayTool.Pitchfork && tool != HayTool.Shovel && tool != HayTool.Blower && tool != HayTool.Vacuum && tool != HayTool.Wheelbarrow && tool != HayTool.MetalDetector && tool != HayTool.Magnet && tool != HayTool.Bucket && tool != HayTool.Radio && tool != HayTool.Conveyor && tool != HayTool.Shredder && !AutomationBalance.IsBlueprint(tool) && tool != HayTool.Tutorial && tool != HayTool.WalkieTalkie && tool != HayTool.Needle && tool != HayTool.StrongGrip && !BuriedFindInventory.IsFindTool(tool) && tool != HayTool.Pig)
			{
				return tool == HayTool.PaintingCanvas;
			}
			return true;
		}
	}
}
