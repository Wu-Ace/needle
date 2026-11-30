using System;
using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;

namespace NeedleInAHaystack
{
	public static class AdminSpawnCatalog
	{
		public const int FirstNonToolArgument = 256;

		public const int HorseArgument = 256;

		public const string HorseLabel = "Horse (wild)";

		public const int WildDogArgument = 257;

		public const int TamedDogArgument = 258;

		public const string WildDogLabel = "Dog (wild)";

		public const string TamedDogLabel = "Dog (tamed, yours)";

		public const int LastNonToolArgument = 258;

		public static bool IsSpawnableTool(HayTool tool)
		{
			if (tool != HayTool.None && tool != HayTool.Hands && Enum.IsDefined(typeof(HayTool), tool))
			{
				return HaystackBalance.IsValidTool(tool);
			}
			return false;
		}

		public static bool IsDogArgument(int argument)
		{
			if (argument != 257)
			{
				return argument == 258;
			}
			return true;
		}

		public static bool IsValidArgument(int argument)
		{
			if (argument != 256 && !IsDogArgument(argument))
			{
				if (argument >= 0 && argument <= 255)
				{
					return IsSpawnableTool((HayTool)argument);
				}
				return false;
			}
			return true;
		}

		public static AdminSpawnCategory CategoryOf(HayTool tool)
		{
			switch (tool)
			{
			case HayTool.Pig:
				return AdminSpawnCategory.Animals;
			case HayTool.Needle:
			case HayTool.StrongGrip:
			case HayTool.Tutorial:
			case HayTool.PaintingCanvas:
				return AdminSpawnCategory.Other;
			default:
				if (BuriedFindInventory.IsFindTool(tool))
				{
					return AdminSpawnCategory.Finds;
				}
				if (tool != HayTool.Phone && (AutomationBalance.IsBlueprint(tool) || FactoryCatalog.SoldHere(tool) || FactoryCatalog.IsFactoryItem(tool) || tool == HayTool.Conveyor || tool == HayTool.Shredder))
				{
					return AdminSpawnCategory.Structures;
				}
				return AdminSpawnCategory.Tools;
			}
		}

		public static string CategoryName(AdminSpawnCategory category)
		{
			return category switch
			{
				AdminSpawnCategory.Tools => "Tools", 
				AdminSpawnCategory.Structures => "Machines and structures", 
				AdminSpawnCategory.Finds => "Finds and throwables", 
				AdminSpawnCategory.Animals => "Animals", 
				_ => "Other", 
			};
		}

		public static string Label(int argument)
		{
			if (argument >= 0)
			{
				if (argument <= 255)
				{
					return HayToolNames.DisplayName((HayTool)argument);
				}
				switch (argument)
				{
				case 256:
					return "Horse (wild)";
				case 257:
					return "Dog (wild)";
				case 258:
					return "Dog (tamed, yours)";
				}
			}
			return "Unknown object";
		}

		public static List<AdminSpawnEntry> Build(Func<HayTool, bool> allowsTool, bool horses)
		{
			List<AdminSpawnEntry> list = new List<AdminSpawnEntry>();
			foreach (HayTool value in Enum.GetValues(typeof(HayTool)))
			{
				if (IsSpawnableTool(value) && (allowsTool == null || allowsTool(value)))
				{
					list.Add(new AdminSpawnEntry((int)value, CategoryOf(value), Label((int)value)));
				}
			}
			if (horses)
			{
				list.Add(new AdminSpawnEntry(256, AdminSpawnCategory.Animals, "Horse (wild)"));
				list.Add(new AdminSpawnEntry(257, AdminSpawnCategory.Animals, "Dog (wild)"));
				list.Add(new AdminSpawnEntry(258, AdminSpawnCategory.Animals, "Dog (tamed, yours)"));
			}
			list.Sort((AdminSpawnEntry a, AdminSpawnEntry b) => (a.Category == b.Category) ? StringComparer.OrdinalIgnoreCase.Compare(a.Label, b.Label) : a.Category.CompareTo(b.Category));
			return list;
		}
	}
}
