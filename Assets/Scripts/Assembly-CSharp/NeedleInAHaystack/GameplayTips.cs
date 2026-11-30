using System;
using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

namespace NeedleInAHaystack
{
	public sealed class GameplayTips
	{
		internal readonly struct Tip
		{
			public readonly int Stage;

			public readonly string Text;

			public readonly string Icon;

			public readonly Func<Context, bool> When;

			public readonly Func<Context, bool> Done;

			public Tip(int stage, string text, string icon, Func<Context, bool> when = null, Func<Context, bool> done = null)
			{
				Stage = stage;
				Text = text;
				Icon = icon;
				When = when;
				Done = done;
			}
		}

		internal readonly struct Context
		{
			public readonly HaystackDirector Director;

			public readonly ulong Client;

			public HayTool Equipped => Director.GetEquippedTool(Client);

			public bool AnyMachineUpgraded
			{
				get
				{
					if (Director.AutomationLevel(HayTool.Drone) <= 1 && Director.AutomationLevel(HayTool.Clutcher) <= 1 && Director.AutomationLevel(HayTool.RobotVacuum) <= 1)
					{
						return Director.AutomationLevel(HayTool.RobotArm) > 1;
					}
					return true;
				}
			}

			public Context(HaystackDirector director, ulong client)
			{
				Director = director;
				Client = client;
			}

			public bool Owns(HayTool tool)
			{
				if (!Director.IsToolPurchased(tool))
				{
					return InHotbar(tool);
				}
				return true;
			}

			public bool InHotbar(HayTool tool)
			{
				for (int i = 0; i < 6; i++)
				{
					if (Director.GetHotbarTool(Client, i) == tool)
					{
						return true;
					}
				}
				return false;
			}

			public bool Built(HayTool tool)
			{
				return Director.FactoryItemPurchased(tool);
			}

			public bool Unlocked(HayTool tool)
			{
				return Director.FactoryItemUnlocked(tool);
			}
		}

		internal const float FirstTipSeconds = 90f;

		internal const float MinimumGapSeconds = 200f;

		internal const float MaximumGapSeconds = 260f;

		internal const float EventGapSeconds = 20f;

		internal static readonly Tip[] Tips = new Tip[93]
		{
			new Tip(1, "Pull hay from the haystack and feed it to a pig to earn your first dollars.", "PigPlush"),
			new Tip(1, "Keep clicking the haystack to grow your handful. Click away from it to drop the handful.", "StrongGrip", (Context c) => c.Director.GloveUpgradeLevel >= 1),
			new Tip(1, "Upgrade your Gloves at the computer to grab more hay with each click.", "StrongGrip", null, (Context c) => c.Director.GloveUpgradeLevel >= 1),
			new Tip(1, "Save up for the shovel. It's the biggest early speed-up.", "Shovel", null, (Context c) => c.Owns(HayTool.Shovel)),
			new Tip(1, "Hold a carrot and pigs will come running to you.", "Carrot", (Context c) => c.InHotbar(HayTool.Carrot)),
			new Tip(1, "Snap fences together to pen your pigs so they stay close.", "Fence", null, (Context c) => c.Owns(HayTool.Fence) || c.Built(HayTool.Fence)),
			new Tip(1, "Take a contract from the contract board for extra money.", null, null, (Context c) => c.Director.ContractActive != 0),
			new Tip(1, "Pay the gnome's quota before sunset, or a storm hits.", null, (Context c) => DailyQuotaPolicy.Enabled),
			new Tip(1, "Pay the gnome's quota every day: each day in a row adds 3% to hay sale value, up to 30%.", null, (Context c) => DailyQuotaPolicy.Enabled),
			new Tip(2, "Hold the button to keep digging. You don't need to click for every scoop.", "Shovel"),
			new Tip(2, "Right-click to empty your shovel or pitchfork.", "Shovel"),
			new Tip(2, "Upgrade the shovel at the computer. The pitchfork unlocks after two shovel upgrades.", "Pitchfork", null, (Context c) => c.Director.ToolGateLevels(HayTool.Shovel) >= 2 || c.Owns(HayTool.Pitchfork)),
			new Tip(2, "A bucket scoops up loose hay around you on its own.", "Bucket", (Context c) => c.Owns(HayTool.Bucket)),
			new Tip(2, "Loose pieces of hay combine into bigger bundles when they touch.", null),
			new Tip(2, "Gold, blue and diamond hay sell for more. Keep an eye out for them.", null),
			new Tip(2, "Rare hay pays for a turn at the claw machine.", "PigPlush"),
			new Tip(2, "Claw machine plushies can be redeemed for a skin or for cash.", "PigPlush"),
			new Tip(2, "Buy a phone to open the shop from anywhere.", "Phone", null, (Context c) => c.Owns(HayTool.Phone)),
			new Tip(2, "Buy a Painting to paint with your crew. The picture stays on its canvas wherever you carry it.", "Easel", (Context c) => c.Unlocked(HayTool.Easel) && !c.Built(HayTool.Easel)),
			new Tip(2, "Horses eat straight from the haystack and pay for every mouthful.", null, (Context c) => HorseOnFarm(wildOnly: false)),
			new Tip(3, "An empty pitchfork can lift a whole hay bale.", "Pitchfork"),
			new Tip(3, "The pitchfork can pick its dropped cubes back up.", "Pitchfork"),
			new Tip(3, "A wheelbarrow carries a big load. Push it straight to where you sell.", "Wheelbarrow"),
			new Tip(3, "A shredder sells everything you feed it, so there's no walking to the pigs.", "Shredder", null, (Context c) => c.Built(HayTool.Shredder)),
			new Tip(3, "Build toward machines: shredder and generator first, then conveyors and power poles.", "Generator", null, (Context c) => c.Built(HayTool.Shredder) && c.Built(HayTool.Generator)),
			new Tip(3, "Take a break on a bench: up to three crewmates can sit on one at once.", "Bench", (Context c) => c.Unlocked(HayTool.Bench)),
			new Tip(3, "Take the canvas off a Painting to carry your picture to another one.", "PaintingCanvas", (Context c) => c.Built(HayTool.Easel)),
			new Tip(3, "Place torches to light up the farm at night.", "Torch", (Context c) => c.Unlocked(HayTool.Torch)),
			new Tip(3, "Drop blueprints onto a Blueprint Shelf to tidy them away by type. Open it to take them out again.", "BlueprintShelf", (Context c) => c.Unlocked(HayTool.BlueprintShelf)),
			new Tip(3, "Drop spare blueprints in the campfire to burn them.", "BlueprintShelf", (Context c) => c.Unlocked(HayTool.BlueprintShelf)),
			new Tip(4, "A generator burns hay for power. Rare hay burns longer.", "Generator", (Context c) => c.Built(HayTool.Generator)),
			new Tip(4, "Power poles carry electricity to nearby machines.", "PowerPole", null, (Context c) => c.Built(HayTool.PowerPole)),
			new Tip(4, "Run a conveyor into the shredder and your machines sell hay for you.", "Conveyor", null, (Context c) => c.Built(HayTool.Conveyor) && c.Built(HayTool.Shredder)),
			new Tip(4, "A bale press makes hay worth 25% more. Press a cube again for 40%, then 50%.", "BalePress", (Context c) => c.Unlocked(HayTool.BalePress)),
			new Tip(4, "Machines that process hay stop each load while they work on it. When the belt backs up behind one, upgrade its speed or build a second line.", "BalePress", (Context c) => c.Built(HayTool.BalePress)),
			new Tip(4, "Every machine has its own upgrades for each thing it does: haul, speed, reach and value. Point at a card to see what it changes.", "Shredder", (Context c) => c.Built(HayTool.Shredder)),
			new Tip(4, "Every machine you own makes your shovel and pitchfork 2% stronger.", "Pitchfork"),
			new Tip(4, "Drop tools you don't need into a shredder to get half their price back.", "Shredder", (Context c) => c.Built(HayTool.Shredder)),
			new Tip(4, "Run a conveyor into the back of a Loot Locker to keep every find that arrives, up to 100 of a kind per slot.", "LootLocker", (Context c) => c.Unlocked(HayTool.LootLocker)),
			new Tip(4, "A tamed dog brings loose finds, needles and rare hay to the nearest Loot Locker with room.", "LootLocker", (Context c) => DogOnFarm(tamed: true)),
			new Tip(4, "An industrial light floods a wide area with light at night. Power it like a machine: place it near a power pole or generator.", "IndustrialLight", (Context c) => c.Unlocked(HayTool.IndustrialLight)),
			new Tip(5, "Clutchers grab hay in front of them and push it out the back. Face them at the haystack with a belt behind.", "Clutcher", (Context c) => c.Built(HayTool.Clutcher)),
			new Tip(5, "Robot arms collect nearby hay automatically. Keep a belt within reach.", "RobotArm", (Context c) => c.Built(HayTool.RobotArm)),
			new Tip(5, "Drones fly out, gather hay and deliver it back to a belt.", "Drone", (Context c) => c.Built(HayTool.Drone)),
			new Tip(5, "Robot vacuums unload onto the nearest conveyor, shredder or generator.", "RobotVacuum", (Context c) => c.Built(HayTool.RobotVacuum)),
			new Tip(5, "A robot vacuum near a generator keeps it fueled with hay.", "Generator", (Context c) => c.Built(HayTool.RobotVacuum) && c.Built(HayTool.Generator)),
			new Tip(5, "A sorter pulls needles and rare hay out of mixed loads.", "Sorter", (Context c) => c.Unlocked(HayTool.Sorter)),
			new Tip(5, "A conveyor detector stops needles and nails on a belt.", "ConveyorDetector", (Context c) => c.Unlocked(HayTool.ConveyorDetector)),
			new Tip(5, "A hopper stores hay and feeds it out steadily.", "Hopper", (Context c) => c.Unlocked(HayTool.Hopper)),
			new Tip(5, "A packager adds 25% of the base value to every piece it boxes.", "HayPackager", (Context c) => c.Unlocked(HayTool.HayPackager)),
			new Tip(5, "Machine upgrades at the computer apply to every machine you own.", "RobotArm", null, (Context c) => c.AnyMachineUpgraded),
			new Tip(5, "A crane digs big chunks out of the haystack. Place it beside the pile and get in at its foot to drive it.", "Crane", (Context c) => CranePolicy.Enabled && c.Unlocked(HayTool.Crane), (Context c) => c.Built(HayTool.Crane)),
			new Tip(5, "In a crane's cab, lower the grab onto the hay and grab. Swing it over a belt, hopper or shredder and let go.", "Crane", (Context c) => CranePolicy.Enabled && c.Built(HayTool.Crane)),
			new Tip(5, "Buy Crane automation, then turn automation on in the cab: put the pickup marker on the haystack and the drop marker on a belt, hopper or shredder in reach.", "Crane", (Context c) => CranePolicy.Enabled && c.Built(HayTool.Crane), (Context c) => c.Director.CraneAutomationBought && c.Director.PlacedMachineCount(HayTool.CranePickupMarker) > 0),
			new Tip(5, "Upgrade a crane's height and reach to work the biggest haystacks from their edge.", "Crane", (Context c) => CranePolicy.Enabled && c.Built(HayTool.Crane)),
			new Tip(6, "The metal detector finds needles and rare hay, even inside bundles. Needles give a gold light and a louder alarm.", "MetalDetector", (Context c) => c.Owns(HayTool.MetalDetector)),
			new Tip(6, "Watch the hay left counter in the top right to see how close you are.", null),
			new Tip(6, "Pin every needle you find on the needle board to complete the collection.", "Needle", null, (Context c) => c.Director.NeedlePerkScore > 0),
			new Tip(6, "Place all 47 kinds on the needle board and it grows: 53 new needles start hiding in the hay.", "Needle", (Context c) => c.Director.IsFreePlay && c.Director.NeedlePerkScore >= 10, (Context c) => c.Director.IsNeedleBoardExpanded),
			new Tip(6, "Open a Loot Locker and drag a slot onto the drop area to let those items out at the front.", "LootLocker", (Context c) => c.Built(HayTool.LootLocker)),
			new Tip(6, "Black oil patches lie near the edge of the map. Put an Oil pump on one and pipe the oil to a Sprinkler beside your machines.", "OilPump", (Context c) => c.Unlocked(HayTool.OilPump)),
			new Tip(6, "Pipes carry water or oil, never both. Keep the two lines apart.", "Sprinkler", (Context c) => c.Built(HayTool.OilPump)),
			new Tip(6, "A needle perk at full rank can open its second tier. Mastery perks need several perks at full rank.", "Needle", (Context c) => c.Director.IsFreePlay && c.Director.NeedlePerkScore >= 3),
			new Tip(0, "Breaking a bee nest releases bees. An epi pen can save you.", "BeeNest", (Context c) => c.Equipped == HayTool.BeeNest),
			new Tip(0, "Return Martin to his family.", "GardenGnome", (Context c) => c.Equipped == HayTool.GardenGnome),
			new Tip(0, "Light the fuse, then throw it to blast away hay.", "Bomb", (Context c) =>
			{
				HayTool equipped = c.Equipped;
				return equipped == HayTool.Bomb || equipped == HayTool.Dynamite;
			}),
			new Tip(0, "A bird took something. Chase it to get it back.", null, (Context c) => BirdCarrying()),
			new Tip(0, "The tornado steals loose hay, and players.", null, (Context c) => TornadoAgent.ActiveTornado != null),
			new Tip(0, "Sunset is coming. Pay the gnome's quota before the storm.", null, (Context c) => QuotaDueSoon(c.Director)),
			new Tip(0, "A teammate is down. Go revive them.", null, (Context c) => TeammateDown(c.Client)),
			new Tip(0, "Press Enter to chat with your crew.", null, (Context c) => TeammatePresent(c.Client)),
			new Tip(0, "Feed a wild horse a carrot to tame it. Then anyone can ride it.", "Carrot", (Context c) => c.Equipped == HayTool.Carrot && HorseOnFarm(wildOnly: true)),
			new Tip(0, "Animals drop a bone when they die. Hold one and feed it to a wild dog to tame it.", "Bone", (Context c) => c.InHotbar(HayTool.Bone)),
			new Tip(0, "A wild dog is shy. Hold a bone and it comes closer.", "Bone", (Context c) => DogOnFarm(tamed: false) && !c.InHotbar(HayTool.Bone)),
			new Tip(0, "Your dog needs a Loot Locker to bring finds to. Place one and it gets to work.", "LootLocker", (Context c) => DogWaitingForLocker()),
			new Tip(0, "Look at a tamed dog to tell it to follow you around. Tell it again and it goes back to fetching.", "Bone", (Context c) => DogOnFarm(tamed: true), (Context c) => DogFollowing()),
			new Tip(0, "Throw the dice for money: a 6 wins the crew the most and a 1 costs the most.", "Dice", (Context c) => c.Equipped == HayTool.Dice),
			new Tip(0, "After each roll, the dice stake builds back up over a minute.", "Dice", (Context c) => c.Director.DiceRolledRecently),
			new Tip(0, "A Soul Orb is heavy: while you hold it you move slowly, your voice goes deep and your eyes grow big.", "SoulOrb", (Context c) => SoulOrbPolicy.Enabled && c.Equipped == HayTool.SoulOrb),
			new Tip(0, "A Soul Orb sells for as much as a piece of diamond hay. Sell it at a shredder, or keep it in a Loot Locker.", "SoulOrb", (Context c) => SoulOrbPolicy.Enabled && c.InHotbar(HayTool.SoulOrb)),
			new Tip(0, "Hold the laser on a tree trunk inside the farm fence to cut the tree down.", "Laser", (Context c) => c.Equipped == HayTool.Laser),
			new Tip(0, "Trees you cut down with the laser stay gone. Clear space inside the farm fence.", "Laser", (Context c) => c.Director.LaserCutTreeCount > 0),
			new Tip(0, "Turn on grid snap while placing a structure to line up machines, belts and pipes. Your choice is remembered.", "Platform", (Context c) => PlacementGrid.Applies(c.Equipped) && !HaystackDirector.LocalPlacementGrid),
			new Tip(0, "Grid snap gives way to connections: aim at a belt end or a machine port and the new piece joins it.", "Conveyor", (Context c) => PlacementGrid.Applies(c.Equipped) && HaystackDirector.LocalPlacementGrid),
			new Tip(0, "In Interactive Streamer Mode, bind your stream's gift alerts to the streamer keys: viewers can add hay, summon tornadoes and more.", null, (Context c) => c.Director.IsStreamerMode && c.Director.IsServer),
			new Tip(0, "Interactive Streamer Mode saves never count toward achievements or leaderboards.", null, (Context c) => c.Director.ExcludedFromRecords),
			new Tip(0, "You have perk points to spend. Open the needle board without a needle in hand to choose perks.", "Needle", (Context c) => c.Director.IsFreePlay && c.Director.AvailableNeedlePerks >= 3),
			new Tip(1, "Touching the needle stack hurts. Better gloves soften every prick.", "StrongGrip", (Context c) => c.Director.IsNeedleStack),
			new Tip(0, "Your first shredder and generator are free in the shop.", "Shredder", (Context c) => c.Director.IsNeedleStack, (Context c) => c.Built(HayTool.Shredder)),
			new Tip(1, "Pigs eat needles, but every needle meal hurts them. Horses won't touch needles.", "PigPlush", (Context c) => c.Director.IsNeedleStack),
			new Tip(2, "Loose needles on the ground hurt too. Bundled needles are safe to carry.", "BalePress", (Context c) => c.Director.IsNeedleStack),
			new Tip(1, "Upgrade your max health at the computer. Pricks from grabbing never knock you out.", null, (Context c) => c.Director.MaxHealthLineOffered, (Context c) => c.Director.StatLevel(58) >= 1),
			new Tip(2, "Special hay hides in the needle stack in 47 kinds, from plain golden to rare starlight. Collect them all on the hay board.", "HayKind0", (Context c) => c.Director.IsNeedleStack && c.Director.IsFreePlay)
		};

		private static readonly HashSet<string> NeedleStackHidden = new HashSet<string> { "Horses eat straight from the haystack and pay for every mouthful.", "Place all 47 kinds on the needle board and it grows: 53 new needles start hiding in the hay." };

		private readonly HashSet<int> shownThisStage = new HashSet<int>();

		private readonly HashSet<int> shownEvents = new HashSet<int>();

		internal const string ShownPreferenceKey = "gameplay-tips-shown-v1";

		private static HashSet<string> everShown;

		private int stage = -1;

		private float nextTipAt = -1f;

		private float lastTipAt = -999f;

		private readonly System.Random random = new System.Random();

		private float nextEventCheck;

		private HaystackDirector tickedDirector;

		private float sessionStartedAt;

		private static readonly List<HorseNpcItem> HorseScratch = new List<HorseNpcItem>(4);

		private static readonly List<DogNpcItem> DogScratch = new List<DogNpcItem>(4);

		private static HashSet<string> EverShown
		{
			get
			{
				if (everShown != null)
				{
					return everShown;
				}
				everShown = new HashSet<string>();
				try
				{
					string[] array = global::RecoveryPrefs.GetString("gameplay-tips-shown-v1", string.Empty).Split('\n');
					foreach (string text in array)
					{
						if (text.Length > 0)
						{
							everShown.Add(text);
						}
					}
				}
				catch (Exception)
				{
				}
				return everShown;
			}
		}

		private static bool WasShown(int index)
		{
			return EverShown.Contains(Tips[index].Text);
		}

		private static void RememberShown(int index)
		{
			if (!EverShown.Add(Tips[index].Text))
			{
				return;
			}
			try
			{
				global::RecoveryPrefs.SetString("gameplay-tips-shown-v1", string.Join("\n", EverShown));
				global::RecoveryPrefs.Save();
			}
			catch (Exception)
			{
			}
		}

		public void Tick(HaystackDirector director, ProductionCanvasView view, bool allowed)
		{
			if (director == null || view == null || !director.IsSpawned || director.NetworkManager == null || RoyaleSession.IsActive)
			{
				return;
			}
			float unscaledTime = Time.unscaledTime;
			if (director != tickedDirector)
			{
				tickedDirector = director;
				sessionStartedAt = unscaledTime;
				nextTipAt = unscaledTime + 90f;
			}
			if (nextTipAt < 0f)
			{
				nextTipAt = unscaledTime + 90f;
			}
			if (unscaledTime - sessionStartedAt < 90f)
			{
				return;
			}
			if (!FirstTimeShopTutorial.Finished)
			{
				nextTipAt = unscaledTime + 90f;
			}
			else
			{
				if (!allowed || !FullGameFeatures.Enabled || director.IsCompetitive || FirstTimeShopTutorial.Active)
				{
					return;
				}
				LocalPauseSettingsService instance = LocalPauseSettingsService.Instance;
				if ((object)instance != null && instance.EffectiveSettings?.gameplayTips == false)
				{
					return;
				}
				Context context = new Context(director, director.NetworkManager.LocalClientId);
				if (unscaledTime >= nextEventCheck && unscaledTime - lastTipAt >= 20f)
				{
					nextEventCheck = unscaledTime + 1f;
					for (int i = 0; i < Tips.Length; i++)
					{
						if (Tips[i].Stage == 0 && !shownEvents.Contains(i) && !WasShown(i) && Holds(Tips[i], context))
						{
							shownEvents.Add(i);
							Show(view, i, unscaledTime);
							return;
						}
					}
				}
				int num = ResolveStage(context);
				if (num != stage)
				{
					stage = num;
					shownThisStage.Clear();
				}
				if (unscaledTime < nextTipAt)
				{
					return;
				}
				List<int> list = new List<int>();
				for (int j = 0; j < Tips.Length; j++)
				{
					if (Tips[j].Stage == stage && !shownThisStage.Contains(j) && !WasShown(j) && Holds(Tips[j], context))
					{
						list.Add(j);
					}
				}
				if (list.Count == 0)
				{
					nextTipAt = unscaledTime + 30f;
					return;
				}
				int num2 = list[random.Next(list.Count)];
				shownThisStage.Add(num2);
				Show(view, num2, unscaledTime);
			}
		}

		private void Show(ProductionCanvasView view, int index, float now)
		{
			Tip tip = Tips[index];
			string text = ((tip.Icon == "Needle" && HayKindCatalog.Presented) ? "HayKind0" : tip.Icon);
			Sprite sprite = ((text != null) ? global::RecoveryArt.LoadSprite("NeedleInAHaystack/ToolIcons/" + text) : null);
			if (sprite == null && tip.Icon != null && Enum.TryParse<HayTool>(tip.Icon, out var result))
			{
				sprite = CrewUpgradeMenu.ShopIcon(result);
			}
			if (sprite == null)
			{
				sprite = MinimalUiIcons.Get("MoneySign");
			}
			view.ShowTipLine(GameLocalization.Text(tip.Text), sprite);
			RememberShown(index);
			lastTipAt = now;
			nextTipAt = now + Mathf.Lerp(200f, 260f, (float)random.NextDouble());
		}

		private static bool Holds(Tip tip, Context context)
		{
			if (context.Director.IsNeedleStack && NeedleStackHidden.Contains(tip.Text))
			{
				return false;
			}
			try
			{
				return (tip.When == null || tip.When(context)) && (tip.Done == null || !tip.Done(context));
			}
			catch (Exception)
			{
				return false;
			}
		}

		internal static int ResolveStage(Context c)
		{
			HaystackDirector director = c.Director;
			long num = director.TotalHayPieces;
			bool flag = num > 0 && (float)director.RemainingPileHay < (float)num * 0.4f;
			if ((c.Owns(HayTool.MetalDetector) || c.Owns(HayTool.Vacuum)) | flag)
			{
				return 6;
			}
			if (c.Built(HayTool.Clutcher) || c.Built(HayTool.RobotArm) || c.Built(HayTool.Drone) || c.Built(HayTool.RobotVacuum))
			{
				return 5;
			}
			if (c.Built(HayTool.Shredder) || c.Built(HayTool.Generator) || c.Built(HayTool.Conveyor))
			{
				return 4;
			}
			if (c.Owns(HayTool.Pitchfork))
			{
				return 3;
			}
			if (c.Owns(HayTool.Shovel))
			{
				return 2;
			}
			return 1;
		}

		private static bool BirdCarrying()
		{
			BirdAgent[] array = UnityEngine.Object.FindObjectsByType<BirdAgent>(FindObjectsSortMode.None);
			foreach (BirdAgent birdAgent in array)
			{
				if (birdAgent != null && birdAgent.Phase == BirdFlightPhase.Carrying)
				{
					return true;
				}
			}
			return false;
		}

		private static bool HorseOnFarm(bool wildOnly)
		{
			HorseNpcItem.CopySpawnedHorses(HorseScratch);
			bool result = false;
			foreach (HorseNpcItem item in HorseScratch)
			{
				if (item != null && (!wildOnly || !item.IsTamed))
				{
					result = true;
					break;
				}
			}
			HorseScratch.Clear();
			return result;
		}

		private static bool DogOnFarm(bool tamed)
		{
			DogNpcItem.CopySpawnedDogs(DogScratch);
			bool result = false;
			foreach (DogNpcItem item in DogScratch)
			{
				if (item != null && item.IsTamed == tamed)
				{
					result = true;
					break;
				}
			}
			DogScratch.Clear();
			return result;
		}

		private static bool DogFollowing()
		{
			DogNpcItem.CopySpawnedDogs(DogScratch);
			bool result = false;
			foreach (DogNpcItem item in DogScratch)
			{
				if (item != null && item.FollowingClient != ulong.MaxValue)
				{
					result = true;
					break;
				}
			}
			DogScratch.Clear();
			return result;
		}

		private static bool DogWaitingForLocker()
		{
			DogNpcItem.CopySpawnedDogs(DogScratch);
			bool result = false;
			foreach (DogNpcItem item in DogScratch)
			{
				if (item != null && item.IsWaitingForLocker)
				{
					result = true;
					break;
				}
			}
			DogScratch.Clear();
			return result;
		}

		private static bool QuotaDueSoon(HaystackDirector director)
		{
			if (director.DailyQuotaVisible)
			{
				return DailyQuotaPolicy.PaymentWarningStage(director.DailyQuota, director.DailyQuotaNow) > 0;
			}
			return false;
		}

		private static bool TeammatePresent(ulong local)
		{
			PhysicsPlayerController[] array = UnityEngine.Object.FindObjectsByType<PhysicsPlayerController>(FindObjectsSortMode.None);
			foreach (PhysicsPlayerController physicsPlayerController in array)
			{
				if (physicsPlayerController != null && physicsPlayerController.IsSpawned && physicsPlayerController.OwnerClientId != local && !physicsPlayerController.IsDeveloperSpectator)
				{
					return true;
				}
			}
			return false;
		}

		private static bool TeammateDown(ulong local)
		{
			PhysicsPlayerController[] array = UnityEngine.Object.FindObjectsByType<PhysicsPlayerController>(FindObjectsSortMode.None);
			foreach (PhysicsPlayerController physicsPlayerController in array)
			{
				if (physicsPlayerController != null && physicsPlayerController.OwnerClientId != local && physicsPlayerController.IsCollapsed)
				{
					return true;
				}
			}
			return false;
		}
	}
}
