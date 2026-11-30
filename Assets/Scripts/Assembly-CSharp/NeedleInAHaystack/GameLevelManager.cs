using System;
using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class GameLevelManager : MonoBehaviour
	{
		[SerializeField]
		[Range(1f, 6f)]
		private int partySize = 1;

		[SerializeField]
		private GrabbableBody[] grabbableBodies = Array.Empty<GrabbableBody>();

		[SerializeField]
		private HandheldItem[] handheldItems = Array.Empty<HandheldItem>();

		[SerializeField]
		private RepairSocket[] repairSockets = Array.Empty<RepairSocket>();

		[SerializeField]
		private bool discoverChildrenOnAwake = true;

		private readonly List<RepairSocket> runtimeRepairSockets = new List<RepairSocket>(1);

		public int PartySize => partySize;

		public bool IsComplete { get; private set; }

		public event Action<int> PartySizeChanged;

		public event Action LevelReset;

		public event Action LevelCompleted;

		private void Awake()
		{
			if (grabbableBodies == null)
			{
				grabbableBodies = Array.Empty<GrabbableBody>();
			}
			if (repairSockets == null)
			{
				repairSockets = Array.Empty<RepairSocket>();
			}
			if (handheldItems == null)
			{
				handheldItems = Array.Empty<HandheldItem>();
			}
			if (NeedleGameMode.IsGameplayScene(this))
			{
				grabbableBodies = Array.Empty<GrabbableBody>();
				handheldItems = Array.Empty<HandheldItem>();
				repairSockets = Array.Empty<RepairSocket>();
				runtimeRepairSockets.Clear();
				return;
			}
			ProceduralCampaignLevel proceduralCampaignLevel = ProceduralCampaignLevel.FindForScene(this);
			if (proceduralCampaignLevel != null && proceduralCampaignLevel.UsesAuthoredSceneLayout)
			{
				DiscoverAllSceneGameplayObjects();
			}
			else if (discoverChildrenOnAwake)
			{
				DiscoverChildrenIfUnassigned();
			}
			TowerFuseObjectiveDirector.EnsureInstalled(this, repairSockets);
			ApplyPartySizeToBodies();
		}

		private void OnEnable()
		{
			SubscribeToSockets();
		}

		private void OnDisable()
		{
			UnsubscribeFromSockets();
		}

		private void OnValidate()
		{
			partySize = Mathf.Clamp(partySize, 1, 6);
		}

		public void InitializeLevel(int connectedPlayerCount)
		{
			SetPartySize(connectedPlayerCount);
			ResetLevel();
		}

		public void SetPartySize(int connectedPlayerCount)
		{
			int num = Mathf.Clamp(connectedPlayerCount, 1, 6);
			bool num2 = num != partySize;
			partySize = num;
			ApplyPartySizeToBodies();
			if (num2)
			{
				PartySizeChanged?.Invoke(partySize);
			}
		}

		internal bool ReplacingRun { get; private set; }
        public void ResetLevel() => ResetLevelAfterCommit(false);

        internal void ResetLevelAfterCommit(bool replacedRun)
        {
			IsComplete = false;
			HaystackDirector.ActiveServerDirector?.PrepareForLevelResetServer(replacedRun);
			RuntimeNetworkSpawner.DespawnAllServer();
			for (int i = 0; i < repairSockets.Length; i++)
			{
				if (repairSockets[i] != null)
				{
					repairSockets[i].ResetSocket();
				}
			}
			for (int j = 0; j < runtimeRepairSockets.Count; j++)
			{
				if (runtimeRepairSockets[j] != null)
				{
					runtimeRepairSockets[j].ResetSocket();
				}
			}
			for (int k = 0; k < handheldItems.Length; k++)
			{
				if (handheldItems[k] != null)
				{
					handheldItems[k].ResetItemServer();
				}
			}
			for (int l = 0; l < grabbableBodies.Length; l++)
			{
				if (!(grabbableBodies[l] == null))
				{
					grabbableBodies[l].ApplyPartySize(partySize);
					grabbableBodies[l].ResetBody();
				}
			}
			ReplacingRun = replacedRun;
            try { LevelReset?.Invoke(); }
            finally { ReplacingRun = false; }
		}

		public bool EvaluateCompletion()
		{
			if (IsComplete)
			{
				return true;
			}
			int num = 0;
			for (int i = 0; i < repairSockets.Length; i++)
			{
				if (!(repairSockets[i] == null))
				{
					num++;
					if (!repairSockets[i].IsCompleted)
					{
						return false;
					}
				}
			}
			for (int j = 0; j < runtimeRepairSockets.Count; j++)
			{
				RepairSocket repairSocket = runtimeRepairSockets[j];
				if (!(repairSocket == null))
				{
					num++;
					if (!repairSocket.IsCompleted)
					{
						return false;
					}
				}
			}
			if (num == 0)
			{
				return false;
			}
			IsComplete = true;
			LevelCompleted?.Invoke();
			return true;
		}

		public bool TryCompleteExternalObjective()
		{
			if (IsComplete)
			{
				return false;
			}
			IsComplete = true;
			LevelCompleted?.Invoke();
			return true;
		}

		public void RegisterRuntimeRepairSocket(RepairSocket socket)
		{
			if (!(socket == null) && !runtimeRepairSockets.Contains(socket))
			{
				runtimeRepairSockets.Add(socket);
				if (base.isActiveAndEnabled)
				{
					socket.Accepted -= HandleRepairAccepted;
					socket.Accepted += HandleRepairAccepted;
				}
				if (!socket.IsCompleted)
				{
					IsComplete = false;
				}
			}
		}

		public void UnregisterRuntimeRepairSocket(RepairSocket socket)
		{
			if (!(socket == null) && runtimeRepairSockets.Remove(socket))
			{
				socket.Accepted -= HandleRepairAccepted;
			}
		}

		private void HandleRepairAccepted(RepairSocket socket, GrabbableBody body)
		{
			EvaluateCompletion();
		}

		private void ApplyPartySizeToBodies()
		{
			for (int i = 0; i < grabbableBodies.Length; i++)
			{
				if (grabbableBodies[i] != null)
				{
					grabbableBodies[i].ApplyPartySize(partySize);
				}
			}
		}

		private void DiscoverChildrenIfUnassigned()
		{
			if (grabbableBodies == null || grabbableBodies.Length == 0)
			{
				grabbableBodies = GetComponentsInChildren<GrabbableBody>(includeInactive: true);
			}
			if (repairSockets == null || repairSockets.Length == 0)
			{
				repairSockets = GetComponentsInChildren<RepairSocket>(includeInactive: true);
			}
			if (handheldItems == null || handheldItems.Length == 0)
			{
				handheldItems = FilterAvailableHandhelds(GetComponentsInChildren<HandheldItem>(includeInactive: true));
			}
		}

		private void DiscoverAllSceneGameplayObjects()
		{
			grabbableBodies = MergeSameScene(grabbableBodies);
			handheldItems = FilterAvailableHandhelds(MergeSameScene(handheldItems));
			repairSockets = MergeSameScene(repairSockets);
		}

		private static HandheldItem[] FilterAvailableHandhelds(HandheldItem[] candidates)
		{
			if (candidates == null || candidates.Length == 0)
			{
				return Array.Empty<HandheldItem>();
			}
			List<HandheldItem> list = new List<HandheldItem>(candidates.Length);
			foreach (HandheldItem handheldItem in candidates)
			{
				if (handheldItem != null && handheldItem.IsAvailableAsHandheld)
				{
					list.Add(handheldItem);
				}
			}
			return list.ToArray();
		}

		private T[] MergeSameScene<T>(T[] configured) where T : Component
		{
			List<T> list = new List<T>();
			HashSet<T> hashSet = new HashSet<T>();
			if (configured != null)
			{
				foreach (T val in configured)
				{
					if (val != null && hashSet.Add(val))
					{
						list.Add(val);
					}
				}
			}
			T[] array = UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			foreach (T val2 in array)
			{
				if (!(val2 == null) && !(val2.gameObject.scene.handle != base.gameObject.scene.handle) && hashSet.Add(val2))
				{
					list.Add(val2);
				}
			}
			return list.ToArray();
		}

		private void SubscribeToSockets()
		{
			for (int i = 0; i < repairSockets.Length; i++)
			{
				if (repairSockets[i] != null)
				{
					repairSockets[i].Accepted -= HandleRepairAccepted;
					repairSockets[i].Accepted += HandleRepairAccepted;
				}
			}
			for (int j = 0; j < runtimeRepairSockets.Count; j++)
			{
				RepairSocket repairSocket = runtimeRepairSockets[j];
				if (!(repairSocket == null))
				{
					repairSocket.Accepted -= HandleRepairAccepted;
					repairSocket.Accepted += HandleRepairAccepted;
				}
			}
		}

		private void UnsubscribeFromSockets()
		{
			for (int i = 0; i < repairSockets.Length; i++)
			{
				if (repairSockets[i] != null)
				{
					repairSockets[i].Accepted -= HandleRepairAccepted;
				}
			}
			for (int j = 0; j < runtimeRepairSockets.Count; j++)
			{
				if (runtimeRepairSockets[j] != null)
				{
					runtimeRepairSockets[j].Accepted -= HandleRepairAccepted;
				}
			}
		}
	}
}
