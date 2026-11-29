using System;
using UnityEngine;

namespace NeedleInAHaystack
{
	public static class DemoReleasePolicy
	{
		public const string ScriptingDefine = "NEEDLE_DEMO";

		public const int IncludedLevelIndex = 0;

		public const float ThankYouSeconds = 9f;

		public const string BugReportUrl = "https://discord.com/invite/ZCdSfJBqn3";

		public const bool IsDemo = false;

		public static bool IsThankYouVisible { get; private set; }

		public static bool HasBugReportUrl
		{
			get
			{
				if (Uri.TryCreate("https://discord.com/invite/ZCdSfJBqn3", UriKind.Absolute, out var result))
				{
					if (!(result.Scheme == Uri.UriSchemeHttps))
					{
						return result.Scheme == Uri.UriSchemeHttp;
					}
					return true;
				}
				return false;
			}
		}

		public static event Action PresentationChanged;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			IsThankYouVisible = false;
			PresentationChanged = null;
		}

		public static void ShowThankYou()
		{
		}

		public static void ClearThankYou()
		{
			if (IsThankYouVisible)
			{
				IsThankYouVisible = false;
				PresentationChanged?.Invoke();
			}
		}
	}
}
