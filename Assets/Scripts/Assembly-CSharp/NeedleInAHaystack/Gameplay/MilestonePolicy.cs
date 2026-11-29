using System;

namespace NeedleInAHaystack.Gameplay
{
	public static class MilestonePolicy
	{
		public enum Kind
		{
			None = 0,
			Hay = 1,
			MachineHay = 2,
			PressedLoads = 3,
			Products = 4,
			Paste = 5,
			DogFetches = 6
		}

		public const int Count = 7;

		public const int CollectHay = 1;

		public const int CollectMoreHay = 2;

		public const int MachineHay = 3;

		public const int PressLoads = 4;

		public const int Products = 5;

		public const int MixPaste = 6;

		public const int DogFetches = 7;

		private static readonly HayTool[] None = Array.Empty<HayTool>();

		private static readonly HayTool[][] Opened = new HayTool[8][]
		{
			None,
			new HayTool[5]
			{
				HayTool.Pitchfork,
				HayTool.Bench,
				HayTool.Easel,
				HayTool.Torch,
				HayTool.BlueprintShelf
			},
			new HayTool[3]
			{
				HayTool.Vacuum,
				HayTool.Clutcher,
				HayTool.IndustrialLight
			},
			(!CranePolicy.Enabled) ? new HayTool[2]
			{
				HayTool.RobotArm,
				HayTool.BalePress
			} : new HayTool[3]
			{
				HayTool.RobotArm,
				HayTool.BalePress,
				HayTool.Crane
			},
			new HayTool[7]
			{
				HayTool.HayPackager,
				HayTool.WaterPump,
				HayTool.Composter,
				HayTool.HorizontalPipe,
				HayTool.VerticalPipe,
				HayTool.PipeJunction,
				HayTool.FlexiblePipe
			},
			new HayTool[2]
			{
				HayTool.HayMixer,
				HayTool.Drone
			},
			new HayTool[3]
			{
				HayTool.HayMolder,
				HayTool.OilPump,
				HayTool.Sprinkler
			},
			None
		};

		public static int AllDone => Through(7);

		public static Kind KindOf(int id)
		{
			switch (id)
			{
			case 1:
			case 2:
				return Kind.Hay;
			case 3:
				return Kind.MachineHay;
			case 4:
				return Kind.PressedLoads;
			case 5:
				return Kind.Products;
			case 6:
				return Kind.Paste;
			case 7:
				return Kind.DogFetches;
			default:
				return Kind.None;
			}
		}

		public static int Target(int id)
		{
			return id switch
			{
				1 => 2000, 
				2 => 30000, 
				3 => 15000, 
				4 => 20, 
				5 => 20, 
				6 => 15, 
				7 => 10, 
				_ => 0, 
			};
		}

		public static string ObjectiveKey(int id)
		{
			switch (id)
			{
			case 1:
			case 2:
				return "Collect {0} hay";
			case 3:
				return "Collect {0} hay with Clutchers";
			case 4:
				return "Press {0} hay loads";
			case 5:
				return "Make {0} hay packages or compost bales";
			case 6:
				return "Mix {0} loads of hay paste";
			case 7:
				return "Have dogs bring {0} items to a Loot Locker";
			default:
				return string.Empty;
			}
		}

		public static HayTool[] Opens(int id)
		{
			if (id < 1 || id > 7)
			{
				return None;
			}
			return Opened[id];
		}

		public static int RequiredFor(HayTool tool)
		{
			for (int i = 1; i <= 7; i++)
			{
				if (Array.IndexOf(Opened[i], tool) >= 0)
				{
					return i;
				}
			}
			return 0;
		}

		public static int Bit(int id)
		{
			if (id < 1 || id > 7)
			{
				return 0;
			}
			return 1 << id;
		}

		public static bool IsDone(int mask, int id)
		{
			return (mask & Bit(id)) != 0;
		}

		public static int Through(int id)
		{
			int num = 0;
			for (int i = 1; i <= Math.Min(id, 7); i++)
			{
				num |= Bit(i);
			}
			return num;
		}

		public static int Current(int mask)
		{
			for (int i = 1; i <= 7; i++)
			{
				if (!IsDone(mask, i))
				{
					return i;
				}
			}
			return 0;
		}

		public static int Normalize(int mask)
		{
			return mask & AllDone;
		}
	}
}
