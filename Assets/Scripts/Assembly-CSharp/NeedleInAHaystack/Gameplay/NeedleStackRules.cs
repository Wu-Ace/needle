using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class NeedleStackRules
	{
		public const string Title = "Hay in a Needle Stack";

		public const string HaystackTitle = "Needle in a Haystack";

		public const string Description = "The heap is made of needles: dig, sell and build with them. They hurt to touch.";

		public const string JoinModeFormat = "{0} (Needle Stack)";

		private static readonly int[] ContactDamageByGlove = new int[6] { 15, 12, 9, 7, 5, 3 };

		public const int ContactDamageBare = 15;

		public const float ContactCooldown = 0.8f;

		private static readonly int[] GrabPrickChanceByGlove = new int[6] { 25, 20, 15, 10, 6, 3 };

		private static readonly int[] GrabPrickDamageByGlove = new int[6] { 4, 3, 3, 2, 2, 1 };

		public const float GrabPrickCooldown = 3f;

		public const int PrickFloorPercent = 20;

		public const int MaxHealthPerLevel = 25;

		public const int PigNeedleMealDamage = 5;

		public static bool IsActive => HaystackDirector.ActiveLocalDirector?.IsNeedleStack ?? false;

		public static SearchPileMode PresentedMode => HaystackDirector.ActiveLocalDirector?.PresentedPileMode ?? SearchPileMode.NeedleInHay;

		public static SearchPileMode ObjectiveMode
		{
			get
			{
				if (!NeedleStackLook.ObjectiveIsHay)
				{
					return SearchPileModes.ActiveMode;
				}
				return SearchPileMode.HayInNeedles;
			}
		}

		public static bool IsNeedleStackSlot(int searchPileMode, bool physicsHaystack)
		{
			if (physicsHaystack)
			{
				return SearchPileModes.Normalize(searchPileMode) == SearchPileMode.HayInNeedles;
			}
			return false;
		}

		public static bool CanStart(SearchPileMode pileMode, bool physicsHaystack, NeedleMap map, bool impossible, bool competitive)
		{
			if (((pileMode == SearchPileMode.HayInNeedles) & physicsHaystack) && map == NeedleMap.Haystack && !impossible)
			{
				return !competitive;
			}
			return false;
		}

		public static int ContactDamage(int gloveLevel)
		{
			return ContactDamageByGlove[Mathf.Clamp(gloveLevel, 0, ContactDamageByGlove.Length - 1)];
		}

		public static float KnockbackScale(int gloveLevel)
		{
			return (float)ContactDamage(gloveLevel) / 15f;
		}

		public static int GrabPrickChance(int gloveLevel)
		{
			return GrabPrickChanceByGlove[Mathf.Clamp(gloveLevel, 0, GrabPrickChanceByGlove.Length - 1)];
		}

		public static bool GrabPricks(double roll, int gloveLevel)
		{
			return roll * 100.0 < (double)GrabPrickChance(gloveLevel);
		}

		public static int GrabPrickDamage(int gloveLevel)
		{
			return GrabPrickDamageByGlove[Mathf.Clamp(gloveLevel, 0, GrabPrickDamageByGlove.Length - 1)];
		}

		public static int PrickFloor(int maximumHealth)
		{
			return Mathf.CeilToInt((float)(Mathf.Max(0, maximumHealth) * 20) / 100f);
		}

		public static int FlooredPrick(int damage, int health, int maximumHealth)
		{
			return Mathf.Clamp(Mathf.Min(damage, health - PrickFloor(maximumHealth)), 0, Mathf.Max(0, damage));
		}

		public static float LooseKnockbackScale(int gloveLevel)
		{
			return (float)GrabPrickDamage(gloveLevel) / 15f;
		}

		public static int EffectiveMaxHealth(bool lineOffered, int level)
		{
			return 100 + (lineOffered ? (25 * StatUpgradeCatalog.ClampLevel(58, level)) : 0);
		}

		public static bool ContractApplies(int id)
		{
			return id != 32;
		}

		public static bool HasFreeFirstPurchase(HayTool tool)
		{
			if (tool != HayTool.Shredder)
			{
				return tool == HayTool.Generator;
			}
			return true;
		}

		public static bool FreePurchase(bool needleStack, HayTool tool, bool purchasedBefore)
		{
			if (needleStack && HasFreeFirstPurchase(tool))
			{
				return !purchasedBefore;
			}
			return false;
		}

		public static long OrderPrice(long total, long unitPrice, bool free)
		{
			if (!free)
			{
				return total;
			}
			return Math.Max(0L, total - unitPrice);
		}
	}
}
