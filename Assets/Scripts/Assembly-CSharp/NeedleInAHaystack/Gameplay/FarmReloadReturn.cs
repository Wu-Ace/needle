using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack.Gameplay
{
	internal static class FarmReloadReturn
	{
		internal sealed class Entry
		{
			public Vector3 Position;

			public float Yaw;

			public int Held;

			public int Attempts;

			public Vector3 LastSeen;

			public float LastSeenAt;

			public bool Returned;
		}

		private static readonly Dictionary<ulong, Entry> Entries = new Dictionary<ulong, Entry>();

		private static float expiresAt;

		private static int sourceScene;

		internal const int MaximumAttempts = 40;

		internal const int HeldChecks = 4;

		internal const float PlacedSpeed = 25f;

		internal const float PlacedDistance = 4f;

		internal static bool Pending
		{
			get
			{
				if (Entries.Count > 0)
				{
					return Time.unscaledTime < expiresAt;
				}
				return false;
			}
		}

		internal static bool WasPlaced(Vector3 from, Vector3 to, float seconds)
		{
			if ((to - from).magnitude > 4f)
			{
				return (to - from).magnitude / Mathf.Max(0.05f, seconds) > 25f;
			}
			return false;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			Entries.Clear();
			expiresAt = 0f;
			sourceScene = 0;
		}

		internal static bool IsSourceScene(Scene scene)
		{
			return scene.handle == sourceScene;
		}

		internal static void Cancel() => ResetStatics();

		internal static void Remember(NetworkManager manager, Scene farm)
		{
			Entries.Clear();
			sourceScene = farm.handle;
			if (manager == null)
			{
				return;
			}
			foreach (NetworkClient connectedClients in manager.ConnectedClientsList)
			{
				PhysicsPlayerController physicsPlayerController = ((connectedClients.PlayerObject != null) ? connectedClients.PlayerObject.GetComponent<PhysicsPlayerController>() : null);
				if (!(physicsPlayerController == null) && !physicsPlayerController.IsCollapsed && !physicsPlayerController.IsDeveloperSpectator)
				{
					Entries[connectedClients.ClientId] = new Entry
					{
						Position = physicsPlayerController.transform.position,
						Yaw = physicsPlayerController.transform.eulerAngles.y
					};
				}
			}
			expiresAt = Time.unscaledTime + 600f;
		}

		internal static bool TryGet(ulong client, out Entry entry)
		{
			return Entries.TryGetValue(client, out entry);
		}

		internal static void Done(ulong client)
		{
			Entries.Remove(client);
		}
	}
}
