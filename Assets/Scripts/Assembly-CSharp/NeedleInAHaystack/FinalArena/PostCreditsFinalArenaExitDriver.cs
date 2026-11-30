using System.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack.FinalArena
{
	internal sealed class PostCreditsFinalArenaExitDriver : MonoBehaviour
	{
		private static PostCreditsFinalArenaExitDriver active;

		public static void Begin(float delaySeconds)
		{
			if (!(active != null))
			{
				GameObject obj = new GameObject("Final Arena Local Exit");
				Object.DontDestroyOnLoad(obj);
				active = obj.AddComponent<PostCreditsFinalArenaExitDriver>();
				active.StartCoroutine(active.ExitRoutine(Mathf.Max(0f, delaySeconds)));
			}
		}

		private IEnumerator ExitRoutine(float delaySeconds)
		{
			if (delaySeconds > 0f)
			{
				yield return new WaitForSecondsRealtime(delaySeconds);
			}
			Object.FindFirstObjectByType<SteamLobbySessionAdapter>()?.LeaveLobby();
			GameNetworkSession gameNetworkSession = Object.FindFirstObjectByType<GameNetworkSession>();
			NetworkManager manager = NetworkManager.Singleton;
			if (gameNetworkSession != null)
			{
				gameNetworkSession.BeginShutdown();
			}
			else if (manager != null && manager.IsListening)
			{
				manager.Shutdown();
			}
			while (manager != null && (manager.IsListening || manager.ShutdownInProgress))
			{
				yield return null;
			}
			for (int frame = 0; frame < 4; frame++)
			{
				yield return null;
			}
			AsyncOperation asyncOperation = SceneManager.LoadSceneAsync("Lobby", LoadSceneMode.Single);
			if (asyncOperation != null)
			{
				yield return asyncOperation;
			}
			active = null;
			Object.Destroy(base.gameObject);
		}
	}
}
