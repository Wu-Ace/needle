using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class AutomationSwitchPolicy
	{
		internal const float Radius = 8f;

		private static readonly List<HayInventoryWorldItem> FrameSwitches = new List<HayInventoryWorldItem>();

		private static int frameSwitchesFrame = -1;

		private static IReadOnlyList<HayInventoryWorldItem> frameSwitchesSource;

		internal static bool IsOn(HayInventoryWorldItem item)
		{
			if (item != null)
			{
				return item.MachineState == 0;
			}
			return false;
		}

		internal static bool Allows(HayInventoryWorldItem machine, IReadOnlyList<HayInventoryWorldItem> items)
		{
			if (machine == null || machine.Tool == HayTool.AutomationSwitch || items == null)
			{
				return true;
			}
			IReadOnlyList<HayInventoryWorldItem> readOnlyList = items;
			if (Application.isPlaying)
			{
				int frameCount = Time.frameCount;
				if (frameCount != frameSwitchesFrame || items != frameSwitchesSource)
				{
					frameSwitchesFrame = frameCount;
					frameSwitchesSource = items;
					FrameSwitches.Clear();
					for (int i = 0; i < items.Count; i++)
					{
						if (items[i] != null && items[i].Tool == HayTool.AutomationSwitch)
						{
							FrameSwitches.Add(items[i]);
						}
					}
				}
				readOnlyList = FrameSwitches;
			}
			float num = 64f;
			for (int j = 0; j < readOnlyList.Count; j++)
			{
				HayInventoryWorldItem hayInventoryWorldItem = readOnlyList[j];
				if (!(hayInventoryWorldItem == null) && hayInventoryWorldItem.IsSpawned && hayInventoryWorldItem.ToolActive && !hayInventoryWorldItem.IsHeld && hayInventoryWorldItem.Tool == HayTool.AutomationSwitch && !(hayInventoryWorldItem.gameObject.scene != machine.gameObject.scene) && !((hayInventoryWorldItem.transform.position - machine.transform.position).sqrMagnitude > num) && !IsOn(hayInventoryWorldItem))
				{
					return false;
				}
			}
			return true;
		}
	}
}
