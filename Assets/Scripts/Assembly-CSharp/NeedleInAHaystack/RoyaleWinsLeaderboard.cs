using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

namespace NeedleInAHaystack
{
	internal sealed class RoyaleWinsLeaderboard : MonoBehaviour
	{
		internal const string BoardName = "Needle Royale Wins";

		internal const string KeyFileArgument = "-ctr-steam-webapi-key-file";

		private const string Api = "https://partner.steam-api.com/ISteamLeaderboards/";

		private const int Attempts = 6;

		private static readonly float[] RetrySeconds = new float[5] { 5f, 20f, 60f, 180f, 600f };

		private static RoyaleWinsLeaderboard instance;

		private readonly Queue<(ulong SteamId, string Name, int Attempt)> wins = new Queue<(ulong, string, int)>();

		private string key;

		private bool keyRead;

		private bool working;

		private long boardId;

		private uint appId;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			instance = null;
		}

		internal static void RecordWin(ulong steamId, string playerName)
		{
			if (RoyaleSession.IsDedicatedServer)
			{
				if (instance == null)
				{
					GameObject obj = new GameObject("Needle Royale wins leaderboard")
					{
						hideFlags = HideFlags.HideAndDontSave
					};
					UnityEngine.Object.DontDestroyOnLoad(obj);
					instance = obj.AddComponent<RoyaleWinsLeaderboard>();
					instance.appId = ServerAppId();
				}
				instance.Enqueue(steamId, playerName);
			}
		}

		private void Enqueue(ulong steamId, string playerName)
		{
			if (!keyRead)
			{
				ReadKey();
			}
			if (steamId == 0L)
			{
				Debug.Log("[RoyaleWins] " + playerName + " won (no Steam account: not on the board).");
				return;
			}
			if (string.IsNullOrEmpty(key))
			{
				Debug.Log(string.Format("[RoyaleWins] {0} ({1}) won; no Web API key ({2}): the win is only logged.", playerName, steamId, "-ctr-steam-webapi-key-file"));
				return;
			}
			wins.Enqueue((steamId, playerName, 0));
			if (!working)
			{
				StartCoroutine(Work());
			}
		}

		private void ReadKey()
		{
			keyRead = true;
			string text = Argument("-ctr-steam-webapi-key-file");
			if (string.IsNullOrWhiteSpace(text))
			{
				return;
			}
			try
			{
				if (!File.Exists(text))
				{
					Debug.LogWarning("[RoyaleWins] The Web API key file " + text + " does not exist: wins are only logged.");
					return;
				}
				string input = File.ReadAllText(text).Trim();
				if (!Regex.IsMatch(input, "^[0-9A-Fa-f]{32}$"))
				{
					Debug.LogWarning("[RoyaleWins] The Web API key file " + text + " does not hold a 32-character key: wins are only logged.");
					return;
				}
				key = input;
				Debug.Log(string.Format("[RoyaleWins] Writing wins to the \"{0}\" leaderboard (app {1}).", "Needle Royale Wins", appId));
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[RoyaleWins] The Web API key file " + text + " could not be read (" + ex.GetType().Name + "): wins are only logged.");
			}
		}

		private IEnumerator Work()
		{
			working = true;
			while (wins.Count > 0)
			{
				(ulong SteamId, string Name, int Attempt) win = wins.Peek();
				bool done = false;
				if (boardId == 0L)
				{
					yield return FindOrCreateBoard();
				}
				if (boardId != 0L)
				{
					long current = -1L;
					yield return ReadScore(win.SteamId, (long value) =>
					{
						current = value;
					});
					if (current >= 0)
					{
						bool? set = null;
						yield return SetScore(win.SteamId, current + 1, (bool value) =>
						{
							set = value;
						});
						done = set == true;
						if (done)
						{
							Debug.Log($"[RoyaleWins] {win.Name} ({win.SteamId}): {current + 1} win(s) on the board.");
						}
					}
				}
				wins.Dequeue();
				if (!done)
				{
					int attempt = win.Attempt + 1;
					if (attempt >= 6)
					{
						Debug.LogWarning($"[RoyaleWins] Gave up on {win.Name}'s ({win.SteamId}) win after {6} attempts.");
						continue;
					}
					float num = RetrySeconds[Math.Min(attempt - 1, RetrySeconds.Length - 1)];
					Debug.LogWarning($"[RoyaleWins] Could not write {win.Name}'s win yet; trying again in {num:0} s.");
					yield return new WaitForSecondsRealtime(num);
					wins.Enqueue((win.SteamId, win.Name, attempt));
				}
			}
			working = false;
		}

		private IEnumerator FindOrCreateBoard()
		{
			WWWForm wWWForm = new WWWForm();
			wWWForm.AddField("key", key);
			wWWForm.AddField("appid", appId.ToString(CultureInfo.InvariantCulture));
			wWWForm.AddField("name", "Needle Royale Wins");
			wWWForm.AddField("sortmethod", "Descending");
			wWWForm.AddField("displaytype", "Numeric");
			wWWForm.AddField("createifnotfound", "true");
			wWWForm.AddField("onlytrustedwrites", "true");
			wWWForm.AddField("onlyfriendsreads", "false");
			using UnityWebRequest request = UnityWebRequest.Post("https://partner.steam-api.com/ISteamLeaderboards/FindOrCreateLeaderboard/v2/", wWWForm);
			request.timeout = 20;
			yield return request.SendWebRequest();
			if (request.result != UnityWebRequest.Result.Success)
			{
				LogFailure("FindOrCreateLeaderboard", request);
				yield break;
			}
			boardId = ParseBoardId(request.downloadHandler.text);
			if (boardId == 0L)
			{
				Debug.LogWarning("[RoyaleWins] FindOrCreateLeaderboard answered without a leaderboard id.");
			}
		}

		private IEnumerator ReadScore(ulong steamId, Action<long> result)
		{
			string uri = "https://partner.steam-api.com/ISteamLeaderboards/GetLeaderboardEntries/v1/?key=" + UnityWebRequest.EscapeURL(key) + "&appid=" + appId.ToString(CultureInfo.InvariantCulture) + "&leaderboardid=" + boardId.ToString(CultureInfo.InvariantCulture) + "&rangestart=0&rangeend=0&datarequest=RequestAroundUser&steamid=" + steamId.ToString(CultureInfo.InvariantCulture);
			using UnityWebRequest request = UnityWebRequest.Get(uri);
			request.timeout = 20;
			yield return request.SendWebRequest();
			if (request.result != UnityWebRequest.Result.Success)
			{
				LogFailure("GetLeaderboardEntries", request);
			}
			else
			{
				result(ParseScore(request.downloadHandler.text, steamId));
			}
		}

		private IEnumerator SetScore(ulong steamId, long score, Action<bool> result)
		{
			WWWForm wWWForm = new WWWForm();
			wWWForm.AddField("key", key);
			wWWForm.AddField("appid", appId.ToString(CultureInfo.InvariantCulture));
			wWWForm.AddField("leaderboardid", boardId.ToString(CultureInfo.InvariantCulture));
			wWWForm.AddField("steamid", steamId.ToString(CultureInfo.InvariantCulture));
			wWWForm.AddField("score", Math.Min(2147483647L, score).ToString(CultureInfo.InvariantCulture));
			wWWForm.AddField("scoremethod", "KeepBest");
			using UnityWebRequest request = UnityWebRequest.Post("https://partner.steam-api.com/ISteamLeaderboards/SetLeaderboardScore/v1/", wWWForm);
			request.timeout = 20;
			yield return request.SendWebRequest();
			if (request.result != UnityWebRequest.Result.Success)
			{
				LogFailure("SetLeaderboardScore", request);
				result(obj: false);
			}
			else
			{
				result(ResultOk(request.downloadHandler.text));
			}
		}

		internal static long ParseBoardId(string json)
		{
			Match match = Regex.Match(json ?? string.Empty, "\"(?:leaderBoardID|leaderboardid|leaderboard_id|id)\"\\s*:\\s*\"?(\\d+)", RegexOptions.IgnoreCase);
			if (!match.Success || !long.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var result))
			{
				return 0L;
			}
			return result;
		}

		internal static long ParseScore(string json, ulong steamId)
		{
			if (json == null)
			{
				json = string.Empty;
			}
			if (json.IndexOf("entries", StringComparison.OrdinalIgnoreCase) < 0 && json.IndexOf("leaderboard", StringComparison.OrdinalIgnoreCase) < 0)
			{
				return -1L;
			}
			string text = steamId.ToString(CultureInfo.InvariantCulture);
			foreach (Match item in Regex.Matches(json, "\\{[^{}]*\\}"))
			{
				string value = item.Value;
				if (Regex.IsMatch(value, "\"steamid\"\\s*:\\s*\"?" + text + "\"?", RegexOptions.IgnoreCase))
				{
					Match match = Regex.Match(value, "\"score\"\\s*:\\s*\"?(-?\\d+)", RegexOptions.IgnoreCase);
					if (match.Success && long.TryParse(match.Groups[1].Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var result))
					{
						return Math.Max(0L, result);
					}
				}
			}
			return 0L;
		}

		internal static bool ResultOk(string json)
		{
			return Regex.IsMatch(json ?? string.Empty, "\"result\"\\s*:\\s*1\\b");
		}

		private static void LogFailure(string call, UnityWebRequest request)
		{
			Debug.LogWarning($"[RoyaleWins] {call} failed: {request.result} {request.responseCode} {request.error}");
		}

		private static uint ServerAppId()
		{
			string text = Environment.GetEnvironmentVariable("SteamAppId");
			try
			{
				if (string.IsNullOrWhiteSpace(text) && File.Exists("steam_appid.txt"))
				{
					text = File.ReadAllText("steam_appid.txt");
				}
			}
			catch (Exception)
			{
				text = null;
			}
			if (!uint.TryParse(text?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var result) || result == 0)
			{
				return 5085740u;
			}
			return result;
		}

		private static string Argument(string name)
		{
			string[] commandLineArgs = Environment.GetCommandLineArgs();
			int num = Array.FindIndex(commandLineArgs, (string a) => string.Equals(a, name, StringComparison.OrdinalIgnoreCase));
			if (num < 0 || num + 1 >= commandLineArgs.Length)
			{
				return null;
			}
			return commandLineArgs[num + 1];
		}
	}
}
