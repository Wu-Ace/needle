using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack
{
	public static class RuntimeNetworkSpawner
	{
		private static readonly List<NetworkObject> Spawned = new List<NetworkObject>();

		private static bool tearingDown;

		private static readonly List<NetworkObject> HeldForSceneLoad = new List<NetworkObject>();

		private static bool holdingForSceneLoad;

		private static float holdStartedAt;

		private const float HoldLimitSeconds = 120f;

		public static int ActiveCount
		{
			get
			{
				PruneDestroyed();
				return Spawned.Count;
			}
		}

		internal static int HeldForSceneLoadCount => HeldForSceneLoad.Count;

		public static NetworkObject SpawnServer(GameObject prefab, Vector3 position, Quaternion rotation, Action<GameObject> configureBeforeSpawn = null)
		{
			return SpawnServer(NetworkManager.Singleton, prefab, position, rotation, configureBeforeSpawn);
		}

		public static NetworkObject SpawnServer(NetworkManager manager, GameObject prefab, Vector3 position, Quaternion rotation, Action<GameObject> configureBeforeSpawn = null)
		{
			if (tearingDown || prefab == null || manager == null || !manager.IsListening || !manager.IsServer)
			{
				return null;
			}
			if (prefab.TryGetComponent<Gameplay.PigNpcItem>(out _) && Gameplay.PigNpcItem.IsPopulationFull)
			{
				return null;
			}
			bool giftBees = RecoveryAirdropTrail.Dispatching && prefab.GetComponent<Gameplay.BeeSwarmControllerBase>() != null;
            if (giftBees && manager.LocalClient?.PlayerObject is NetworkObject host)
                position = host.transform.TransformPoint(Vector3.up * 1.1f);
            GameObject gameObject = UnityEngine.Object.Instantiate(prefab, position, rotation);
            if (giftBees) gameObject.GetComponent<Gameplay.BeeSwarmControllerBase>().MarkSentByChatServer();
			NetworkObject component = gameObject.GetComponent<NetworkObject>();
			if (component == null)
			{
				Debug.LogWarning("RuntimeNetworkSpawner: '" + prefab.name + "' has no NetworkObject.");
				UnityEngine.Object.Destroy(gameObject);
				return null;
			}
			configureBeforeSpawn?.Invoke(gameObject);
			if (holdingForSceneLoad && Time.realtimeSinceStartup - holdStartedAt > 120f)
			{
				ReleaseHeldForSceneLoad(manager);
			}
			bool num = holdingForSceneLoad;
			if (num)
			{
				component.SpawnWithObservers = false;
			}
			component.Spawn(destroyWithScene: true);
			if (num)
			{
				component.SpawnWithObservers = true;
				HeldForSceneLoad.Add(component);
			}
			Spawned.Add(component);
			return component;
		}

		internal static void HandleSceneEventServer(NetworkManager manager, SceneEvent sceneEvent)
		{
			if (manager == null || !manager.IsServer || sceneEvent == null)
			{
				return;
			}
			bool flag = sceneEvent.ClientId == 0;
			if (((sceneEvent.SceneEventType == SceneEventType.Load) & flag) && sceneEvent.LoadSceneMode == LoadSceneMode.Single)
			{
				holdingForSceneLoad = true;
				holdStartedAt = Time.realtimeSinceStartup;
			}
			else if (holdingForSceneLoad)
			{
				SceneEventType sceneEventType = sceneEvent.SceneEventType;
				if (sceneEventType == SceneEventType.LoadComplete || sceneEventType == SceneEventType.LoadEventCompleted || sceneEventType == SceneEventType.SynchronizeComplete)
				{
					ReleaseHeldForSceneLoad(manager);
				}
			}
		}

		internal static void ReleaseHeldForSceneLoad(NetworkManager manager)
		{
			holdingForSceneLoad = false;
			if (HeldForSceneLoad.Count == 0)
			{
				return;
			}
			List<NetworkObject> list = new List<NetworkObject>(HeldForSceneLoad.Count);
			foreach (NetworkObject item in HeldForSceneLoad)
			{
				if (item != null && item.IsSpawned)
				{
					list.Add(item);
				}
			}
			HeldForSceneLoad.Clear();
			if (manager == null || !manager.IsListening || !manager.IsServer || list.Count == 0)
			{
				return;
			}
			foreach (ulong connectedClientsId in manager.ConnectedClientsIds)
			{
				if (connectedClientsId == 0L)
				{
					continue;
				}
				foreach (NetworkObject item2 in list)
				{
					if (item2 != null && item2.IsSpawned && !item2.IsNetworkVisibleTo(connectedClientsId))
					{
						item2.NetworkShow(connectedClientsId);
					}
				}
			}
		}

		public static void DespawnServer(NetworkObject networkObject)
		{
			if (!(networkObject == null))
			{
				Spawned.Remove(networkObject);
				NetworkManager singleton = NetworkManager.Singleton;
				if (!(singleton == null) && singleton.IsListening && singleton.IsServer && networkObject.IsSpawned)
				{
					networkObject.Despawn();
				}
			}
		}

		public static void DespawnAllServer()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			bool flag = singleton != null && singleton.IsListening && singleton.IsServer;
			NetworkObject[] array = Spawned.ToArray();
			Spawned.Clear();
			tearingDown = true;
			try
			{
				for (int num = array.Length - 1; num >= 0; num--)
				{
					NetworkObject networkObject = array[num];
					if (!(networkObject == null) && flag && networkObject.IsSpawned)
					{
						networkObject.Despawn();
					}
				}
			}
			finally
			{
				tearingDown = false;
			}
		}

		private static void PruneDestroyed()
		{
			for (int num = Spawned.Count - 1; num >= 0; num--)
			{
				if (Spawned[num] == null)
				{
					Spawned.RemoveAt(num);
				}
			}
		}
	}
}
