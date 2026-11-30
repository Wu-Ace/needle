using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class FactoryCatalog
	{
		public static readonly HayTool[] Items = new HayTool[42]
		{
			HayTool.Conveyor,
			HayTool.Shredder,
			HayTool.Splitter,
			HayTool.Sorter,
			HayTool.BalePress,
			HayTool.RobotArm,
			HayTool.Drone,
			HayTool.ConveyorDetector,
			HayTool.ConveyorTJunction,
			HayTool.Platform,
			HayTool.Ladder,
			HayTool.Fence,
			HayTool.Generator,
			HayTool.PowerPole,
			HayTool.RobotVacuum,
			HayTool.Clutcher,
			HayTool.Hopper,
			HayTool.FilterConveyor,
			HayTool.Joiner,
			HayTool.HayPackager,
			HayTool.Phone,
			HayTool.Floor,
			HayTool.Bridge,
			HayTool.StorageSilo,
			HayTool.BeltLift,
			HayTool.WaterPump,
			HayTool.Composter,
			HayTool.HorizontalPipe,
			HayTool.VerticalPipe,
			HayTool.PipeJunction,
			HayTool.FlexiblePipe,
			HayTool.HayMixer,
			HayTool.HayMolder,
			HayTool.LootLocker,
			HayTool.OilPump,
			HayTool.Sprinkler,
			HayTool.Bench,
			HayTool.Easel,
			HayTool.Torch,
			HayTool.BlueprintShelf,
			HayTool.IndustrialLight,
			HayTool.Crane
		};

		public static int BufferCapacity(HayTool tool)
		{
			switch (tool)
			{
			case HayTool.StorageSilo:
				return SiloStorageUpgrade.Capacity(0);
			case HayTool.Hopper:
				return 30000;
			case HayTool.BalePress:
				return FullGameFeatures.Enabled ? 65535 : 24000;
			case HayTool.Splitter:
			case HayTool.Sorter:
				return 12000;
			default:
				return 0;
			}
		}

		public static bool IsExperimental(HayTool tool)
		{
			return tool == HayTool.AutomationSwitch;
		}

		public static bool IsFactoryItem(HayTool tool)
		{
			switch (tool)
			{
			default:
				return tool == HayTool.IndustrialLight;
			case HayTool.Splitter:
			case HayTool.Sorter:
			case HayTool.Hopper:
			case HayTool.BalePress:
			case HayTool.Platform:
			case HayTool.Fence:
			case HayTool.Generator:
			case HayTool.PowerPole:
			case HayTool.StorageSilo:
			case HayTool.BeltLift:
			case HayTool.ConveyorTJunction:
			case HayTool.FilterConveyor:
			case HayTool.Joiner:
			case HayTool.HayPackager:
			case HayTool.Floor:
			case HayTool.Bridge:
			case HayTool.WaterPump:
			case HayTool.Composter:
			case HayTool.HorizontalPipe:
			case HayTool.VerticalPipe:
			case HayTool.PipeJunction:
			case HayTool.HayMixer:
			case HayTool.HayMolder:
			case HayTool.FlexiblePipe:
			case HayTool.LootLocker:
			case HayTool.OilPump:
			case HayTool.Sprinkler:
			case HayTool.Bench:
			case HayTool.Easel:
			case HayTool.Torch:
			case HayTool.BlueprintShelf:
				return true;
			case HayTool.AutomationSwitch:
				return true;
			}
		}

		public static bool IsMachine(HayTool tool)
		{
			if (IsFactoryItem(tool))
			{
				if (tool != HayTool.Platform && tool != HayTool.Fence && tool != HayTool.Generator && tool != HayTool.PowerPole && tool != HayTool.AutomationSwitch && tool != HayTool.ConveyorTJunction && tool != HayTool.Joiner && tool != HayTool.Floor && tool != HayTool.Bridge && tool != HayTool.WaterPump && tool != HayTool.HorizontalPipe && tool != HayTool.VerticalPipe && tool != HayTool.PipeJunction && tool != HayTool.FlexiblePipe && tool != HayTool.OilPump && tool != HayTool.Sprinkler && tool != HayTool.Bench && tool != HayTool.Easel && tool != HayTool.Torch && tool != HayTool.BlueprintShelf)
				{
					return tool != HayTool.IndustrialLight;
				}
				return false;
			}
			return false;
		}

		public static bool SoldHere(HayTool tool)
		{
			return Array.IndexOf(Items, tool) >= 0;
		}

		public static int PortCount(HayTool tool)
		{
			switch (tool)
			{
			default:
				return 2;
			case HayTool.Splitter:
			case HayTool.Sorter:
			case HayTool.ConveyorTJunction:
			case HayTool.FilterConveyor:
			case HayTool.Joiner:
				return 3;
			case HayTool.Generator:
			case HayTool.AutomationSwitch:
				return 1;
			}
		}

		public static Vector3 Port(HayTool tool, int index)
		{
			switch (tool)
			{
			case HayTool.HayPackager:
				return new Vector3(0f, 0f, (index == 0) ? (-1.5f) : 1.5f);
			case HayTool.Generator:
				return new Vector3(0f, 0.19f, -1.125f);
			case HayTool.BeltLift:
				if (index != 0)
				{
					return new Vector3(0f, 2f, 1.5f);
				}
				return new Vector3(0f, 0f, -1.5f);
			case HayTool.Splitter:
				if (index != 0)
				{
					return new Vector3((index == 1) ? (-1.75f) : 1.75f, 0f, 2.05f);
				}
				return new Vector3(0f, 0f, -1.5f);
			case HayTool.Joiner:
				if (index != 2)
				{
					return new Vector3((index == 0) ? (-1.75f) : 1.75f, 0f, -2.05f);
				}
				return new Vector3(0f, 0f, 1.5f);
			case HayTool.ConveyorTJunction:
			case HayTool.FilterConveyor:
				return index switch
				{
					0 => new Vector3(-2f, 0f, 0f), 
					1 => new Vector3(2f, 0f, 0f), 
					_ => new Vector3(0f, 0f, -2f), 
				};
			default:
			{
				float num = Size(tool).z * 0.5f;
				return new Vector3((tool != HayTool.Sorter || index <= 0) ? 0f : ((index == 1) ? (-0.62f) : 0.62f), -0.03999999f, (index == 0) ? (0f - num) : num);
			}
			}
		}

		public static Vector3 Size(HayTool tool)
		{
			switch (tool)
			{
			case HayTool.Generator:
				return new Vector3(2f, 2f, 2f);
			case HayTool.PowerPole:
				return new Vector3(0.6f, 4f, 0.6f);
			case HayTool.Splitter:
				return new Vector3(4.68f, 0.65f, 4.1f);
			case HayTool.Joiner:
				return new Vector3(4.68f, 0.65f, 4.1f);
			case HayTool.Platform:
				return new Vector3(5f, 3f, 5f);
			case HayTool.Floor:
				return new Vector3(5f, 0.3f, 5f);
			case HayTool.Bridge:
				return new Vector3(2f, 1.1f, 4f);
			case HayTool.WaterPump:
				return new Vector3(1.2f, 1.3f, 1.6f);
			case HayTool.Composter:
				return new Vector3(2.5f, 2.2f, 3f);
			case HayTool.HayMixer:
				return new Vector3(2.5f, 2.8f, 3f);
			case HayTool.HayMolder:
				return new Vector3(2.5f, 2.4f, 3f);
			case HayTool.HorizontalPipe:
				return new Vector3(0.4f, 0.5f, 2f);
			case HayTool.VerticalPipe:
				return new Vector3(0.34f, 1f, 0.34f);
			case HayTool.PipeJunction:
				return new Vector3(0.72f, 0.5f, 0.72f);
			case HayTool.FlexiblePipe:
				return new Vector3(0.4f, 0.5f, 2f);
			case HayTool.Fence:
				return new Vector3(2.4f, 0.8f, 0.16f);
			case HayTool.Hopper:
				return new Vector3(2f, 2f, 2f);
			case HayTool.BalePress:
				return new Vector3(2.5f, 2f, 3f);
			case HayTool.HayPackager:
				return new Vector3(2.5f, 2.5f, 3f);
			case HayTool.StorageSilo:
				return new Vector3(2.8f, 4f, 2.8f);
			case HayTool.LootLocker:
				return LootLockerPolicy.Size;
			case HayTool.OilPump:
				return OilSprinklerPolicy.PumpSize;
			case HayTool.Sprinkler:
				return OilSprinklerPolicy.SprinklerSize;
			case HayTool.Bench:
				return BenchPolicy.Size;
			case HayTool.Easel:
				return PaintingPolicy.EaselSize;
			case HayTool.Torch:
				return TorchPolicy.Size;
			case HayTool.BlueprintShelf:
				return BlueprintShelfPolicy.Size;
			case HayTool.IndustrialLight:
				return IndustrialLightPolicy.Size;
			case HayTool.BeltLift:
				return new Vector3(2f, 2.5f, 3f);
			case HayTool.AutomationSwitch:
				return new Vector3(0.8f, 1f, 0.8f);
			case HayTool.ConveyorTJunction:
			case HayTool.FilterConveyor:
				return new Vector3(4f, 0.65f, 4f);
			default:
				return new Vector3(2.5f, 0.65f, 2.5f);
			}
		}

		public static string Description(HayTool tool)
		{
			return tool switch
			{
				HayTool.Jetpack => "Keep in your hotbar. Press jump again in the air, then hold to fly. Fuel recharges on the ground.", 
				HayTool.Phone => "Open the shop from anywhere. Orders go to your hotbar, or next to you when it is full.", 
				HayTool.Cannon => "Launch a crewmate, bowling ball or cannonball. Adjust elevation before firing.", 
				HayTool.Cannonball => "Reusable heavy ammunition for the cannon.", 
				HayTool.Laser => "Carves a narrow path through hay. Overheats with use. Lethal to players.", 
				HayTool.Fan => "Blows loose objects and gently removes hay. Works held or on the ground.", 
				HayTool.Bazooka => "Fires one unlit Bomb from your hotbar. Two-second reload.", 
				HayTool.Conveyor => "Moves hay between your machines.", 
				HayTool.Shredder => "Sells the hay and items you feed into it.", 
				HayTool.FilterConveyor => "Routes matching cargo to the side. Other cargo continues straight.", 
				HayTool.Hopper => "Stores hay and feeds it out steadily.", 
				HayTool.Splitter => "Alternates hay between two outputs.", 
				HayTool.Joiner => "Merges two incoming conveyors into one output.", 
				HayTool.Sorter => "Separates needles and rare hay from mixed bundles. Ordinary hay uses the other output.", 
				HayTool.BalePress => FullGameFeatures.Enabled ? "Presses hay into cubes worth 25% more. Each further press shrinks a cube and raises it to 40%, then 50%." : "Presses passing hay to increase its sale value by 25%. No minimum batch.", 
				HayTool.HayPackager => "Boxes passing hay for an extra 25% of its base sale value. Each piece can be packaged once.", 
				HayTool.StorageSilo => "Stores hay until you choose how much to release onto a belt.", 
				HayTool.LootLocker => "Stores the loot that goes in at the back, up to 100 of a kind per slot. Open it to drop items out at the front.", 
				HayTool.BeltLift => "Moves hay up to a higher conveyor level, or down to a lower one.", 
				HayTool.Clutcher => "Grips hay in front and ejects it through the rear tube.", 
				HayTool.RobotVacuum => "Roams for hay, fills up, then unloads onto a conveyor or into a shredder or generator.", 
				HayTool.AutomationSwitch => "Turns nearby automation machines and belts on or off.", 
				HayTool.ConveyorTJunction => "Merges a side conveyor into a one-way main conveyor.", 
				HayTool.RobotArm => "Collects nearby hay automatically.", 
				HayTool.Drone => "Flies out to collect and deliver hay.", 
				HayTool.ConveyorDetector => "Stops needles and nails passing along a conveyor.", 
				HayTool.Platform => "Build higher floors for your equipment.", 
				HayTool.Floor => "Snaps beside platforms and other floors, or lies on the ground.", 
				HayTool.Bridge => "Aim between two platforms for a walkway, or from a platform to the ground for a ramp.", 
				HayTool.WaterPump => "Pumps lake water into pipes. Place it at the lake and power it.", 
				HayTool.Composter => "Turns hay bales into compost worth 50% more. Needs power and water.", 
				HayTool.HayMixer => "Mixes hay bales with water into hay paste worth 50% more. Needs power and water.", 
				HayTool.HayMolder => "Molds hay paste into heavy hay ingots worth 125% more. Needs power.", 
				HayTool.HorizontalPipe => "Carries water. Snaps to pipes, pumps and composters.", 
				HayTool.VerticalPipe => "Carries water up or down. Stacks on a 4-way pipe.", 
				HayTool.PipeJunction => "Joins up to four pipes, plus a vertical pipe above or below.", 
				HayTool.FlexiblePipe => "A bendable hose between two free pipe ends, up to 10 m apart.", 
				HayTool.OilPump => "Pumps oil into pipes, which never mix oil and water. Place it on a black oil patch near the map's edge.", 
				HayTool.Sprinkler => "Fits on any open pipe end. Sprays the oil its pipe brings. Harvesting machines, bale presses and generators within 11 m work 25% faster.", 
				HayTool.Ladder => "Reach higher floors and hay.", 
				HayTool.Generator => "Burns hay for electricity. Rare hay lasts longer.", 
				HayTool.PowerPole => "Carries electricity between poles and nearby machines.", 
				HayTool.Fence => "Snap fences together to keep pigs in a pen.", 
				HayTool.Bench => "A picnic bench for the crew. Up to three crewmates can sit on it at once.", 
				HayTool.Easel => "A stand with a blank canvas. Paint on it together; the picture stays with the canvas.", 
				HayTool.Torch => "A standing fire torch that lights up the farm around it at night.", 
				HayTool.BlueprintShelf => "Drop blueprints onto its boards to put them away, sorted by type. Open it to take them out again.", 
				HayTool.IndustrialLight => "An electric floodlight on a stand. It lights up a wide area at night, far brighter than a torch. Needs power.", 
				HayTool.Crane => "A tower crane you drive from its cab. Grab big chunks of hay from the haystack and drop them on a belt, in a hopper or into a shredder. Needs power.", 
				HayTool.CranePickupMarker => "Where an automatic crane grabs its hay. Place it on the haystack within the crane's reach.", 
				HayTool.CraneDropMarker => "Where an automatic crane drops its load. Place it on a belt, a hopper or a shredder within the crane's reach.", 
				_ => string.Empty, 
			};
		}
	}
}
