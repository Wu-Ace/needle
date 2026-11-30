using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class HayHeldPresentationProfiles
	{
		public const string ResourceName = "HeldItemPoseLibrary";

		private static HayHeldPresentationLibrary overrideLibrary;

		private static bool overrideLookupComplete;

		private static readonly HayHeldPresentationProfile TutorialProfile = CreateTutorialProfile();

		private static readonly HayHeldPresentationProfile RopeProfile = CreateRopeProfile();

		public static bool MirrorThirdPersonPoseInFirstPerson => false;

		public static HayHeldPresentationProfile RescueRope => Resolve(HayHeldItemKind.RescueRope, BuiltInRescueRope);

		private static HayHeldPresentationProfile BuiltInRescueRope => RopeProfile;

		private static HayHeldPresentationProfile BuiltInLooseHay => Profile(new Vector3(0.33f, -0.24f, 0.72f), new Vector3(-6f, 1f, 2f), 1f, Vector3.zero, Vector3.zero, 1f, new Vector3(0.01f, -0.015f, -0.08f));

		private static HayHeldPresentationProfile BuiltInDuck => Profile(new Vector3(0.34f, -0.38f, 0.9f), Vector3.zero, 1f, new Vector3(0.3f, 0.92f, 0.46f), Vector3.zero, 1f, new Vector3(0f, 0.12f, 0f));

		public static HayHeldPresentationProfile Duck => Resolve(HayHeldItemKind.Duck, BuiltInDuck);

		public static HayHeldPresentationProfile Goose => Duck;

		private static HayHeldPresentationProfile BuiltInSearchSlender => Profile(new Vector3(0.3f, -0.25f, 0.7f), new Vector3(-10f, 70f, 0f), 1f, new Vector3(0.3f, 1.02f, 0.46f), new Vector3(-10f, 70f, 0f), 1f, new Vector3(0f, 0f, -0.08f));

		private static HayHeldPresentationProfile BuiltInSearchCrystal => Profile(new Vector3(0.32f, -0.28f, 0.66f), new Vector3(12f, 20f, 0f), 1f, new Vector3(0.3f, 1.02f, 0.46f), new Vector3(12f, 20f, 0f), 1f, new Vector3(0f, -0.04f, -0.03f));

		private static HayHeldPresentationProfile BuiltInHayBale => Profile(new Vector3(0f, -0.5f, 1.04f), new Vector3(-8f, 0f, 0f), 1f, new Vector3(0f, 1.06f, 0.48f), new Vector3(-4f, 0f, 0f), 1f, new Vector3(0.6f, 0.03f, 0f), new Vector3(-0.6f, 0.03f, 0f), usesLeftGrip: true);

		public static HayHeldPresentationProfile LooseHay => Resolve(HayHeldItemKind.LooseHay, BuiltInLooseHay);

		public static HayHeldPresentationProfile HayCluster => Resolve(HayHeldItemKind.HayCluster, LooseHay);

		public static HayHeldPresentationProfile HayCube => Resolve(HayHeldItemKind.HayCube, LooseHay);

		public static HayHeldPresentationProfile HayBale => Resolve(HayHeldItemKind.HayBale, BuiltInHayBale);

		private static HayHeldPresentationProfile CreateRopeProfile()
		{
			HayHeldPresentationEntry hayHeldPresentationEntry = new HayHeldPresentationEntry();
			hayHeldPresentationEntry.item = HayHeldItemKind.RescueRope;
			hayHeldPresentationEntry.CopyFrom(Profile(new Vector3(0.24f, -0.12f, 0.62f), Vector3.zero, 1f, new Vector3(0.24f, 1.9f, 0.25f), Vector3.zero, 1f, Vector3.zero));
			hayHeldPresentationEntry.SetItemLocalWristOrientations(firstPerson: true, new Vector3(-20f, -90f, -90f), Vector3.zero);
			hayHeldPresentationEntry.SetItemLocalWristOrientations(firstPerson: false, new Vector3(-20f, -90f, -90f), Vector3.zero);
			return hayHeldPresentationEntry.ToProfile();
		}

		public static HayHeldPresentationProfile ForTool(HayTool tool)
		{
			if (tool == HayTool.Shredder || AutomationBalance.IsBlueprint(tool))
			{
				return Resolve(HayHeldItemKind.ConveyorBlueprint, BuiltInForTool(HayTool.Conveyor));
			}
			HayHeldPresentationProfile hayHeldPresentationProfile = BuiltInForTool(tool);
			if (!TryMapTool(tool, out var item))
			{
				return hayHeldPresentationProfile;
			}
			return Resolve(item, hayHeldPresentationProfile);
		}

		public static HayHeldPresentationProfile BuiltInForKind(HayHeldItemKind item)
		{
			item = HayHeldPresentationLibrary.PoseKind(item);
			return item switch
			{
				HayHeldItemKind.Pitchfork => BuiltInForTool(HayTool.Pitchfork), 
				HayHeldItemKind.Shovel => BuiltInForTool(HayTool.Shovel), 
				HayHeldItemKind.Blower => BuiltInForTool(HayTool.Blower), 
				HayHeldItemKind.Vacuum => BuiltInForTool(HayTool.Vacuum), 
				HayHeldItemKind.MetalDetector => BuiltInForTool(HayTool.MetalDetector), 
				HayHeldItemKind.Magnet => BuiltInForTool(HayTool.Magnet), 
				HayHeldItemKind.Bucket => BuiltInForTool(HayTool.Bucket), 
				HayHeldItemKind.Radio => BuiltInForTool(HayTool.Radio), 
				HayHeldItemKind.WalkieTalkie => BuiltInForTool(HayTool.WalkieTalkie), 
				HayHeldItemKind.RescueRope => BuiltInRescueRope, 
				HayHeldItemKind.LooseHay => BuiltInLooseHay, 
				HayHeldItemKind.HayCluster => BuiltInLooseHay, 
				HayHeldItemKind.HayCube => BuiltInLooseHay, 
				HayHeldItemKind.HayBale => BuiltInHayBale, 
				HayHeldItemKind.ConveyorBlueprint => BuiltInForTool(HayTool.Conveyor), 
				HayHeldItemKind.Needle => BuiltInForTool(HayTool.Needle), 
				HayHeldItemKind.Tutorial => BuiltInForTool(HayTool.Tutorial), 
				HayHeldItemKind.Duck => BuiltInDuck, 
				HayHeldItemKind.Goose => BuiltInDuck, 
				HayHeldItemKind.PileNeedle => BuiltInSearchSlender, 
				HayHeldItemKind.HayPiece => BuiltInSearchSlender, 
				HayHeldItemKind.Salt => BuiltInSearchCrystal, 
				HayHeldItemKind.Sugar => BuiltInSearchCrystal, 
				HayHeldItemKind.StrongGrip => BuiltInForTool(HayTool.StrongGrip), 
				HayHeldItemKind.BeeNest => BuiltInForTool(HayTool.BeeNest), 
				HayHeldItemKind.WrappedPackage => BuiltInForTool(HayTool.WrappedPackage), 
				HayHeldItemKind.GardenGnome => BuiltInForTool(HayTool.GardenGnome), 
				HayHeldItemKind.BowlingBall => BuiltInForTool(HayTool.BowlingBall), 
				HayHeldItemKind.Basketball => BuiltInForTool(HayTool.Basketball), 
				HayHeldItemKind.UnlabeledPills => BuiltInForTool(HayTool.UnlabeledPills), 
				HayHeldItemKind.Plunger => BuiltInForTool(HayTool.Plunger), 
				HayHeldItemKind.Nail => BuiltInForTool(HayTool.Nail), 
				HayHeldItemKind.PigPlush => BuiltInForTool(HayTool.PigPlush), 
				HayHeldItemKind.Pig => BuiltInForTool(HayTool.Pig), 
				HayHeldItemKind.Bomb => BuiltInForTool(HayTool.Bomb), 
				HayHeldItemKind.Dynamite => BuiltInForTool(HayTool.Dynamite), 
				HayHeldItemKind.Rock => BuiltInForTool(HayTool.Rock), 
				HayHeldItemKind.Carrot => BuiltInForTool(HayTool.Carrot), 
				HayHeldItemKind.Dice => BuiltInForTool(HayTool.Dice), 
				HayHeldItemKind.SoulOrb => BuiltInForTool(HayTool.SoulOrb), 
				HayHeldItemKind.Bone => BuiltInForTool(HayTool.Bone), 
				HayHeldItemKind.PaintingCanvas => BuiltInForTool(HayTool.PaintingCanvas), 
				HayHeldItemKind.ShredderBlueprint => BuiltInForTool(HayTool.Conveyor), 
				_ => BuiltInForTool(HayTool.Hands), 
			};
		}

		public static void ReloadOverrides()
		{
			overrideLibrary = null;
			overrideLookupComplete = false;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetRuntimeCache()
		{
			ReloadOverrides();
		}

		private static HayHeldPresentationProfile BuiltInForTool(HayTool tool)
		{
			switch (tool)
			{
			case HayTool.Pitchfork:
				return Profile(new Vector3(0.3f, -0.34f, 0.76f), new Vector3(-9f, 0f, -5f), 0.78f, new Vector3(0.34f, 1.02f, 0.34f), new Vector3(-12f, 0f, -9f), 0.78f, new Vector3(0f, 0.08f, -0.64f));
			case HayTool.Shovel:
				return Profile(new Vector3(0.3f, -0.36f, 0.74f), new Vector3(-10f, 0f, -5f), 0.74f, new Vector3(0.34f, 1f, 0.34f), new Vector3(-12f, 0f, -9f), 0.76f, new Vector3(0f, 0.28f, -0.72f));
			case HayTool.Blower:
				return Profile(new Vector3(0.25f, -0.48f, 0.7f), new Vector3(-5f, -2f, -4f), 0.72f, new Vector3(0.26f, 0.78f, 0.28f), new Vector3(-8f, 0f, -7f), 0.76f, new Vector3(-0.18f, 0.36f, -0.12f));
			case HayTool.Vacuum:
				return Profile(new Vector3(0.16f, -0.46f, 0.3f), new Vector3(-4f, 90f, -2f), 0.7f, new Vector3(0.15f, 0.74f, 0.1f), new Vector3(-7f, 90f, -4f), 0.72f, new Vector3(-0.5f, 0.55f, 0f));
			case HayTool.MetalDetector:
				return Profile(new Vector3(0.3f, -0.52f, 0.7f), new Vector3(58f, 0f, -8f), 0.76f, new Vector3(0.3f, 0.72f, 0.38f), new Vector3(55f, 0f, -8f), 0.78f, new Vector3(0f, 0.42f, -0.36f));
			case HayTool.Magnet:
				return Profile(new Vector3(0.3f, -0.42f, 0.7f), new Vector3(-8f, 0f, -8f), 0.74f, new Vector3(0.3f, 0.88f, 0.36f), new Vector3(-8f, 0f, -10f), 0.78f, new Vector3(0.24f, -0.05f, 0f));
			case HayTool.Bucket:
				return Profile(new Vector3(0f, -0.84f, 0.96f), Vector3.zero, 1f, new Vector3(0f, 0.72f, 0.52f), Vector3.zero, 1f, new Vector3(0.38f, 0.56f, 0f), new Vector3(-0.38f, 0.56f, 0f), usesLeftGrip: true);
			case HayTool.Radio:
				return Profile(new Vector3(0f, -0.44f, 0.78f), new Vector3(-2f, 0f, 0f), 1f, new Vector3(0f, 0.86f, 0.42f), Vector3.zero, 1f, new Vector3(0.26f, 0.02f, 0f), new Vector3(-0.26f, 0.02f, 0f), usesLeftGrip: true);
			case HayTool.Conveyor:
				return Profile(new Vector3(0.28f, -0.34f, 0.72f), new Vector3(-8f, 0f, -6f), 0.82f, new Vector3(0.3f, 0.94f, 0.34f), new Vector3(-8f, 0f, -7f), 0.84f, new Vector3(0.12f, 0f, -0.1f));
			case HayTool.Tutorial:
				return TutorialProfile;
			case HayTool.PaintingCanvas:
				return TutorialProfile;
			case HayTool.MrTidy:
				return BuiltInDuck;
			case HayTool.WalkieTalkie:
				return Profile(new Vector3(0.29f, -0.22f, 0.49f), new Vector3(-8f, 170f, -8f), 1f, new Vector3(0.25f, 1.1f, 0.27f), new Vector3(-8f, 170f, -8f), 1f, new Vector3(0f, -0.035f, 0f));
			case HayTool.Shredder:
				return Profile(new Vector3(0.28f, -0.34f, 0.72f), new Vector3(-8f, 0f, -6f), 0.82f, new Vector3(0.3f, 0.94f, 0.34f), new Vector3(-8f, 0f, -7f), 0.84f, new Vector3(0.12f, 0f, -0.1f));
			case HayTool.Needle:
				return Profile(new Vector3(0.3f, -0.25f, 0.7f), new Vector3(-7f, 0f, 4f), 1.22f, new Vector3(0.28f, 0.94f, 0.34f), new Vector3(-7f, 0f, -5f), 1.15f, new Vector3(0f, 0f, -0.04f));
			case HayTool.StrongGrip:
				return Profile(new Vector3(0.3f, -0.27f, 0.68f), new Vector3(-8f, 14f, -7f), 1f, new Vector3(0.28f, 0.94f, 0.34f), new Vector3(-8f, 14f, -8f), 1f, Vector3.zero);
			case HayTool.PigPlush:
				return Profile(new Vector3(0.18f, -0.13f, 0.82f), new Vector3(2f, 72f, -3f), 1f, new Vector3(0.24f, 0.9f, 0.38f), new Vector3(2f, 72f, -5f), 1f, new Vector3(-0.04f, -0.14f, -0.08f));
			case HayTool.Pig:
				return Profile(new Vector3(0.25f, -0.34f, 0.78f), new Vector3(-4f, 90f, -3f), 0.72f, new Vector3(0.28f, 0.92f, 0.38f), new Vector3(-4f, 90f, -5f), 0.78f, new Vector3(0f, -0.1f, -0.08f));
			case HayTool.BeeNest:
			case HayTool.WrappedPackage:
			case HayTool.GardenGnome:
			case HayTool.BowlingBall:
			case HayTool.Plunger:
			case HayTool.Nail:
			case HayTool.Bomb:
			case HayTool.Dynamite:
			case HayTool.Rock:
			case HayTool.Carrot:
			case HayTool.Basketball:
			case HayTool.Dice:
			case HayTool.Bone:
			case HayTool.SoulOrb:
				return Profile(new Vector3(0.29f, -0.32f, 0.72f), new Vector3(-7f, 8f, -5f), 0.82f, new Vector3(0.28f, 0.92f, 0.34f), new Vector3(-7f, 8f, -7f), 0.86f, Vector3.zero);
			default:
				return Profile(new Vector3(0.28f, -0.34f, 0.76f), new Vector3(-7f, 0f, -5f), 0.74f, new Vector3(0.3f, 0.92f, 0.34f), new Vector3(-7f, 0f, -7f), 0.76f, new Vector3(0.18f, 0f, -0.16f));
			}
		}

		public static HayHeldItemKind SearchPieceKind(SearchPileMode mode, bool goal)
		{
			return mode switch
			{
				SearchPileMode.GooseInDucks => HayHeldItemKind.Duck, 
				SearchPileMode.HayInNeedles => goal ? HayHeldItemKind.LooseHay : HayHeldItemKind.Needle, 
				SearchPileMode.SugarInSalt => goal ? HayHeldItemKind.Sugar : HayHeldItemKind.Salt, 
				_ => goal ? HayHeldItemKind.Needle : HayHeldItemKind.LooseHay, 
			};
		}

		public static HayHeldPresentationProfile ForSearchPiece(SearchPileMode mode, bool goal)
		{
			HayHeldItemKind item = SearchPieceKind(mode, goal);
			return Resolve(item, BuiltInForKind(item));
		}

		private static HayHeldPresentationProfile Resolve(HayHeldItemKind item, HayHeldPresentationProfile builtIn)
		{
			if (!overrideLookupComplete)
			{
				overrideLookupComplete = true;
				overrideLibrary = Resources.Load<HayHeldPresentationLibrary>("HeldItemPoseLibrary");
			}
			if (!(overrideLibrary != null) || !overrideLibrary.TryGet(item, out var profile))
			{
				return builtIn;
			}
			return profile;
		}

		public static bool TryGetAuthoredEntry(HayHeldItemKind item, out HayHeldPresentationEntry entry)
		{
			if (!overrideLookupComplete)
			{
				overrideLookupComplete = true;
				overrideLibrary = Resources.Load<HayHeldPresentationLibrary>("HeldItemPoseLibrary");
			}
			entry = null;
			if (overrideLibrary == null)
			{
				return false;
			}
			foreach (HayHeldPresentationEntry entry2 in overrideLibrary.Entries)
			{
				if (entry2 != null && entry2.item == item)
				{
					entry = entry2;
					return true;
				}
			}
			return false;
		}

		private static bool TryMapTool(HayTool tool, out HayHeldItemKind item)
		{
			switch (tool)
			{
			case HayTool.UnlabeledPills:
				item = HayHeldItemKind.UnlabeledPills;
				return true;
			case HayTool.Phone:
				item = HayHeldItemKind.Phone;
				return true;
			case HayTool.Laser:
				item = HayHeldItemKind.Laser;
				return true;
			case HayTool.Balloon:
				item = HayHeldItemKind.Balloon;
				return true;
			case HayTool.AirstrikeRemote:
				item = HayHeldItemKind.AirstrikeRemote;
				return true;
			case HayTool.Jetpack:
				item = HayHeldItemKind.Jetpack;
				return true;
			case HayTool.Fan:
				item = HayHeldItemKind.Fan;
				return true;
			case HayTool.Megaphone:
				item = HayHeldItemKind.Megaphone;
				return true;
			case HayTool.Cannonball:
				item = HayHeldItemKind.Cannonball;
				return true;
			case HayTool.Bazooka:
				item = HayHeldItemKind.Bazooka;
				return true;
			case HayTool.Pitchfork:
				item = HayHeldItemKind.Pitchfork;
				return true;
			case HayTool.Shovel:
				item = HayHeldItemKind.Shovel;
				return true;
			case HayTool.Blower:
				item = HayHeldItemKind.Blower;
				return true;
			case HayTool.Vacuum:
				item = HayHeldItemKind.Vacuum;
				return true;
			case HayTool.MetalDetector:
				item = HayHeldItemKind.MetalDetector;
				return true;
			case HayTool.Magnet:
				item = HayHeldItemKind.Magnet;
				return true;
			case HayTool.Bucket:
				item = HayHeldItemKind.Bucket;
				return true;
			case HayTool.Radio:
				item = HayHeldItemKind.Radio;
				return true;
			case HayTool.Conveyor:
				item = HayHeldItemKind.ConveyorBlueprint;
				return true;
			case HayTool.Needle:
				item = HayHeldItemKind.Needle;
				return true;
			case HayTool.StrongGrip:
				item = HayHeldItemKind.StrongGrip;
				return true;
			case HayTool.BeeNest:
				item = HayHeldItemKind.BeeNest;
				return true;
			case HayTool.WrappedPackage:
				item = HayHeldItemKind.WrappedPackage;
				return true;
			case HayTool.GardenGnome:
				item = HayHeldItemKind.GardenGnome;
				return true;
			case HayTool.BowlingBall:
				item = HayHeldItemKind.BowlingBall;
				return true;
			case HayTool.Basketball:
				item = HayHeldItemKind.Basketball;
				return true;
			case HayTool.Plunger:
				item = HayHeldItemKind.Plunger;
				return true;
			case HayTool.Nail:
				item = HayHeldItemKind.Nail;
				return true;
			case HayTool.PigPlush:
				item = HayHeldItemKind.PigPlush;
				return true;
			case HayTool.MrTidy:
				item = HayHeldItemKind.Duck;
				return true;
			case HayTool.Pig:
				item = HayHeldItemKind.Pig;
				return true;
			case HayTool.Bomb:
				item = HayHeldItemKind.Bomb;
				return true;
			case HayTool.Dynamite:
				item = HayHeldItemKind.Dynamite;
				return true;
			case HayTool.Rock:
				item = HayHeldItemKind.Rock;
				return true;
			case HayTool.Carrot:
				item = HayHeldItemKind.Carrot;
				return true;
			case HayTool.Dice:
				item = HayHeldItemKind.Dice;
				return true;
			case HayTool.SoulOrb:
				item = HayHeldItemKind.SoulOrb;
				return true;
			case HayTool.Bone:
				item = HayHeldItemKind.Bone;
				return true;
			case HayTool.Shredder:
				item = HayHeldItemKind.ShredderBlueprint;
				return true;
			case HayTool.Drone:
			case HayTool.RobotArm:
			case HayTool.ConveyorDetector:
			case HayTool.Ladder:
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
			case HayTool.Clutcher:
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
			case HayTool.IndustrialLight:
			case HayTool.Crane:
			case HayTool.CranePickupMarker:
			case HayTool.CraneDropMarker:
				item = HayHeldItemKind.ConveyorBlueprint;
				return true;
			case HayTool.PaintingCanvas:
				item = HayHeldItemKind.PaintingCanvas;
				return true;
			case HayTool.Tutorial:
				item = HayHeldItemKind.Tutorial;
				return true;
			case HayTool.WalkieTalkie:
				item = HayHeldItemKind.WalkieTalkie;
				return true;
			default:
				item = HayHeldItemKind.Pitchfork;
				return false;
			}
		}

		private static HayHeldPresentationProfile CreateTutorialProfile()
		{
			HayHeldPresentationEntry hayHeldPresentationEntry = new HayHeldPresentationEntry();
			hayHeldPresentationEntry.item = HayHeldItemKind.Tutorial;
			hayHeldPresentationEntry.CopyFrom(Profile(new Vector3(0f, -0.07f, 0.6f), new Vector3(8f, 0f, 0f), 0.85f, new Vector3(0f, 1.12f, 0.45f), new Vector3(18f, 0f, 0f), 1f, new Vector3(0.16f, -0.22f, 0f), new Vector3(-0.16f, -0.22f, 0f), usesLeftGrip: true));
			hayHeldPresentationEntry.SetItemLocalWristOrientations(firstPerson: true, new Vector3(-20f, -90f, -90f), new Vector3(-20f, 90f, 90f));
			hayHeldPresentationEntry.SetItemLocalWristOrientations(firstPerson: false, new Vector3(-20f, -90f, -90f), new Vector3(-20f, 90f, 90f));
			return hayHeldPresentationEntry.ToProfile();
		}

		private static HayHeldPresentationProfile Profile(Vector3 ownerPosition, Vector3 ownerEuler, float ownerScale, Vector3 observerPosition, Vector3 observerEuler, float observerScale, Vector3 rightGrip, Vector3 leftGrip = default(Vector3), bool usesLeftGrip = false)
		{
			return new HayHeldPresentationProfile(ownerPosition, ownerEuler, ownerScale, observerPosition, observerEuler, observerScale, rightGrip, leftGrip, usesLeftGrip);
		}
	}
}
