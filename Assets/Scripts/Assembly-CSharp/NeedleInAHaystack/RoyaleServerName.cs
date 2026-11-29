using System;
using System.IO;
using System.Text;
using Steamworks;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class RoyaleServerName
	{
		internal const string DefaultName = "Needle Royale";

		internal const float ReloadSeconds = 60f;

		private const int MaximumFileBytes = 4096;

		private static string filePath = string.Empty;

		private static string fallback = "Needle Royale";

		private static float nextReadAt;

		internal static string Current { get; private set; } = "Needle Royale";

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			filePath = string.Empty;
			fallback = (Current = "Needle Royale");
			nextReadAt = 0f;
		}

		internal static string Configure()
		{
			return Configure(RoyaleServer.Argument("-ctr-server-name"), RoyaleServer.Argument("-ctr-server-name-file"), Time.unscaledTime);
		}

		internal static string Configure(string name, string file, float now)
		{
			fallback = RoyaleServerSteam.CleanServerName(name);
			filePath = (string.IsNullOrWhiteSpace(file) ? string.Empty : Path.GetFullPath(file.Trim()));
			Current = (TryRead(out var name2) ? name2 : fallback);
			nextReadAt = now + 60f;
			Debug.Log("[RoyaleServer] Server name '" + Current + "'" + ((filePath.Length == 0) ? "." : $" (name file '{filePath}', re-read every {60f:0} s)."));
			return Current;
		}

		internal static bool Tick(float now)
		{
			if (filePath.Length == 0 || now < nextReadAt)
			{
				return false;
			}
			nextReadAt = now + 60f;
			if (!TryRead(out var name) || name == Current)
			{
				return false;
			}
			Current = name;
			Debug.Log("[RoyaleServer] Server name changed to '" + name + "'.");
			if (RoyaleServerSteam.IsActive)
			{
				try
				{
					SteamGameServer.SetServerName(name);
				}
				catch (Exception ex)
				{
					Debug.LogWarning("[RoyaleServer] Could not rename the server on Steam: " + ex.Message);
				}
			}
			return true;
		}

		private static bool TryRead(out string name)
		{
			name = fallback;
			if (filePath.Length == 0)
			{
				return true;
			}
			try
			{
				if (!File.Exists(filePath))
				{
					return true;
				}
				byte[] array;
				using (FileStream fileStream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
				{
					array = new byte[(int)Math.Min(fileStream.Length, 4096L)];
					int i;
					int num;
					for (i = 0; i < array.Length; i += num)
					{
						num = fileStream.Read(array, i, array.Length - i);
						if (num <= 0)
						{
							break;
						}
					}
					if (i < array.Length)
					{
						Array.Resize(ref array, i);
					}
				}
				name = FirstLine(new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetString(array), fallback);
				return true;
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[RoyaleServer] Could not read the server name file '" + filePath + "': " + ex.Message);
				return false;
			}
		}

		internal static string FirstLine(string text, string fallbackName)
		{
			string[] array = (text ?? string.Empty).TrimStart('\ufeff').Split('\n');
			foreach (string text2 in array)
			{
				if (text2.Trim().Length > 0)
				{
					return RoyaleServerSteam.CleanServerName(text2);
				}
			}
			return RoyaleServerSteam.CleanServerName(fallbackName);
		}
	}
}
