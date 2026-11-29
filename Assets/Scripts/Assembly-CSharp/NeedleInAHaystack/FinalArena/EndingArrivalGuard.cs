using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack.FinalArena
{
	internal sealed class EndingArrivalGuard : MonoBehaviour
	{
		private static EndingArrivalGuard active;

		private float deadline;

		private string finder;

		private string payload;

		internal static void Arm(string finder, string payload)
		{
			Cancel();
			GameObject obj = new GameObject("Ending arrival recovery");
			Object.DontDestroyOnLoad(obj);
			active = obj.AddComponent<EndingArrivalGuard>();
			active.finder = finder;
			active.payload = payload;
			active.deadline = Time.realtimeSinceStartup + 95f;
		}

		internal static void Cancel()
		{
			if (!(active == null))
			{
				Object.Destroy(active.gameObject);
				active = null;
			}
		}

		private void Update()
		{
			if (SceneManager.GetActiveScene().name == "Lobby")
			{
				Cancel();
			}
			else if (!(Time.realtimeSinceStartup < deadline))
			{
				Debug.LogWarning("The ending scene did not finish revealing; showing the completed session recap.");
				NeedleVictoryCinematic.Show(finder, payload);
				PostCreditsFinalArenaExitDriver.Begin(84f);
				Cancel();
			}
		}
	}
}
