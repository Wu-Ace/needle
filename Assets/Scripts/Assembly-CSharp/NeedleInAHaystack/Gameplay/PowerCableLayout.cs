using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class PowerCableLayout
	{
		private struct Placed
		{
			public HayInventoryWorldItem Item;

			public FactoryPowerPolicy.Node Node;
		}

		private sealed class ByGroupThenId : IComparer<Placed>
		{
			internal static readonly ByGroupThenId Instance = new ByGroupThenId();

			public int Compare(Placed a, Placed b)
			{
				if (a.Node.Group == b.Node.Group)
				{
					return a.Node.Id.CompareTo(b.Node.Id);
				}
				return a.Node.Group.CompareTo(b.Node.Group);
			}
		}

		private static readonly FactoryPowerPolicy.Layout layout = new FactoryPowerPolicy.Layout();

		private static readonly List<Placed> placed = new List<Placed>();

		private static readonly List<FactoryPowerPolicy.Node> nodes = new List<FactoryPowerPolicy.Node>();

		private static readonly List<int> order = new List<int>();

		private static readonly List<HayInventoryWorldItem> items = new List<HayInventoryWorldItem>();

		private static readonly Dictionary<HayInventoryWorldItem, int> indices = new Dictionary<HayInventoryWorldItem, int>();

		private static float nextRead = float.NegativeInfinity;

		private static int signature;

		private static int readFrame = -1;

		internal static int Revision { get; private set; }

		internal static FactoryPowerPolicy.Layout Current
		{
			get
			{
				Refresh();
				return layout;
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			placed.Clear();
			nodes.Clear();
			order.Clear();
			items.Clear();
			indices.Clear();
			layout.Build(nodes);
			nextRead = float.NegativeInfinity;
			signature = 0;
			readFrame = -1;
			Revision = 0;
		}

		internal static HayInventoryWorldItem Item(int index)
		{
			if (index < 0 || index >= items.Count)
			{
				return null;
			}
			return items[index];
		}

		internal static int IndexOf(HayInventoryWorldItem item)
		{
			if (!(item != null) || !indices.TryGetValue(item, out var value))
			{
				return -1;
			}
			return value;
		}

		internal static void Invalidate()
		{
			if (readFrame != Time.frameCount)
			{
				nextRead = float.NegativeInfinity;
			}
		}

		private static void Refresh()
		{
			if (Time.unscaledTime < nextRead)
			{
				return;
			}
			readFrame = Time.frameCount;
			nextRead = Time.unscaledTime + 0.25f;
			placed.Clear();
			IReadOnlyList<HayInventoryWorldItem> activeInstances = HayInventoryWorldItem.ActiveInstances;
			for (int i = 0; i < activeInstances.Count; i++)
			{
				HayInventoryWorldItem hayInventoryWorldItem = activeInstances[i];
				if (!(hayInventoryWorldItem == null) && hayInventoryWorldItem.IsSpawned && hayInventoryWorldItem.ToolActive && !hayInventoryWorldItem.IsHeld && FactoryPowerPolicy.IsNode(hayInventoryWorldItem.Tool))
				{
					placed.Add(new Placed
					{
						Item = hayInventoryWorldItem,
						Node = new FactoryPowerPolicy.Node(hayInventoryWorldItem.DropId, hayInventoryWorldItem.transform.position, hayInventoryWorldItem.Tool == HayTool.Generator, FactoryPowerPolicy.LinkModeOf(hayInventoryWorldItem.Tool, hayInventoryWorldItem.MachineState), hayInventoryWorldItem.gameObject.scene.handle)
					});
				}
			}
			placed.Sort(ByGroupThenId.Instance);
			int num = 17;
			for (int j = 0; j < placed.Count; j++)
			{
				FactoryPowerPolicy.Node node = placed[j].Node;
				num = num * 31 + (int)node.Id;
				num = num * 31 + node.Position.GetHashCode();
				num = num * 31 + (int)node.Mode;
				num = num * 31 + node.Group;
			}
			num = num * 31 + placed.Count;
			if (num != signature || Revision == 0)
			{
				signature = num;
				Revision++;
				nodes.Clear();
				for (int k = 0; k < placed.Count; k++)
				{
					nodes.Add(placed[k].Node);
				}
				layout.Build(nodes);
				order.Clear();
				for (int l = 0; l < layout.Count; l++)
				{
					order.Add(layout.Source(l));
				}
			}
			items.Clear();
			indices.Clear();
			for (int m = 0; m < order.Count; m++)
			{
				HayInventoryWorldItem hayInventoryWorldItem2 = ((order[m] < placed.Count) ? placed[order[m]].Item : null);
				items.Add(hayInventoryWorldItem2);
				if (hayInventoryWorldItem2 != null)
				{
					indices[hayInventoryWorldItem2] = m;
				}
			}
		}
	}
}
