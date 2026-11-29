using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	public static class RoyaleNetworkDiet
	{
		public delegate bool ListenerPositionResolver(ulong clientId, out Vector3 position);

		public const string LoadTestArgument = "-ctr-royale-loadtest";

		internal const float VoiceRelayMargin = 6f;

		internal const float HandPoseRelayRadius = 40f;

		internal static bool PoseRelayEnabled = true;

		public static ListenerPositionResolver ListenerPosition;

		public static bool Active
		{
			get
			{
				if (!RoyaleSession.IsServerSession)
				{
					return RoyaleSession.IsActive;
				}
				return true;
			}
		}

		internal static bool TryGetListenerPosition(NetworkManager manager, ulong clientId, out Vector3 position)
		{
			position = default;
			if (ListenerPosition != null)
			{
				try
				{
					if (ListenerPosition(clientId, out position))
					{
						return true;
					}
				}
				catch (Exception exception)
				{
					Debug.LogException(exception);
				}
			}
			if (manager == null || !manager.ConnectedClients.TryGetValue(clientId, out var value) || value?.PlayerObject == null || !value.PlayerObject.IsSpawned)
			{
				return false;
			}
			position = value.PlayerObject.transform.position;
			return true;
		}

		internal static void CollectClientsInRange(NetworkManager manager, ulong excludedClientId, Vector3 origin, float radius, List<ulong> targets)
		{
			if (targets == null)
			{
				throw new ArgumentNullException("targets");
			}
			targets.Clear();
			if (manager == null)
			{
				return;
			}
			IReadOnlyList<ulong> connectedClientsIds = manager.ConnectedClientsIds;
			float radiusSquared = radius * radius;
			for (int i = 0; i < connectedClientsIds.Count; i++)
			{
				ulong num = connectedClientsIds[i];
				if (num != excludedClientId && (num != 0L || manager.IsHost) && (!TryGetListenerPosition(manager, num, out var position) || !IsBeyond(origin, position, radiusSquared)))
				{
					targets.Add(num);
				}
			}
		}

		internal static bool IsBeyond(Vector3 origin, Vector3 listener, float radiusSquared)
		{
			return (listener - origin).sqrMagnitude > radiusSquared;
		}
	}
}
