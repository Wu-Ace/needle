namespace NeedleInAHaystack.Gameplay
{
	internal static class ShopItemDescriptions
	{
		internal static string For(HayTool tool)
		{
			return tool switch
			{
				HayTool.Shovel => "Scoop hay into bales.", 
				HayTool.Pitchfork => "Scoop larger loads of hay.", 
				HayTool.Vacuum => "Vacuum up hay for easy unloading.", 
				HayTool.Wheelbarrow => "Carry large loads of hay.", 
				HayTool.Bucket => "Collect and carry hay.", 
				HayTool.Conveyor => "Move hay to your machines.", 
				HayTool.Shredder => "Turn hay into money.", 
				HayTool.MetalDetector => "Find buried metal.", 
				HayTool.Magnet => "Pull nearby metal to you.", 
				HayTool.Bomb => "Clear hay with a huge blast.", 
				HayTool.Dynamite => "Blast through the hay.", 
				HayTool.Drone => "Fly hay to a conveyor or shredder.", 
				HayTool.RobotArm => "Load nearby hay onto a conveyor or shredder.", 
				HayTool.ConveyorDetector => "Stops needles and nails, even inside bundles. Needles trigger a gold light and a louder alarm.", 
				HayTool.Sorter => FactoryCatalog.Description(HayTool.Sorter), 
				HayTool.BalePress => FactoryCatalog.Description(HayTool.BalePress), 
				HayTool.HayPackager => FactoryCatalog.Description(HayTool.HayPackager), 
				HayTool.Ladder => "Climb to higher places.", 
				HayTool.Blower => "Blow hay out of the way.", 
				HayTool.StrongGrip => "Grab more hay by hand.", 
				_ => string.Empty, 
			};
		}
	}
}
