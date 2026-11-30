using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class BuriedFindPolishPresentation
	{
		private static BuriedFindPolishOverlayHost host;

		public static float CurrentHotbarCharge01
		{
			get
			{
				if (!(host != null))
				{
					return 0f;
				}
				return host.CurrentHotbarCharge01;
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			host = null;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
		private static void Bootstrap()
		{
			if (Application.isPlaying && !(host != null))
			{
				GameObject gameObject = new GameObject("Buried Find Polish Presentation");
				Object.DontDestroyOnLoad(gameObject);
				host = gameObject.AddComponent<BuriedFindPolishOverlayHost>();
			}
		}

		public static void ShowWorldLabel(Vector3 worldPosition, string text, Color color, float duration = 0.62f)
		{
			host?.ShowWorldLabel(worldPosition, text, color, duration);
		}

		public static void ShowThrowCharge(ChargedBuriedFindItem item, float charge01)
		{
			host?.ShowThrowCharge(item, charge01);
		}

		public static void ClearThrowCharge(ChargedBuriedFindItem item)
		{
			host?.ClearThrowCharge(item);
		}

		public static void ResetForPlayerLifecycle()
		{
			host?.ResetForPlayerLifecycle();
			ChargedThrowAudioPresentation.ResetForPlayerLifecycle();
		}

		public static void SetHotbarThrowCharge(bool charging, float fullChargeSeconds)
		{
			host?.SetHotbarThrowCharge(charging, fullChargeSeconds);
		}

		public static void SetWorldCarryThrowCharge(Object source, bool charging, float fullChargeSeconds)
		{
			host?.SetWorldCarryThrowCharge(source, charging, fullChargeSeconds);
		}

		public static void RefreshHotbarThrowCharge()
		{
			host?.RefreshHotbarThrowCharge();
		}
	}
}
