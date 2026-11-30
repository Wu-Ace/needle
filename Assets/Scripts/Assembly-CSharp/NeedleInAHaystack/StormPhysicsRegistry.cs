using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class StormPhysicsRegistry
	{
		private static readonly Dictionary<Rigidbody, int> RefCounts = new Dictionary<Rigidbody, int>(256);

		private static readonly Dictionary<Rigidbody, StormPhysicsBody> Metadata = new Dictionary<Rigidbody, StormPhysicsBody>(256);

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			RefCounts.Clear();
			Metadata.Clear();
		}

		internal static void Register(Rigidbody body)
		{
			if (!(body == null))
			{
				RefCounts.TryGetValue(body, out var value);
				RefCounts[body] = value + 1;
				Metadata[body] = new StormPhysicsBody(body);
			}
		}

		internal static void Unregister(Rigidbody body)
		{
			if (!(body == null) && RefCounts.TryGetValue(body, out var value))
			{
				if (value <= 1)
				{
					RefCounts.Remove(body);
					Metadata.Remove(body);
				}
				else
				{
					RefCounts[body] = value - 1;
				}
			}
		}

		internal static void CopyActiveBodies(List<Rigidbody> destination)
		{
			destination.Clear();
			foreach (Rigidbody key in RefCounts.Keys)
			{
				if (key != null && key.gameObject.activeInHierarchy)
				{
					destination.Add(key);
				}
			}
		}

		internal static void CopyActiveBodyMetadata(List<StormPhysicsBody> destination)
		{
			destination.Clear();
			foreach (Rigidbody key in RefCounts.Keys)
			{
				if (key != null && key.gameObject.activeInHierarchy)
				{
					destination.Add(Metadata[key]);
				}
			}
		}
	}
}
