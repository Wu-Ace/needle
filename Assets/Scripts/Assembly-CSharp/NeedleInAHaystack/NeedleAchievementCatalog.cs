using System;
using System.Collections.Generic;

namespace NeedleInAHaystack
{
	public static class NeedleAchievementCatalog
	{
		private static readonly NeedleAchievementDefinition[] Definitions = new NeedleAchievementDefinition[41]
		{
			D(NeedleAchievement.SellHay, "ACH_SELL_HAY", "Hay There", "Sell your first hay."),
			D(NeedleAchievement.SellBale, "ACH_SELL_BALE", "Bale to the Bank", "Make and sell a hay bale."),
			D(NeedleAchievement.PayTribute, "ACH_PAY_TRIBUTE", "Home Sweet Gnome", "Return Martin to his family."),
			D(NeedleAchievement.RideOutStorm, "ACH_RIDE_OUT_STORM", "You Gnome What You Did", "Make the giant gnome mad."),
			D(NeedleAchievement.FindNeedle, "ACH_FIND_NEEDLE", "Finders Keepers", "Pick up the needle."),
			D(NeedleAchievement.CompleteRun, "ACH_COMPLETE_RUN", "Needle in a Haystack", "Find a needle in Campaign mode."),
			D(NeedleAchievement.ClearHaystack, "ACH_CLEAR_HAYSTACK", "Clean Sweep", "Remove every piece of hay from the haystack."),
			D(NeedleAchievement.WinUnderThirtyMinutes, "ACH_WIN_UNDER_30", "Hay Now!", "Finish a run in under 30 minutes."),
			D(NeedleAchievement.HardWin, "ACH_HARD_WIN", "Hard Hat Required", "Finish a run on a Massive haystack."),
			D(NeedleAchievement.MultiHaystackWin, "ACH_MULTI_HAYSTACK_WIN", "Stack Overflow", "Finish a run in Multi-Haystacks."),
			D(NeedleAchievement.ImpossibleWin, "ACH_IMPOSSIBLE_WIN", "Actually Impossible", "Finish a run on Impossible.", hidden: true),
			D(NeedleAchievement.FindGold, "ACH_FIND_GOLD", "Golden Straw", "Find a gold piece of hay."),
			D(NeedleAchievement.FindLapis, "ACH_FIND_LAPIS", "Out of the Blue", "Find lapis or win a rare blue plushie."),
			D(NeedleAchievement.FindDiamond, "ACH_FIND_DIAMOND", "Haymond", "Find a diamond piece of hay."),
			D(NeedleAchievement.PlaceConveyor, "ACH_BUY_CONVEYOR", "Industrial Revolution", "Place your first conveyor belt."),
			D(NeedleAchievement.ArmDelivery, "ACH_ARM_DELIVERY", "Hands Off", "Have a robot arm deliver hay onto a belt."),
			D(NeedleAchievement.PressBale, "ACH_PRESS_BALE", "Pressed for Time", "Press hay with the bale press."),
			D(NeedleAchievement.MaxMachine, "ACH_MAX_MACHINE", "Top of the Line", "Upgrade a machine to its maximum level."),
			D(NeedleAchievement.Contractor, "ACH_CONTRACTOR", "Contractor", "Complete 10 contracts in one save."),
			D(NeedleAchievement.BoardNeedle, "ACH_BOARD_NEEDLE", "Pinned It", "Put your first needle on the needle board."),
			D(NeedleAchievement.NeedlesQuarter, "ACH_NEEDLES_25", "Pin Cushion", "Collect 25% of all needle types."),
			D(NeedleAchievement.NeedlesHalf, "ACH_NEEDLES_50", "Sharp Eye", "Collect half of all needle types."),
			D(NeedleAchievement.NeedlesThreeQuarters, "ACH_NEEDLES_75", "Needle Connoisseur", "Collect 75% of all needle types."),
			D(NeedleAchievement.NeedlesAll, "ACH_NEEDLES_100", "The Whole Set", "Collect every needle type."),
			D(NeedleAchievement.Basketball, "ACH_BASKETBALL", "Nothing but Net", "Sink a basketball in the hoop."),
			D(NeedleAchievement.WinClawPrize, "ACH_CLAW_PRIZE", "The Claw Chose Me", "Win a plushie from the claw machine."),
			D(NeedleAchievement.MrTidy, "ACH_MR_TIDY", "Mr. Tidy", "Win Mr. Tidy from the claw machine.", hidden: true),
			D(NeedleAchievement.HumanCannonball, "ACH_HUMAN_CANNONBALL", "Human Cannonball", "Get fired out of the cannon."),
			D(NeedleAchievement.TornadoRide, "ACH_TORNADO_RIDE", "Free Range", "Get picked up by the tornado."),
			D(NeedleAchievement.FowlPlay, "ACH_FOWL_PLAY", "Fowl Play", "Get the needle back from a bird."),
			D(NeedleAchievement.SeeingThings, "ACH_SEEING_THINGS", "Seeing Things", "Watch needles fall from the sky."),
			D(NeedleAchievement.AirSupport, "ACH_AIR_SUPPORT", "Air Support", "Find out what the remote does."),
			D(NeedleAchievement.SellNeedle, "ACH_SELL_NEEDLE", "That Was Important", "Sell the needle.", hidden: true),
			D(NeedleAchievement.RevivePlayer, "ACH_REVIVE_PLAYER", "Not On My Watch", "Revive a teammate."),
			D(NeedleAchievement.NeedleStackWin, "ACH_NEEDLE_STACK_WIN", "Hay Presto", "Find the hay in Hay in a Needle Stack."),
			D(NeedleAchievement.HayBoardComplete, "ACH_HAY_BOARD", "Hay Collector", "Fill the hay board in Hay in a Needle Stack."),
			D(NeedleAchievement.TameDog, "ACH_TAME_DOG", "Good Boy", "Tame a dog with a bone."),
			D(NeedleAchievement.DogFetch, "ACH_DOG_FETCH", "Fetch!", "Have your dog bring something to a Loot Locker."),
			D(NeedleAchievement.NeedlesFullBoard, "ACH_NEEDLES_FULL_BOARD", "Full Board", "Collect all 100 needle types."),
			D(NeedleAchievement.UnicornNeedle, "ACH_UNICORN_NEEDLE", "Unicorn", "Put the Unicorn horn needle on the needle board.", hidden: true),
			D(NeedleAchievement.TitanWin, "ACH_TITAN_WIN", "Titanic", "Finish a run on a Titan haystack.")
		};

		private static readonly Dictionary<NeedleAchievement, NeedleAchievementDefinition> ById = BuildLookup();

		public static IReadOnlyList<NeedleAchievementDefinition> All => Definitions;

		public static bool TryGet(string apiName, out NeedleAchievementDefinition definition)
		{
			NeedleAchievementDefinition[] definitions = Definitions;
			for (int i = 0; i < definitions.Length; i++)
			{
				NeedleAchievementDefinition needleAchievementDefinition = definitions[i];
				if (needleAchievementDefinition.ApiName == apiName)
				{
					definition = needleAchievementDefinition;
					return true;
				}
			}
			definition = default;
			return false;
		}

		public static NeedleAchievementDefinition Get(NeedleAchievement id)
		{
			if (!ById.TryGetValue(id, out var value))
			{
				throw new ArgumentOutOfRangeException("id", id, "Unknown achievement.");
			}
			return value;
		}

		private static NeedleAchievementDefinition D(NeedleAchievement id, string apiName, string title, string description, bool hidden = false)
		{
			return new NeedleAchievementDefinition(id, apiName, title, description, hidden);
		}

		private static Dictionary<NeedleAchievement, NeedleAchievementDefinition> BuildLookup()
		{
			Dictionary<NeedleAchievement, NeedleAchievementDefinition> dictionary = new Dictionary<NeedleAchievement, NeedleAchievementDefinition>();
			HashSet<string> hashSet = new HashSet<string>(StringComparer.Ordinal);
			NeedleAchievementDefinition[] definitions = Definitions;
			for (int i = 0; i < definitions.Length; i++)
			{
				NeedleAchievementDefinition value = definitions[i];
				if (!dictionary.TryAdd(value.Id, value))
				{
					throw new InvalidOperationException($"Duplicate achievement id '{value.Id}'.");
				}
				if (!hashSet.Add(value.ApiName))
				{
					throw new InvalidOperationException("Duplicate achievement API name '" + value.ApiName + "'.");
				}
			}
			return dictionary;
		}
	}
}
