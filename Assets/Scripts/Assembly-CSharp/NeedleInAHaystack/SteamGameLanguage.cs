using System;
using Steamworks;

namespace NeedleInAHaystack
{
	public static class SteamGameLanguage
	{
		public static string Current(SteamLobbySessionAdapter steam)
		{
			if (steam == null || !steam.IsAvailable)
			{
				return null;
			}
			try
			{
				string text = GameLocalization.FromSteamLanguage(SteamApps.GetCurrentGameLanguage());
				return (text != null) ? GameLocalization.NormalizeCode(text) : null;
			}
			catch (Exception)
			{
				return null;
			}
		}
	}
}
