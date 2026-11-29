using System;

namespace NeedleInAHaystack.Gameplay
{
	public static class NeedlePerkPolicy
	{
		public readonly struct Requirement
		{
			public readonly int Perk;

			public readonly int Rank;

			public Requirement(int perk, int rank)
			{
				Perk = perk;
				Rank = rank;
			}
		}

		public readonly struct Definition
		{
			public readonly string Name;

			public readonly string Description;

			public readonly string Icon;

			public readonly int Category;

			public readonly int Step;

			public readonly int[] Costs;

			public readonly Requirement[] Requires;

			public Definition(string name, string description, string icon, int category, int step, int[] costs, params Requirement[] requires)
			{
				Name = name;
				Description = description;
				Icon = icon;
				Category = category;
				Step = step;
				Costs = costs ?? Array.Empty<int>();
				Requires = requires ?? Array.Empty<Requirement>();
			}
		}

		public const int Collector = 0;

		public const int LightLoad = 1;

		public const int FastHands = 2;

		public const int FactoryTuneUp = 3;

		public const int LuckyFinds = 4;

		public const int CollectorII = 5;

		public const int GoldDigger = 6;

		public const int Contractor = 7;

		public const int Farmhand = 8;

		public const int LightLoadII = 9;

		public const int FastHandsII = 10;

		public const int FleetFoot = 11;

		public const int SpringStep = 12;

		public const int NeedleSense = 13;

		public const int CollectorsInstinct = 14;

		public const int FactoryTuneUpII = 15;

		public const int EfficientBurners = 16;

		public const int Artisan = 17;

		public const int QuickTurnaround = 18;

		public const int Overtime = 19;

		public const int PartyFavours = 20;

		public const int Tycoon = 21;

		public const int IronCrew = 22;

		public const int ClockworkFactory = 23;

		public const int NeedleMagnet = 24;

		public const int Legend = 25;

		public const int LegacyCount = 5;

		public const int Count = 26;

		public const int Maximum = 3;

		public const int HighCapacity = 32;

		public const int MoneyCategory = 0;

		public const int CrewCategory = 1;

		public const int MachinesCategory = 2;

		public const int NeedlesCategory = 3;

		public const int ContractsCategory = 4;

		public const int MasteryCategory = 5;

		public const int CategoryCount = 6;

		public static readonly Definition[] Definitions = new Definition[26]
		{
			new Definition("Collector", "Hay sale bonus: +{0}% / +{1}%", "Needle", 0, 5, Ranks(1, 1, 1)),
			new Definition("Light load", "Carry capacity: +{0}% / +{1}%", "Backpack", 1, 5, Ranks(1, 1, 1)),
			new Definition("Fast hands", "Hand and tool speed: +{0}% / +{1}%", "Gloves", 1, 5, Ranks(1, 1, 1)),
			new Definition("Factory tune-up", "Drone and robot-arm speed: +{0}% / +{1}%", "RobotArm", 2, 5, Ranks(1, 1, 1)),
			new Definition("Lucky finds", "Extra rare hay next pile: +{0} / +{1}", "Needle", 3, 1, Ranks(1, 1, 1)),
			new Definition("Collector II", "Hay sale bonus: +{0}% / +{1}%", "Needle", 0, 3, Ranks(2, 3, 4), Needs(0, 3)),
			new Definition("Gold digger", "Rare hay value: +{0}% / +{1}%", "Sorter", 0, 10, Ranks(2, 3, 4), Needs(0, 1)),
			new Definition("Contractor", "Contract rewards: +{0}% / +{1}%", "Quota", 4, 10, Ranks(1, 2, 3)),
			new Definition("Farmhand", "Pig and horse feeding pays: +{0}% / +{1}%", "Pig", 0, 10, Ranks(1, 1)),
			new Definition("Light load II", "Carry capacity: +{0}% / +{1}%", "Backpack", 1, 5, Ranks(2, 3, 4), Needs(1, 3)),
			new Definition("Fast hands II", "Hand and tool speed: +{0}% / +{1}%", "Gloves", 1, 3, Ranks(2, 3, 4), Needs(2, 3)),
			new Definition("Fleet foot", "Movement speed: +{0}% / +{1}%", "Boots", 1, 3, Ranks(1, 2, 3)),
			new Definition("Spring step", "Jump height: +{0}% / +{1}%", "Ladder", 1, 6, Ranks(1, 1)),
			new Definition("Needle sense", "Metal detector range: +{0}% / +{1}%", "MetalDetector", 3, 10, Ranks(1, 2, 3)),
			new Definition("Collector's instinct", "Chance of a needle kind not on the board: +{0}% / +{1}%", "NeedleType8", 3, 15, Ranks(2, 3, 4), Needs(4, 1)),
			new Definition("Factory tune-up II", "Drone and robot-arm speed: +{0}% / +{1}%", "RobotArm", 2, 4, Ranks(3, 4, 5), Needs(3, 3)),
			new Definition("Efficient burners", "Generator fuel lasts: +{0}% / +{1}%", "Generator", 2, 8, Ranks(1, 2, 3)),
			new Definition("Artisan", "Compost, hay paste and heavy hay bonus: +{0}% / +{1}%", "HayMixer", 2, 5, Ranks(2, 3, 4), Needs(3, 1)),
			new Definition("Quick turnaround", "Contract board wait: {0} s / {1} s", "Tutorial", 4, 20, Ranks(1, 2), Needs(7, 1)),
			new Definition("Overtime", "Timed contract clock: +{0} s / +{1} s", "SessionTimer", 4, 30, Ranks(1, 1), Needs(7, 1)),
			new Definition("Party favours", "Plushie bonus time: +{0} min / +{1} min", "PigPlush", 1, 1, Ranks(1, 1)),
			new Definition("Tycoon", "Hay sale bonus and contract rewards: +{0}% / +{1}%", "MoneySign", 5, 5, Ranks(6), Needs(5, 3), Needs(6, 3), Needs(7, 3)),
			new Definition("Iron crew", "Carry capacity, hand and tool speed and movement speed: +{0}% / +{1}%", "CrewUpgrade", 5, 5, Ranks(6), Needs(9, 3), Needs(10, 3), Needs(11, 3)),
			new Definition("Clockwork factory", "Drone and robot-arm speed: +{0}% / +{1}%", "Conveyor", 5, 6, Ranks(6), Needs(15, 3), Needs(16, 3), Needs(17, 3)),
			new Definition("Needle magnet", "Chance of an extra needle in each new haystack: +{0}% / +{1}%", "Magnet", 5, 40, Ranks(6), Needs(4, 3), Needs(13, 3), Needs(14, 3)),
			new Definition("Legend of the haystack", "Hay sale bonus and drone and robot-arm speed: +{0}% / +{1}%", "NeedleType7", 5, 5, Ranks(10), Needs(21, 1), Needs(22, 1), Needs(23, 1), Needs(24, 1))
		};

		public static readonly int[] DisplayOrder = new int[26]
		{
			0, 5, 6, 8, 1, 9, 2, 10, 11, 12,
			20, 3, 15, 17, 16, 4, 13, 14, 7, 18,
			19, 21, 22, 23, 24, 25
		};

		public static readonly int TotalRanks = SumRanks();

		public static readonly int TotalPoints = SumPoints();

		public const int MaximumOvertimeSeconds = 60;

		public static string CategoryName(int category)
		{
			return category switch
			{
				0 => "Money", 
				1 => "Crew", 
				2 => "Machines", 
				3 => "Needles", 
				4 => "Contracts", 
				_ => "Mastery", 
			};
		}

		private static Requirement Needs(int perk, int rank)
		{
			return new Requirement(perk, rank);
		}

		private static int[] Ranks(params int[] costs)
		{
			return costs;
		}

		public static string Name(int perk)
		{
			if (!Valid(perk))
			{
				return string.Empty;
			}
			return Definitions[perk].Name;
		}

		public static string Description(int perk)
		{
			if (!Valid(perk))
			{
				return string.Empty;
			}
			return Definitions[perk].Description;
		}

		public static string Icon(int perk)
		{
			if (!Valid(perk))
			{
				return "Needle";
			}
			return HayBoardIcon(Definitions[perk].Icon);
		}

		private static string HayBoardIcon(string icon)
		{
			if (!HayKindCatalog.Presented || !icon.StartsWith("NeedleType", StringComparison.Ordinal) || !int.TryParse(icon.Substring("NeedleType".Length), out var result) || result >= 47)
			{
				return icon;
			}
			return HayKindCatalog.IconName(result);
		}

		public static int Category(int perk)
		{
			if (!Valid(perk))
			{
				return 5;
			}
			return Definitions[perk].Category;
		}

		public static int DisplayRank(int perk)
		{
			return Array.IndexOf(DisplayOrder, perk);
		}

		public static int MaxRank(int perk)
		{
			if (!Valid(perk))
			{
				return 0;
			}
			return Definitions[perk].Costs.Length;
		}

		public static int Cost(int perk, int rank)
		{
			if (rank < 0 || rank >= MaxRank(perk))
			{
				return 0;
			}
			return Definitions[perk].Costs[rank];
		}

		public static int CostThrough(int perk, int rank)
		{
			int num = 0;
			for (int i = 0; i < Math.Min(rank, MaxRank(perk)); i++)
			{
				num += Definitions[perk].Costs[i];
			}
			return num;
		}

		private static bool Valid(int perk)
		{
			if (perk >= 0 && perk < 26)
			{
				return perk < Definitions.Length;
			}
			return false;
		}

		public static int Level(uint levels, int perk)
		{
			if (perk < 0 || perk >= 5)
			{
				return 0;
			}
			return (int)((levels >> perk * 2) & 3);
		}

		public static uint WithLevel(uint levels, int perk, int level)
		{
			if (perk < 0 || perk >= 5)
			{
				return levels;
			}
			return (levels & (uint)(~(3 << perk * 2))) | (uint)(Math.Clamp(level, 0, 3) << perk * 2);
		}

		public static int HighLevel(ulong high, int perk)
		{
			if (perk < 5 || perk >= 26)
			{
				return 0;
			}
			return (int)((high >> (perk - 5) * 2) & 3);
		}

		public static ulong WithHighLevel(ulong high, int perk, int level)
		{
			if (perk < 5 || perk >= 26)
			{
				return high;
			}
			int num = (perk - 5) * 2;
			return (high & (ulong)(~(3L << num))) | (ulong)((long)Math.Clamp(level, 0, MaxRank(perk)) << num);
		}

		public static int LevelOf(uint legacy, ulong high, int perk)
		{
			return Math.Min(MaxRank(perk), (perk < 5) ? Level(legacy, perk) : HighLevel(high, perk));
		}

		public static int Spent(uint levels)
		{
			return PointsSpent(levels, 0uL);
		}

		public static int PointsSpent(uint legacy, ulong high)
		{
			int num = 0;
			for (int i = 0; i < 26; i++)
			{
				num += CostThrough(i, LevelOf(legacy, high, i));
			}
			return num;
		}

		public static int Unlocked(long depositedNeedles)
		{
			return (int)Math.Clamp(depositedNeedles, 0L, TotalPoints);
		}

		public static int Available(long depositedNeedles, uint legacy, ulong high)
		{
			return Math.Max(0, Unlocked(depositedNeedles) - PointsSpent(legacy, high));
		}

		public static int Next(long depositedNeedles)
		{
			if (depositedNeedles >= TotalPoints)
			{
				return 0;
			}
			return (int)Math.Max(0L, depositedNeedles) + 1;
		}

		public static bool RequirementsMet(uint legacy, ulong high, int perk)
		{
			if (!Valid(perk))
			{
				return false;
			}
			Requirement[] requires = Definitions[perk].Requires;
			for (int i = 0; i < requires.Length; i++)
			{
				Requirement requirement = requires[i];
				if (LevelOf(legacy, high, requirement.Perk) < requirement.Rank)
				{
					return false;
				}
			}
			return true;
		}

		public static bool CanChoose(long depositedNeedles, uint legacy, ulong high, int perk, int expectedLevel)
		{
			if (Valid(perk) && expectedLevel == LevelOf(legacy, high, perk) && expectedLevel < MaxRank(perk) && RequirementsMet(legacy, high, perk))
			{
				return Available(depositedNeedles, legacy, high) >= Cost(perk, expectedLevel);
			}
			return false;
		}

		public static int DisplayValue(int perk, int rank)
		{
			if (!Valid(perk))
			{
				return 0;
			}
			rank = Math.Clamp(rank, 0, MaxRank(perk));
			if (perk == 18)
			{
				return BoardWaitSeconds(rank);
			}
			return Definitions[perk].Step * rank;
		}

		private static int Of(uint legacy, ulong high, int perk)
		{
			return Definitions[perk].Step * LevelOf(legacy, high, perk);
		}

		public static int SalePercent(uint legacy, ulong high)
		{
			return Of(legacy, high, 0) + Of(legacy, high, 5) + Of(legacy, high, 21) + Of(legacy, high, 25);
		}

		public static int ContractPercent(uint legacy, ulong high)
		{
			return Of(legacy, high, 7) + Of(legacy, high, 21);
		}

		public static int RareHayPercent(uint legacy, ulong high)
		{
			return Of(legacy, high, 6);
		}

		public static int AnimalFeedPercent(uint legacy, ulong high)
		{
			return Of(legacy, high, 8);
		}

		public static int CarryPercent(uint legacy, ulong high)
		{
			return Of(legacy, high, 1) + Of(legacy, high, 9) + Of(legacy, high, 22);
		}

		public static int HandSpeedPercent(uint legacy, ulong high)
		{
			return Of(legacy, high, 2) + Of(legacy, high, 10) + Of(legacy, high, 22);
		}

		public static int MovementPercent(uint legacy, ulong high)
		{
			return Of(legacy, high, 11) + Of(legacy, high, 22);
		}

		public static int JumpPercent(uint legacy, ulong high)
		{
			return Of(legacy, high, 12);
		}

		public static int AutomationPercent(uint legacy, ulong high)
		{
			return Of(legacy, high, 3) + Of(legacy, high, 15) + Of(legacy, high, 23) + Of(legacy, high, 25);
		}

		public static int FuelPercent(uint legacy, ulong high)
		{
			return Of(legacy, high, 16);
		}

		public static int ProductPercent(uint legacy, ulong high)
		{
			return Of(legacy, high, 17);
		}

		public static int DetectorPercent(uint legacy, ulong high)
		{
			return Of(legacy, high, 13);
		}

		public static int NewKindPercent(uint legacy, ulong high)
		{
			return Of(legacy, high, 14);
		}

		public static int ExtraRareHay(uint legacy, ulong high)
		{
			return Of(legacy, high, 4);
		}

		public static int ExtraNeedlePercent(uint legacy, ulong high)
		{
			return DisplayValue(24, LevelOf(legacy, high, 24));
		}

		public static int ContractBoardWaitSeconds(uint legacy, ulong high)
		{
			return BoardWaitSeconds(LevelOf(legacy, high, 18));
		}

		public static int OvertimeSeconds(uint legacy, ulong high)
		{
			return Of(legacy, high, 19);
		}

		public static int PlushieSeconds(uint legacy, ulong high)
		{
			return 60 * Of(legacy, high, 20);
		}

		public static int BoardWaitSeconds(int rank)
		{
			return (int)Math.Round(180.0 * (double)(100 - Definitions[18].Step * Math.Clamp(rank, 0, MaxRank(18))) / 100.0);
		}

		public static int LinePercent(uint legacy, ulong high, int perk)
		{
			return perk switch
			{
				1 => CarryPercent(legacy, high), 
				2 => HandSpeedPercent(legacy, high), 
				3 => AutomationPercent(legacy, high), 
				_ => 5 * LevelOf(legacy, high, perk), 
			};
		}

		public static int Sale(int credits, int level, ref int remainder)
		{
			return SaleAtPercent(credits, Math.Clamp(level, 0, 3) * 5, ref remainder);
		}

		public static int SaleAtPercent(int credits, int percent, ref int remainder)
		{
			long num = (long)Math.Max(0, credits) * (long)Math.Max(0, percent) + Math.Clamp(remainder, 0, 99);
			remainder = (int)(num % 100);
			return (int)Math.Min(2147483647L, Math.Max(0, credits) + num / 100);
		}

		private static int SumRanks()
		{
			int num = 0;
			Definition[] definitions = Definitions;
			for (int i = 0; i < definitions.Length; i++)
			{
				Definition definition = definitions[i];
				num += definition.Costs.Length;
			}
			return num;
		}

		private static int SumPoints()
		{
			int num = 0;
			Definition[] definitions = Definitions;
			for (int i = 0; i < definitions.Length; i++)
			{
				int[] costs = definitions[i].Costs;
				foreach (int num2 in costs)
				{
					num += num2;
				}
			}
			return num;
		}
	}
}
