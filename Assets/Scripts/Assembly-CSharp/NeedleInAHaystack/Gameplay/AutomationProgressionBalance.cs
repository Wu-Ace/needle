namespace NeedleInAHaystack.Gameplay
{
	public static class AutomationProgressionBalance
	{
		public static float VacuumMultiplier(bool fullGame)
		{
			if (!fullGame)
			{
				return 1f;
			}
			return 0.65f;
		}

		public static float VacuumTierMultiplier(int level, bool fullGame)
		{
			if (fullGame)
			{
				if (level > 0)
				{
					return 0.9f;
				}
				return 0.8f;
			}
			return 1f;
		}

		public static int CapacityMultiplier(HayTool tool, bool fullGame)
		{
			if (fullGame)
			{
				return FullGameEconomy.MachineCapacityMultiplier(tool);
			}
			return 1;
		}

		public static int PurchasePrice(HayTool tool, int existing, bool fullGame)
		{
			if (!fullGame)
			{
				return existing;
			}
			return tool switch
			{
				HayTool.Clutcher => 24000, 
				HayTool.RobotArm => 48000, 
				HayTool.Drone => 90000, 
				HayTool.Vacuum => 132000, 
				HayTool.RobotVacuum => 60000, 
				_ => existing, 
			};
		}
	}
}
