using System;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class StackLoadCoordinator
	{
		private readonly struct ActiveBody
		{
			public readonly StackLoadTransfer Transfer;

			public readonly float Height;

			public readonly int InstanceId;

			public ActiveBody(StackLoadTransfer transfer)
			{
				Transfer = transfer;
				Height = transfer.VerticalSortPosition;
				InstanceId = transfer.GetInstanceID();
			}
		}

		private static readonly ProfilerMarker StackLoadSolveMarker = new ProfilerMarker("Needle.Physics.StackLoadSolve");

		private static readonly List<StackLoadTransfer> Registered = new List<StackLoadTransfer>(32);

		private static readonly List<ActiveBody> Active = new List<ActiveBody>(32);

		private static readonly Dictionary<StackLoadTransfer, float> IncomingLoads = new Dictionary<StackLoadTransfer, float>(32);

		private static double lastResolvedFixedTime = double.NegativeInfinity;

		private static readonly Comparison<ActiveBody> HighestFirst = CompareHighestFirst;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			Registered.Clear();
			Active.Clear();
			IncomingLoads.Clear();
			lastResolvedFixedTime = double.NegativeInfinity;
		}

		public static void Register(StackLoadTransfer transfer)
		{
			if (transfer != null && !Registered.Contains(transfer))
			{
				Registered.Add(transfer);
			}
		}

		public static void Unregister(StackLoadTransfer transfer)
		{
			Registered.Remove(transfer);
			for (int num = Active.Count - 1; num >= 0; num--)
			{
				if (Active[num].Transfer == transfer)
				{
					Active.RemoveAt(num);
				}
			}
			IncomingLoads.Remove(transfer);
		}

		public static void CopyRegistered(List<StackLoadTransfer> destination)
		{
			if (destination == null)
			{
				return;
			}
			destination.Clear();
			for (int i = 0; i < Registered.Count; i++)
			{
				StackLoadTransfer stackLoadTransfer = Registered[i];
				if (stackLoadTransfer != null && stackLoadTransfer.isActiveAndEnabled)
				{
					destination.Add(stackLoadTransfer);
				}
			}
		}

		public static void ResolveOncePerFixedStep()
		{
			double fixedTimeAsDouble = Time.fixedTimeAsDouble;
			if (Math.Abs(fixedTimeAsDouble - lastResolvedFixedTime) < 1E-07)
			{
				return;
			}
			lastResolvedFixedTime = fixedTimeAsDouble;
			using (StackLoadSolveMarker.Auto())
			{
				ResolveActiveStacks();
			}
		}

		private static void ResolveActiveStacks()
		{
			Active.Clear();
			IncomingLoads.Clear();
			for (int num = Registered.Count - 1; num >= 0; num--)
			{
				StackLoadTransfer stackLoadTransfer = Registered[num];
				if (stackLoadTransfer == null)
				{
					Registered.RemoveAt(num);
				}
				else if (stackLoadTransfer.CanSimulate)
				{
					Active.Add(new ActiveBody(stackLoadTransfer));
					IncomingLoads[stackLoadTransfer] = 0f;
				}
				else
				{
					stackLoadTransfer.ApplyResolvedSupportedMass(0f);
				}
			}
			Active.Sort(HighestFirst);
			for (int i = 0; i < Active.Count; i++)
			{
				StackLoadTransfer transfer = Active[i].Transfer;
				if (transfer.Grabbable.HasAnyReservation)
				{
					continue;
				}
				float num2 = transfer.BaseMass + IncomingLoads[transfer];
				Dictionary<StackLoadTransfer, int> dictionary = transfer.CollectDirectSupports();
				if (dictionary.Count == 0)
				{
					continue;
				}
				int num3 = 0;
				foreach (KeyValuePair<StackLoadTransfer, int> item in dictionary)
				{
					if (IncomingLoads.ContainsKey(item.Key))
					{
						num3 += item.Value;
					}
				}
				if (num3 <= 0)
				{
					continue;
				}
				foreach (KeyValuePair<StackLoadTransfer, int> item2 in dictionary)
				{
					if (IncomingLoads.TryGetValue(item2.Key, out var value))
					{
						float num4 = (float)item2.Value / (float)num3;
						IncomingLoads[item2.Key] = value + num2 * num4;
					}
				}
			}
			for (int j = 0; j < Active.Count; j++)
			{
				StackLoadTransfer transfer2 = Active[j].Transfer;
				transfer2.ApplyResolvedSupportedMass(IncomingLoads[transfer2]);
			}
		}

		private static int CompareHighestFirst(ActiveBody left, ActiveBody right)
		{
			int num = right.Height.CompareTo(left.Height);
			if (num == 0)
			{
				return left.InstanceId.CompareTo(right.InstanceId);
			}
			return num;
		}
	}
}
