using System;
using System.IO;
using System.Threading.Tasks;
using Steamworks;

namespace NeedleInAHaystack
{
	internal sealed class SteamCampaignCloudStorage : ICampaignCloudStorage
	{
		internal const string CloudFile = "campaign/campaign-save-slots-v1.json.gz";

		private readonly SteamLobbySessionAdapter adapter;

		private readonly ulong account;

		private CallResult<RemoteStorageFileWriteAsyncComplete_t> writeCallback;

		private TaskCompletionSource<bool> pendingWrite;

		public bool Available
		{
			get
			{
				if (adapter != null && adapter.IsAvailable && SteamUser.GetSteamID().m_SteamID == account && SteamRemoteStorage.IsCloudEnabledForAccount())
				{
					return SteamRemoteStorage.IsCloudEnabledForApp();
				}
				return false;
			}
		}

		public SteamCampaignCloudStorage(SteamLobbySessionAdapter adapter, ulong account)
		{
			this.adapter = adapter;
			this.account = account;
		}

		public byte[] Read()
		{
			if (!Available)
			{
				throw new IOException("Steam Cloud is unavailable.");
			}
			if (!SteamRemoteStorage.FileExists("campaign/campaign-save-slots-v1.json.gz"))
			{
				return null;
			}
			int fileSize = SteamRemoteStorage.GetFileSize("campaign/campaign-save-slots-v1.json.gz");
			if (fileSize <= 0 || fileSize > 100663296)
			{
				throw new InvalidDataException("Cloud save has an unsupported size.");
			}
			byte[] array = new byte[fileSize];
			if (SteamRemoteStorage.FileRead("campaign/campaign-save-slots-v1.json.gz", array, fileSize) != fileSize)
			{
				throw new IOException("Steam Cloud returned an incomplete save.");
			}
			return array;
		}

		private bool CanWrite(byte[] bytes)
		{
			if (!Available || bytes == null || bytes.Length > 100663296)
			{
				return false;
			}
			int num = (SteamRemoteStorage.FileExists("campaign/campaign-save-slots-v1.json.gz") ? Math.Max(0, SteamRemoteStorage.GetFileSize("campaign/campaign-save-slots-v1.json.gz")) : 0);
			if (SteamRemoteStorage.GetQuota(out var _, out var puAvailableBytes))
			{
				return (ulong)Math.Max(0, bytes.Length - num) <= puAvailableBytes;
			}
			return false;
		}

		public Task<bool> WriteAsync(byte[] bytes)
		{
			if (pendingWrite != null && !pendingWrite.Task.IsCompleted)
			{
				throw new InvalidOperationException("A Cloud write is already pending.");
			}
			if (!CanWrite(bytes))
			{
				return Task.FromResult(result: false);
			}
			SteamAPICall_t steamAPICall_t = SteamRemoteStorage.FileWriteAsync("campaign/campaign-save-slots-v1.json.gz", bytes, (uint)bytes.Length);
			if (steamAPICall_t == SteamAPICall_t.Invalid)
			{
				return Task.FromResult(result: false);
			}
			pendingWrite = new TaskCompletionSource<bool>();
			if (writeCallback == null)
			{
				writeCallback = CallResult<RemoteStorageFileWriteAsyncComplete_t>.Create((RemoteStorageFileWriteAsyncComplete_t result, bool failed) =>
				{
					pendingWrite?.TrySetResult(!failed && result.m_eResult == EResult.k_EResultOK);
				});
			}
			writeCallback.Set(steamAPICall_t);
			return pendingWrite.Task;
		}

		public bool WriteOnShutdown(byte[] bytes)
		{
			if ((pendingWrite == null || pendingWrite.Task.IsCompleted) && CanWrite(bytes))
			{
				return SteamRemoteStorage.FileWrite("campaign/campaign-save-slots-v1.json.gz", bytes, bytes.Length);
			}
			return false;
		}
	}
}
