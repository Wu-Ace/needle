using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class LootLockerPolicy
	{
		public const int SlotCount = 24;

		public const int Columns = 6;

		public const int SlotCapacity = 100;

		public const double IntakeSeconds = 0.15;

		public const double OutputSeconds = 0.25;

		public static readonly Vector3 Size = new Vector3(1.8f, 2.2f, 1.6f);

		public static readonly Vector3 IntakeCenter = new Vector3(0f, 0.85f, (0f - Size.z) * 0.5f);

		public static readonly Vector3 IntakeHalfExtents = new Vector3(0.8f, 0.85f, 0.4f);

		public static readonly Vector3 OutputPoint = new Vector3(0f, 0.72f, Size.z * 0.5f + 0.22f);

		public const float OutputSpeed = 0.6f;

		public static readonly int[] DropOptions = new int[3] { 1, 10, 0 };

		private const int RareHayKindBase = 240;

		public static int MaximumDropRequest => FactoryMachineUpgrades.LootSlotCapacity(FactoryMachineUpgrades.MaxLevel(20));

		public static bool IsDropRequest(int amount)
		{
			if (amount >= 0)
			{
				return amount <= MaximumDropRequest;
			}
			return false;
		}

		public static int DropAmount(int requested, int stored)
		{
			return Mathf.Max(0, (requested <= 0) ? stored : Mathf.Min(requested, stored));
		}

		public static bool IsLootTool(HayTool tool)
		{
			if (BuriedFindInventory.IsFindTool(tool))
			{
				return tool != HayTool.Bone;
			}
			return false;
		}

		public static bool IsStorableItem(HayTool tool)
		{
			if (tool != HayTool.None && tool != HayTool.Hands && tool != HayTool.Needle)
			{
				return tool != HayTool.Wheelbarrow;
			}
			return false;
		}

		public static bool CanStore(HayTool tool, bool freePlay)
		{
			if (!IsStorableItem(tool))
			{
				if (freePlay)
				{
					return tool == HayTool.Needle;
				}
				return false;
			}
			return true;
		}

		public static bool IsLootType(BuriedFindType type, int variantStage)
		{
			if (type != BuriedFindType.JokerNeedle)
			{
				return IsLootTool(BuriedFindInventory.ToTool(type, variantStage));
			}
			return false;
		}

		public static int KindVariant(HayTool tool, int variantStage)
		{
			if (tool != HayTool.PigPlush || !PigPlushFindItem.TryGetRedeemablePrize(variantStage, out var rarity, out var cash))
			{
				return 0;
			}
			return (cash ? 16 : 8) + (int)(rarity & ClawPrizeRarity.Exclusive);
		}

		public static int ChooseSlot(HayTool[] tools, int[] variants, int[] counts, HayTool tool, int variant)
		{
			return ChooseSlotWithin(tools, variants, counts, tool, variant, 100);
		}

		public static int ChooseSlotWithin(HayTool[] tools, int[] variants, int[] counts, HayTool tool, int variant, int capacity)
		{
			if (tools == null || variants == null || counts == null)
			{
				return -1;
			}
			int num = Mathf.Min(24, Mathf.Min(tools.Length, Mathf.Min(variants.Length, counts.Length)));
			for (int i = 0; i < num; i++)
			{
				if (counts[i] > 0 && counts[i] < capacity && tools[i] == tool && variants[i] == variant)
				{
					return i;
				}
			}
			for (int j = 0; j < num; j++)
			{
				if (counts[j] <= 0)
				{
					return j;
				}
			}
			return -1;
		}

		public static int ChooseSlotForCopies(HayTool[] tools, int[] variants, int[] counts, HayTool tool, int variant, int capacity, int copies)
		{
			if (tools == null || variants == null || counts == null)
			{
				return -1;
			}
			copies = Mathf.Max(1, copies);
			int num = Mathf.Min(24, Mathf.Min(tools.Length, Mathf.Min(variants.Length, counts.Length)));
			for (int i = 0; i < num; i++)
			{
				if (counts[i] > 0 && counts[i] + copies <= capacity && tools[i] == tool && variants[i] == variant)
				{
					return i;
				}
			}
			for (int j = 0; j < num; j++)
			{
				if (counts[j] <= 0)
				{
					if (copies > capacity)
					{
						return -1;
					}
					return j;
				}
			}
			return -1;
		}

		public static HayTool RareHayKind(HayRarity rarity)
		{
			return (HayTool)(240 + Mathf.Clamp((int)rarity, 1, 3));
		}

		public static bool IsRareHayKind(HayTool tool)
		{
			if ((int)tool > 240)
			{
				return (int)tool <= 243;
			}
			return false;
		}

		public static HayRarity RareHayRarity(HayTool tool)
		{
			if (!IsRareHayKind(tool))
			{
				return HayRarity.Common;
			}
			return (HayRarity)(tool - 240);
		}

		public static string KindName(HayTool tool, int variant)
		{
			if (!IsRareHayKind(tool))
			{
				if (tool != HayTool.PigPlush || !PigPlushFindItem.TryGetRedeemablePrize(variant, out var rarity, out var cash))
				{
					if (tool != HayTool.Needle)
					{
						return UiTitleCase.Format(HayToolNames.DisplayName(tool));
					}
					return UiTitleCase.Format(NeedleRarityName(variant));
				}
				return UiTitleCase.Format(rarity.ToString() + (cash ? " cash plushie" : " pig plushie"));
			}
			return UiTitleCase.Format(AutomationCargoFilter.Name((int)RareHayRarity(tool)));
		}

		public static string IconName(HayTool tool, int variant)
		{
			if (tool != HayTool.PigPlush || !PigPlushFindItem.TryGetRedeemablePrize(variant, out var rarity, out var _))
			{
				if (tool != HayTool.Needle || !HayKindCatalog.Presented)
				{
					return tool.ToString();
				}
				return "HayKind0";
			}
			return "PigPlush" + rarity;
		}

		public static string NeedleRarityName(int rarity)
		{
			if (HayKindCatalog.Presented)
			{
				return HayKindCatalog.LockerName(rarity);
			}
			return Mathf.Clamp(rarity, 0, 3) switch
			{
				1 => "Rare needle", 
				2 => "Legendary needle", 
				3 => "Exclusive needle", 
				_ => "Common needle", 
			};
		}
	}
}
