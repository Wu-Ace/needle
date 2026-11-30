using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class NeedleRunFunStats
	{
		internal readonly struct PlayerSnapshot
		{
			internal ulong ClientId { get; }

			internal string DisplayName { get; }

			internal int HayCollected { get; }

			internal PlayerSnapshot(ulong clientId, string displayName, int hayCollected)
			{
				ClientId = clientId;
				DisplayName = CleanName(displayName, clientId);
				HayCollected = Math.Max(0, hayCollected);
			}
		}

		[Serializable]
		private sealed class PlayerFacts
		{
			[SerializeField]
			internal long HaySoldCredits;

			[SerializeField]
			internal int RarePieces;

			[SerializeField]
			internal int TornadoPickups;

			[SerializeField]
			internal int RevivesGiven;

			[SerializeField]
			internal int RevivesReceived;

			[SerializeField]
			internal int Throws;

			[SerializeField]
			internal int PigsFed;

			[SerializeField]
			internal int PigsShredded;

			[SerializeField]
			internal int PackagesOpened;

			[SerializeField]
			internal int Plunged;

			[SerializeField]
			internal int PlungedOthers;

			[SerializeField]
			internal int ConveyorsBought;
		}

		private readonly struct CreditCandidate
		{
			internal string Category { get; }

			internal SessionRecapMomentKind Moment { get; }

			internal string Text { get; }

			internal int Priority { get; }

			internal ulong ActorClientId { get; }

			internal CreditCandidate(string category, SessionRecapMomentKind moment, string text, int priority, ulong actorClientId = ulong.MaxValue)
			{
				ActorClientId = actorClientId;
				Category = category;
				Moment = moment;
				Text = text;
				Priority = priority;
			}
		}

		[Serializable]
		private sealed class SavedFacts
		{
			public string playerId;

			public PlayerFacts facts;
		}

		[Serializable]
		private sealed class SavedLedger
		{
			public int version = 1;

			public List<SavedFacts> players = new List<SavedFacts>();

			public List<int> rareIds = new List<int>();

			public int burned;

			public int tornado;

			public int eaten;
		}

		private static readonly Dictionary<string, PlayerFacts> Facts = new Dictionary<string, PlayerFacts>();

		private static readonly HashSet<int> CountedRareLogicalIds = new HashSet<int>();

		private static int hayBurned;

		private static int hayDestroyedByTornado;

		private static int hayEatenByPigs;

		private static ulong firstObjectivePicker = ulong.MaxValue;

		private static string firstObjectivePickerName = string.Empty;

		private const int MaximumRecapCards = 10;

		private const int MinimumStatCards = 4;

		private const int MaximumStoryCards = 5;

		private static string PlayerKey(ulong clientId)
		{
			return NeedlePlayerIdentity.Resolve(NetworkManager.Singleton, clientId);
		}

		internal static string CaptureSave()
		{
			SavedLedger savedLedger = new SavedLedger
			{
				rareIds = CountedRareLogicalIds.ToList(),
				burned = hayBurned,
				tornado = hayDestroyedByTornado,
				eaten = hayEatenByPigs
			};
			foreach (KeyValuePair<string, PlayerFacts> fact in Facts)
			{
				savedLedger.players.Add(new SavedFacts
				{
					playerId = fact.Key,
					facts = fact.Value
				});
			}
			return JsonUtility.ToJson(savedLedger);
		}

		internal static void RestoreSave(string json)
		{
			Reset();
			if (string.IsNullOrEmpty(json))
			{
				return;
			}
			SavedLedger savedLedger;
			try
			{
				savedLedger = JsonUtility.FromJson<SavedLedger>(json);
			}
			catch (ArgumentException)
			{
				return;
			}
			if (savedLedger == null || savedLedger.version != 1)
			{
				return;
			}
			if (savedLedger.players != null)
			{
				foreach (SavedFacts player in savedLedger.players)
				{
					if (player != null && !string.IsNullOrEmpty(player.playerId) && player.facts != null)
					{
						Facts[player.playerId] = player.facts;
					}
				}
			}
			if (savedLedger.rareIds != null)
			{
				foreach (int rareId in savedLedger.rareIds)
				{
					if (rareId >= 0)
					{
						CountedRareLogicalIds.Add(rareId);
					}
				}
			}
			hayBurned = Math.Max(0, savedLedger.burned);
			hayDestroyedByTornado = Math.Max(0, savedLedger.tornado);
			hayEatenByPigs = Math.Max(0, savedLedger.eaten);
		}

		internal static void Reset()
		{
			Facts.Clear();
			CountedRareLogicalIds.Clear();
			hayBurned = 0;
			hayDestroyedByTornado = 0;
			hayEatenByPigs = 0;
			firstObjectivePicker = ulong.MaxValue;
			firstObjectivePickerName = string.Empty;
		}

		internal static void RecordFirstObjectivePickup(ulong clientId, string displayName)
		{
			if (clientId != ulong.MaxValue && firstObjectivePicker == ulong.MaxValue)
			{
				firstObjectivePicker = clientId;
				firstObjectivePickerName = CleanName(displayName, clientId);
			}
		}

		internal static void RecordHaySold(ulong clientId, int credits)
		{
			if (clientId != ulong.MaxValue && credits > 0)
			{
				For(clientId).HaySoldCredits += credits;
				Award(clientId, NeedleAchievement.SellHay);
				Capture(clientId, SessionRecapMomentKind.Sales, 58, ulong.MaxValue);
			}
		}

		internal static void RecordRareFound(ulong clientId, int logicalId, HayRarity rarity)
		{
			if (clientId != ulong.MaxValue && logicalId >= 0 && CountedRareLogicalIds.Add(logicalId))
			{
				For(clientId).RarePieces++;
				Capture(clientId, SessionRecapMomentKind.RareFind, 82, ulong.MaxValue);
				switch (rarity)
				{
				case HayRarity.Gold:
					Award(clientId, NeedleAchievement.FindGold);
					break;
				case HayRarity.Lapis:
					Award(clientId, NeedleAchievement.FindLapis);
					break;
				case HayRarity.Diamond:
					Award(clientId, NeedleAchievement.FindDiamond);
					break;
				}
			}
		}

		internal static void RecordTornadoPickup(ulong clientId)
		{
			if (clientId != ulong.MaxValue)
			{
				For(clientId).TornadoPickups++;
				Award(clientId, NeedleAchievement.TornadoRide);
				Capture(clientId, SessionRecapMomentKind.TornadoRide, 92, ulong.MaxValue);
			}
		}

		internal static void RecordRevive(ulong reviver, ulong revived)
		{
			if (reviver != ulong.MaxValue)
			{
				For(reviver).RevivesGiven++;
			}
			if (revived != ulong.MaxValue)
			{
				For(revived).RevivesReceived++;
			}
			Award(reviver, NeedleAchievement.RevivePlayer);
			Capture(reviver, SessionRecapMomentKind.Revive, 86, revived);
			HaystackDirector.ActiveServerDirector?.RecordContractReviveServer();
		}

		internal static void RecordThrow(ulong clientId, Vector3? position = null)
		{
			if (clientId != ulong.MaxValue)
			{
				For(clientId).Throws++;
			}
			CaptureAt(clientId, SessionRecapMomentKind.Throw, 74, position);
		}

		internal static void RecordPigFed(ulong clientId, Vector3? position = null)
		{
			if (clientId != ulong.MaxValue)
			{
				For(clientId).PigsFed++;
			}
			CaptureAt(clientId, SessionRecapMomentKind.PigFed, 68, position);
		}

		internal static void RecordPigShredded(ulong clientId)
		{
			if (clientId != ulong.MaxValue)
			{
				For(clientId).PigsShredded++;
			}
		}

		internal static void RecordPackageOpened(ulong clientId)
		{
			if (clientId != ulong.MaxValue)
			{
				For(clientId).PackagesOpened++;
			}
			Capture(clientId, SessionRecapMomentKind.Package, 72, ulong.MaxValue);
		}

		internal static void RecordPlungerStick(ulong thrower, ulong target)
		{
			if (thrower != ulong.MaxValue)
			{
				For(thrower).PlungedOthers++;
			}
			if (target != ulong.MaxValue)
			{
				For(target).Plunged++;
			}
			Capture(thrower, SessionRecapMomentKind.Plunger, 86, target);
		}

		internal static void RecordConveyorBought(ulong clientId)
		{
			if (clientId != ulong.MaxValue)
			{
				For(clientId).ConveyorsBought++;
			}
			Capture(clientId, SessionRecapMomentKind.Conveyor, 56, ulong.MaxValue);
		}

		internal static void RecordHayBurned(ulong clientId, int amount, Vector3? position = null)
		{
			if (amount > 0)
			{
				hayBurned += Math.Max(0, amount);
				CaptureAt(clientId, SessionRecapMomentKind.Fire, 76, position);
			}
		}

		internal static void RecordTornadoHayDestroyed(int amount)
		{
			hayDestroyedByTornado += Math.Max(0, amount);
		}

		internal static void RecordPigHayEaten(int amount, Vector3? position = null)
		{
			hayEatenByPigs += Math.Max(0, amount);
			if (amount > 0 && position.HasValue)
			{
				CaptureAt(ulong.MaxValue, SessionRecapMomentKind.PigFed, 68, position);
			}
		}

		private static void CaptureAt(ulong actor, SessionRecapMomentKind kind, int priority, Vector3? point)
		{
			if (point.HasValue)
			{
				HaystackDirector.ActiveLocalDirector?.CaptureRecapMomentServer(kind, point.Value, actor, ulong.MaxValue, priority);
			}
			else
			{
				Capture(actor, kind, priority, ulong.MaxValue);
			}
		}

		internal static SessionRecapCard[] BuildRecapCards(IReadOnlyList<PlayerSnapshot> players, double completionSeconds, long crewCash)
		{
			if (players == null || players.Count == 0)
			{
				players = new PlayerSnapshot[1]
				{
					new PlayerSnapshot(0uL, "The crew", 0)
				};
			}
			bool solo = players.Count == 1;
			List<CreditCandidate> list = new List<CreditCandidate>();
			PlayerSnapshot playerSnapshot = players.OrderByDescending((PlayerSnapshot p) => p.HayCollected).First();
			int num = players.Sum((PlayerSnapshot p) => p.HayCollected);
			if (playerSnapshot.HayCollected > 0)
			{
				Add(list, "hay", SessionRecapMomentKind.Hay, solo ? $"You picked up {EconomyDisplay.Hay(num)} pieces of hay." : ("Most hay picked up: " + playerSnapshot.DisplayName + ". No surprise there."), 100, playerSnapshot.ClientId);
			}
			if (num > 0 && !solo)
			{
				Add(list, "totalHay", SessionRecapMomentKind.Hay, $"You moved {EconomyDisplay.Hay(num)} pieces of hay.", 82, ulong.MaxValue);
			}
			PlayerSnapshot playerSnapshot2 = players.OrderByDescending((PlayerSnapshot p) => Get(p.ClientId).HaySoldCredits).First();
			PlayerSnapshot playerSnapshot3 = players.OrderBy((PlayerSnapshot p) => Get(p.ClientId).HaySoldCredits).First();
			long haySoldCredits = Get(playerSnapshot2.ClientId).HaySoldCredits;
			long haySoldCredits2 = Get(playerSnapshot3.ClientId).HaySoldCredits;
			if (haySoldCredits > 0 && players.Count > 1 && playerSnapshot2.ClientId != playerSnapshot3.ClientId && haySoldCredits2 == 0L)
			{
				Add(list, "sales", SessionRecapMomentKind.Sales, $"{playerSnapshot2.DisplayName} sold ${EconomyDisplay.Money(haySoldCredits)} worth of hay. {playerSnapshot3.DisplayName} left the selling to someone else.", 99, playerSnapshot2.ClientId);
			}
			else if (haySoldCredits > 0)
			{
				Add(list, "sales", SessionRecapMomentKind.Sales, solo ? $"You sold ${EconomyDisplay.Money(haySoldCredits)} worth of hay." : $"{playerSnapshot2.DisplayName} sold ${EconomyDisplay.Money(haySoldCredits)} worth of hay.", 92, playerSnapshot2.ClientId);
			}
			AddBestPositive(list, players, "rare", SessionRecapMomentKind.RareFind, 96, (PlayerFacts f) => f.RarePieces, (PlayerSnapshot p, int count) => (!solo) ? $"{p.DisplayName} found {count:N0} rare pieces." : $"You found {count:N0} rare pieces.");
			AddBestPositive(list, players, "tornado", SessionRecapMomentKind.TornadoRide, 89, (PlayerFacts f) => f.TornadoPickups, (PlayerSnapshot p, int count) => (!solo) ? $"{p.DisplayName} got taken by the tornado {count:N0} times." : $"You got taken by the tornado {count:N0} times.");
			AddBestPositive(list, players, "plunged", SessionRecapMomentKind.Plunger, 86, (PlayerFacts f) => f.Plunged, (PlayerSnapshot p, int count) => (!solo) ? $"{p.DisplayName} got plunged {count:N0} times." : $"You got plunged {count:N0} times.");
			AddBestPositive(list, players, "reviver", SessionRecapMomentKind.Revive, 88, (PlayerFacts f) => f.RevivesGiven, (PlayerSnapshot p, int count) => (!solo) ? $"Everyone say thank you to {p.DisplayName} for {count:N0} revives." : $"You revived teammates {count:N0} times.");
			AddBestPositive(list, players, "revived", SessionRecapMomentKind.Revive, 73, (PlayerFacts f) => f.RevivesReceived, (PlayerSnapshot p, int count) => (!solo) ? $"{p.DisplayName} needed saving {count:N0} times." : $"You needed saving {count:N0} times.");
			AddBestPositive(list, players, "packages", SessionRecapMomentKind.Package, 71, (PlayerFacts f) => f.PackagesOpened, (PlayerSnapshot p, int _) => (!solo) ? (p.DisplayName + " opened the most suspicious boxes.") : "You opened some suspicious boxes.");
			AddBestPositive(list, players, "feeding", SessionRecapMomentKind.PigFed, 69, (PlayerFacts f) => f.PigsFed, (PlayerSnapshot p, int count) => (!solo) ? $"{p.DisplayName} fed {count:N0} pigs. Nice." : $"You fed {count:N0} pigs. Nice.");
			AddBestPositive(list, players, "pigShred", SessionRecapMomentKind.PigKilled, 95, (PlayerFacts f) => f.PigsShredded, (PlayerSnapshot p, int _) => (!solo) ? (p.DisplayName + " is wanted for animal brutality.") : "You are wanted for animal brutality.");
			AddBestPositive(list, players, "throws", SessionRecapMomentKind.Throw, 68, (PlayerFacts f) => f.Throws, (PlayerSnapshot p, int count) => (!solo) ? $"{p.DisplayName} threw {count:N0} things." : $"You threw {count:N0} things.");
			AddBestPositive(list, players, "belts", SessionRecapMomentKind.Conveyor, 60, (PlayerFacts f) => f.ConveyorsBought, (PlayerSnapshot p, int count) => (!solo) ? $"{p.DisplayName} bought {count:N0} conveyor belts." : $"You bought {count:N0} conveyor belts.");
			if (hayBurned > 0)
			{
				Add(list, "burned", SessionRecapMomentKind.Fire, solo ? $"You burned {EconomyDisplay.Hay(hayBurned)} pieces of hay." : $"You burned {EconomyDisplay.Hay(hayBurned)} hay instead of selling it.", 74, ulong.MaxValue);
			}
			if (hayDestroyedByTornado > 0)
			{
				Add(list, "stolen", SessionRecapMomentKind.TornadoRide, $"The tornado stole {EconomyDisplay.Hay(hayDestroyedByTornado)} hay.", 75, ulong.MaxValue);
			}
			if (hayEatenByPigs > 0)
			{
				Add(list, "eaten", SessionRecapMomentKind.PigFed, $"The pigs ate {EconomyDisplay.Hay(hayEatenByPigs)} hay.", 77, ulong.MaxValue);
			}
			if (crewCash > 0)
			{
				Add(list, "cash", SessionRecapMomentKind.Sales, solo ? $"You finished with ${EconomyDisplay.Money(crewCash)}." : $"The crew finished with ${EconomyDisplay.Money(crewCash)}.", 58, ulong.MaxValue);
			}
			if (!solo && firstObjectivePicker != ulong.MaxValue)
			{
				Add(list, "finder", SessionRecapMomentKind.NeedleFound, solo ? ("You found the " + SearchPileModes.Objective(NeedleStackRules.ObjectiveMode).ToLowerInvariant() + ".") : (firstObjectivePickerName + " picked up the " + SearchPileModes.Objective(NeedleStackRules.ObjectiveMode).ToLowerInvariant() + " first. Everyone else was supervising."), 99, firstObjectivePicker);
			}
			Add(list, "time", SessionRecapMomentKind.NeedleFound, "So you actually just spent " + FormatTime(completionSeconds) + " looking for " + SearchPileModes.SearchPhrase(NeedleStackRules.ObjectiveMode) + ", wow.", 98, ulong.MaxValue);
			if (!solo)
			{
				foreach (PlayerSnapshot player in players)
				{
					if (player.HayCollected > 0)
					{
						Add(list, "player_" + player.ClientId, SessionRecapMomentKind.FinalCrew, $"{player.DisplayName} picked up {EconomyDisplay.Hay(player.HayCollected)} pieces of hay.", 48, player.ClientId);
					}
				}
			}
			int rotation = (int)Math.Abs(Math.Round(completionSeconds) + (double)crewCash) % 17;
			int num2 = (solo ? 1 : Math.Min(players.Count, 5));
			int limit = Math.Min(list.Count, Math.Max(4, 10 - num2));
			return Interleave((from candidate in SelectBalancedCandidates(list, players, rotation, limit)
				select new SessionRecapCard(candidate.Moment, candidate.Text, candidate.ActorClientId)).ToList(), BuildStoryCards(players, list, num2)).ToArray();
		}

		private static List<SessionRecapCard> BuildStoryCards(IReadOnlyList<PlayerSnapshot> players, IReadOnlyList<CreditCandidate> candidates, int count)
		{
			List<SessionRecapCard> list = new List<SessionRecapCard>(count);
			System.Random random = new System.Random((Environment.TickCount * 397) ^ players.Count);
			HashSet<string> hashSet = new HashSet<string>();
			List<string> list2 = RecapEpilogues.LoadHistory();
			foreach (PlayerSnapshot player in players.OrderBy((PlayerSnapshot _) => random.Next()).Take(count).ToList())
			{
				string standout = (from candidate in candidates
					where candidate.ActorClientId == player.ClientId && RecapEpilogues.ByStandout.ContainsKey(candidate.Category)
					orderby candidate.Priority descending
					select candidate.Category).FirstOrDefault();
				List<PlayerSnapshot> list3 = players.Where((PlayerSnapshot other) => other.ClientId != player.ClientId).ToList();
				string text = ((players.Count == 1) ? RecapEpilogues.PickSolo(random, hashSet, list2) : RecapEpilogues.Pick(standout, list3.Count > 0, random, hashSet, list2));
				if (text != null)
				{
					string arg = ((list3.Count > 0) ? list3[random.Next(list3.Count)].DisplayName : string.Empty);
					list.Add(new SessionRecapCard(SessionRecapMomentKind.FinalCrew, string.Format(text, player.DisplayName, arg), player.ClientId, RecapEpilogues.SceneFor(text)));
				}
			}
			RecapEpilogues.SaveHistory(hashSet, list2);
			return list;
		}

		internal static List<SessionRecapCard> Interleave(IReadOnlyList<SessionRecapCard> stats, IReadOnlyList<SessionRecapCard> stories)
		{
			List<SessionRecapCard> list = new List<SessionRecapCard>(stats.Count + stories.Count);
			int num = 0;
			int num2 = 0;
			while (num < stats.Count || num2 < stories.Count)
			{
				if (num < stats.Count)
				{
					list.Add(stats[num++]);
				}
				if (num2 < stories.Count)
				{
					list.Add(stories[num2++]);
				}
			}
			return list;
		}

		private static IEnumerable<CreditCandidate> SelectBalancedCandidates(IReadOnlyList<CreditCandidate> candidates, IReadOnlyList<PlayerSnapshot> players, int rotation, int limit)
		{
			if (players.Count <= 1)
			{
				return (from candidate in candidates
					orderby candidate.Priority descending, StableOrder(candidate.Category, rotation)
					select candidate).Take(limit);
			}
			List<CreditCandidate> list = new List<CreditCandidate>(limit);
			HashSet<string> selectedCategories = new HashSet<string>();
			Dictionary<ulong, int> actorUses = players.ToDictionary((PlayerSnapshot playerSnapshot) => playerSnapshot.ClientId, (PlayerSnapshot _) => 0);
			foreach (PlayerSnapshot player in players)
			{
				CreditCandidate[] array = candidates.Where((CreditCandidate candidate) => candidate.ActorClientId == player.ClientId).ToArray();
				if (array.Length != 0)
				{
					CreditCandidate item = (from candidate in array
						orderby candidate.Priority descending, StableOrder(candidate.Category, rotation)
						select candidate).First();
					list.Add(item);
					selectedCategories.Add(item.Category);
					actorUses[player.ClientId]++;
					if (list.Count >= limit)
					{
						return list;
					}
				}
			}
			while (list.Count < limit)
			{
				CreditCandidate? creditCandidate = (from candidate in candidates
					where !selectedCategories.Contains(candidate.Category)
					orderby candidate.Priority - ((candidate.ActorClientId != ulong.MaxValue && actorUses.TryGetValue(candidate.ActorClientId, out var value2)) ? (value2 * 45) : 0) descending, StableOrder(candidate.Category, rotation)
					select candidate).Cast<CreditCandidate?>().FirstOrDefault();
				if (!creditCandidate.HasValue)
				{
					break;
				}
				CreditCandidate value = creditCandidate.Value;
				list.Add(value);
				selectedCategories.Add(value.Category);
				if (value.ActorClientId != ulong.MaxValue && actorUses.ContainsKey(value.ActorClientId))
				{
					actorUses[value.ActorClientId]++;
				}
			}
			return list;
		}

		internal static string[] BuildCredits(IReadOnlyList<PlayerSnapshot> players, double completionSeconds, long crewCash)
		{
			return (from card in BuildRecapCards(players, completionSeconds, crewCash)
				select card.Text).ToArray();
		}

		private static void AddBestPositive(ICollection<CreditCandidate> candidates, IReadOnlyList<PlayerSnapshot> players, string category, SessionRecapMomentKind moment, int priority, Func<PlayerFacts, int> selector, Func<PlayerSnapshot, int, string> format)
		{
			PlayerSnapshot arg = players.OrderByDescending((PlayerSnapshot p) => selector(Get(p.ClientId))).First();
			int num = selector(Get(arg.ClientId));
			if (num > 0)
			{
				Add(candidates, category, moment, format(arg, num), priority, arg.ClientId);
			}
		}

		private static void Add(ICollection<CreditCandidate> candidates, string category, SessionRecapMomentKind moment, string text, int priority, ulong actorClientId = ulong.MaxValue)
		{
			if (!string.IsNullOrWhiteSpace(text))
			{
				candidates.Add(new CreditCandidate(category, moment, text, priority, actorClientId));
			}
		}

		private static void Capture(ulong primaryClientId, SessionRecapMomentKind moment, int priority, ulong secondaryClientId = ulong.MaxValue)
		{
			((primaryClientId == ulong.MaxValue) ? HaystackDirector.ActiveServerDirector : HaystackDirector.ForClient(primaryClientId, server: true))?.CaptureRecapMomentForPlayerServer(moment, primaryClientId, secondaryClientId, priority);
		}

		private static PlayerFacts For(ulong clientId)
		{
			if (!Facts.TryGetValue(PlayerKey(clientId), out var value))
			{
				value = new PlayerFacts();
				Facts.Add(PlayerKey(clientId), value);
			}
			return value;
		}

		private static void Award(ulong clientId, NeedleAchievement achievement)
		{
			if (clientId != ulong.MaxValue)
			{
				HaystackDirector.ForClient(clientId, server: true)?.AwardAchievementServer(clientId, achievement);
			}
		}

		private static PlayerFacts Get(ulong clientId)
		{
			if (!Facts.TryGetValue(PlayerKey(clientId), out var value))
			{
				return new PlayerFacts();
			}
			return value;
		}

		private static int StableOrder(string value, int rotation)
		{
			int num = 17 + rotation;
			for (int i = 0; i < value.Length; i++)
			{
				num = num * 31 + value[i];
			}
			return num;
		}

		private static string CleanName(string name, ulong clientId)
		{
			return (string.IsNullOrWhiteSpace(name) ? $"Player {clientId + 1}" : name.Trim()).Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;")
				.Replace("\r", " ")
				.Replace("\n", " ");
		}

		private static string FormatTime(double seconds)
		{
			int num = Math.Max(0, (int)Math.Round(seconds));
			int num2 = num / 3600;
			int num3 = num / 60 % 60;
			int num4 = num % 60;
			List<string> list = new List<string>(3);
			if (num2 > 0)
			{
				list.Add(string.Format("{0} hour{1}", num2, (num2 == 1) ? "" : "s"));
			}
			if (num3 > 0)
			{
				list.Add(string.Format("{0} minute{1}", num3, (num3 == 1) ? "" : "s"));
			}
			if (num4 > 0 || list.Count == 0)
			{
				list.Add(string.Format("{0} second{1}", num4, (num4 == 1) ? "" : "s"));
			}
			return list.Count switch
			{
				1 => list[0], 
				2 => list[0] + " and " + list[1], 
				_ => list[0] + ", " + list[1] + " and " + list[2], 
			};
		}
	}
}
