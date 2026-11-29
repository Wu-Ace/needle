using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NeedleInAHaystack.Gameplay;
using Steamworks;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class SteamLeaderboardService : MonoBehaviour
	{
		internal readonly struct ModeUploadRequest
		{
			public string Board { get; }

			public bool Timed { get; }

			public bool Ascending { get; }

			public bool Encoded { get; }

			public long Total { get; }

			public int Score { get; }

			public int[] Details { get; }

			public ModeUploadRequest(string board, bool timed, bool encoded, long total, int version)
			{
				bool flag = encoded && !timed;
				Board = board;
				Timed = timed;
				Ascending = timed;
				Encoded = flag;
				Total = total;
				Score = UploadScore(flag, total);
				Details = UploadDetails(flag ? total : (-1), version);
			}

			public override string ToString()
			{
				return string.Format("\"{0}\" ({1}, {2}): KeepBest score {3}", Board, Ascending ? "ascending" : "descending", Timed ? "milliseconds" : "numeric", Score) + (Encoded ? $" (total {Total:N0} encoded)" : string.Empty) + ", details [" + string.Join(", ", Details) + "]";
			}
		}

		private sealed class ModeBoard : IDisposable
		{
			public readonly List<Entry> Entries = new List<Entry>();

			public string Status = "Ready";

			public int OwnRank;

			public bool Refresh;

			public bool FindOnly;

			public float Retry;

			private readonly SteamLeaderboardService owner;

			private readonly string name;

			private readonly string path;

			private readonly bool timed;

			private readonly bool encoded;

			private readonly HayHarvestProgress progress;

			private bool dirty;

			private float saveAt;

			private float requestDeadline;

			private bool waitingForUpload;

			private bool syncingScore;

			private bool lastRequestFailed;

			private int best = -1;

			private string[] mergeSources;

			private string mergeDirectory;

			private string mergeAccount;

			private int[] mergeDivisors;

			private int[] mergeGroups;

			private long[] mergeValues;

			private long[] mergeScores;

			private double centsRemainder;

			private int mergeStep;

			private long floor;

			private SteamLeaderboard_t handle;

			private SteamLeaderboard_t mergeHandle;

			private CallResult<LeaderboardFindResult_t> find;

			private CallResult<LeaderboardFindResult_t> mergeFind;

			private CallResult<LeaderboardScoresDownloaded_t> download;

			private CallResult<LeaderboardScoresDownloaded_t> own;

			private CallResult<LeaderboardScoresDownloaded_t> rankDownload;

			private CallResult<LeaderboardScoresDownloaded_t> mergeOwn;

			private CallResult<LeaderboardScoresDownloaded_t> mergeSelf;

			private readonly int[] details = new int[4];

			public bool Busy { get; private set; }

			public bool DisplayLoading
			{
				get
				{
					if (!lastRequestFailed)
					{
						if (!Refresh)
						{
							if (Busy)
							{
								return !syncingScore;
							}
							return false;
						}
						return true;
					}
					return false;
				}
			}

			private bool NeedsMerge
			{
				get
				{
					if (mergeSources != null && progress != null && !progress.ReadOnly)
					{
						return progress.mergedSizeBoards == 0;
					}
					return false;
				}
			}

			private bool HasUpload
			{
				get
				{
					if (progress != null && !progress.ReadOnly)
					{
						if (progress.pending <= 0)
						{
							if (encoded)
							{
								return floor > progress.Total;
							}
							return false;
						}
						return true;
					}
					return false;
				}
			}

			public void RaiseTo(long total)
			{
				if (encoded && !timed && progress != null && !progress.ReadOnly)
				{
					floor = Math.Max(floor, Math.Clamp(total, 0L, progress.Limit));
				}
			}

			public void MergeFrom(string[] sources, string directory, string account, LeaderboardMetric metric)
			{
				if (!timed && sources != null && sources.Length != 0)
				{
					mergeSources = sources;
					mergeDirectory = directory;
					mergeAccount = account;
					mergeDivisors = new int[sources.Length];
					mergeGroups = new int[sources.Length];
					mergeValues = new long[sources.Length];
					mergeScores = new long[sources.Length];
					for (int i = 0; i < sources.Length; i++)
					{
						mergeDivisors[i] = Math.Max(1, ModeLeaderboardPolicy.MergeDivisor(metric, sources[i]));
						mergeGroups[i] = ModeLeaderboardPolicy.MergeGroup(metric, sources.Length, i);
					}
				}
			}

			internal static long CombineMerged(long[] values, int[] groups)
			{
				Dictionary<int, long> dictionary = new Dictionary<int, long>();
				long val = 0L;
				for (int i = 0; i < values.Length; i++)
				{
					if (groups[i] < 0)
					{
						val = Math.Max(val, values[i]);
					}
					else
					{
						dictionary[groups[i]] = (dictionary.TryGetValue(groups[i], out var value) ? Math.Max(value, values[i]) : values[i]);
					}
				}
				long num = 0L;
				foreach (long value2 in dictionary.Values)
				{
					num += value2;
				}
				return Math.Max(val, num);
			}

			public void AddCents(double cents)
			{
				if (cents > 0.0 && !progress.ReadOnly)
				{
					centsRemainder += cents;
					double num = Math.Floor(centsRemainder / 100.0);
					if (!(num < 1.0))
					{
						centsRemainder -= num * 100.0;
						Add((long)Math.Min(1E+18, num));
					}
				}
			}

			public ModeBoard(SteamLeaderboardService owner, string name, string path, string account, bool timed)
				: this(owner, name, path, account, timed, encoded: false)
			{
			}

			public ModeBoard(SteamLeaderboardService owner, string name, string path, string account, bool timed, bool encoded)
			{
				this.owner = owner;
				this.name = name;
				this.path = path;
				this.timed = timed;
				this.encoded = encoded && !timed;
				progress = (this.encoded ? HayHarvestProgress.LoadWide(path, account) : HayHarvestProgress.Load(path, account));
				if (timed && progress.pendingBestMilliseconds > 0)
				{
					best = progress.pendingBestMilliseconds;
				}
			}

			public void Add(long score)
			{
				if (timed && !progress.ReadOnly)
				{
					progress.AddBest((int)Math.Clamp(score, 1L, 2147483647L));
					best = progress.pendingBestMilliseconds;
					dirty = true;
					Save();
				}
				else if (!progress.ReadOnly)
				{
					progress.Add(score);
					dirty = true;
				}
			}

			public bool Save()
			{
				if (!dirty)
				{
					return true;
				}
				if (!progress.Save(path))
				{
					saveAt = Time.unscaledTime + 15f;
					return false;
				}
				dirty = false;
				saveAt = Time.unscaledTime + 15f;
				return true;
			}

			private void End(bool failed = false)
			{
				Busy = false;
				waitingForUpload = false;
				syncingScore = false;
				lastRequestFailed = failed;
				Retry = Time.unscaledTime + (float)((!failed) ? 1 : 30);
				if (failed)
				{
					Status = "Steam leaderboard request failed due to an I/O error.";
				}
				owner.NotifyChanged();
			}

			public void Tick()
			{
				if (dirty && Time.unscaledTime >= saveAt)
				{
					Save();
				}
				if (Busy && !waitingForUpload && Time.unscaledTime >= requestDeadline)
				{
					find?.Cancel();
					own?.Cancel();
					download?.Cancel();
					rankDownload?.Cancel();
					mergeFind?.Cancel();
					mergeOwn?.Cancel();
					mergeSelf?.Cancel();
					Refresh = true;
					End(failed: true);
				}
				if ((timed && dirty) || Busy || Time.unscaledTime < Retry || (!Refresh && best < 0 && !NeedsMerge && !HasUpload))
				{
					return;
				}
				Busy = true;
				lastRequestFailed = false;
				syncingScore = false;
				requestDeadline = Time.unscaledTime + 30f;
				if (handle.m_SteamLeaderboard == 0L)
				{
					syncingScore = !Refresh && (timed ? (best > 0) : HasUpload);
					if (find == null)
					{
						find = CallResult<LeaderboardFindResult_t>.Create((LeaderboardFindResult_t r, bool failed) =>
						{
							if (!failed && r.m_bLeaderboardFound != 0)
							{
								handle = r.m_hSteamLeaderboard;
							}
							if (FindOnly && !failed && r.m_bLeaderboardFound == 0)
							{
								Refresh = false;
								Entries.Clear();
								Status = "Ready";
								End();
								Retry = Time.unscaledTime + 60f;
							}
							else
							{
								End(failed || r.m_bLeaderboardFound == 0);
							}
						});
					}
					find.Set(FindOnly ? SteamUserStats.FindLeaderboard(name) : SteamUserStats.FindOrCreateLeaderboard(name, timed ? ELeaderboardSortMethod.k_ELeaderboardSortMethodAscending : ELeaderboardSortMethod.k_ELeaderboardSortMethodDescending, (!timed) ? ELeaderboardDisplayType.k_ELeaderboardDisplayTypeNumeric : ELeaderboardDisplayType.k_ELeaderboardDisplayTypeTimeMilliSeconds));
				}
				else if (Refresh)
				{
					Refresh = false;
					if (download == null)
					{
						download = CallResult<LeaderboardScoresDownloaded_t>.Create((LeaderboardScoresDownloaded_t r, bool failed) =>
						{
							if (failed || r.m_hSteamLeaderboard != handle)
							{
								End(failed: true);
							}
							else
							{
								Entries.Clear();
								for (int i = 0; i < Math.Min(100, r.m_cEntryCount); i++)
								{
									if (ReadEntry(r.m_hSteamLeaderboardEntries, i, out var entry, out var score))
									{
										Entries.Add(new Entry(entry.m_nGlobalRank, entry.m_steamIDUser.m_SteamID, SteamFriends.GetFriendPersonaName(entry.m_steamIDUser), score, entry.m_steamIDUser == SteamUser.GetSteamID()));
									}
								}
								if (encoded)
								{
									OrderTiesByExactTotal(Entries);
								}
								Status = "Ready";
								requestDeadline = Time.unscaledTime + 30f;
								if (rankDownload == null)
								{
									rankDownload = CallResult<LeaderboardScoresDownloaded_t>.Create((LeaderboardScoresDownloaded_t mine, bool rankFailed) =>
									{
										if (rankFailed || mine.m_hSteamLeaderboard != handle)
										{
											OwnRank = 0;
											End(failed: true);
										}
										else
										{
											OwnRank = -1;
											for (int j = 0; j < mine.m_cEntryCount; j++)
											{
												if (SteamUserStats.GetDownloadedLeaderboardEntry(mine.m_hSteamLeaderboardEntries, j, out var pLeaderboardEntry, Array.Empty<int>(), 0) && pLeaderboardEntry.m_steamIDUser == SteamUser.GetSteamID())
												{
													OwnRank = pLeaderboardEntry.m_nGlobalRank;
												}
											}
											End();
										}
									});
								}
								rankDownload.Set(SteamUserStats.DownloadLeaderboardEntriesForUsers(handle, new CSteamID[1] { SteamUser.GetSteamID() }, 1));
							}
						});
					}
					download.Set(SteamUserStats.DownloadLeaderboardEntries(handle, ELeaderboardDataRequest.k_ELeaderboardDataRequestGlobal, 1, 100));
				}
				else if (NeedsMerge)
				{
					syncingScore = true;
					MergeNext();
				}
				else if (timed && best > 0)
				{
					syncingScore = true;
					Send(best);
				}
				else if (!timed && HasUpload)
				{
					syncingScore = true;
					if (own == null)
					{
						own = CallResult<LeaderboardScoresDownloaded_t>.Create((LeaderboardScoresDownloaded_t r, bool failed) =>
						{
							if (failed || r.m_hSteamLeaderboard != handle)
							{
								End(failed: true);
							}
							else
							{
								long remote = 0L;
								for (int i = 0; i < r.m_cEntryCount; i++)
								{
									if (!ReadEntry(r.m_hSteamLeaderboardEntries, i, out var entry, out var score))
									{
										End(failed: true);
										return;
									}
									if (entry.m_steamIDUser == SteamUser.GetSteamID())
									{
										remote = score;
									}
								}
								progress.Reconcile(remote);
								dirty = true;
								if (progress.pending == 0L && floor <= progress.Total)
								{
									Save();
									End();
								}
								else
								{
									long total = progress.BeginUploadAtLeast(floor);
									dirty = true;
									if (Save())
									{
										Send(total);
									}
									else
									{
										End(failed: true);
									}
								}
							}
						});
					}
					own.Set(SteamUserStats.DownloadLeaderboardEntriesForUsers(handle, new CSteamID[1] { SteamUser.GetSteamID() }, 1));
				}
				else
				{
					End();
				}
			}

			private void MergeNext()
			{
				if (mergeStep < mergeSources.Length)
				{
					if (mergeFind == null)
					{
						mergeFind = CallResult<LeaderboardFindResult_t>.Create((LeaderboardFindResult_t r, bool failed) =>
						{
							if (failed)
							{
								End(failed: true);
							}
							else if (r.m_bLeaderboardFound == 0 || r.m_hSteamLeaderboard.m_SteamLeaderboard == 0L)
							{
								mergeStep++;
								End();
							}
							else
							{
								mergeHandle = r.m_hSteamLeaderboard;
								requestDeadline = Time.unscaledTime + 30f;
								if (mergeOwn == null)
								{
									mergeOwn = CallResult<LeaderboardScoresDownloaded_t>.Create((LeaderboardScoresDownloaded_t mine, bool ownFailed) =>
									{
										if (ownFailed || mine.m_hSteamLeaderboard != mergeHandle)
										{
											End(failed: true);
										}
										else
										{
											for (int i = 0; i < mine.m_cEntryCount; i++)
											{
												if (SteamUserStats.GetDownloadedLeaderboardEntry(mine.m_hSteamLeaderboardEntries, i, out var pLeaderboardEntry, Array.Empty<int>(), 0) && pLeaderboardEntry.m_steamIDUser == SteamUser.GetSteamID())
												{
													mergeScores[mergeStep] = Math.Max(0, pLeaderboardEntry.m_nScore);
													mergeValues[mergeStep] = mergeScores[mergeStep] / mergeDivisors[mergeStep];
												}
											}
											mergeStep++;
											End();
										}
									});
								}
								mergeOwn.Set(SteamUserStats.DownloadLeaderboardEntriesForUsers(mergeHandle, new CSteamID[1] { SteamUser.GetSteamID() }, 1));
							}
						});
					}
					mergeFind.Set(SteamUserStats.FindLeaderboard(mergeSources[mergeStep]));
					return;
				}
				if (mergeSelf == null)
				{
					mergeSelf = CallResult<LeaderboardScoresDownloaded_t>.Create((LeaderboardScoresDownloaded_t mine, bool failed) =>
					{
						if (failed || mine.m_hSteamLeaderboard != handle)
						{
							End(failed: true);
						}
						else
						{
							int num = 0;
							for (int i = 0; i < mine.m_cEntryCount; i++)
							{
								if (SteamUserStats.GetDownloadedLeaderboardEntry(mine.m_hSteamLeaderboardEntries, i, out var pLeaderboardEntry, Array.Empty<int>(), 0) && pLeaderboardEntry.m_steamIDUser == SteamUser.GetSteamID())
								{
									num = pLeaderboardEntry.m_nScore;
								}
							}
							long num2 = ((num > 0) ? 0 : CombineMerged(mergeValues, mergeGroups));
							int num3 = Array.IndexOf(mergeGroups, -1);
							bool flag = num3 >= 0 && HayHarvestProgress.Load(Path.Combine(mergeDirectory, FileName(mergeSources[num3]) + ".json"), mergeAccount).mergedSizeBoards != 0;
							for (int j = 0; j < mergeSources.Length; j++)
							{
								if (!flag || mergeGroups[j] < 0)
								{
									HayHarvestProgress hayHarvestProgress = HayHarvestProgress.Load(Path.Combine(mergeDirectory, FileName(mergeSources[j]) + ".json"), mergeAccount);
									if (!hayHarvestProgress.ReadOnly)
									{
										hayHarvestProgress.Reconcile(mergeScores[j]);
										num2 += hayHarvestProgress.pending / mergeDivisors[j];
									}
								}
							}
							if (num2 > 0)
							{
								progress.Add(num2);
							}
							progress.mergedSizeBoards = 1;
							dirty = true;
							if (Save())
							{
								End();
							}
							else
							{
								End(failed: true);
							}
						}
					});
				}
				mergeSelf.Set(SteamUserStats.DownloadLeaderboardEntriesForUsers(handle, new CSteamID[1] { SteamUser.GetSteamID() }, 1));
			}

			private bool ReadEntry(SteamLeaderboardEntries_t entries, int index, out LeaderboardEntry_t entry, out long score)
			{
				if (!encoded)
				{
					bool downloadedLeaderboardEntry = SteamUserStats.GetDownloadedLeaderboardEntry(entries, index, out entry, Array.Empty<int>(), 0);
					score = entry.m_nScore;
					return downloadedLeaderboardEntry;
				}
				Array.Clear(details, 0, details.Length);
				bool downloadedLeaderboardEntry2 = SteamUserStats.GetDownloadedLeaderboardEntry(entries, index, out entry, details, details.Length);
				score = LeaderboardScoreEncoding.Exact(entry.m_nScore, details, entry.m_cDetails);
				return downloadedLeaderboardEntry2;
			}

			private void Send(long total)
			{
				waitingForUpload = true;
				int score = UploadScore(encoded, total);
				owner.QueueLeaderboardUpload(handle, score, (LeaderboardScoreUploaded_t r, bool failed) =>
				{
					if (!failed && r.m_bSuccess != 0)
					{
						if (timed)
						{
							progress.AcknowledgeBest(score);
							best = ((progress.pendingBestMilliseconds > 0) ? progress.pendingBestMilliseconds : (-1));
							dirty = true;
							Save();
						}
						else
						{
							progress.Acknowledge(encoded ? total : r.m_nScore);
							dirty = true;
							Save();
						}
						if (owner.selectedModeBoard == this || owner.worldHayBoard == this)
						{
							Refresh = true;
						}
					}
					End(failed || r.m_bSuccess == 0);
				}, owner.worldHayBoard == this, encoded ? total : (-1));
			}

			internal static void OrderTiesByExactTotal(List<Entry> entries)
			{
				for (int i = 1; i < entries.Count; i++)
				{
					int num = i;
					while (num > 0 && entries[num].Score > entries[num - 1].Score)
					{
						Entry entry = entries[num - 1];
						Entry entry2 = entries[num];
						entries[num - 1] = new Entry(entry.Rank, entry2.SteamId, entry2.PlayerName, entry2.Score, entry2.IsLocal);
						entries[num] = new Entry(entry2.Rank, entry.SteamId, entry.PlayerName, entry.Score, entry.IsLocal);
						num--;
					}
				}
			}

			public void Dispose()
			{
				Save();
				find?.Dispose();
				download?.Dispose();
				own?.Dispose();
				rankDownload?.Dispose();
				mergeFind?.Dispose();
				mergeOwn?.Dispose();
				mergeSelf?.Dispose();
			}
		}

		public readonly struct Entry
		{
			public int Rank { get; }

			public ulong SteamId { get; }

			public string PlayerName { get; }

			public long Score { get; }

			public int Milliseconds => (int)Math.Min(2147483647L, Score);

			public bool IsLocal { get; }

			public Entry(int rank, ulong steamId, string playerName, long score, bool isLocal)
			{
				Rank = rank;
				SteamId = steamId;
				PlayerName = playerName ?? string.Empty;
				Score = Math.Max(0L, score);
				IsLocal = isLocal;
			}
		}

		public const string HayCollectedLeaderboardName = "most_hay_collected_lifetime_v1";

		private readonly List<Entry> hayEntries = new List<Entry>(100);

		private string hayStatus = "Ready";

		private HayHarvestProgress hayProgress;

		private string hayProgressPath;

		private bool hayRefreshQueued;

		private bool hayFinding;

		private bool hayDownloading;

		private bool hayReadingOwn;

		private bool hayUploading;

		private bool hayDirty;

		private float nextHaySyncAt;

		private float nextHaySaveAt;

		private SteamLeaderboard_t hayLeaderboard;

		private CallResult<LeaderboardFindResult_t> hayFindResult;

		private CallResult<LeaderboardScoresDownloaded_t> hayGlobalResult;

		private CallResult<LeaderboardScoresDownloaded_t> hayOwnResult;

		private CallResult<LeaderboardScoreUploaded_t> hayUploadResult;

		public const string HayClearTimeLeaderboardName = "fastest_haystack_clear_time_ms_v1";

		private readonly List<Entry> clearEntries = new List<Entry>(100);

		private string clearStatus = "Ready";

		private bool clearFinding;

		private bool clearDownloading;

		private bool clearUploading;

		private bool clearRefresh;

		private int clearQueuedScore = -1;

		private int clearUploadingScore = -1;

		private float clearRetryAt;

		private SteamLeaderboard_t clearLeaderboard;

		private CallResult<LeaderboardFindResult_t> clearFindResult;

		private CallResult<LeaderboardScoresDownloaded_t> clearDownloadResult;

		private CallResult<LeaderboardScoreUploaded_t> clearUploadResult;

		private readonly Dictionary<string, ModeBoard> modeBoards = new Dictionary<string, ModeBoard>();

		private ModeBoard selectedModeBoard;

		private string modeAccount;

		private ModeBoard worldHayBoard;

		public const string MoneyEarnedLeaderboardName = "most_money_earned_lifetime_v1";

		private readonly List<Entry> moneyEntries = new List<Entry>(100);

		private string moneyStatus = "Ready";

		private HayHarvestProgress moneyProgress;

		private string moneyProgressPath;

		private bool moneyRefreshQueued;

		private bool moneyFinding;

		private bool moneyDownloading;

		private bool moneyReadingOwn;

		private bool moneyUploading;

		private bool moneyDirty;

		private float nextMoneySyncAt;

		private float nextMoneySaveAt;

		private SteamLeaderboard_t moneyLeaderboard;

		private CallResult<LeaderboardFindResult_t> moneyFindResult;

		private CallResult<LeaderboardScoresDownloaded_t> moneyGlobalResult;

		private CallResult<LeaderboardScoresDownloaded_t> moneyOwnResult;

		private CallResult<LeaderboardScoreUploaded_t> moneyUploadResult;

		private HayHarvestProgress completionTimeProgress;

		private HayHarvestProgress clearTimeProgress;

		private string completionTimePath;

		private string clearTimePath;

		private string timedAccount;

		private readonly List<Action> leaderboardUploads = new List<Action>();

		private readonly LeaderboardUploadGate leaderboardUploadGate = new LeaderboardUploadGate();

		private CallResult<LeaderboardScoreUploaded_t> serializedUpload;

		private Action<LeaderboardScoreUploaded_t, bool> activeUploadCompletion;

		private double uploadDeadline;

		public const string CompletionTimeLeaderboardName = "fastest_completion_time_ms_v1";

		private const int GlobalEntryCount = 100;

		[SerializeField]
		private SteamLobbySessionAdapter steamLobby;

		[SerializeField]
		private string statusMessage = "Steam leaderboard is waiting for Steam";

		private readonly List<Entry> entries = new List<Entry>(100);

		private bool queuedRefresh;

		private int queuedScoreMilliseconds = -1;

		private bool resolvingLeaderboard;

		private bool downloading;

		private bool uploading;

		private SteamLeaderboard_t leaderboard;

		private CallResult<LeaderboardFindResult_t> findResult;

		private CallResult<LeaderboardScoresDownloaded_t> downloadResult;

		private CallResult<LeaderboardScoreUploaded_t> uploadResult;

		public bool ShowingHay { get; private set; }

		private bool HayBusy
		{
			get
			{
				if (!hayFinding && !hayDownloading && !hayReadingOwn)
				{
					return hayUploading;
				}
				return true;
			}
		}

		private static bool TransientHarvest => CampaignProgressService.Instance?.IsTransientSmokeRun ?? false;

		public bool ShowingHayClear { get; private set; }

		private bool ClearBusy
		{
			get
			{
				if (!clearFinding && !clearDownloading)
				{
					return clearUploading;
				}
				return true;
			}
		}

		public LeaderboardGameMode SelectedMode { get; private set; }

		public LeaderboardMetric SelectedMetric { get; private set; }

		public int SelectedHaystackSize { get; private set; } = 2;

		public int SelectedCrewSize => SelectedHaystackSize;

		public bool SelectedMultiMap => SelectedMode == LeaderboardGameMode.MultiHaystacks;

		public bool UsesModeBoards => true;

		public bool ShowingCount => !ModeLeaderboardPolicy.Timed(SelectedMetric);

		public bool SelectedModeHasSizes => ModeLeaderboardPolicy.SplitsBySize(SelectedMode, SelectedMetric);

		public string SelectedBoardName => ModeLeaderboardPolicy.Name(SelectedMode, SelectedMetric, SelectedHaystackSize);

		public bool ShowingMoney { get; private set; }

		private bool MoneyBusy
		{
			get
			{
				if (!moneyFinding && !moneyDownloading && !moneyReadingOwn)
				{
					return moneyUploading;
				}
				return true;
			}
		}

		public IReadOnlyList<Entry> Entries
		{
			get
			{
				if (!UsesModeBoards)
				{
					return ShowingHayClear ? clearEntries : (ShowingMoney ? moneyEntries : (ShowingHay ? hayEntries : entries));
				}
				IReadOnlyList<Entry> readOnlyList = selectedModeBoard?.Entries;
				return readOnlyList ?? Array.Empty<Entry>();
			}
		}

		public string StatusMessage
		{
			get
			{
				if (!UsesModeBoards)
				{
					if (!ShowingHayClear)
					{
						if (!ShowingMoney)
						{
							if (!ShowingHay)
							{
								return statusMessage;
							}
							return hayStatus;
						}
						return moneyStatus;
					}
					return clearStatus;
				}
				return selectedModeBoard?.Status ?? statusMessage;
			}
		}

		public bool IsLoadingDisplay
		{
			get
			{
				if (!IsBusy)
				{
					if (UsesModeBoards)
					{
						if (selectedModeBoard != null)
						{
							return selectedModeBoard.DisplayLoading;
						}
						return true;
					}
					return false;
				}
				return true;
			}
		}

		public bool IsBusy
		{
			get
			{
				if (!UsesModeBoards)
				{
					if (!ShowingHayClear)
					{
						if (!ShowingMoney)
						{
							if (!ShowingHay)
							{
								if (!resolvingLeaderboard && !downloading)
								{
									return uploading;
								}
								return true;
							}
							return HayBusy;
						}
						return MoneyBusy;
					}
					return ClearBusy;
				}
				return selectedModeBoard?.Busy ?? false;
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

		internal static bool CanRecordLocalGameplayScore
		{
			get
			{
				NetworkManager singleton = NetworkManager.Singleton;
				if (singleton != null && singleton.IsListening && singleton.LocalClient?.PlayerObject != null && singleton.LocalClient.PlayerObject.IsSpawned && !HaystackDirector.StreamerSessionBlocksRecords)
				{
					return !RoyaleSession.IsActive;
				}
				return false;
			}
		}

		private ModeBoard RoyaleWinsBoard => GetModeBoard(LeaderboardGameMode.Royale, LeaderboardMetric.Wins, 1, multi: false);

		public IReadOnlyList<Entry> RoyaleWinsEntries
		{
			get
			{
				IReadOnlyList<Entry> readOnlyList = RoyaleWinsBoard?.Entries;
				return readOnlyList ?? Array.Empty<Entry>();
			}
		}

		public int RoyaleWinsRank => RoyaleWinsBoard?.OwnRank ?? 0;

		public string RoyaleWinsStatus
		{
			get
			{
				ModeBoard royaleWinsBoard = RoyaleWinsBoard;
				if (royaleWinsBoard == null)
				{
					return "Steam leaderboard is waiting for Steam";
				}
				if (!royaleWinsBoard.DisplayLoading)
				{
					return royaleWinsBoard.Status;
				}
				return "Loading wins...";
			}
		}

		internal static event Action<string, LeaderboardMetric, double> TransientScoreRouted;

		public event Action Changed;

		public void SelectHayLeaderboard(bool hay)
		{
			ShowingHayClear = false;
			ShowingHay = hay;
			ShowingMoney = false;
			RefreshGlobal();
			NotifyChanged();
		}

		public void RecordCollectedHay(int count)
		{
			if (CanRecordLocalGameplayScore && count > 0 && !TransientHarvest && IsAvailable)
			{
				EnsureHayAccount();
				if (hayProgress != null && !hayProgress.ReadOnly)
				{
					hayProgress.Add(count);
					hayDirty = true;
				}
			}
		}

		private void EnsureHayAccount()
		{
			if (IsAvailable && !TransientHarvest)
			{
				string text = "steam_" + steamLobby.SteamAppId + "_" + SteamUser.GetSteamID().m_SteamID;
				if (!(hayProgress?.account == text))
				{
					SaveHayProgress();
					hayProgressPath = Path.Combine(global::RecoveryIsolation.PersistentDataPath, "Profiles", text, "hay-harvest.json");
					hayProgress = HayHarvestProgress.Load(hayProgressPath, text);
					nextHaySyncAt = 0f;
				}
			}
		}

		private void SaveHayProgress()
		{
			if (hayProgress != null && !hayProgress.ReadOnly && hayDirty && !TransientHarvest)
			{
				if (hayProgress.Save(hayProgressPath))
				{
					hayDirty = false;
				}
				nextHaySaveAt = Time.unscaledTime + 2f;
			}
		}

		private void OnApplicationQuit()
		{
			SaveModeBoards();
			SaveHayProgress();
			SaveMoneyProgress();
		}

		private void OnApplicationPause(bool paused)
		{
			if (paused)
			{
				SaveModeBoards();
				SaveHayProgress();
				SaveMoneyProgress();
			}
		}

		private void UpdateHayLeaderboard()
		{
			EnsureHayAccount();
			if (hayDirty && Time.unscaledTime >= nextHaySaveAt)
			{
				SaveHayProgress();
			}
			if (hayLeaderboard.m_SteamLeaderboard == 0L)
			{
				if (!hayRefreshQueued)
				{
					HayHarvestProgress hayHarvestProgress = hayProgress;
					if (hayHarvestProgress == null || hayHarvestProgress.pending <= 0)
					{
						return;
					}
				}
				if (!hayFinding && Time.unscaledTime >= nextHaySyncAt)
				{
					ResolveHayLeaderboard();
				}
			}
			else
			{
				if (hayRefreshQueued && !hayDownloading)
				{
					DownloadHayEntries();
				}
				if (hayProgress != null && !hayProgress.ReadOnly && hayProgress.pending > 0 && !hayReadingOwn && !hayUploading && Time.unscaledTime >= nextHaySyncAt)
				{
					ReadOwnHayScore();
				}
			}
		}

		private void RefreshHayLeaderboard()
		{
			hayEntries.Clear();
			hayRefreshQueued = true;
			if (!IsAvailable)
			{
				RefreshAvailabilityStatus();
				hayStatus = statusMessage;
			}
			else
			{
				hayStatus = "Connecting to Steam leaderboard...";
				nextHaySyncAt = 0f;
			}
			NotifyChanged();
		}

		private void DisposeHayLeaderboard()
		{
			SaveHayProgress();
			hayFindResult?.Dispose();
			hayGlobalResult?.Dispose();
			hayOwnResult?.Dispose();
			hayUploadResult?.Dispose();
		}

		private void ResolveHayLeaderboard()
		{
			hayFinding = true;
			if (hayFindResult == null)
			{
				hayFindResult = CallResult<LeaderboardFindResult_t>.Create((LeaderboardFindResult_t result, bool failure) =>
				{
					hayFinding = false;
					nextHaySyncAt = Time.unscaledTime + 30f;
					if (failure || result.m_bLeaderboardFound == 0 || result.m_hSteamLeaderboard.m_SteamLeaderboard == 0L)
					{
						hayStatus = "Steam leaderboard request failed due to an I/O error.";
						NotifyChanged();
					}
					else
					{
						hayLeaderboard = result.m_hSteamLeaderboard;
						if (hayRefreshQueued)
						{
							DownloadHayEntries();
						}
						if (hayProgress != null && !hayProgress.ReadOnly)
						{
							ReadOwnHayScore();
						}
					}
				});
			}
			hayFindResult.Set(SteamUserStats.FindOrCreateLeaderboard("most_hay_collected_lifetime_v1", ELeaderboardSortMethod.k_ELeaderboardSortMethodDescending, ELeaderboardDisplayType.k_ELeaderboardDisplayTypeNumeric));
		}

		private void ReadOwnHayScore()
		{
			hayReadingOwn = true;
			if (hayOwnResult == null)
			{
				hayOwnResult = CallResult<LeaderboardScoresDownloaded_t>.Create((LeaderboardScoresDownloaded_t result, bool failure) =>
				{
					hayReadingOwn = false;
					nextHaySyncAt = Time.unscaledTime + 30f;
					if (!failure && !(result.m_hSteamLeaderboard != hayLeaderboard))
					{
						int num = 0;
						for (int i = 0; i < result.m_cEntryCount; i++)
						{
							if (!SteamUserStats.GetDownloadedLeaderboardEntry(result.m_hSteamLeaderboardEntries, i, out var pLeaderboardEntry, Array.Empty<int>(), 0))
							{
								return;
							}
							if (pLeaderboardEntry.m_steamIDUser == SteamUser.GetSteamID())
							{
								num = Math.Max(num, pLeaderboardEntry.m_nScore);
							}
						}
						hayProgress.Reconcile(num);
						hayDirty = true;
						SaveHayProgress();
						if (!hayDirty && hayProgress.pending > 0)
						{
							UploadHayScore();
						}
					}
				});
			}
			hayOwnResult.Set(SteamUserStats.DownloadLeaderboardEntriesForUsers(hayLeaderboard, new CSteamID[1] { SteamUser.GetSteamID() }, 1));
		}

		private void UploadHayScore()
		{
			int score = (int)hayProgress.BeginUpload();
			hayDirty = true;
			SaveHayProgress();
			if (hayDirty)
			{
				return;
			}
			hayUploading = true;
			QueueLeaderboardUpload(hayLeaderboard, score, (LeaderboardScoreUploaded_t result, bool failure) =>
			{
				hayUploading = false;
				nextHaySyncAt = Time.unscaledTime + 30f;
				if (!failure && result.m_bSuccess != 0)
				{
					hayProgress.Acknowledge(result.m_nScore);
					hayDirty = true;
					SaveHayProgress();
					if (ShowingHay)
					{
						hayRefreshQueued = true;
					}
				}
				NotifyChanged();
			}, first: false, -1L);
		}

		private void DownloadHayEntries()
		{
			hayRefreshQueued = false;
			hayDownloading = true;
			hayStatus = "Loading hay collection totals...";
			if (hayGlobalResult == null)
			{
				hayGlobalResult = CallResult<LeaderboardScoresDownloaded_t>.Create((LeaderboardScoresDownloaded_t result, bool failure) =>
				{
					hayDownloading = false;
					hayEntries.Clear();
					if (failure || result.m_hSteamLeaderboard != hayLeaderboard)
					{
						hayStatus = "Steam leaderboard download failed due to an I/O error.";
						NotifyChanged();
					}
					else
					{
						CSteamID steamID = SteamUser.GetSteamID();
						for (int i = 0; i < Math.Min(100, result.m_cEntryCount); i++)
						{
							if (SteamUserStats.GetDownloadedLeaderboardEntry(result.m_hSteamLeaderboardEntries, i, out var pLeaderboardEntry, Array.Empty<int>(), 0))
							{
								string text = ((pLeaderboardEntry.m_steamIDUser == steamID) ? SteamFriends.GetPersonaName() : SteamFriends.GetFriendPersonaName(pLeaderboardEntry.m_steamIDUser));
								if (string.IsNullOrWhiteSpace(text) || text == "[unknown]")
								{
									SteamFriends.RequestUserInformation(pLeaderboardEntry.m_steamIDUser, bRequireNameOnly: true);
									text = $"STEAM USER {pLeaderboardEntry.m_steamIDUser.m_SteamID % 100000:00000}";
								}
								hayEntries.Add(new Entry(pLeaderboardEntry.m_nGlobalRank, pLeaderboardEntry.m_steamIDUser.m_SteamID, text, pLeaderboardEntry.m_nScore, pLeaderboardEntry.m_steamIDUser == steamID));
							}
						}
						hayStatus = ((hayEntries.Count == 0) ? "No hay collection totals have been posted yet." : "Ready");
						NotifyChanged();
					}
				});
			}
			hayGlobalResult.Set(SteamUserStats.DownloadLeaderboardEntries(hayLeaderboard, ELeaderboardDataRequest.k_ELeaderboardDataRequestGlobal, 1, 100));
			NotifyChanged();
		}

		public void SelectHayClearLeaderboard()
		{
			ShowingHayClear = true;
			bool showingHay = (ShowingMoney = false);
			ShowingHay = showingHay;
			RefreshGlobal();
		}

		public bool SubmitHayClearTime(double seconds)
		{
			if (!CanRecordLocalGameplayScore || TransientHarvest || double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds <= 0.0)
			{
				return false;
			}
			int num = (int)Math.Clamp(Math.Round(seconds * 1000.0), 1.0, 2147483647.0);
			PersistTimedScore(clear: true, num);
			clearQueuedScore = ((clearQueuedScore < 0) ? num : Math.Min(num, clearQueuedScore));
			return IsAvailable;
		}

		private void RefreshClearLeaderboard()
		{
			clearEntries.Clear();
			clearRefresh = true;
			clearRetryAt = 0f;
			if (!IsAvailable)
			{
				RefreshAvailabilityStatus();
				clearStatus = statusMessage;
			}
			else
			{
				clearStatus = "Connecting to Steam leaderboard...";
			}
			NotifyChanged();
		}

		private void UpdateClearLeaderboard()
		{
			if (Time.unscaledTime < clearRetryAt || TransientHarvest)
			{
				return;
			}
			if (clearLeaderboard.m_SteamLeaderboard == 0L)
			{
				if (!clearFinding && (clearRefresh || clearQueuedScore >= 0))
				{
					clearFinding = true;
					if (clearFindResult == null)
					{
						clearFindResult = CallResult<LeaderboardFindResult_t>.Create(ClearBoardFound);
					}
					clearFindResult.Set(SteamUserStats.FindOrCreateLeaderboard("fastest_haystack_clear_time_ms_v1", ELeaderboardSortMethod.k_ELeaderboardSortMethodAscending, ELeaderboardDisplayType.k_ELeaderboardDisplayTypeTimeMilliSeconds));
				}
				return;
			}
			if (clearQueuedScore >= 0 && !clearUploading)
			{
				clearUploading = true;
				clearUploadingScore = clearQueuedScore;
				clearQueuedScore = -1;
				QueueLeaderboardUpload(clearLeaderboard, clearUploadingScore, ClearScoreUploaded, first: false, -1L);
			}
			if (clearRefresh && !clearDownloading && !clearUploading)
			{
				clearRefresh = false;
				clearDownloading = true;
				if (clearDownloadResult == null)
				{
					clearDownloadResult = CallResult<LeaderboardScoresDownloaded_t>.Create(ClearScoresDownloaded);
				}
				clearDownloadResult.Set(SteamUserStats.DownloadLeaderboardEntries(clearLeaderboard, ELeaderboardDataRequest.k_ELeaderboardDataRequestGlobal, 1, 100));
			}
		}

		private void DisposeClearLeaderboard()
		{
			clearFindResult?.Dispose();
			clearDownloadResult?.Dispose();
			clearUploadResult?.Dispose();
		}

		private void ClearBoardFound(LeaderboardFindResult_t result, bool failed)
		{
			clearFinding = false;
			if (failed || result.m_bLeaderboardFound == 0 || result.m_hSteamLeaderboard.m_SteamLeaderboard == 0L)
			{
				clearStatus = "Steam leaderboard request failed due to an I/O error.";
				clearRetryAt = Time.unscaledTime + 30f;
			}
			else
			{
				clearLeaderboard = result.m_hSteamLeaderboard;
			}
			NotifyChanged();
		}

		private void ClearScoreUploaded(LeaderboardScoreUploaded_t result, bool failed)
		{
			clearUploading = false;
			if (failed || result.m_bSuccess == 0)
			{
				clearQueuedScore = ((clearQueuedScore < 0) ? clearUploadingScore : Math.Min(clearQueuedScore, clearUploadingScore));
				clearStatus = "Steam score upload failed due to an I/O error.";
				clearRetryAt = Time.unscaledTime + 30f;
			}
			else
			{
				PersistTimedScore(clear: true, clearUploadingScore, acknowledged: true);
				clearStatus = "Ready";
				clearRefresh = true;
			}
			clearUploadingScore = -1;
			NotifyChanged();
		}

		private void ClearScoresDownloaded(LeaderboardScoresDownloaded_t result, bool failed)
		{
			clearDownloading = false;
			clearEntries.Clear();
			if (failed)
			{
				clearStatus = "Steam leaderboard download failed due to an I/O error.";
				NotifyChanged();
				return;
			}
			CSteamID steamID = SteamUser.GetSteamID();
			for (int i = 0; i < Mathf.Min(result.m_cEntryCount, 100); i++)
			{
				if (SteamUserStats.GetDownloadedLeaderboardEntry(result.m_hSteamLeaderboardEntries, i, out var pLeaderboardEntry, Array.Empty<int>(), 0))
				{
					string text = ((pLeaderboardEntry.m_steamIDUser == steamID) ? SteamFriends.GetPersonaName() : SteamFriends.GetFriendPersonaName(pLeaderboardEntry.m_steamIDUser));
					if (string.IsNullOrWhiteSpace(text) || text == "[unknown]")
					{
						SteamFriends.RequestUserInformation(pLeaderboardEntry.m_steamIDUser, bRequireNameOnly: true);
						text = $"STEAM USER {pLeaderboardEntry.m_steamIDUser.m_SteamID % 100000:00000}";
					}
					clearEntries.Add(new Entry(pLeaderboardEntry.m_nGlobalRank, pLeaderboardEntry.m_steamIDUser.m_SteamID, text, pLeaderboardEntry.m_nScore, pLeaderboardEntry.m_steamIDUser == steamID));
				}
			}
			clearStatus = ((clearEntries.Count == 0) ? "No haystack clear times yet." : "Ready");
			NotifyChanged();
		}

		public void SelectMode(LeaderboardGameMode mode)
		{
			if (Array.IndexOf(ModeLeaderboardPolicy.MenuModes, mode) < 0)
			{
				mode = LeaderboardGameMode.Campaign;
			}
			SelectedMode = mode;
			if (!ModeLeaderboardPolicy.Supports(mode, SelectedMetric))
			{
				SelectedMetric = ((!ModeLeaderboardPolicy.Supports(mode, LeaderboardMetric.NeedleTime)) ? (ModeLeaderboardPolicy.Supports(mode, LeaderboardMetric.Hay) ? LeaderboardMetric.Hay : LeaderboardMetric.Wins) : LeaderboardMetric.NeedleTime);
			}
			SyncMetricFlags();
			RefreshGlobal();
			NotifyChanged();
		}

		public void CycleMode(int delta)
		{
			LeaderboardGameMode[] menuModes = ModeLeaderboardPolicy.MenuModes;
			int num = Math.Max(0, Array.IndexOf(menuModes, SelectedMode));
			SelectMode(menuModes[((num + delta) % menuModes.Length + menuModes.Length) % menuModes.Length]);
		}

		public void SelectMetric(LeaderboardMetric metric)
		{
			if (ModeLeaderboardPolicy.Supports(SelectedMode, metric))
			{
				SelectedMetric = metric;
				SyncMetricFlags();
				RefreshGlobal();
				NotifyChanged();
			}
		}

		private void SyncMetricFlags()
		{
			ShowingHay = SelectedMetric == LeaderboardMetric.Hay;
			ShowingMoney = SelectedMetric == LeaderboardMetric.Money;
			ShowingHayClear = SelectedMetric == LeaderboardMetric.ClearTime;
		}

		public void CycleLeaderboardHaystackSize(int delta)
		{
			SelectedHaystackSize = NeedleHaystackPlayerScale.CycleSelectableSize(SelectedHaystackSize, delta);
			RefreshGlobal();
			NotifyChanged();
		}

		public void CycleLeaderboardCrew(int delta)
		{
			CycleLeaderboardHaystackSize(delta);
		}

		public IReadOnlyList<Entry> CompletionBoardEntries(LeaderboardGameMode mode, int haystackSize, bool multi)
		{
			IReadOnlyList<Entry> readOnlyList = GetModeBoard(mode, LeaderboardMetric.NeedleTime, haystackSize, multi)?.Entries;
			return readOnlyList ?? Array.Empty<Entry>();
		}

		public string CompletionBoardStatus(LeaderboardGameMode mode, int haystackSize, bool multi)
		{
			ModeBoard modeBoard = GetModeBoard(mode, LeaderboardMetric.NeedleTime, haystackSize, multi);
			if (modeBoard == null)
			{
				return "Steam leaderboard is waiting for Steam";
			}
			if (modeBoard.DisplayLoading)
			{
				return "Loading fastest completion times...";
			}
			return modeBoard.Status;
		}

		public void RefreshCompletionBoard(LeaderboardGameMode mode, int haystackSize, bool multi)
		{
			ModeBoard modeBoard = GetModeBoard(mode, LeaderboardMetric.NeedleTime, haystackSize, multi);
			if (modeBoard != null && !modeBoard.Busy)
			{
				modeBoard.Refresh = true;
			}
		}

		public IReadOnlyList<Entry> WorldHayBoardEntries(LeaderboardGameMode mode, int haystackSize, bool multi)
		{
			IReadOnlyList<Entry> readOnlyList = GetModeBoard(mode, LeaderboardMetric.Hay, haystackSize, multi)?.Entries;
			return readOnlyList ?? Array.Empty<Entry>();
		}

		public int WorldHayBoardRank(LeaderboardGameMode mode, int haystackSize, bool multi)
		{
			return GetModeBoard(mode, LeaderboardMetric.Hay, haystackSize, multi)?.OwnRank ?? 0;
		}

		public string WorldHayBoardStatus(LeaderboardGameMode mode, int haystackSize, bool multi)
		{
			ModeBoard modeBoard = GetModeBoard(mode, LeaderboardMetric.Hay, haystackSize, multi);
			if (modeBoard == null)
			{
				return "Steam leaderboard is waiting for Steam";
			}
			if (modeBoard.DisplayLoading)
			{
				if (mode != LeaderboardGameMode.NeedleStack)
				{
					return "Loading hay collection totals...";
				}
				return "Loading needle collection totals...";
			}
			return modeBoard.Status;
		}

		public void RefreshWorldHayBoard(LeaderboardGameMode mode, int haystackSize, bool multi)
		{
			ModeBoard modeBoard = (worldHayBoard = GetModeBoard(mode, LeaderboardMetric.Hay, haystackSize, multi));
			if (modeBoard != null && !modeBoard.Busy)
			{
				modeBoard.Refresh = true;
			}
		}

		private void RefreshModeBoard()
		{
			selectedModeBoard = GetModeBoard(SelectedMode, SelectedMetric, SelectedHaystackSize, multi: false);
			if (selectedModeBoard != null)
			{
				selectedModeBoard.Refresh = true;
				selectedModeBoard.Retry = 0f;
			}
		}

		private ModeBoard GetModeBoard(LeaderboardGameMode mode, LeaderboardMetric metric, int haystackSize, bool multi)
		{
			if (!IsAvailable || TransientHarvest)
			{
				return null;
			}
			if (mode == LeaderboardGameMode.FreePlay || mode == LeaderboardGameMode.AllModes)
			{
				mode = LeaderboardGameMode.Campaign;
			}
			if (multi && mode == LeaderboardGameMode.Campaign)
			{
				mode = LeaderboardGameMode.MultiHaystacks;
			}
			if (!ModeLeaderboardPolicy.Supports(mode, metric))
			{
				return null;
			}
			string text = ModeLeaderboardPolicy.Name(mode, metric, haystackSize);
			return GetModeBoardByName(text, metric, ModeLeaderboardPolicy.MergedFrom(mode, metric, haystackSize));
		}

		private ModeBoard GetModeBoardByName(string name, LeaderboardMetric metric, string[] mergedFrom = null)
		{
			if (!modeBoards.TryGetValue(name, out var value))
			{
				string text = "steam_" + steamLobby.SteamAppId + "_" + SteamUser.GetSteamID().m_SteamID;
				string path = Path.Combine(global::RecoveryIsolation.PersistentDataPath, "Profiles", text, "leaderboards", FileName(name) + ".json");
				value = new ModeBoard(this, name, path, text, ModeLeaderboardPolicy.Timed(metric), ModeLeaderboardPolicy.EncodesTotals(metric))
				{
					FindOnly = (name == "Needle Royale Wins")
				};
				value.MergeFrom(mergedFrom, Path.GetDirectoryName(path), text, metric);
				modeBoards.Add(name, value);
			}
			return value;
		}

		internal static string FileName(string boardName)
		{
			StringBuilder stringBuilder = new StringBuilder(boardName.Length);
			foreach (char c in boardName)
			{
				stringBuilder.Append(char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : '_');
			}
			return stringBuilder.ToString();
		}

		public void RecordModeMetric(HaystackDirector director, LeaderboardMetric metric, double amount, bool ownClock = false)
		{
			if (!CanRecordLocalGameplayScore || director == null || !double.IsFinite(amount) || amount <= 0.0 || director.IsBonusSearchLevel || director.IsChill || director.ExcludedFromRecords || !director.EndlessRegrowCountsForRecords || (director.IsFreePlay && metric == LeaderboardMetric.NeedleTime))
			{
				return;
			}
			LeaderboardGameMode mode = ModeLeaderboardPolicy.RunModeOf(director.IsNeedleStack, director.IsCompetitive, director.IsImpossible, director.HasMultipleHaystacks, !director.UsesPhysicsPile, director.IsEndless);
			if (!ModeLeaderboardPolicy.Records(mode, metric, director.IsEndless))
			{
				return;
			}
			int haystackSize = NeedleHaystackPlayerScale.NormalizeSelectableSize(director.TargetPlayerCount);
			if (TransientHarvest)
			{
				TransientScoreRouted?.Invoke(ModeLeaderboardPolicy.Name(mode, metric, haystackSize), metric, amount);
			}
			else
			{
				if (!LeaderboardScoreGuard.Accept(director, metric, amount, ownClock))
				{
					return;
				}
				ModeBoard modeBoard = GetModeBoard(mode, metric, haystackSize, multi: false);
				if (modeBoard != null)
				{
					if (ModeLeaderboardPolicy.ScoresInWholeDollars(metric))
					{
						modeBoard.AddCents(amount);
					}
					else
					{
						modeBoard.Add(BoardScore(metric, amount));
					}
				}
			}
		}

		internal static long BoardScore(LeaderboardMetric metric, double amount)
		{
			if (!ModeLeaderboardPolicy.ScoresInWholeDollars(metric))
			{
				return (int)Math.Clamp(Math.Round(amount * (double)((!ModeLeaderboardPolicy.Timed(metric)) ? 1 : 1000)), 1.0, 2147483647.0);
			}
			return (long)Math.Floor(amount / 100.0);
		}

		internal static ModeUploadRequest UploadRequest(string board, LeaderboardMetric metric, long total)
		{
			return new ModeUploadRequest(board, ModeLeaderboardPolicy.Timed(metric), ModeLeaderboardPolicy.EncodesTotals(metric), total, VersionCode(Application.version));
		}

		internal static int UploadScore(bool encoded, long total)
		{
			if (!encoded)
			{
				return (int)Math.Clamp(total, 0L, 2147483647L);
			}
			return LeaderboardScoreEncoding.Encode(total);
		}

		public void RaiseModeTotal(HaystackDirector director, LeaderboardMetric metric, long total)
		{
			if (!CanRecordLocalGameplayScore || director == null || TransientHarvest || total <= 0 || !ModeLeaderboardPolicy.EncodesTotals(metric) || director.IsBonusSearchLevel || director.IsChill || director.ExcludedFromRecords || director.LeaderboardTainted || !director.EndlessRegrowCountsForRecords)
			{
				return;
			}
			if (metric == LeaderboardMetric.Hay)
			{
				total -= director.EndlessBoostedHayCollected;
			}
			if (total <= 0)
			{
				return;
			}
			if (total > ModeLeaderboardPolicy.MostHayARunHolds(director.FreePlayResetCount) + 2 * director.EndlessHayRegrown)
			{
				Debug.LogWarning($"[Leaderboard] Save total not used ({metric} {total:N0}): more than this run's haystacks hold.");
				return;
			}
			LeaderboardGameMode mode = ModeLeaderboardPolicy.RunModeOf(director.IsNeedleStack, director.IsCompetitive, director.IsImpossible, director.HasMultipleHaystacks, !director.UsesPhysicsPile, director.IsEndless);
			if (ModeLeaderboardPolicy.Records(mode, metric, director.IsEndless))
			{
				int haystackSize = NeedleHaystackPlayerScale.NormalizeSelectableSize(director.TargetPlayerCount);
				GetModeBoard(mode, metric, haystackSize, multi: false)?.RaiseTo(total);
			}
		}

		private void UpdateModeBoards()
		{
			string text = "steam_" + steamLobby.SteamAppId + "_" + SteamUser.GetSteamID().m_SteamID;
			if (modeAccount != text)
			{
				if (modeAccount != null)
				{
					DisposeModeBoards();
					modeBoards.Clear();
					selectedModeBoard = null;
				}
				modeAccount = text;
				string directory = Path.Combine(global::RecoveryIsolation.PersistentDataPath, "Profiles", text, "leaderboards");
				LeaderboardGameMode[] browsableModes = ModeLeaderboardPolicy.BrowsableModes;
				foreach (LeaderboardGameMode mode in browsableModes)
				{
					LeaderboardMetric[] browsableMetrics = ModeLeaderboardPolicy.BrowsableMetrics;
					foreach (LeaderboardMetric metric in browsableMetrics)
					{
						if (!ModeLeaderboardPolicy.Supports(mode, metric))
						{
							continue;
						}
						int[] array = (ModeLeaderboardPolicy.SplitsBySize(mode, metric) ? ModeLeaderboardPolicy.Sizes : new int[1] { 1 });
						foreach (int haystackSize in array)
						{
							string boardName = ModeLeaderboardPolicy.Name(mode, metric, haystackSize);
							string[] array2 = ModeLeaderboardPolicy.MergedFrom(mode, metric, haystackSize);
							if ((array2 != null && !File.Exists(Path.Combine(directory, FileName(boardName) + ".json")) && Array.Exists(array2, (string old) => File.Exists(Path.Combine(directory, FileName(old) + ".json")))) || File.Exists(Path.Combine(directory, FileName(boardName) + ".json")))
							{
								GetModeBoardByName(boardName, metric, array2);
							}
						}
					}
				}
			}
			if (selectedModeBoard == null)
			{
				RefreshModeBoard();
			}
			foreach (ModeBoard value in modeBoards.Values)
			{
				value.Tick();
			}
		}

		private void DisposeModeBoards()
		{
			foreach (ModeBoard value in modeBoards.Values)
			{
				value.Dispose();
			}
		}

		private void SaveModeBoards()
		{
			foreach (ModeBoard value in modeBoards.Values)
			{
				value.Save();
			}
		}

		public void SelectMoneyLeaderboard(bool money)
		{
			ShowingHayClear = false;
			ShowingMoney = money;
			ShowingHay = false;
			RefreshGlobal();
			NotifyChanged();
		}

		public void RecordEarnedMoney(int count)
		{
			if (CanRecordLocalGameplayScore && count > 0 && !TransientHarvest && IsAvailable)
			{
				EnsureMoneyAccount();
				if (moneyProgress != null && !moneyProgress.ReadOnly)
				{
					moneyProgress.Add(count);
					moneyDirty = true;
				}
			}
		}

		private void EnsureMoneyAccount()
		{
			if (IsAvailable && !TransientHarvest)
			{
				string text = "steam_" + steamLobby.SteamAppId + "_" + SteamUser.GetSteamID().m_SteamID;
				if (!(moneyProgress?.account == text))
				{
					SaveMoneyProgress();
					moneyProgressPath = Path.Combine(global::RecoveryIsolation.PersistentDataPath, "Profiles", text, "money-earned.json");
					moneyProgress = HayHarvestProgress.Load(moneyProgressPath, text);
					nextMoneySyncAt = 0f;
				}
			}
		}

		private void SaveMoneyProgress()
		{
			if (moneyProgress != null && !moneyProgress.ReadOnly && moneyDirty && !TransientHarvest)
			{
				if (moneyProgress.Save(moneyProgressPath))
				{
					moneyDirty = false;
				}
				nextMoneySaveAt = Time.unscaledTime + 2f;
			}
		}

		private void UpdateMoneyLeaderboard()
		{
			EnsureMoneyAccount();
			if (moneyDirty && Time.unscaledTime >= nextMoneySaveAt)
			{
				SaveMoneyProgress();
			}
			if (moneyLeaderboard.m_SteamLeaderboard == 0L)
			{
				if (!moneyRefreshQueued)
				{
					HayHarvestProgress hayHarvestProgress = moneyProgress;
					if (hayHarvestProgress == null || hayHarvestProgress.pending <= 0)
					{
						return;
					}
				}
				if (!moneyFinding && Time.unscaledTime >= nextMoneySyncAt)
				{
					ResolveMoneyLeaderboard();
				}
			}
			else
			{
				if (moneyRefreshQueued && !moneyDownloading)
				{
					DownloadMoneyEntries();
				}
				if (moneyProgress != null && !moneyProgress.ReadOnly && moneyProgress.pending > 0 && !moneyReadingOwn && !moneyUploading && Time.unscaledTime >= nextMoneySyncAt)
				{
					ReadOwnMoneyScore();
				}
			}
		}

		private void RefreshMoneyLeaderboard()
		{
			moneyEntries.Clear();
			moneyRefreshQueued = true;
			if (!IsAvailable)
			{
				RefreshAvailabilityStatus();
				moneyStatus = statusMessage;
			}
			else
			{
				moneyStatus = "Connecting to Steam leaderboard...";
				nextMoneySyncAt = 0f;
			}
			NotifyChanged();
		}

		private void DisposeMoneyLeaderboard()
		{
			SaveMoneyProgress();
			moneyFindResult?.Dispose();
			moneyGlobalResult?.Dispose();
			moneyOwnResult?.Dispose();
			moneyUploadResult?.Dispose();
		}

		private void ResolveMoneyLeaderboard()
		{
			moneyFinding = true;
			if (moneyFindResult == null)
			{
				moneyFindResult = CallResult<LeaderboardFindResult_t>.Create((LeaderboardFindResult_t result, bool failure) =>
				{
					moneyFinding = false;
					nextMoneySyncAt = Time.unscaledTime + 30f;
					if (failure || result.m_bLeaderboardFound == 0 || result.m_hSteamLeaderboard.m_SteamLeaderboard == 0L)
					{
						moneyStatus = "Steam leaderboard request failed due to an I/O error.";
						NotifyChanged();
					}
					else
					{
						moneyLeaderboard = result.m_hSteamLeaderboard;
						if (moneyRefreshQueued)
						{
							DownloadMoneyEntries();
						}
						if (moneyProgress != null && !moneyProgress.ReadOnly)
						{
							ReadOwnMoneyScore();
						}
					}
				});
			}
			moneyFindResult.Set(SteamUserStats.FindOrCreateLeaderboard("most_money_earned_lifetime_v1", ELeaderboardSortMethod.k_ELeaderboardSortMethodDescending, ELeaderboardDisplayType.k_ELeaderboardDisplayTypeNumeric));
		}

		private void ReadOwnMoneyScore()
		{
			moneyReadingOwn = true;
			if (moneyOwnResult == null)
			{
				moneyOwnResult = CallResult<LeaderboardScoresDownloaded_t>.Create((LeaderboardScoresDownloaded_t result, bool failure) =>
				{
					moneyReadingOwn = false;
					nextMoneySyncAt = Time.unscaledTime + 30f;
					if (!failure && !(result.m_hSteamLeaderboard != moneyLeaderboard))
					{
						int num = 0;
						for (int i = 0; i < result.m_cEntryCount; i++)
						{
							if (!SteamUserStats.GetDownloadedLeaderboardEntry(result.m_hSteamLeaderboardEntries, i, out var pLeaderboardEntry, Array.Empty<int>(), 0))
							{
								return;
							}
							if (pLeaderboardEntry.m_steamIDUser == SteamUser.GetSteamID())
							{
								num = Math.Max(num, pLeaderboardEntry.m_nScore);
							}
						}
						moneyProgress.Reconcile(num);
						moneyDirty = true;
						SaveMoneyProgress();
						if (!moneyDirty && moneyProgress.pending > 0)
						{
							UploadMoneyScore();
						}
					}
				});
			}
			moneyOwnResult.Set(SteamUserStats.DownloadLeaderboardEntriesForUsers(moneyLeaderboard, new CSteamID[1] { SteamUser.GetSteamID() }, 1));
		}

		private void UploadMoneyScore()
		{
			int score = (int)moneyProgress.BeginUpload();
			moneyDirty = true;
			SaveMoneyProgress();
			if (moneyDirty)
			{
				return;
			}
			moneyUploading = true;
			QueueLeaderboardUpload(moneyLeaderboard, score, (LeaderboardScoreUploaded_t result, bool failure) =>
			{
				moneyUploading = false;
				nextMoneySyncAt = Time.unscaledTime + 30f;
				if (!failure && result.m_bSuccess != 0)
				{
					moneyProgress.Acknowledge(result.m_nScore);
					moneyDirty = true;
					SaveMoneyProgress();
					if (ShowingMoney)
					{
						moneyRefreshQueued = true;
					}
				}
				NotifyChanged();
			}, first: false, -1L);
		}

		private void DownloadMoneyEntries()
		{
			moneyRefreshQueued = false;
			moneyDownloading = true;
			moneyStatus = "Loading money earned totals...";
			if (moneyGlobalResult == null)
			{
				moneyGlobalResult = CallResult<LeaderboardScoresDownloaded_t>.Create((LeaderboardScoresDownloaded_t result, bool failure) =>
				{
					moneyDownloading = false;
					moneyEntries.Clear();
					if (failure || result.m_hSteamLeaderboard != moneyLeaderboard)
					{
						moneyStatus = "Steam leaderboard download failed due to an I/O error.";
						NotifyChanged();
					}
					else
					{
						CSteamID steamID = SteamUser.GetSteamID();
						for (int i = 0; i < Math.Min(100, result.m_cEntryCount); i++)
						{
							if (SteamUserStats.GetDownloadedLeaderboardEntry(result.m_hSteamLeaderboardEntries, i, out var pLeaderboardEntry, Array.Empty<int>(), 0))
							{
								string text = ((pLeaderboardEntry.m_steamIDUser == steamID) ? SteamFriends.GetPersonaName() : SteamFriends.GetFriendPersonaName(pLeaderboardEntry.m_steamIDUser));
								if (string.IsNullOrWhiteSpace(text) || text == "[unknown]")
								{
									SteamFriends.RequestUserInformation(pLeaderboardEntry.m_steamIDUser, bRequireNameOnly: true);
									text = $"STEAM USER {pLeaderboardEntry.m_steamIDUser.m_SteamID % 100000:00000}";
								}
								moneyEntries.Add(new Entry(pLeaderboardEntry.m_nGlobalRank, pLeaderboardEntry.m_steamIDUser.m_SteamID, text, pLeaderboardEntry.m_nScore, pLeaderboardEntry.m_steamIDUser == steamID));
							}
						}
						moneyStatus = ((moneyEntries.Count == 0) ? "No money earned totals have been posted yet." : "Ready");
						NotifyChanged();
					}
				});
			}
			moneyGlobalResult.Set(SteamUserStats.DownloadLeaderboardEntries(moneyLeaderboard, ELeaderboardDataRequest.k_ELeaderboardDataRequestGlobal, 1, 100));
			NotifyChanged();
		}

		private void EnsureTimedScoreAccount()
		{
			if (!IsAvailable || TransientHarvest)
			{
				return;
			}
			string text = "steam_" + steamLobby.SteamAppId + "_" + SteamUser.GetSteamID().m_SteamID;
			if (!(timedAccount == text))
			{
				timedAccount = text;
				string path = Path.Combine(global::RecoveryIsolation.PersistentDataPath, "Profiles", text);
				completionTimePath = Path.Combine(path, "completion-time-pending.json");
				clearTimePath = Path.Combine(path, "clear-time-pending.json");
				completionTimeProgress = HayHarvestProgress.Load(completionTimePath, text);
				clearTimeProgress = HayHarvestProgress.Load(clearTimePath, text);
				if (!completionTimeProgress.ReadOnly && completionTimeProgress.pendingBestMilliseconds > 0)
				{
					queuedScoreMilliseconds = ((queuedScoreMilliseconds < 0) ? completionTimeProgress.pendingBestMilliseconds : Math.Min(queuedScoreMilliseconds, completionTimeProgress.pendingBestMilliseconds));
				}
				if (!clearTimeProgress.ReadOnly && clearTimeProgress.pendingBestMilliseconds > 0)
				{
					clearQueuedScore = ((clearQueuedScore < 0) ? clearTimeProgress.pendingBestMilliseconds : Math.Min(clearQueuedScore, clearTimeProgress.pendingBestMilliseconds));
				}
			}
		}

		internal static int VersionCode(string version)
		{
			string[] parts = (version ?? string.Empty).Split('.');
			return Part(0) * 10000 + Part(1) * 100 + Part(2);
			int Part(int i)
			{
				if (i >= parts.Length || !int.TryParse(parts[i], out var result))
				{
					return 0;
				}
				return Math.Clamp(result, 0, 99);
			}
		}

		internal static int[] UploadDetails(long exact, int version)
		{
			if (exact < 0)
			{
				return new int[2] { 1, version };
			}
			return LeaderboardScoreEncoding.Details(exact, version);
		}

		private void PersistTimedScore(bool clear, int score, bool acknowledged = false)
		{
			EnsureTimedScoreAccount();
			HayHarvestProgress hayHarvestProgress = (clear ? clearTimeProgress : completionTimeProgress);
			if (hayHarvestProgress != null && !hayHarvestProgress.ReadOnly)
			{
				if (acknowledged)
				{
					hayHarvestProgress.AcknowledgeBest(score);
				}
				else
				{
					hayHarvestProgress.AddBest(score);
				}
				hayHarvestProgress.Save(clear ? clearTimePath : completionTimePath);
			}
		}

		private void QueueLeaderboardUpload(SteamLeaderboard_t board, int score, Action<LeaderboardScoreUploaded_t, bool> completed, bool first = false, long exact = -1L)
		{
			leaderboardUploads.Insert((!first) ? leaderboardUploads.Count : 0, () =>
			{
				activeUploadCompletion = completed;
				uploadDeadline = Time.realtimeSinceStartupAsDouble + 30.0;
				serializedUpload?.Dispose();
				serializedUpload = CallResult<LeaderboardScoreUploaded_t>.Create(FinishLeaderboardUpload);
				int[] array = UploadDetails(exact, VersionCode(Application.version));
				SteamAPICall_t steamAPICall_t = SteamUserStats.UploadLeaderboardScore(board, ELeaderboardUploadScoreMethod.k_ELeaderboardUploadScoreMethodKeepBest, score, array, array.Length);
				if (steamAPICall_t == SteamAPICall_t.Invalid)
				{
					FinishLeaderboardUpload(default, failed: true);
				}
				else
				{
					serializedUpload.Set(steamAPICall_t);
				}
			});
		}

		private void FinishLeaderboardUpload(LeaderboardScoreUploaded_t result, bool failed)
		{
			Action<LeaderboardScoreUploaded_t, bool> action = activeUploadCompletion;
			activeUploadCompletion = null;
			leaderboardUploadGate.Complete();
			action?.Invoke(result, failed);
		}

		private void TickLeaderboardUploads()
		{
			double realtimeSinceStartupAsDouble = Time.realtimeSinceStartupAsDouble;
			if (activeUploadCompletion != null && realtimeSinceStartupAsDouble >= uploadDeadline)
			{
				serializedUpload?.Cancel();
				FinishLeaderboardUpload(default, failed: true);
			}
			if (leaderboardUploads.Count > 0 && leaderboardUploadGate.TryStart(realtimeSinceStartupAsDouble))
			{
				Action action = leaderboardUploads[0];
				leaderboardUploads.RemoveAt(0);
				action();
			}
		}

		private void DisposeLeaderboardUploads()
		{
			serializedUpload?.Dispose();
			leaderboardUploads.Clear();
			activeUploadCompletion = null;
		}

		public static SteamLeaderboardService FindOrCreate()
		{
			SteamLeaderboardService steamLeaderboardService = UnityEngine.Object.FindFirstObjectByType<SteamLeaderboardService>();
			if (steamLeaderboardService != null)
			{
				return steamLeaderboardService;
			}
			SteamLobbySessionAdapter steamLobbySessionAdapter = UnityEngine.Object.FindFirstObjectByType<SteamLobbySessionAdapter>();
			if (steamLobbySessionAdapter == null)
			{
				return null;
			}
			steamLeaderboardService = steamLobbySessionAdapter.gameObject.AddComponent<SteamLeaderboardService>();
			steamLeaderboardService.Configure(steamLobbySessionAdapter);
			return steamLeaderboardService;
		}

		public void Configure(SteamLobbySessionAdapter lobby)
		{
			steamLobby = lobby;
			RefreshAvailabilityStatus();
		}

		private void Reset()
		{
			steamLobby = GetComponent<SteamLobbySessionAdapter>() ?? UnityEngine.Object.FindFirstObjectByType<SteamLobbySessionAdapter>();
		}

		private void Awake()
		{
			if (steamLobby == null)
			{
				steamLobby = GetComponent<SteamLobbySessionAdapter>() ?? UnityEngine.Object.FindFirstObjectByType<SteamLobbySessionAdapter>();
			}
			findResult = CallResult<LeaderboardFindResult_t>.Create(HandleLeaderboardFound);
			downloadResult = CallResult<LeaderboardScoresDownloaded_t>.Create(HandleScoresDownloaded);
			uploadResult = CallResult<LeaderboardScoreUploaded_t>.Create(HandleScoreUploaded);
			RefreshAvailabilityStatus();
		}

		private void Update()
		{
			if (IsAvailable)
			{
				UpdateModeBoards();
				TickLeaderboardUploads();
			}
		}

		private void OnDestroy()
		{
			DisposeLeaderboardUploads();
			DisposeModeBoards();
			DisposeHayLeaderboard();
			DisposeMoneyLeaderboard();
			DisposeClearLeaderboard();
			findResult?.Dispose();
			downloadResult?.Dispose();
			uploadResult?.Dispose();
		}

		public void RefreshGlobal()
		{
			if (UsesModeBoards)
			{
				RefreshModeBoard();
				return;
			}
			if (ShowingHayClear)
			{
				RefreshClearLeaderboard();
				return;
			}
			if (ShowingMoney)
			{
				RefreshMoneyLeaderboard();
				return;
			}
			if (ShowingHay)
			{
				RefreshHayLeaderboard();
				return;
			}
			entries.Clear();
			if (!IsAvailable)
			{
				queuedRefresh = true;
				RefreshAvailabilityStatus();
				NotifyChanged();
				return;
			}
			queuedRefresh = true;
			if (leaderboard.m_SteamLeaderboard == 0L)
			{
				ResolveLeaderboard();
			}
			else
			{
				DownloadGlobalEntries();
			}
		}

		public bool SubmitCompletionTime(double completionSeconds)
		{
			if (!CanRecordLocalGameplayScore)
			{
				return false;
			}
			if (double.IsNaN(completionSeconds) || double.IsInfinity(completionSeconds) || completionSeconds <= 0.0)
			{
				return false;
			}
			long val = (long)Math.Round(completionSeconds * 1000.0);
			int num = (int)Math.Min(2147483647L, Math.Max(1L, val));
			PersistTimedScore(clear: false, num);
			queuedScoreMilliseconds = ((queuedScoreMilliseconds < 0) ? num : Math.Min(queuedScoreMilliseconds, num));
			if (!IsAvailable)
			{
				RefreshAvailabilityStatus();
				NotifyChanged();
				return false;
			}
			if (leaderboard.m_SteamLeaderboard == 0L)
			{
				ResolveLeaderboard();
			}
			else
			{
				UploadQueuedScore();
			}
			return true;
		}

		public static string FormatMilliseconds(int milliseconds)
		{
			milliseconds = Mathf.Max(0, milliseconds);
			TimeSpan timeSpan = TimeSpan.FromMilliseconds(milliseconds);
			int num = (int)timeSpan.TotalHours;
			if (num <= 0)
			{
				return $"{timeSpan.Minutes}:{timeSpan.Seconds:00}.{timeSpan.Milliseconds:000}";
			}
			return $"{num}:{timeSpan.Minutes:00}:{timeSpan.Seconds:00}.{timeSpan.Milliseconds:000}";
		}

		private void RefreshAvailabilityStatus()
		{
			statusMessage = ((steamLobby == null) ? "Steam is unavailable" : ((!steamLobby.IsAvailable) ? "Steam is unavailable. Start the game through Steam to view leaderboards." : ((!SteamLobbySessionAdapter.IsOfficialSteamAppId(steamLobby.SteamAppId)) ? "Leaderboards use an official Steam app and are disabled in Spacewar testing." : "Ready")));
		}

		private void ResolveLeaderboard()
		{
			if (IsAvailable && !resolvingLeaderboard && leaderboard.m_SteamLeaderboard == 0L)
			{
				resolvingLeaderboard = true;
				statusMessage = "Connecting to Steam leaderboard...";
				NotifyChanged();
				SteamAPICall_t hAPICall = SteamUserStats.FindOrCreateLeaderboard("fastest_completion_time_ms_v1", ELeaderboardSortMethod.k_ELeaderboardSortMethodAscending, ELeaderboardDisplayType.k_ELeaderboardDisplayTypeTimeMilliSeconds);
				findResult.Set(hAPICall);
			}
		}

		private void HandleLeaderboardFound(LeaderboardFindResult_t result, bool ioFailure)
		{
			resolvingLeaderboard = false;
			if (ioFailure || result.m_bLeaderboardFound == 0 || result.m_hSteamLeaderboard.m_SteamLeaderboard == 0L)
			{
				statusMessage = (ioFailure ? "Steam leaderboard request failed due to an I/O error." : "Steam could not find or create the completion leaderboard.");
				queuedRefresh = false;
				NotifyChanged();
				return;
			}
			leaderboard = result.m_hSteamLeaderboard;
			if (queuedScoreMilliseconds >= 0)
			{
				UploadQueuedScore();
				return;
			}
			if (queuedRefresh)
			{
				DownloadGlobalEntries();
				return;
			}
			statusMessage = "Ready";
			NotifyChanged();
		}

		private void UploadQueuedScore()
		{
			if (!IsAvailable || uploading || queuedScoreMilliseconds < 0 || leaderboard.m_SteamLeaderboard == 0L)
			{
				return;
			}
			int score = queuedScoreMilliseconds;
			queuedScoreMilliseconds = -1;
			uploading = true;
			statusMessage = "Publishing fastest completion time...";
			NotifyChanged();
			QueueLeaderboardUpload(leaderboard, score, (LeaderboardScoreUploaded_t result, bool failed) =>
			{
				if (failed || result.m_bSuccess == 0)
				{
					queuedScoreMilliseconds = ((queuedScoreMilliseconds < 0) ? score : Math.Min(queuedScoreMilliseconds, score));
				}
				else
				{
					PersistTimedScore(clear: false, score, acknowledged: true);
				}
				HandleScoreUploaded(result, failed);
			}, first: false, -1L);
		}

		private void HandleScoreUploaded(LeaderboardScoreUploaded_t result, bool ioFailure)
		{
			uploading = false;
			if (ioFailure || result.m_bSuccess == 0)
			{
				statusMessage = (ioFailure ? "Steam score upload failed due to an I/O error." : "Steam rejected the completion-time upload.");
				NotifyChanged();
				return;
			}
			statusMessage = ((result.m_bScoreChanged != 0) ? $"New personal best — global rank #{result.m_nGlobalRankNew:N0}" : "Run complete — your existing Steam time is faster.");
			queuedRefresh = true;
			if (queuedScoreMilliseconds >= 0)
			{
				UploadQueuedScore();
			}
			else
			{
				DownloadGlobalEntries();
			}
		}

		private void DownloadGlobalEntries()
		{
			if (IsAvailable && !downloading && leaderboard.m_SteamLeaderboard != 0L)
			{
				queuedRefresh = false;
				downloading = true;
				statusMessage = "Loading fastest completion times...";
				NotifyChanged();
				downloadResult.Set(SteamUserStats.DownloadLeaderboardEntries(leaderboard, ELeaderboardDataRequest.k_ELeaderboardDataRequestGlobal, 1, 100));
			}
		}

		private void HandleScoresDownloaded(LeaderboardScoresDownloaded_t result, bool ioFailure)
		{
			downloading = false;
			entries.Clear();
			if (ioFailure)
			{
				statusMessage = "Steam leaderboard download failed due to an I/O error.";
				NotifyChanged();
				return;
			}
			CSteamID steamID = SteamUser.GetSteamID();
			int num = Mathf.Clamp(result.m_cEntryCount, 0, 100);
			for (int i = 0; i < num; i++)
			{
				if (SteamUserStats.GetDownloadedLeaderboardEntry(result.m_hSteamLeaderboardEntries, i, out var pLeaderboardEntry, Array.Empty<int>(), 0))
				{
					string text = ((pLeaderboardEntry.m_steamIDUser == steamID) ? SteamFriends.GetPersonaName() : SteamFriends.GetFriendPersonaName(pLeaderboardEntry.m_steamIDUser));
					if (string.IsNullOrWhiteSpace(text) || string.Equals(text, "[unknown]", StringComparison.OrdinalIgnoreCase))
					{
						SteamFriends.RequestUserInformation(pLeaderboardEntry.m_steamIDUser, bRequireNameOnly: true);
						text = $"STEAM USER {pLeaderboardEntry.m_steamIDUser.m_SteamID % 100000:00000}";
					}
					entries.Add(new Entry(pLeaderboardEntry.m_nGlobalRank, pLeaderboardEntry.m_steamIDUser.m_SteamID, text, pLeaderboardEntry.m_nScore, pLeaderboardEntry.m_steamIDUser == steamID));
				}
			}
			statusMessage = ((entries.Count == 0) ? "Global top 100 — no completion times have been posted yet." : ($"Global top 100 — {entries.Count:N0} completion time" + ((entries.Count == 1) ? " posted" : "s posted")));
			NotifyChanged();
		}

		private void NotifyChanged()
		{
			Changed?.Invoke();
		}

		public void RefreshRoyaleWinsBoard()
		{
			ModeBoard royaleWinsBoard = RoyaleWinsBoard;
			if (royaleWinsBoard != null && !royaleWinsBoard.Busy)
			{
				royaleWinsBoard.Refresh = true;
			}
		}
	}
}
