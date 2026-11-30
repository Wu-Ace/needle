using System;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack.FinalArena
{
	public static class PostCreditsFinalArenaFlow
	{
		public const string SceneName = "FinalNeedleArena";

		public const string ScenePath = "Assets/NeedleInAHaystack/Scenes/FinalNeedleArena.unity";

		private const string DefaultCredits = "NEEDLE IN A HAYSTACK\n\nTHANK YOU TO EVERYONE WHO HELPED US PLAYTEST";

		private static PostCreditsFinalArenaStaging staged;

		private static bool hasStagedTransition;

		private static bool transitionInProgress;

		private static bool allPeersLoadBarrierCompleted;

		private static bool stagedRecoveryRequested;

		private static NetworkSceneManager hookedSceneManager;

		public static bool HasStagedTransition => hasStagedTransition;

		public static bool TransitionInProgress => transitionInProgress;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			UnhookSceneEvents();
			staged = default;
			hasStagedTransition = false;
			transitionInProgress = false;
			allPeersLoadBarrierCompleted = false;
			stagedRecoveryRequested = false;
		}

		public static bool StageServer(ulong finderClientId, string finderDisplayName, string creditsPayload, float creditsDurationSeconds)
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (singleton == null || !singleton.IsListening || !singleton.IsServer)
			{
				Debug.LogWarning("[PostCreditsFinalArenaFlow] Only the active server can stage the arena.");
				return false;
			}
			if (transitionInProgress)
			{
				Debug.LogWarning("[PostCreditsFinalArenaFlow] The arena load is already in progress.");
				return false;
			}
			string text = (string.IsNullOrWhiteSpace(finderDisplayName) ? $"PLAYER {finderClientId + 1}" : finderDisplayName.Trim());
			string text2 = (string.IsNullOrWhiteSpace(creditsPayload) ? "NEEDLE IN A HAYSTACK\n\nTHANK YOU TO EVERYONE WHO HELPED US PLAYTEST" : creditsPayload.Trim());
			if (text.Length > 64)
			{
				text = text.Substring(0, 64);
			}
			if (text2.Length > 8192)
			{
				text2 = text2.Substring(0, 8192);
			}
			staged = new PostCreditsFinalArenaStaging(finderClientId, text, text2, Mathf.Clamp(creditsDurationSeconds, 3f, 90f));
			hasStagedTransition = true;
			allPeersLoadBarrierCompleted = false;
			stagedRecoveryRequested = false;
			return true;
		}

		public static bool CancelStagedServer()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (singleton == null || !singleton.IsListening || !singleton.IsServer || transitionInProgress)
			{
				return false;
			}
			staged = default;
			hasStagedTransition = false;
			allPeersLoadBarrierCompleted = false;
			stagedRecoveryRequested = false;
			UnhookSceneEvents();
			return true;
		}

		public static bool TryEnterServer(out string failure)
		{
			failure = string.Empty;
			NetworkManager singleton = NetworkManager.Singleton;
			if (singleton == null || !singleton.IsListening || !singleton.IsServer)
			{
				failure = "Only the active server can enter the post-credits arena.";
				return false;
			}
			if (!hasStagedTransition)
			{
				failure = "StageServer must be called before entering the post-credits arena.";
				return false;
			}
			if (transitionInProgress)
			{
				failure = "The post-credits arena transition is already in progress.";
				return false;
			}
			if (singleton.SceneManager == null || !singleton.NetworkConfig.EnableSceneManagement)
			{
				failure = "NGO scene management is unavailable for the post-credits arena.";
				return false;
			}
			HookSceneEvents(singleton.SceneManager);
			transitionInProgress = true;
			allPeersLoadBarrierCompleted = false;
			SceneEventProgressStatus sceneEventProgressStatus = singleton.SceneManager.LoadScene("FinalNeedleArena", LoadSceneMode.Single);
			if (sceneEventProgressStatus == SceneEventProgressStatus.Started)
			{
				return true;
			}
			transitionInProgress = false;
			UnhookSceneEvents();
			failure = string.Format("Could not load '{0}': {1}.", "FinalNeedleArena", sceneEventProgressStatus);
			return false;
		}

		internal static void NotifyArenaControllerSpawned(PostCreditsFinalArenaController controller)
		{
			if (allPeersLoadBarrierCompleted && !(controller == null))
			{
				DeliverStagedPresentation(controller);
			}
		}

		private static void HookSceneEvents(NetworkSceneManager sceneManager)
		{
			UnhookSceneEvents();
			hookedSceneManager = sceneManager;
			hookedSceneManager.OnSceneEvent += HandleNetworkSceneEvent;
		}

		private static void UnhookSceneEvents()
		{
			if (hookedSceneManager != null)
			{
				hookedSceneManager.OnSceneEvent -= HandleNetworkSceneEvent;
			}
			hookedSceneManager = null;
		}

		private static void HandleNetworkSceneEvent(SceneEvent sceneEvent)
		{
			if (sceneEvent.SceneEventType == SceneEventType.LoadEventCompleted && string.Equals(sceneEvent.SceneName, "FinalNeedleArena", StringComparison.OrdinalIgnoreCase))
			{
				transitionInProgress = false;
				UnhookSceneEvents();
				if (sceneEvent.ClientsThatTimedOut != null && sceneEvent.ClientsThatTimedOut.Count > 0)
				{
					Debug.LogWarning(string.Format("[{0}] {1} ", "PostCreditsFinalArenaFlow", sceneEvent.ClientsThatTimedOut.Count) + "client(s) timed out while loading the final arena. Showing the session recap to the remaining crew.");
					stagedRecoveryRequested = true;
				}
				allPeersLoadBarrierCompleted = true;
				DeliverStagedPresentation(UnityEngine.Object.FindFirstObjectByType<PostCreditsFinalArenaController>());
			}
		}

		private static void DeliverStagedPresentation(PostCreditsFinalArenaController controller)
		{
			if (allPeersLoadBarrierCompleted && hasStagedTransition && !(controller == null) && controller.IsSpawned && controller.IsServer)
			{
				if (stagedRecoveryRequested)
				{
					controller.ShowRecoveryCreditsServer(staged);
				}
				else if (!controller.BeginStagedCinematicServer(staged))
				{
					return;
				}
				hasStagedTransition = false;
				allPeersLoadBarrierCompleted = false;
				stagedRecoveryRequested = false;
				staged = default;
			}
		}

		internal static void RecoverStalledPresentationServer(PostCreditsFinalArenaController controller)
		{
			if (!(controller == null) && controller.IsSpawned && controller.IsServer)
			{
				PostCreditsFinalArenaStaging staging = staged;
				bool num = hasStagedTransition;
				hasStagedTransition = false;
				transitionInProgress = false;
				allPeersLoadBarrierCompleted = false;
				stagedRecoveryRequested = false;
				staged = default;
				UnhookSceneEvents();
				if (num)
				{
					controller.ShowRecoveryCreditsServer(staging);
				}
				else
				{
					controller.RecoverInitializationServer();
				}
			}
		}
	}
}
