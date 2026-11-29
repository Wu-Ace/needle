using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Unity.Netcode.Components;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class NetworkTransformMute
	{
		[Flags]
		internal enum Owner : byte
		{
			None = 0,
			BeltRide = 1,
			CargoStream = 2
		}

		private struct Record
		{
			public float Position;

			public float Rotation;

			public Owner Owners;
		}

		private sealed class ByReference : IEqualityComparer<NetworkTransform>
		{
			public bool Equals(NetworkTransform a, NetworkTransform b)
			{
				return (object)a == b;
			}

			public int GetHashCode(NetworkTransform value)
			{
				return RuntimeHelpers.GetHashCode(value);
			}
		}

		internal const float MutedThreshold = 10000f;

		private static readonly Dictionary<NetworkTransform, Record> Records = new Dictionary<NetworkTransform, Record>(new ByReference());

		private static readonly List<NetworkTransform> Scratch = new List<NetworkTransform>();

		private static int pruneAt = 1024;

		internal static int StaleTokensReleased;

		internal static int Count => Records.Count;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			Records.Clear();
			pruneAt = 1024;
			StaleTokensReleased = 0;
		}

		internal static bool IsMutedValue(float threshold)
		{
			return threshold >= 5000f;
		}

		internal static bool Acquire(NetworkTransform networkTransform, Owner owner, bool exclusive = false)
		{
			if (networkTransform == null || owner == Owner.None)
			{
				return false;
			}
			if (Records.TryGetValue(networkTransform, out var value))
			{
				if (exclusive && ((uint)value.Owners & (uint)(byte)(~(int)owner)) != 0)
				{
					return false;
				}
				value.Owners |= owner;
				Records[networkTransform] = value;
				networkTransform.PositionThreshold = 10000f;
				networkTransform.RotAngleThreshold = 10000f;
				return true;
			}
			float positionThreshold = networkTransform.PositionThreshold;
			float rotAngleThreshold = networkTransform.RotAngleThreshold;
			if (IsMutedValue(positionThreshold) || IsMutedValue(rotAngleThreshold))
			{
				return false;
			}
			if (Records.Count >= pruneAt)
			{
				Prune();
				pruneAt = Mathf.Max(1024, Records.Count * 2);
			}
			Records[networkTransform] = new Record
			{
				Position = positionThreshold,
				Rotation = rotAngleThreshold,
				Owners = owner
			};
			networkTransform.PositionThreshold = 10000f;
			networkTransform.RotAngleThreshold = 10000f;
			return true;
		}

		internal static bool Release(NetworkTransform networkTransform, Owner owner)
		{
			if ((object)networkTransform == null || !Records.TryGetValue(networkTransform, out var record))
			{
				return false;
			}
			record.Owners &= (Owner)(byte)(~(int)owner);
			if (record.Owners != Owner.None)
			{
				Records[networkTransform] = record;
				return false;
			}
			Records.Remove(networkTransform);
			Restore(networkTransform, in record);
			return true;
		}

		internal static void ReleaseAll(NetworkTransform networkTransform)
		{
			if ((object)networkTransform != null && Records.TryGetValue(networkTransform, out var value))
			{
				Records.Remove(networkTransform);
				Restore(networkTransform, in value);
			}
		}

		internal static bool IsHeldBy(NetworkTransform networkTransform, Owner owner)
		{
			if ((object)networkTransform != null && Records.TryGetValue(networkTransform, out var value))
			{
				return (value.Owners & owner) != 0;
			}
			return false;
		}

		internal static Owner OwnersOf(NetworkTransform networkTransform)
		{
			if ((object)networkTransform == null || !Records.TryGetValue(networkTransform, out var value))
			{
				return Owner.None;
			}
			return value.Owners;
		}

		private static void Restore(NetworkTransform networkTransform, in Record record)
		{
			if (!(networkTransform == null))
			{
				networkTransform.PositionThreshold = record.Position;
				networkTransform.RotAngleThreshold = record.Rotation;
			}
		}

		private static void Prune()
		{
			Scratch.Clear();
			foreach (KeyValuePair<NetworkTransform, Record> record in Records)
			{
				if (record.Key == null)
				{
					Scratch.Add(record.Key);
				}
			}
			for (int i = 0; i < Scratch.Count; i++)
			{
				Records.Remove(Scratch[i]);
			}
			Scratch.Clear();
		}
	}
}
