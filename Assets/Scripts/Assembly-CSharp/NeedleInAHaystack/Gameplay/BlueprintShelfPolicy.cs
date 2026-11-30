using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class BlueprintShelfPolicy
	{
		public const int SlotCount = 24;

		public const int SlotCapacity = 99;

		public const double IntakeSeconds = 0.2;

		public const double OutputSeconds = 0.3;

		public static readonly Vector3 Size = new Vector3(2.2f, 2f, 0.62f);

		public static readonly Vector3 IntakeCenter = new Vector3(0f, 1.05f, 0.1f);

		public static readonly Vector3 IntakeHalfExtents = new Vector3(1.05f, 1f, 0.5f);

		public static readonly Vector3 OutputPoint = new Vector3(0f, 0.45f, Size.z * 0.5f + 0.55f);

		public const float OutputSpeed = 0.8f;

		public static bool IsBurnable(HayTool tool)
		{
			if (HayPlayerToolState.IsStackableBlueprint(tool) || tool == HayTool.BalePress)
			{
				return !PaintingPolicy.CarriesCanvas(tool);
			}
			return false;
		}

		public static bool IsStorable(HayTool tool)
		{
			if (HayPlayerToolState.IsStackableBlueprint(tool) && !PaintingPolicy.KeepsPressIdentity(tool))
			{
				return tool != HayTool.None;
			}
			return false;
		}

		public static int ChooseSlot(HayTool[] tools, int[] states, int[] counts, HayTool tool, int state)
		{
			return LootLockerPolicy.ChooseSlotWithin(tools, states, counts, tool, state, 99);
		}

		public static int Room(HayTool[] tools, int[] states, int[] counts, HayTool tool, int state)
		{
			if (tools == null || states == null || counts == null)
			{
				return 0;
			}
			int num = 0;
			int num2 = Mathf.Min(24, Mathf.Min(tools.Length, Mathf.Min(states.Length, counts.Length)));
			for (int i = 0; i < num2; i++)
			{
				if (counts[i] <= 0)
				{
					num += 99;
				}
				else if (tools[i] == tool && states[i] == state)
				{
					num += Mathf.Max(0, 99 - counts[i]);
				}
			}
			return num;
		}

		public static string KindName(HayTool tool)
		{
			return UiTitleCase.Format(HayToolNames.DisplayName(tool));
		}

		public static int TakeAmount(int requested, int stored)
		{
			return LootLockerPolicy.DropAmount(requested, stored);
		}
	}
}
