using System;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject), typeof(NetworkLevelTimer), typeof(NetworkLevelCoordinator))]
	public sealed class CampaignLevelRuntime : NetworkBehaviour
	{
		[SerializeField]
		private CampaignDefinition campaign;

		[SerializeField]
		[Min(0f)]
		private int levelIndex;

		[SerializeField]
		private bool deriveLevelIndexFromScene = true;

		[SerializeField]
		private NetworkLevelTimer levelTimer;

		[SerializeField]
		private NetworkLevelCoordinator levelCoordinator;

		[SerializeField]
		private CampaignProgressService progressService;

		[SerializeField]
		private CampaignSessionDirector sessionDirector;

		private uint completionPublicationSequence;

		private uint lastProcessedPublicationSequence;

		private int runtimeLevelIndex;

		public CampaignDefinition Campaign => campaign;

		public int LevelIndex => runtimeLevelIndex;

		public CampaignLevelResult LatestLocalResult { get; private set; }

		public bool HasLocalResult { get; private set; }

		public string LastTransitionError { get; private set; } = string.Empty;

		public bool CanHostReset
		{
			get
			{
				if (base.IsSpawned && base.IsHost && levelCoordinator != null)
				{
					return levelCoordinator.CanLocalPlayerReset;
				}
				return false;
			}
		}

		public bool CanHostContinue
		{
			get
			{
				if (base.IsSpawned && base.IsHost && HasLocalResult && levelTimer != null && levelTimer.IsCompleted && CampaignVanHub.Active == null && campaign != null)
				{
					return runtimeLevelIndex + 1 < campaign.LevelCount;
				}
				return false;
			}
		}

		public event Action<CampaignLevelResult> LocalResultReady;

		public event Action LocalResultCleared;

		public event Action<int, string> TransitionStarted;

		public event Action<string> TransitionFailed;

		private void Reset()
		{
			levelTimer = GetComponent<NetworkLevelTimer>();
			levelCoordinator = GetComponent<NetworkLevelCoordinator>();
		}

		private void Awake()
		{
			ResolveReferences();
			ResolveRuntimeLevelIndex();
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			ResolveReferences();
			ResolveRuntimeLevelIndex();
			if (base.IsServer && levelTimer != null)
			{
				levelTimer.ServerRunCompleted += HandleServerRunCompleted;
			}
			if (levelTimer != null)
			{
				levelTimer.Changed += HandleTimerChanged;
			}
		}

		public override void OnNetworkDespawn()
		{
			if (base.IsServer && levelTimer != null)
			{
				levelTimer.ServerRunCompleted -= HandleServerRunCompleted;
			}
			if (levelTimer != null)
			{
				levelTimer.Changed -= HandleTimerChanged;
			}
			base.OnNetworkDespawn();
		}

		public bool TryResetWholeLevelAsHost()
		{
			if (!CanHostReset)
			{
				return SetTransitionFailure("Only the active host can reset the whole level.");
			}
			levelCoordinator.ResetLevelFromUi();
			HasLocalResult = false;
			LastTransitionError = string.Empty;
			return true;
		}

		public bool TryPersistAuthoritativeCompletionServer()
		{
			if (!base.IsServer || levelTimer == null || !levelTimer.IsCompleted || !double.IsFinite(levelTimer.CompletionSeconds) || levelTimer.CompletionSeconds < 0.0)
			{
				return false;
			}
			ResolveProgressService();
			if (progressService == null)
			{
				return false;
			}
			if (progressService.IsLevelCompleted(runtimeLevelIndex))
			{
				return true;
			}
			CaptureRoundPropValue(out var preservedPropValue, out var maximumPropValue);
			if (!progressService.TryRecordCompletionWithValue(runtimeLevelIndex, levelTimer.CompletionSeconds, preservedPropValue, maximumPropValue, out var result))
			{
				return false;
			}
			LatestLocalResult = result;
			bool num = !HasLocalResult;
			HasLocalResult = true;
			if (num)
			{
				LocalResultReady?.Invoke(result);
			}
			return true;
		}

		public bool TryLoadNextLevelAsHost()
		{
			if (CampaignVanHub.Active != null)
			{
				return SetTransitionFailure("Use the van computer and board the whole crew to travel.");
			}
			if (!base.IsSpawned || !base.IsHost)
			{
				return SetTransitionFailure("Only the active host can change campaign levels.");
			}
			if (levelTimer == null || !levelTimer.IsCompleted)
			{
				return SetTransitionFailure("Finish the current repair before continuing.");
			}
			int num = runtimeLevelIndex + 1;
			if (campaign == null || num >= campaign.LevelCount)
			{
				return SetTransitionFailure("The campaign is complete.");
			}
			if (!HasLocalResult)
			{
				return SetTransitionFailure("The completion result has not been recorded locally yet.");
			}
			ResolveSessionDirector();
			if (sessionDirector != null)
			{
				if (!sessionDirector.TryLoadCompletedNextLevel(runtimeLevelIndex))
				{
					return SetTransitionFailure(sessionDirector.LastTransitionError);
				}
				return true;
			}
			return TryLoadLevelInternal(num, completionAuthorizesNext: true);
		}

		public bool TryReturnToLobbyAsHost()
		{
			if (!base.IsSpawned || !base.IsHost)
			{
				return SetTransitionFailure("Only the active host can return the session to the lobby.");
			}
			ResolveSessionDirector();
			if (sessionDirector == null)
			{
				return SetTransitionFailure("No persistent campaign session director is available.");
			}
			if (!sessionDirector.TryReturnToLobby())
			{
				return SetTransitionFailure(sessionDirector.LastTransitionError);
			}
			return true;
		}

		public bool TryLoadUnlockedLevelAsHost(int targetLevelIndex)
		{
			if (!base.IsSpawned || !base.IsHost)
			{
				return SetTransitionFailure("Only the active host can change campaign levels.");
			}
			bool flag = levelTimer != null && levelTimer.IsCompleted && targetLevelIndex == runtimeLevelIndex + 1;
			ResolveProgressService();
			if ((!(progressService != null) || !progressService.IsLevelUnlocked(targetLevelIndex)) && !flag)
			{
				return SetTransitionFailure("That campaign level is still locked for the host.");
			}
			return TryLoadLevelInternal(targetLevelIndex, flag);
		}

		private void HandleServerRunCompleted(double completionSeconds)
		{
			if (base.IsServer && !double.IsNaN(completionSeconds) && !double.IsInfinity(completionSeconds) && !(completionSeconds < 0.0))
			{
				completionPublicationSequence++;
				CaptureRoundPropValue(out var preservedPropValue, out var maximumPropValue);
				PublishCompletionResultRpc(runtimeLevelIndex, completionSeconds, preservedPropValue, maximumPropValue, completionPublicationSequence);
			}
		}

		private void HandleTimerChanged()
		{
			if (!(levelTimer == null) && levelTimer.Phase == LevelTimerPhase.Running && HasLocalResult)
			{
				HasLocalResult = false;
				LocalResultCleared?.Invoke();
			}
		}

		[Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
		private void PublishCompletionResultRpc(int completedLevelIndex, double completionSeconds, int preservedPropValue, int maximumPropValue, uint sequence)
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				RpcAttribute.RpcAttributeParams attributeParams = new RpcAttribute.RpcAttributeParams
				{
					InvokePermission = RpcInvokePermission.Server
				};
				RpcParams rpcParams = default;
				FastBufferWriter bufferWriter = __beginSendRpc(3016623119u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
				BytePacker.WriteValueBitPacked(bufferWriter, completedLevelIndex);
				bufferWriter.WriteValueSafe(in completionSeconds, default(FastBufferWriter.ForPrimitives));
				BytePacker.WriteValueBitPacked(bufferWriter, preservedPropValue);
				BytePacker.WriteValueBitPacked(bufferWriter, maximumPropValue);
				BytePacker.WriteValueBitPacked(bufferWriter, sequence);
				__endSendRpc(ref bufferWriter, 3016623119u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			if (sequence != 0 && IsNewerSequence(sequence, lastProcessedPublicationSequence) && !double.IsNaN(completionSeconds) && !double.IsInfinity(completionSeconds) && !(completionSeconds < 0.0))
			{
				lastProcessedPublicationSequence = sequence;
				ResolveProgressService();
				maximumPropValue = Mathf.Max(0, maximumPropValue);
				preservedPropValue = Mathf.Clamp(preservedPropValue, 0, maximumPropValue);
				if (progressService != null && progressService.TryRecordCompletionWithValue(completedLevelIndex, completionSeconds, preservedPropValue, maximumPropValue, out var result))
				{
					LatestLocalResult = result;
				}
				else
				{
					string levelId = ((campaign != null && campaign.TryGetLevel(completedLevelIndex, out var level)) ? level.LevelId : $"level-{completedLevelIndex + 1:00}");
					LatestLocalResult = new CampaignLevelResult(completedLevelIndex, levelId, completionSeconds, 0.0, completionSeconds, 1, firstCompletion: true, newBest: false, unlockedNextLevel: false, completedLevelIndex, preservedPropValue, maximumPropValue);
				}
				HasLocalResult = true;
				LocalResultReady?.Invoke(LatestLocalResult);
			}
		}

		private static void CaptureRoundPropValue(out int preservedPropValue, out int maximumPropValue)
		{
			CampaignVanHub active = CampaignVanHub.Active;
			preservedPropValue = ((active != null) ? active.RemainingRoundPropValue : 0);
			maximumPropValue = ((active != null) ? active.MaximumRoundPropValue : 0);
			preservedPropValue = Mathf.Clamp(preservedPropValue, 0, maximumPropValue);
		}

		private bool TryLoadLevelInternal(int targetLevelIndex, bool completionAuthorizesNext)
		{
			if (campaign == null || !campaign.TryGetLevel(targetLevelIndex, out var level))
			{
				return SetTransitionFailure("Campaign level metadata is missing.");
			}
			if (string.IsNullOrWhiteSpace(level.SceneName))
			{
				return SetTransitionFailure("Campaign level '" + level.LevelId + "' has no scene name.");
			}
			if (base.NetworkManager == null || base.NetworkManager.SceneManager == null || !base.NetworkManager.NetworkConfig.EnableSceneManagement)
			{
				return SetTransitionFailure("NGO scene management is not available.");
			}
			if (!completionAuthorizesNext)
			{
				ResolveProgressService();
				if (progressService == null || !progressService.IsLevelUnlocked(targetLevelIndex))
				{
					return SetTransitionFailure("That campaign level is locked for the host.");
				}
			}
			SceneEventProgressStatus sceneEventProgressStatus = base.NetworkManager.SceneManager.LoadScene(level.SceneName, LoadSceneMode.Single);
			if (sceneEventProgressStatus != SceneEventProgressStatus.Started)
			{
				return SetTransitionFailure($"Could not load '{level.SceneName}': {sceneEventProgressStatus}.");
			}
			LastTransitionError = string.Empty;
			TransitionStarted?.Invoke(targetLevelIndex, level.SceneName);
			return true;
		}

		private bool SetTransitionFailure(string message)
		{
			LastTransitionError = message;
			TransitionFailed?.Invoke(message);
			return false;
		}

		private void ResolveReferences()
		{
			if (levelTimer == null)
			{
				levelTimer = GetComponent<NetworkLevelTimer>();
			}
			if (levelCoordinator == null)
			{
				levelCoordinator = GetComponent<NetworkLevelCoordinator>();
			}
			ResolveProgressService();
			ResolveSessionDirector();
		}

		private void ResolveProgressService()
		{
			if (progressService == null)
			{
				progressService = CampaignProgressService.Instance;
			}
		}

		private void ResolveSessionDirector()
		{
			if (sessionDirector == null)
			{
				sessionDirector = CampaignSessionDirector.Instance;
			}
		}

		private void ResolveRuntimeLevelIndex()
		{
			runtimeLevelIndex = Mathf.Max(0, levelIndex);
			if (deriveLevelIndexFromScene && !(campaign == null))
			{
				int num = campaign.FindLevelIndexBySceneName(SceneManager.GetActiveScene().name);
				if (num >= 0)
				{
					runtimeLevelIndex = num;
				}
			}
		}

		private static bool IsNewerSequence(uint incoming, uint previous)
		{
			return (int)(incoming - previous) > 0;
		}

		protected override void __initializeVariables()
		{
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(3016623119u, __rpc_handler_3016623119, "PublishCompletionResultRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_3016623119(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				ByteUnpacker.ReadValueBitPacked(reader, out int value);
				reader.ReadValueSafe(out double value2, default(FastBufferWriter.ForPrimitives));
				ByteUnpacker.ReadValueBitPacked(reader, out int value3);
				ByteUnpacker.ReadValueBitPacked(reader, out int value4);
				ByteUnpacker.ReadValueBitPacked(reader, out uint value5);
				((CampaignLevelRuntime)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((CampaignLevelRuntime)target).PublishCompletionResultRpc(value, value2, value3, value4, value5);
				((CampaignLevelRuntime)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "CampaignLevelRuntime";
		}
	}
}
