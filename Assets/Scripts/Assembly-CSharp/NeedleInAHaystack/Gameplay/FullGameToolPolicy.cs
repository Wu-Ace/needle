using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class FullGameToolPolicy
	{
		public static bool IsFullGameOnly(HayTool tool)
		{
			if (tool != HayTool.RobotVacuum && tool != HayTool.Bazooka && tool != HayTool.Cannon && tool != HayTool.Cannonball && tool != HayTool.Megaphone && tool != HayTool.Fan && tool != HayTool.Laser && tool != HayTool.Balloon && tool != HayTool.UnlabeledPills && tool != HayTool.Jetpack && tool != HayTool.AirstrikeRemote && tool != HayTool.Basketball && tool != HayTool.Clutcher && tool != HayTool.Hopper && tool != HayTool.FilterConveyor && tool != HayTool.Joiner && tool != HayTool.HayPackager && tool != HayTool.MrTidy && tool != HayTool.Phone && tool != HayTool.Floor && tool != HayTool.Bridge && tool != HayTool.StorageSilo && tool != HayTool.BeltLift && tool != HayTool.WaterPump && tool != HayTool.Composter && tool != HayTool.HorizontalPipe && tool != HayTool.VerticalPipe && tool != HayTool.PipeJunction && tool != HayTool.HayMixer && tool != HayTool.HayMolder && tool != HayTool.FlexiblePipe && tool != HayTool.LootLocker && tool != HayTool.Dice && tool != HayTool.SoulOrb && tool != HayTool.OilPump && tool != HayTool.Sprinkler && tool != HayTool.Bench && tool != HayTool.Easel && tool != HayTool.PaintingCanvas && tool != HayTool.Torch && tool != HayTool.BlueprintShelf && tool != HayTool.IndustrialLight && tool != HayTool.Crane && tool != HayTool.CranePickupMarker && tool != HayTool.CraneDropMarker)
			{
				return tool == HayTool.Bone;
			}
			return true;
		}

		public static bool Allows(HayTool tool)
		{
			if (tool == HayTool.Cannon)
			{
				return false;
			}
			IsFullGameOnly(tool);
			if (!CranePolicy.IsCranePart(tool) || (!RoyaleSession.IsActive && CranePolicy.Enabled))
			{
				if (tool == HayTool.SoulOrb)
				{
					return SoulOrbPolicy.Enabled;
				}
				return true;
			}
			return false;
		}

		public static GameObject CreateBazookaVisual()
		{
			if (!Allows(HayTool.Bazooka))
			{
				return null;
			}
			GameObject gameObject = global::RecoveryArt.LoadModel("FullGameTools/Bazooka Visual");
			if (gameObject == null)
			{
				return null;
			}
			GameObject gameObject2 = Object.Instantiate(gameObject);
			gameObject2.AddComponent<BazookaReloadPresentation>();
			return gameObject2;
		}
	}
}
