using System;

namespace NeedleInAHaystack.Gameplay
{
	public static class RareHayProgressionValue
	{
		public static ulong RestorePurchases(NeedleRunSaveData saved)
		{
			if (saved == null)
			{
				return 0uL;
			}
			if (saved.rareValueProgressionInitialized)
			{
				return saved.rareValuePurchasedMask;
			}
			ulong mask = ((saved.factoryProgressionVersion > 0 && saved.factoryPurchasedMask != ulong.MaxValue) ? saved.factoryPurchasedMask : 0);
			if (saved.toolDrops != null)
			{
				foreach (NeedleToolDropSaveData toolDrop in saved.toolDrops)
				{
					if (toolDrop != null)
					{
						Add(toolDrop.tool);
					}
				}
			}
			if (saved.playerInventories != null)
			{
				foreach (NeedlePlayerInventorySaveData playerInventory in saved.playerInventories)
				{
					if (playerInventory != null)
					{
						Add(playerInventory.slot0);
						Add(playerInventory.slot1);
						Add(playerInventory.slot2);
						Add(playerInventory.slot3);
						Add(playerInventory.slot4);
						Add(playerInventory.slot5);
						Add(playerInventory.slot6);
					}
				}
			}
			return mask;
			void Add(int tool)
			{
				if (tool >= 0 && tool < 64)
				{
					mask |= FactoryProgression.Bit((HayTool)tool);
				}
			}
		}

		public static int Value(HayRarity rarity, int baseValue, ulong purchases, bool fullGame)
		{
			return ValueWithMachines(rarity, baseValue, purchases, fullGame, int.MaxValue, int.MaxValue);
		}

		public static int ValueWithMachines(HayRarity rarity, int baseValue, ulong purchases, bool fullGame, int tierThreeMachines, int tierFourMachines)
		{
			if (!fullGame || rarity == HayRarity.Common)
			{
				return baseValue;
			}
			int num = 5;
			int num2 = (((Has(HayTool.Drone) || Has(HayTool.RobotVacuum)) && tierFourMachines >= num) ? 4 : (((Has(HayTool.RobotArm) || Has(HayTool.Clutcher)) && tierThreeMachines >= num) ? 3 : ((Has(HayTool.Sorter) || Has(HayTool.BalePress)) ? 2 : (Has(HayTool.Conveyor) ? 1 : 0)))) switch
			{
				1 => 200, 
				2 => 1000, 
				3 => 2500, 
				4 => 5000, 
				_ => 0, 
			};
			return Math.Max(baseValue, rarity switch
			{
				HayRarity.Gold => num2, 
				HayRarity.Lapis => num2 * 3, 
				HayRarity.Diamond => num2 * 10, 
				_ => 0, 
			});
			bool Has(HayTool tool)
			{
				return (purchases & FactoryProgression.Bit(tool)) != 0;
			}
		}
	}
}
