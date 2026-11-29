using System;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class VanInventoryShelf : MonoBehaviour
	{
		[SerializeField]
		private Transform[] toolSlots = Array.Empty<Transform>();

		[SerializeField]
		private Transform[] largeItemSlots = Array.Empty<Transform>();

		public int ToolSlotCount
		{
			get
			{
				Transform[] array = toolSlots;
				if (array == null)
				{
					return 0;
				}
				return array.Length;
			}
		}

		public int LargeItemSlotCount
		{
			get
			{
				Transform[] array = largeItemSlots;
				if (array == null)
				{
					return 0;
				}
				return array.Length;
			}
		}

		private int ReservedVacuumRowSlotCount
		{
			get
			{
				Transform[] array = toolSlots;
				int num = ((array != null) ? array.Length : 0);
				if (num <= 1)
				{
					return num;
				}
				return Mathf.Max(1, num / 2);
			}
		}

		public static bool CanStoreOnShelf(HayTool tool)
		{
			switch (tool)
			{
			case HayTool.Hands:
			case HayTool.Pitchfork:
			case HayTool.Blower:
			case HayTool.Wheelbarrow:
			case HayTool.MetalDetector:
			case HayTool.Shovel:
			case HayTool.Radio:
			case HayTool.Magnet:
			case HayTool.None:
				return false;
			default:
				return true;
			}
		}

		public bool TryGetItemPose(HayTool tool, int ordinal, out Pose pose)
		{
			pose = default;
			if (!CanStoreOnShelf(tool))
			{
				return false;
			}
			int num = ((ordinal == int.MinValue) ? int.MaxValue : Mathf.Abs(ordinal));
			Transform transform;
			switch (tool)
			{
			case HayTool.Bucket:
				transform = ResolveSlot(largeItemSlots, num);
				break;
			case HayTool.Vacuum:
			{
				int reservedVacuumRowSlotCount2 = ReservedVacuumRowSlotCount;
				int index = ((reservedVacuumRowSlotCount2 > 0) ? ((reservedVacuumRowSlotCount2 - 1) / 2) : 0);
				transform = ResolveSlot(toolSlots, index);
				break;
			}
			default:
			{
				int reservedVacuumRowSlotCount = ReservedVacuumRowSlotCount;
				Transform[] array = toolSlots;
				int num2 = ((array != null) ? array.Length : 0) - reservedVacuumRowSlotCount;
				transform = ((num2 > 0) ? ResolveSlot(toolSlots, reservedVacuumRowSlotCount + num % num2) : null);
				break;
			}
			}
			if (transform == null)
			{
				return false;
			}
			pose = new Pose(transform.position, transform.rotation);
			return true;
		}

		public Pose GetItemPose(HayTool tool, int ordinal)
		{
			if (!TryGetItemPose(tool, ordinal, out var pose))
			{
				return new Pose(base.transform.position + base.transform.up * 0.5f, base.transform.rotation);
			}
			return pose;
		}

		private static Transform ResolveSlot(Transform[] slots, int index)
		{
			if (slots == null || slots.Length == 0)
			{
				return null;
			}
			int num = ((index == int.MinValue) ? int.MaxValue : Mathf.Abs(index));
			return slots[num % slots.Length];
		}
	}
}
