using System;
using System.Collections.Generic;
using System.IO;
using NeedleInAHaystack.Gameplay;
using Steamworks;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class SteamAchievementService : MonoBehaviour
	{
		[SerializeField]
		private SteamLobbySessionAdapter steamLobby;

		private static SteamAchievementService instance;

		private AchievementProgress progress;

		private string savePath;

		private float nextIdentityCheck;

		private float nextSaveAt;

		private float nextSyncAt;

		private float syncStartedAt;

		private float nextImportAt;

		private bool waitingForStore;

		private bool importedSteam;

		private bool flushAfterStore;

		private readonly HashSet<string> inFlight = new HashSet<string>(StringComparer.Ordinal);

		private readonly HashSet<string> warnedApiNames = new HashSet<string>(StringComparer.Ordinal);

		private Callback<UserStatsStored_t> storedCallback;

		private string inFlightAccount;

		private static bool Transient
		{
			get
			{
				if (CampaignProgressService.Instance != null)
				{
					return CampaignProgressService.Instance.IsTransientSmokeRun;
				}
				return false;
			}
		}

		public bool IsAvailable
		{
			get
			{
				if (steamLobby != null && steamLobby.IsAvailable)
				{
					return SteamLobbySessionAdapter.IsOfficialSteamAppId(steamLobby.SteamAppId);
				}
				return false;
			}
		}

		public bool HasCompletedCampaign
		{
			get
			{
				if (Transient)
				{
					return false;
				}
				EnsureAccount();
				if (progress.Has("ACH_COMPLETE_RUN"))
				{
					return true;
				}
				bool pbAchieved = default;
				if ((IsAvailable && SteamUserStats.GetAchievement("ACH_COMPLETE_RUN", out pbAchieved)) & pbAchieved)
				{
					return true;
				}
				return false;
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatic()
		{
			instance = null;
		}

		public static SteamAchievementService FindOrCreate()
		{
			if (instance != null)
			{
				return instance;
			}
			instance = UnityEngine.Object.FindFirstObjectByType<SteamAchievementService>();
			if (instance != null)
			{
				return instance;
			}
			SteamLobbySessionAdapter steamLobbySessionAdapter = UnityEngine.Object.FindFirstObjectByType<SteamLobbySessionAdapter>();
			GameObject gameObject = ((steamLobbySessionAdapter != null) ? steamLobbySessionAdapter.gameObject : new GameObject("Local achievements"));
			if (steamLobbySessionAdapter == null)
			{
				UnityEngine.Object.DontDestroyOnLoad(gameObject);
			}
			instance = gameObject.AddComponent<SteamAchievementService>();
			instance.steamLobby = steamLobbySessionAdapter;
			return instance;
		}

		private void Awake()
		{
			if (instance != null && instance != this)
			{
				UnityEngine.Object.Destroy(this);
				return;
			}
			instance = this;
			if ((object)steamLobby == null)
			{
				steamLobby = GetComponent<SteamLobbySessionAdapter>() ?? UnityEngine.Object.FindFirstObjectByType<SteamLobbySessionAdapter>();
			}
		}

		public bool Unlock(NeedleAchievement achievement)
		{
			return Unlock(NeedleAchievementCatalog.Get(achievement).ApiName);
		}

		public bool Unlock(string apiName)
		{
			if (Transient || HaystackDirector.StreamerSessionBlocksRecords || !NeedleAchievementCatalog.TryGet(apiName, out var _))
			{
				return false;
			}
			EnsureAccount();
			if (progress.Has(apiName))
			{
				return true;
			}
			if (!progress.Unlock(apiName, DateTimeOffset.UtcNow.ToUnixTimeSeconds()))
			{
				return false;
			}
			SaveProgress();
			if (waitingForStore)
			{
				flushAfterStore = true;
			}
			else
			{
				nextSyncAt = Time.unscaledTime;
			}
			CheckAggregateAchievements();
			return true;
		}

		private void Update()
		{
			if (Transient)
			{
				return;
			}
			if (Time.unscaledTime >= nextIdentityCheck)
			{
				EnsureAccount();
				nextIdentityCheck = Time.unscaledTime + 1f;
			}
			if (progress == null)
			{
				return;
			}
			if (progress.Dirty && Time.unscaledTime >= nextSaveAt)
			{
				SaveProgress();
			}
			if (IsAvailable && !progress.ReadOnly)
			{
				if (storedCallback == null)
				{
					storedCallback = Callback<UserStatsStored_t>.Create(OnStatsStored);
				}
				if (!importedSteam || Time.unscaledTime >= nextImportAt)
				{
					ImportSteamProgress();
				}
				if (waitingForStore && Time.unscaledTime - syncStartedAt > 30f)
				{
					waitingForStore = false;
					inFlight.Clear();
					nextSyncAt = Time.unscaledTime + (flushAfterStore ? 0f : 60f);
					flushAfterStore = false;
				}
				if (!waitingForStore && Time.unscaledTime >= nextSyncAt)
				{
					FlushPending();
				}
			}
		}

		private void EnsureAccount()
		{
			string text = "local";
			if (steamLobby != null && steamLobby.IsAvailable)
			{
				ulong steamID = SteamUser.GetSteamID().m_SteamID;
				if (steamID != 0L)
				{
					text = "steam_" + steamLobby.SteamAppId + "_" + steamID;
				}
			}
			if (progress != null && progress.AccountId == text)
			{
				return;
			}
			if (progress != null && progress.Dirty)
			{
				SaveProgress();
			}
			progress = new AchievementProgress(text);
			savePath = Path.Combine(global::RecoveryIsolation.PersistentDataPath, "Profiles", text, "achievements.json");
			if (!Transient && File.Exists(savePath))
			{
				bool flag = TryLoad(savePath);
				if (!flag && !progress.ReadOnly && File.Exists(savePath + ".bak"))
				{
					flag = TryLoad(savePath + ".bak");
				}
				if (!flag)
				{
					progress.ProtectUnreadableData();
					Debug.LogWarning("Achievement progress could not be loaded. Original files are retained: " + savePath);
				}
			}
			importedSteam = false;
			waitingForStore = false;
			inFlight.Clear();
			warnedApiNames.Clear();
			nextSyncAt = Time.unscaledTime + 1f;
			CheckAggregateAchievements();
		}

		private bool TryLoad(string path)
		{
			try
			{
				if (progress.TryLoadJson(File.ReadAllText(path), out var error))
				{
					return true;
				}
				Debug.LogWarning("Achievement progress: " + error);
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				Debug.LogWarning("Achievement progress: " + ex.Message);
			}
			return false;
		}

		private void SaveProgress()
		{
			if (!Transient && progress != null && progress.Dirty && !progress.ReadOnly)
			{
				nextSaveAt = Time.unscaledTime + 10f;
				if (!progress.TrySave(savePath, out var error))
				{
					Debug.LogWarning("Achievement save will retry: " + error);
				}
			}
		}

		private void CheckAggregateAchievements()
		{
		}

		private void ImportSteamProgress()
		{
			importedSteam = true;
			nextImportAt = Time.unscaledTime + 300f;
			foreach (NeedleAchievementDefinition item in NeedleAchievementCatalog.All)
			{
				if (SteamUserStats.GetAchievementAndUnlockTime(item.ApiName, out var pbAchieved, out var punUnlockTime) & pbAchieved)
				{
					progress.ImportSteamUnlock(item.ApiName, (punUnlockTime != 0) ? punUnlockTime : DateTimeOffset.UtcNow.ToUnixTimeSeconds());
				}
			}
			SaveProgress();
			CheckAggregateAchievements();
		}

		private void FlushPending()
		{
			nextSyncAt = Time.unscaledTime + 60f;
			inFlight.Clear();
			string[] pending = progress.Pending;
			foreach (string text in pending)
			{
				if (!NeedleAchievementCatalog.TryGet(text, out var _))
				{
					continue;
				}
				if (!SteamUserStats.GetAchievement(text, out var pbAchieved))
				{
					if (warnedApiNames.Add(text))
					{
						Debug.LogWarning("Steam achievement is not available in the published schema yet; unlock retained for retry: " + text);
					}
				}
				else if (pbAchieved || SteamUserStats.SetAchievement(text))
				{
					inFlight.Add(text);
				}
			}
			if (inFlight.Count != 0)
			{
				inFlightAccount = progress.AccountId;
				waitingForStore = SteamUserStats.StoreStats();
				syncStartedAt = Time.unscaledTime;
				if (!waitingForStore)
				{
					inFlight.Clear();
				}
			}
		}

		private void OnStatsStored(UserStatsStored_t result)
		{
			if (waitingForStore && IsAvailable && result.m_nGameID == steamLobby.SteamAppId && progress != null && !(progress.AccountId != inFlightAccount))
			{
				waitingForStore = false;
				if (result.m_eResult == EResult.k_EResultOK)
				{
					progress.ConfirmUploaded(inFlight);
					SaveProgress();
				}
				inFlight.Clear();
				nextSyncAt = Time.unscaledTime + (flushAfterStore ? 0f : 60f);
				flushAfterStore = false;
			}
		}

		private void OnApplicationQuit()
		{
			SaveProgress();
		}

		private void OnDestroy()
		{
			SaveProgress();
			storedCallback?.Dispose();
			storedCallback = null;
			if (instance == this)
			{
				instance = null;
			}
		}
	}
}
