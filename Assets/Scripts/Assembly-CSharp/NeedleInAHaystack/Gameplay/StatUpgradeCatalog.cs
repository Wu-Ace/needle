using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class StatUpgradeCatalog
	{
		private readonly struct Line
		{
			public readonly HayTool Owner;

			public readonly UpgradeStat Stat;

			public readonly int Maximum;

			public readonly string Name;

			public readonly string Short;

			public readonly double Base;

			public readonly double Growth;

			public readonly double[] Table;

			public readonly bool OwnFields;

			public Line(HayTool owner, UpgradeStat stat, int maximum, string name, string shortTitle, double[] table, double baseCredits = 0.0, double growth = 1.0, bool ownFields = false)
			{
				Owner = owner;
				Stat = stat;
				Maximum = maximum;
				Name = name;
				Short = shortTitle;
				Table = table;
				Base = baseCredits;
				Growth = growth;
				OwnFields = ownFields;
			}
		}

		public const int Count = 59;

		public const int LastCategory = 58;

		public const int FirstAppended = 26;

		public const int Gloves = 0;

		public const int Backpack = 1;

		public const int DroneCargo = 2;

		public const int ArmGrab = 3;

		public const int ShovelLoad = 4;

		public const int PitchforkLoad = 5;

		public const int VacuumCanister = 6;

		public const int BucketSize = 7;

		public const int WheelbarrowSize = 8;

		public const int Movement = 9;

		public const int Jump = 10;

		public const int Hotbar = 11;

		public const int GeneratorEfficiency = 12;

		public const int ShredderPayout = 13;

		public const int RobotVacuumTank = 14;

		public const int PressSpeed = 15;

		public const int Pig = 16;

		public const int ClutcherGrip = 17;

		public const int HopperCapacity = 18;

		public const int SiloCapacity = 19;

		public const int LootLocker = 20;

		public const int CompostValue = 21;

		public const int PasteValue = 22;

		public const int HeavyValue = 23;

		public const int OilBoost = 24;

		public const int SprinklerRadius = 25;

		public const int ShovelDig = 26;

		public const int PitchforkDig = 27;

		public const int VacuumSuction = 28;

		public const int BucketScoop = 29;

		public const int WheelbarrowScoop = 30;

		public const int MagnetStrength = 31;

		public const int DetectorRange = 32;

		public const int DetectorBattery = 33;

		public const int ClutcherSpeed = 34;

		public const int ClutcherReach = 35;

		public const int ArmSpeed = 36;

		public const int ArmReach = 37;

		public const int DroneSpeed = 38;

		public const int DroneRange = 39;

		public const int RobotVacuumSpeed = 40;

		public const int RobotVacuumRange = 41;

		public const int RareAppraisal = 42;

		public const int BeltSpeed = 43;

		public const int GeneratorTank = 44;

		public const int PressValue = 45;

		public const int PressBatch = 46;

		public const int PackagingValue = 47;

		public const int PackagerSpeed = 48;

		public const int ComposterSpeed = 49;

		public const int MixerSpeed = 50;

		public const int MolderSpeed = 51;

		public const int SiloRelease = 52;

		public const int CraneGrab = 53;

		public const int CraneSpeed = 54;

		public const int CraneReach = 55;

		public const int CraneHeight = 56;

		public const int CraneAutomation = 57;

		public const int MaxHealth = 58;

		private static readonly Line[] Lines = new Line[59]
		{
			new Line(HayTool.None, UpgradeStat.Haul, 5, "Gloves", "Gloves", null, 0.0, 1.0, ownFields: true),
			new Line(HayTool.None, UpgradeStat.Capacity, 5, "Backpack", "Backpack", null, 0.0, 1.0, ownFields: true),
			F(HayTool.Drone, UpgradeStat.Haul, 7, "Drone cargo", "Cargo", 1170000.0, 2.2),
			F(HayTool.RobotArm, UpgradeStat.Haul, 7, "Robot arm grab", "Grab", 260000.0, 2.2),
			F(HayTool.Shovel, UpgradeStat.Haul, 5, "Shovel load", "Load", 1610.0, 1.7),
			F(HayTool.Pitchfork, UpgradeStat.Haul, 5, "Pitchfork load", "Load", 43700.0, 1.6),
			F(HayTool.Vacuum, UpgradeStat.Capacity, 5, "Vacuum canister", "Tank", 92000.0, 1.45),
			new Line(HayTool.Bucket, UpgradeStat.Capacity, 5, "Bucket size", "Capacity", T(600.0, 2500.0, 8000.0, 200000.0, 400000.0)),
			new Line(HayTool.Wheelbarrow, UpgradeStat.Capacity, 5, "Wheelbarrow size", "Capacity", T(3000.0, 12000.0, 24000.0, 300000.0, 600000.0)),
			new Line(HayTool.None, UpgradeStat.Speed, 5, "Movement speed", "Movement speed", null, 0.0, 1.0, ownFields: true),
			new Line(HayTool.None, UpgradeStat.Other, 5, "Jump height", "Jump height", null, 0.0, 1.0, ownFields: true),
			new Line(HayTool.None, UpgradeStat.Capacity, 4, "Hotbar slots", "Hotbar slots", null, 0.0, 1.0, ownFields: true),
			new Line(HayTool.Generator, UpgradeStat.Fuel, 5, "Generator fuel efficiency", "Fuel use", T(4000.0, 12000.0, 30000.0, 60000.0, 120000.0)),
			new Line(HayTool.Shredder, UpgradeStat.Value, 8, "Shredder payout", "Value", T(44800.0, 136000.0, 336000.0, 768000.0, 1664000.0, 4759040.0, 10469888.0, 23033753.6)),
			F(HayTool.RobotVacuum, UpgradeStat.Capacity, 7, "Robot vacuum tank", "Tank", 715000.0, 2.2),
			F(HayTool.BalePress, UpgradeStat.Speed, 8, "Press speed", "Speed", 39000.0, 1.9),
			new Line(HayTool.Fence, UpgradeStat.Value, 3, "Pig", "Pig", null, 0.0, 1.0, ownFields: true),
			F(HayTool.Clutcher, UpgradeStat.Haul, 7, "Clutcher grip", "Grip", 494000.0, 2.2),
			new Line(HayTool.Hopper, UpgradeStat.Capacity, 3, "Hopper", "Capacity", null, 0.0, 1.0, ownFields: true),
			new Line(HayTool.StorageSilo, UpgradeStat.Capacity, 6, "Silo capacity", "Capacity", T(20000.0, 50000.0, 120000.0, 300000.0, 750000.0, 1800000.0)),
			new Line(HayTool.LootLocker, UpgradeStat.Capacity, 3, "Loot Locker", "Capacity", T(8000.0, 20000.0, 50000.0)),
			new Line(HayTool.Composter, UpgradeStat.Value, 5, "Compost value", "Value", T(300000.0, 750000.0, 1800000.0, 5200000.0, 11700000.0)),
			new Line(HayTool.HayMixer, UpgradeStat.Value, 5, "Paste value", "Value", T(400000.0, 1000000.0, 2400000.0, 7020000.0, 15600000.0)),
			new Line(HayTool.HayMolder, UpgradeStat.Value, 5, "Heavy hay value", "Value", T(700000.0, 1750000.0, 4200000.0, 12220000.0, 27300000.0)),
			new Line(HayTool.OilPump, UpgradeStat.Speed, 5, "Oil boost", "Boost", T(1000000.0, 2500000.0, 6000000.0, 17550000.0, 39000000.0)),
			new Line(HayTool.Sprinkler, UpgradeStat.Reach, 5, "Sprinkler radius", "Radius", T(600000.0, 1500000.0, 3600000.0, 10400000.0, 23400000.0)),
			F(HayTool.Shovel, UpgradeStat.Speed, 4, "Shovel dig speed", "Dig speed", 575.0, 1.7),
			F(HayTool.Pitchfork, UpgradeStat.Speed, 4, "Pitchfork dig speed", "Dig speed", 13800.0, 1.6),
			F(HayTool.Vacuum, UpgradeStat.Speed, 5, "Vacuum suction", "Suction", 92000.0, 1.45),
			new Line(HayTool.Bucket, UpgradeStat.Reach, 5, "Bucket scoop reach", "Range", T(300.0, 1250.0, 4000.0, 100000.0, 200000.0)),
			new Line(HayTool.Wheelbarrow, UpgradeStat.Reach, 5, "Wheelbarrow scoop reach", "Range", T(1500.0, 6000.0, 12000.0, 150000.0, 300000.0)),
			F(HayTool.Magnet, UpgradeStat.Reach, 5, "Magnet strength", "Strength", 5000.0, 1.8),
			F(HayTool.MetalDetector, UpgradeStat.Reach, 5, "Detector range", "Range", 5000.0, 1.8),
			F(HayTool.MetalDetector, UpgradeStat.Battery, 3, "Detector battery", "Battery", 3000.0, 1.8),
			F(HayTool.Clutcher, UpgradeStat.Speed, 7, "Clutcher speed", "Speed", 260000.0, 2.2),
			F(HayTool.Clutcher, UpgradeStat.Reach, 5, "Clutcher reach", "Range", 104000.0, 2.0),
			F(HayTool.RobotArm, UpgradeStat.Speed, 7, "Robot arm speed", "Speed", 650000.0, 2.2),
			F(HayTool.RobotArm, UpgradeStat.Reach, 5, "Robot arm reach", "Range", 130000.0, 2.0),
			F(HayTool.Drone, UpgradeStat.Speed, 5, "Drone flight speed", "Speed", 585000.0, 2.2),
			F(HayTool.Drone, UpgradeStat.Reach, 5, "Drone range", "Range", 260000.0, 2.0),
			F(HayTool.RobotVacuum, UpgradeStat.Speed, 7, "Robot vacuum speed", "Speed", 520000.0, 2.2),
			F(HayTool.RobotVacuum, UpgradeStat.Reach, 5, "Robot vacuum range", "Range", 195000.0, 2.0),
			F(HayTool.Shredder, UpgradeStat.Value, 5, "Rare appraisal", "Appraisal", 65000.0, 2.0),
			F(HayTool.Conveyor, UpgradeStat.Speed, 6, "Belt speed", "Speed", 78000.0, 2.0),
			new Line(HayTool.Generator, UpgradeStat.Fuel, 5, "Generator fuel tank", "Fuel tank", T(2000.0, 6000.0, 15000.0, 30000.0, 60000.0)),
			F(HayTool.BalePress, UpgradeStat.Value, 5, "Press value", "Value", 325000.0, 2.1),
			F(HayTool.BalePress, UpgradeStat.Batch, 5, "Press batch size", "Bale size", 78000.0, 1.9),
			F(HayTool.HayPackager, UpgradeStat.Value, 5, "Packaging value", "Value", 390000.0, 2.1),
			F(HayTool.HayPackager, UpgradeStat.Speed, 5, "Packager speed", "Speed", 195000.0, 2.0),
			F(HayTool.Composter, UpgradeStat.Speed, 5, "Composter speed", "Speed", 260000.0, 2.0),
			F(HayTool.HayMixer, UpgradeStat.Speed, 5, "Hay mixer speed", "Speed", 325000.0, 2.0),
			F(HayTool.HayMolder, UpgradeStat.Speed, 5, "Hay molder speed", "Speed", 520000.0, 2.0),
			new Line(HayTool.StorageSilo, UpgradeStat.Batch, 4, "Silo release size", "Release size", T(20000.0, 40000.0, 80000.0, 160000.0)),
			F(HayTool.Crane, UpgradeStat.Haul, 7, "Crane grab", "Grab", 300000.0, 2.2),
			F(HayTool.Crane, UpgradeStat.Speed, 7, "Crane speed", "Speed", 520000.0, 2.2),
			F(HayTool.Crane, UpgradeStat.Reach, 5, "Crane reach", "Range", 130000.0, 2.0),
			F(HayTool.Crane, UpgradeStat.Reach, 5, "Crane height", "Height", 104000.0, 2.0),
			new Line(HayTool.Crane, UpgradeStat.Other, 1, "Crane automation", "Automation", T(400000.0)),
			new Line(HayTool.None, UpgradeStat.Other, 4, "Max health", "Max health", T(200.0, 1000.0, 6000.0, 20000.0))
		};

		private static double[] T(params double[] credits)
		{
			return credits;
		}

		private static Line F(HayTool owner, UpgradeStat stat, int maximum, string name, string shortTitle, double baseCredits, double growth)
		{
			return new Line(owner, stat, maximum, name, shortTitle, null, baseCredits, growth);
		}

		public static bool IsLine(int category)
		{
			if (category >= 0)
			{
				return category < 59;
			}
			return false;
		}

		public static bool InState(int category)
		{
			if (IsLine(category))
			{
				return !Lines[category].OwnFields;
			}
			return false;
		}

		public static HayTool Owner(int category)
		{
			if (!IsLine(category))
			{
				return HayTool.None;
			}
			return Lines[category].Owner;
		}

		public static UpgradeStat Stat(int category)
		{
			if (!IsLine(category))
			{
				return UpgradeStat.Other;
			}
			return Lines[category].Stat;
		}

		public static string Name(int category)
		{
			if (!IsLine(category))
			{
				return string.Empty;
			}
			return Lines[category].Name;
		}

		public static string ShortTitle(int category)
		{
			if (!IsLine(category))
			{
				return string.Empty;
			}
			return Lines[category].Short;
		}

		public static int Maximum(int category)
		{
			if (!IsLine(category))
			{
				return 0;
			}
			return Lines[category].Maximum;
		}

		public static int ClampLevel(int category, int level)
		{
			return Mathf.Clamp(level, 0, Maximum(category));
		}

		public static double BaseCredits(int category, int level)
		{
			if (!IsLine(category) || level < 0 || level >= Maximum(category))
			{
				return 0.0;
			}
			Line line = Lines[category];
			if (line.OwnFields)
			{
				return 0.0;
			}
			if (line.Table != null)
			{
				if (level >= line.Table.Length)
				{
					return 0.0;
				}
				return line.Table[level];
			}
			return line.Base * Math.Pow(line.Growth, level);
		}

		public static int Price(int category, int level)
		{
			return WorkTimeEconomy.RoundPurchasePrice(BaseCredits(category, level) * FullGameEconomy.SharedCrewMultiplier(FullGameEconomy.CrewFactor));
		}

		public static int HaulCategory(HayTool tool)
		{
			return tool switch
			{
				HayTool.Drone => 2, 
				HayTool.RobotArm => 3, 
				HayTool.RobotVacuum => 14, 
				HayTool.Clutcher => 17, 
				HayTool.Crane => 53, 
				_ => -1, 
			};
		}

		public static int SpeedCategory(HayTool tool)
		{
			return tool switch
			{
				HayTool.Drone => 38, 
				HayTool.RobotArm => 36, 
				HayTool.RobotVacuum => 40, 
				HayTool.Clutcher => 34, 
				HayTool.Crane => 54, 
				_ => -1, 
			};
		}

		public static int ReachCategory(HayTool tool)
		{
			return tool switch
			{
				HayTool.Drone => 39, 
				HayTool.RobotArm => 37, 
				HayTool.RobotVacuum => 41, 
				HayTool.Clutcher => 35, 
				HayTool.Crane => 55, 
				_ => -1, 
			};
		}

		public static int PrimaryCategory(HayTool tool)
		{
			return tool switch
			{
				HayTool.Shovel => 4, 
				HayTool.Pitchfork => 5, 
				HayTool.Vacuum => 6, 
				HayTool.Magnet => 31, 
				HayTool.MetalDetector => 32, 
				HayTool.Bucket => 7, 
				HayTool.Wheelbarrow => 8, 
				HayTool.Generator => 12, 
				HayTool.Shredder => 13, 
				HayTool.BalePress => 15, 
				_ => -1, 
			};
		}

		public static int DigSpeedCategory(HayTool tool)
		{
			return tool switch
			{
				HayTool.Shovel => 26, 
				HayTool.Pitchfork => 27, 
				_ => -1, 
			};
		}

		public static int ScoopCategory(HayTool tool)
		{
			return tool switch
			{
				HayTool.Bucket => 29, 
				HayTool.Wheelbarrow => 30, 
				_ => -1, 
			};
		}

		public static int StationSpeedCategory(HayTool tool)
		{
			return tool switch
			{
				HayTool.BalePress => 15, 
				HayTool.HayPackager => 48, 
				HayTool.Composter => 49, 
				HayTool.HayMixer => 50, 
				HayTool.HayMolder => 51, 
				_ => -1, 
			};
		}

		public static bool CountsTowardGate(int category, HayTool gateTool)
		{
			if (IsLine(category) && gateTool != HayTool.None && Owner(category) == gateTool)
			{
				if (category != PrimaryCategory(gateTool))
				{
					return category == DigSpeedCategory(gateTool);
				}
				return true;
			}
			return false;
		}

		public static int LineCount(HayTool owner)
		{
			int num = 0;
			for (int i = 0; i < 59; i++)
			{
				if (Lines[i].Owner == owner && owner != HayTool.None)
				{
					num++;
				}
			}
			return num;
		}

		public static int TotalLevels(Func<int, bool> include = null)
		{
			int num = 0;
			for (int i = 0; i < 59; i++)
			{
				if (include == null || include(i))
				{
					num += Maximum(i);
				}
			}
			return num;
		}
	}
}
