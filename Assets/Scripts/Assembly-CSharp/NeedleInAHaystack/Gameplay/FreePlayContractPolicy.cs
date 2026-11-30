using System;
using System.Collections.Generic;

namespace NeedleInAHaystack.Gameplay
{
	public static class FreePlayContractPolicy
	{
		public const int CollectHay = 1;

		public const int AutomateHay = 2;

		public const int SortRare = 3;

		public const int PressBales = 4;

		public const int FindNails = 5;

		public const int FeedPigs = 6;

		public const int PenPigs = 7;

		public const int QuickQuota = 8;

		public const int DigFind = 9;

		public const int ShovelFeed = 10;

		public const int SellRare = 11;

		public const int ClawPrize = 12;

		public const int Tunnel = 13;

		public const int PitchforkShred = 14;

		public const int WheelbarrowSale = 15;

		public const int ShredLine = 16;

		public const int BeltSales = 17;

		public const int GeneratorRun = 18;

		public const int ThreeFeeders = 19;

		public const int DetectorCatch = 20;

		public const int PackageBoxes = 21;

		public const int ClearQuarter = 22;

		public const int DepositNeedles = 23;

		public const int BigEarner = 24;

		public const int SellFast = 25;

		public const int Revive = 26;

		public const int MixPaste = 27;

		public const int MoldHeavy = 28;

		public const int LootStore = 29;

		public const int LaserTrees = 30;

		public const int VacuumIntake = 31;

		public const int HorseHay = 32;

		public const int RollSix = 33;

		public const int PaintStrokes = 34;

		public const int BenchSit = 35;

		public const int OilBoost = 36;

		public const int PlaceTorches = 37;

		public const int ShelveBlueprints = 38;

		public const int PlaceIndustrialLights = 39;

		public const int BuyMachineUpgrades = 40;

		public const int UpgradeMachineSpeed = 41;

		public const int CraneMoveHay = 42;

		public const int CraneShredLoad = 43;

		public const int CraneAutomatic = 44;

		public const int CollectBones = 45;

		public const int TameDog = 46;

		public const int DogFetch = 47;

		public const int FindSoulOrb = 48;

		public const int SellSoulOrb = 49;

		public const int Count = 49;

		public const int MaximumId = 63;

		public const int StageHands = 0;

		public const int StageShovel = 1;

		public const int StagePitchfork = 2;

		public const int StageMachines = 3;

		public const int StageAutomation = 4;

		public const int StageLate = 5;

		public const int BonusSlot = 2;

		public const int SellFastSeconds = 180;

		public const double BoardCooldownSeconds = 180.0;

		public const double CycleTargetGrowth = 1.5;

		public static long Bit(int id)
		{
			if (id <= 0 || id > 63)
			{
				return 0L;
			}
			return 1L << id;
		}

		public static bool HasBit(long mask, int id)
		{
			return (mask & Bit(id)) != 0;
		}

		public static int Target(int id)
		{
			return id switch
			{
				1 => 5000, 
				2 => 20000, 
				3 => 3, 
				4 => 10, 
				5 => 3, 
				6 => 3, 
				7 => 2, 
				8 => 1, 
				9 => 1, 
				10 => 5, 
				11 => 1, 
				12 => 1, 
				13 => 1, 
				14 => 1, 
				15 => 1, 
				16 => 1, 
				17 => 2000, 
				18 => 5, 
				19 => 1, 
				20 => 1, 
				21 => 20, 
				22 => 25, 
				23 => 3, 
				24 => 100000, 
				25 => 500, 
				26 => 1, 
				27 => 10, 
				28 => 10, 
				29 => 5, 
				30 => 5, 
				31 => 5000, 
				32 => 300, 
				33 => 1, 
				34 => 40, 
				35 => 60, 
				36 => 5, 
				37 => 3, 
				38 => 5, 
				39 => 2, 
				40 => 5, 
				41 => 2, 
				42 => 30000, 
				43 => 1, 
				44 => 10, 
				48 => 1, 
				49 => 1, 
				45 => 3, 
				46 => 1, 
				47 => 10, 
				_ => 0, 
			};
		}

		public static int EffectiveTarget(FreePlayContractProgress state)
		{
			if (state != null)
			{
				if (state.target <= 0)
				{
					return Target(state.activeId);
				}
				return state.target;
			}
			return 0;
		}

		public static int Reward(int id)
		{
			return id switch
			{
				1 => 3000, 
				2 => 10000, 
				3 => 7500, 
				4 => 6000, 
				5 => 4000, 
				_ => 5000, 
			};
		}

		public static int EffectiveReward(FreePlayContractProgress state)
		{
			if (state != null)
			{
				if (state.reward <= 0)
				{
					return Reward(state.activeId);
				}
				return state.reward;
			}
			return 0;
		}

		public static string ObjectiveKey(int id)
		{
			return id switch
			{
				1 => "Collect {0} hay", 
				2 => "Collect {0} hay using robot arms or drones", 
				3 => "Separate {0} rare pieces using a sorter", 
				4 => "Press {0} hay loads", 
				5 => "Find {0} different nails", 
				6 => "Feed {0} different pigs", 
				7 => "Pen {0} pigs inside a fence", 
				8 => "Pay the gnome within 20 seconds of sunset", 
				9 => "Dig out a buried find", 
				10 => "Feed {0} full shovel loads to pigs", 
				11 => "Sell a gold or blue piece of hay", 
				12 => "Win a prize at the claw machine", 
				13 => "Dig a tunnel through the haystack", 
				14 => "Shred a pitchfork load", 
				15 => "Sell a full wheelbarrow in one go", 
				16 => "Sell hay through a conveyor into a shredder", 
				17 => "Sell {0} hay from conveyors without touching it", 
				18 => "Keep a generator running for {0} minutes", 
				19 => "Have 3 machines feed one conveyor", 
				20 => "Catch a needle or nail with a conveyor detector", 
				21 => "Package {0} hay packages", 
				27 => "Mix {0} loads of hay paste", 
				28 => "Mold {0} heavy hay ingots", 
				22 => "Clear {0}% of the remaining haystack", 
				23 => "Put {0} needles in the collection cabinet", 
				24 => "Earn ${0}", 
				25 => "Sell {0} hay in 3 minutes", 
				26 => "Revive a teammate", 
				29 => "Store {0} finds in a Loot Locker", 
				30 => "Cut down {0} trees with the laser", 
				31 => "Have robot vacuums deliver {0} hay to shredders or generators", 
				32 => "Let horses eat {0} hay from the haystack", 
				33 => "Roll a 6 with the dice", 
				34 => "Paint {0} brush strokes on a Painting", 
				35 => "Sit on a bench for {0} seconds", 
				36 => "Boost {0} machines with oil", 
				37 => "Place {0} torches", 
				38 => "Store {0} blueprints on a Blueprint Shelf", 
				39 => "Place {0} industrial lights", 
				40 => "Buy {0} machine upgrade levels", 
				41 => "Upgrade a machine's speed {0} times", 
				42 => "Move {0} hay with a crane", 
				43 => "Drop a crane load into a shredder", 
				44 => "Have automatic cranes deliver {0} loads", 
				48 => "Dig out a Soul Orb", 
				49 => "Sell a Soul Orb", 
				45 => "Pick up {0} bones", 
				46 => "Tame a wild dog with a bone", 
				47 => "Have dogs bring {0} items to a Loot Locker", 
				_ => string.Empty, 
			};
		}

		public static bool IsMoneyTarget(int id)
		{
			return id == 24;
		}

		public static bool IsTimed(int id)
		{
			return id == 25;
		}

		public static bool IsBonus(int id)
		{
			if (id != 25 && id != 26 && id != 33 && id != 48)
			{
				return id == 49;
			}
			return true;
		}

		public static (int from, int to) Stages(int id)
		{
			switch (id)
			{
			case 1:
				return (from: 0, to: 1);
			case 6:
			case 7:
			case 8:
			case 9:
				return (from: 0, to: 1);
			case 10:
			case 11:
			case 12:
			case 13:
				return (from: 1, to: 2);
			case 14:
			case 15:
			case 16:
				return (from: 2, to: 3);
			case 4:
			case 17:
			case 18:
				return (from: 3, to: 4);
			case 2:
			case 3:
			case 19:
			case 20:
			case 21:
			case 27:
			case 28:
				return (from: 4, to: 5);
			case 5:
			case 22:
			case 23:
			case 24:
				return (from: 5, to: 5);
			case 25:
			case 26:
			case 33:
				return (from: 0, to: 5);
			case 48:
			case 49:
				return (from: 0, to: 5);
			case 30:
			case 32:
			case 34:
			case 35:
				return (from: 0, to: 5);
			case 37:
				return (from: 0, to: 5);
			case 38:
				return (from: 0, to: 5);
			case 29:
				return (from: 3, to: 5);
			case 39:
				return (from: 3, to: 5);
			case 31:
			case 36:
				return (from: 4, to: 5);
			case 40:
				return (from: 3, to: 5);
			case 41:
				return (from: 4, to: 5);
			case 42:
			case 43:
			case 44:
				return (from: 4, to: 5);
			case 45:
			case 46:
				return (from: 0, to: 5);
			case 47:
				return (from: 3, to: 5);
			default:
				return (from: int.MaxValue, to: -1);
			}
		}

		public static int StageFloor(int stage)
		{
			return stage switch
			{
				0 => 1500, 
				1 => 4000, 
				2 => 8000, 
				3 => 15000, 
				4 => 30000, 
				_ => 60000, 
			};
		}

		public static int ScaledReward(int id, int stage, double creditsPerMinute)
		{
			double num = (IsBonus(id) ? 4.0 : 3.0);
			return RoundToDollars(Math.Max(StageFloor(stage), Math.Max(0.0, creditsPerMinute) * num));
		}

		public static double BoardOpensAt(double now, double currentOpensAt, bool afterCompletion)
		{
			if (!afterCompletion)
			{
				return Math.Max(now, double.IsFinite(currentOpensAt) ? currentOpensAt : now);
			}
			return now + 180.0;
		}

		public static double BoardOpensAfter(double now, double currentOpensAt, bool afterCompletion, double waitSeconds)
		{
			if (!afterCompletion)
			{
				return BoardOpensAt(now, currentOpensAt, afterCompletion: false);
			}
			return now + (double.IsFinite(waitSeconds) ? Math.Clamp(waitSeconds, 0.0, 180.0) : 180.0);
		}

		public static double ResumableSeconds(double saved, double longest)
		{
			if (!double.IsFinite(saved))
			{
				return 0.0;
			}
			return Math.Clamp(saved, 0.0, longest);
		}

		private static int RoundToDollars(double credits)
		{
			if (!double.IsNaN(credits))
			{
				return (int)(Math.Round(Math.Min(credits, 2147483600.0) / 100.0, MidpointRounding.AwayFromZero) * 100.0);
			}
			return 0;
		}

		public static int ScaledTarget(int id, int stage, double creditsPerMinute)
		{
			double num = (double.IsFinite(creditsPerMinute) ? Math.Max(0.0, creditsPerMinute) : 0.0);
			switch (id)
			{
			case 24:
				return RoundToDollars(Math.Max((double)StageFloor(stage) * 2.0, num * 15.0));
			case 1:
			case 2:
				return HayTarget(Target(id), num * 4.0);
			case 17:
				return HayTarget(Target(id), num * 3.0);
			case 42:
				return HayTarget(Target(id), num * 3.0);
			case 25:
				return HayTarget(Target(id), num * 2.5);
			default:
				return Target(id);
			}
		}

		internal static int HayTarget(int fixedAmount, double paced)
		{
			if (paced <= (double)fixedAmount)
			{
				return fixedAmount;
			}
			paced = Math.Min(paced, 1000000000.0);
			double num = Math.Pow(10.0, Math.Floor(Math.Log10(paced)) - 1.0);
			return (int)Math.Max(fixedAmount, Math.Round(paced / num) * num);
		}

		public static bool GrowsWithCycle(int id)
		{
			if (id != 1 && id != 2 && id != 4 && id != 10 && id != 17 && id != 18 && id != 21 && id != 27 && id != 28 && id != 24 && id != 25 && id != 31 && id != 32)
			{
				return id == 42;
			}
			return true;
		}

		public static int CycleTarget(int id, int target, int cycle)
		{
			if (cycle <= 0 || !GrowsWithCycle(id))
			{
				return target;
			}
			double num = (double)target * Math.Pow(1.5, Math.Min(cycle, 20));
			if (!IsMoneyTarget(id))
			{
				return (int)Math.Min(1073741823.0, Math.Round(num));
			}
			return RoundToDollars(num);
		}

		public static ContractOffer[] BuildOffers(int completed, int seed, int stage, Func<int, bool> eligible, double creditsPerMinute, long excludedMask = 0L, int cycle = 0)
		{
			ContractOffer[] array = new ContractOffer[3];
			List<int> list = new List<int>();
			for (int i = 1; i <= 49; i++)
			{
				if (!IsBonus(i))
				{
					var (num, num2) = Stages(i);
					if (stage >= num && stage <= num2 && Allowed(i))
					{
						list.Add(i);
					}
				}
			}
			int num3 = stage - 1;
			while (list.Count < 2 && num3 >= 0)
			{
				for (int j = 1; j <= 49; j++)
				{
					var (num4, num5) = Stages(j);
					if (!IsBonus(j) && !list.Contains(j) && num3 >= num4 && num3 <= num5 && Allowed(j))
					{
						list.Add(j);
					}
				}
				num3--;
			}
			Random random = new Random(seed * 31 + completed * 7919 + stage);
			for (int k = 0; k < 2; k++)
			{
				if (list.Count <= 0)
				{
					break;
				}
				int num6 = list[random.Next(list.Count)];
				list.Remove(num6);
				array[k] = Make(num6, stage, creditsPerMinute, cycle);
			}
			List<int> list2 = new List<int>();
			for (int l = 1; l <= 49; l++)
			{
				if (IsBonus(l) && Allowed(l))
				{
					list2.Add(l);
				}
			}
			if (list2.Count > 0)
			{
				array[2] = Make(list2[random.Next(list2.Count)], stage, creditsPerMinute, cycle);
			}
			else if (list.Count > 0)
			{
				array[2] = Make(list[random.Next(list.Count)], stage, creditsPerMinute, cycle);
			}
			return array;
			bool Allowed(int id)
			{
				if (!HasBit(excludedMask, id))
				{
					if (eligible != null)
					{
						return eligible(id);
					}
					return true;
				}
				return false;
			}
		}

		private static ContractOffer Make(int id, int stage, double creditsPerMinute, int cycle = 0)
		{
			return new ContractOffer
			{
				Id = id,
				Target = CycleTarget(id, ScaledTarget(id, stage, creditsPerMinute), cycle),
				Reward = ScaledReward(id, stage, creditsPerMinute)
			};
		}

		public static int Offer(int completed, int slot)
		{
			return 1 + (int)(((long)completed + (long)slot) % 5);
		}

		public static void WithdrawUnknownActive(FreePlayContractProgress state)
		{
			if (state != null && state.activeId > 49)
			{
				state.activeId = 0;
				state.progress = 0;
				state.target = 0;
				state.reward = 0;
				state.baseline = 0L;
				state.timedSecondsLeft = 0.0;
				state.creditedIdentities?.Clear();
			}
		}

		public static void Validate(FreePlayContractProgress state)
		{
			if (state == null || (state.activeId >= 0 && state.activeId <= 49 && state.completed >= 0 && state.progress >= 0 && state.reward >= 0 && state.target >= 0 && ((state.activeId == 0) ? state.progress : ((state.progress >= EffectiveTarget(state)) ? 1 : 0)) == 0))
			{
				return;
			}
			throw new InvalidOperationException("Unsupported or invalid contract progress; the original save is preserved.");
		}

		public static bool Accept(FreePlayContractProgress state, ContractOffer offer, int expectedCompleted, long baseline = 0L)
		{
			Validate(state);
			if (state == null || state.activeId != 0 || state.completed != expectedCompleted || offer.IsEmpty || offer.Id > 49)
			{
				return false;
			}
			state.activeId = offer.Id;
			state.progress = 0;
			state.target = ((offer.Target > 0) ? offer.Target : Target(offer.Id));
			state.reward = ((offer.Reward > 0) ? offer.Reward : Reward(offer.Id));
			state.baseline = baseline;
			if (state.creditedIdentities == null)
			{
				state.creditedIdentities = new List<string>();
			}
			return true;
		}

		public static bool Accept(FreePlayContractProgress state, int id, int expectedCompleted)
		{
			bool flag = false;
			for (int i = 0; i < 3; i++)
			{
				flag |= Offer(expectedCompleted, i) == id;
			}
			if (flag)
			{
				return Accept(state, new ContractOffer
				{
					Id = id
				}, expectedCompleted, 0L);
			}
			return false;
		}

		public static bool Cancel(FreePlayContractProgress state, int id, int expectedCompleted)
		{
			Validate(state);
			if (state == null || id == 0 || state.activeId != id || state.completed != expectedCompleted)
			{
				return false;
			}
			state.activeId = 0;
			state.progress = 0;
			state.reward = (state.target = 0);
			state.baseline = 0L;
			return true;
		}

		public static int Credit(FreePlayContractProgress state, int kind, int amount, string identity = null)
		{
			if (state == null || state.activeId == 0 || state.activeId != kind || amount <= 0)
			{
				return 0;
			}
			if (state.creditedIdentities == null)
			{
				state.creditedIdentities = new List<string>();
			}
			if (!string.IsNullOrEmpty(identity))
			{
				if (state.creditedIdentities.Contains(identity))
				{
					return 0;
				}
				state.creditedIdentities.Add(identity);
			}
			int num = EffectiveTarget(state);
			state.progress = (int)Math.Min(num, (long)state.progress + (long)amount);
			if (state.progress < num)
			{
				return 0;
			}
			int result = EffectiveReward(state);
			state.lastCompletedId = kind;
			state.MarkCompleted(kind);
			state.activeId = 0;
			state.progress = 0;
			state.reward = (state.target = 0);
			state.baseline = 0L;
			state.completed = (int)Math.Min(2147483647L, (long)state.completed + 1L);
			return result;
		}

		public static int RaiseTo(FreePlayContractProgress state, int kind, int value)
		{
			if (state != null && state.activeId == kind)
			{
				return Credit(state, kind, value - state.progress);
			}
			return 0;
		}
	}
}
