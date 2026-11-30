using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NeedleInAHaystack.Gameplay;
using Steamworks;
using UnityEngine;

namespace NeedleInAHaystack
{
	public sealed class SkinInventory : MonoBehaviour
	{
		private const string CloudFile = "cosmetics/skin_inventory_v1.json";

		private const int MaxFileBytes = 8388608;

		private static SkinInventory instance;

		private SteamLobbySessionAdapter steam;

		private SkinInventoryDocument document;

		private string path;

		private float checkAt;

		private float syncAt;

		private bool cloudDirty;

		private bool protectedData;

		private bool steamAccount;

		public SkinSyncState SyncState { get; private set; }

		public IReadOnlyList<SkinReward> Rewards
		{
			get
			{
				EnsureAccount();
				return document.rewards.AsReadOnly();
			}
		}

		public SkinLoadout Loadout
		{
			get
			{
				EnsureAccount();
				return document.Loadout;
			}
		}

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

		public static SkinInventory Existing => instance;

		public static SkinInventory Instance
		{
			get
			{
				if (instance != null)
				{
					return instance;
				}
				GameObject obj = new GameObject("Account cosmetics");
				UnityEngine.Object.DontDestroyOnLoad(obj);
				instance = obj.AddComponent<SkinInventory>();
				return instance;
			}
		}

		public event Action Changed;

		public event Action<SkinReward> Redeemed;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			instance = null;
		}

		private void Awake()
		{
			instance = this;
			EnsureAccount();
		}

		private void Update()
		{
			if (Time.unscaledTime >= checkAt)
			{
				checkAt = Time.unscaledTime + 1f;
				EnsureAccount();
			}
			if (steamAccount && Time.unscaledTime >= syncAt && !protectedData)
			{
				SyncCloud();
			}
		}

		private void OnApplicationQuit()
		{
			if (cloudDirty && steamAccount)
			{
				SyncCloud();
			}
		}

		private void EnsureAccount()
		{
			string text = (Transient ? "test" : "local");
			bool flag = false;
			if (steam == null)
			{
				steam = UnityEngine.Object.FindFirstObjectByType<SteamLobbySessionAdapter>();
			}
			flag = steam != null && steam.IsAvailable;
			if (flag && !Transient)
			{
				text = "steam_" + steam.SteamAppId + "_" + SteamUser.GetSteamID().m_SteamID;
			}
			if (document != null && document.account == text)
			{
				return;
			}
			steamAccount = flag && !Transient;
			document = new SkinInventoryDocument
			{
				account = text
			};
			protectedData = false;
			path = Path.Combine(global::RecoveryIsolation.PersistentDataPath, "Profiles", text, "skins.json");
			if (!Transient && File.Exists(path))
			{
				try
				{
					SkinInventoryDocument skinInventoryDocument = ReadDocument(File.ReadAllBytes(path));
					if (skinInventoryDocument == null || !skinInventoryDocument.Validate(text))
					{
						protectedData = true;
					}
					else
					{
						document = skinInventoryDocument;
					}
				}
				catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
				{
					protectedData = true;
					Debug.LogWarning("Skin inventory preserved after load failure: " + ex.Message);
				}
			}
			cloudDirty = steamAccount;
			syncAt = 0f;
			SyncState = (protectedData ? SkinSyncState.Protected : (steamAccount ? SkinSyncState.Pending : SkinSyncState.Local));
			if (!flag && !Transient && !Application.isEditor)
			{
				SyncState = SkinSyncState.SteamUnavailable;
			}
			Changed?.Invoke();
		}

		public bool TryRedeem(string receipt, ClawPrizeRarity rarity, out SkinReward reward)
		{
			EnsureAccount();
			reward = null;
			if (protectedData || SyncState == SkinSyncState.SteamUnavailable)
			{
				return false;
			}
			try
			{
				reward = SkinCatalog.Generate(receipt, rarity);
			}
			catch (ArgumentException)
			{
				return false;
			}
			SkinReward skinReward = document.rewards.Find((SkinReward r) => r.receipt == receipt);
			if (skinReward != null)
			{
				reward = skinReward;
				return true;
			}
			SkinInventoryDocument skinInventoryDocument = document.Copy();
			skinInventoryDocument.rewards.Add(reward);
			if (!Commit(skinInventoryDocument))
			{
				reward = null;
				return false;
			}
			Redeemed?.Invoke(reward);
			return true;
		}

		public bool Equip(SkinTarget target, string receipt)
		{
			EnsureAccount();
			if (protectedData || target >= (SkinTarget)12 || SyncState == SkinSyncState.SteamUnavailable)
			{
				return false;
			}
			if (!string.IsNullOrEmpty(receipt) && !document.rewards.Any((SkinReward r) => r.receipt == receipt))
			{
				return false;
			}
			SkinInventoryDocument skinInventoryDocument = document.Copy();
			SkinSelection skinSelection = skinInventoryDocument.selections.Find((SkinSelection s) => s.target == (int)target);
			if (skinSelection == null)
			{
				skinSelection = new SkinSelection
				{
					target = (int)target
				};
				skinInventoryDocument.selections.Add(skinSelection);
			}
			skinSelection.receipt = receipt ?? "";
			skinSelection.changedAt = Math.Max(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), skinSelection.changedAt + 1);
			return Commit(skinInventoryDocument);
		}

		public string EquippedReceipt(SkinTarget target)
		{
			EnsureAccount();
			return document.selections.Find((SkinSelection s) => s.target == (int)target)?.receipt ?? "";
		}

		public bool ResetSelections()
		{
			EnsureAccount();
			if (protectedData || SyncState == SkinSyncState.SteamUnavailable)
			{
				return false;
			}
			SkinInventoryDocument skinInventoryDocument = document.Copy();
			int target;
			for (target = 0; target < 12; target++)
			{
				SkinSelection skinSelection = skinInventoryDocument.selections.Find((SkinSelection s) => s.target == target);
				if (skinSelection == null)
				{
					skinSelection = new SkinSelection
					{
						target = target
					};
					skinInventoryDocument.selections.Add(skinSelection);
				}
				skinSelection.receipt = "";
				skinSelection.changedAt = Math.Max(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), skinSelection.changedAt + 1);
			}
			return Commit(skinInventoryDocument);
		}

		private bool Commit(SkinInventoryDocument next)
		{
			try
			{
				if (!Transient)
				{
					SkinInventoryDocument.SaveAtomic(path, next);
				}
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
			{
				Debug.LogWarning("Skin reward could not be saved; plushie retained: " + ex.Message);
				return false;
			}
			document = next;
			cloudDirty = steamAccount;
			syncAt = 0f;
			if (steamAccount)
			{
				SyncState = SkinSyncState.Pending;
			}
			Changed?.Invoke();
			return true;
		}

		private static SkinInventoryDocument ReadDocument(byte[] bytes)
		{
			if (bytes == null || bytes.Length == 0 || bytes.Length > 8388608)
			{
				return null;
			}
			return JsonUtility.FromJson<SkinInventoryDocument>(Encoding.UTF8.GetString(bytes));
		}

		private void SyncCloud()
		{
			syncAt = Time.unscaledTime + 30f;
			if (Transient || !steamAccount || steam == null || !steam.IsAvailable || protectedData)
			{
				return;
			}
			SyncState = SkinSyncState.Pending;
			if (!SteamRemoteStorage.IsCloudEnabledForAccount() || !SteamRemoteStorage.IsCloudEnabledForApp())
			{
				return;
			}
			try
			{
				SkinInventoryDocument obj = document;
				if (SteamRemoteStorage.FileExists("cosmetics/skin_inventory_v1.json"))
				{
					int fileSize = SteamRemoteStorage.GetFileSize("cosmetics/skin_inventory_v1.json");
					if (fileSize <= 0 || fileSize > 8388608)
					{
						ProtectCloud();
						return;
					}
					byte[] array = new byte[fileSize];
					if (SteamRemoteStorage.FileRead("cosmetics/skin_inventory_v1.json", array, fileSize) != fileSize)
					{
						return;
					}
					SkinInventoryDocument skinInventoryDocument = ReadDocument(array);
					if (skinInventoryDocument == null || !skinInventoryDocument.Validate(document.account))
					{
						ProtectCloud();
						return;
					}
					obj = SkinInventoryDocument.Merge(document, skinInventoryDocument);
				}
				string text = JsonUtility.ToJson(document);
				string text2 = JsonUtility.ToJson(obj);
				bool flag = text2 != text;
				if (flag)
				{
					SkinInventoryDocument.SaveAtomic(path, obj);
					document = obj;
					Changed?.Invoke();
				}
				if (cloudDirty | flag)
				{
					byte[] bytes = Encoding.UTF8.GetBytes(text2);
					int num = (SteamRemoteStorage.FileExists("cosmetics/skin_inventory_v1.json") ? Math.Max(0, SteamRemoteStorage.GetFileSize("cosmetics/skin_inventory_v1.json")) : 0);
					ulong num2 = (ulong)Math.Max(0, bytes.Length - num);
					if (!SteamRemoteStorage.GetQuota(out var _, out var puAvailableBytes) || num2 > puAvailableBytes || !SteamRemoteStorage.FileWrite("cosmetics/skin_inventory_v1.json", bytes, bytes.Length))
					{
						return;
					}
					cloudDirty = false;
				}
				SyncState = SkinSyncState.Synced;
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
			{
				Debug.LogWarning("Skin cloud sync will retry: " + ex.Message);
			}
		}

		private void ProtectCloud()
		{
			protectedData = true;
			SyncState = SkinSyncState.Protected;
		}
	}
}
