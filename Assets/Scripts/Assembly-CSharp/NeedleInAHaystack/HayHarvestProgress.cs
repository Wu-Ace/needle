using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace NeedleInAHaystack
{
	[Serializable]
	public sealed class HayHarvestProgress
	{
		public const int WideVersion = 2;

		public int version = 1;

		public string account;

		public long confirmed;

		public long pending;

		public long inFlightTotal;

		public long inFlightCount;

		public int pendingBestMilliseconds;

		public int mergedSizeBoards;

		public string sig;

		[NonSerialized]
		public bool ReadOnly;

		private const string SignatureSalt = "niah-lb-7c1f9e2a5d";

		public long Limit
		{
			get
			{
				if (version < 2)
				{
					return 2147483647L;
				}
				return 1000000000000000000L;
			}
		}

		public long Total => Math.Min(Limit, confirmed + pending);

		public void AddBest(int score)
		{
			if (score > 0)
			{
				pendingBestMilliseconds = ((pendingBestMilliseconds == 0) ? score : Math.Min(pendingBestMilliseconds, score));
			}
		}

		public void AcknowledgeBest(int sent)
		{
			if (pendingBestMilliseconds == sent)
			{
				pendingBestMilliseconds = 0;
			}
		}

		public void Add(long count)
		{
			pending = Math.Min(Limit - confirmed, pending + Math.Clamp(count, 0L, Limit));
		}

		public void Reconcile(long remote)
		{
			remote = Math.Clamp(remote, 0L, Limit);
			if (inFlightCount > 0 && remote >= inFlightTotal)
			{
				pending = Math.Max(0L, pending - inFlightCount);
			}
			confirmed = Math.Max(confirmed, remote);
			pending = Math.Min(pending, Limit - confirmed);
			inFlightTotal = (inFlightCount = 0L);
		}

		public long BeginUpload()
		{
			inFlightCount = pending;
			return inFlightTotal = Total;
		}

		public long BeginUploadAtLeast(long floor)
		{
			long num = Math.Clamp(floor, 0L, Limit) - Total;
			if (num > 0)
			{
				pending = Math.Min(Limit - confirmed, pending + num);
			}
			return BeginUpload();
		}

		public void Acknowledge(long score)
		{
			Reconcile(Math.Max(score, inFlightTotal));
		}

		public static HayHarvestProgress Load(string path, string account)
		{
			return Load(path, account, 1);
		}

		public static HayHarvestProgress LoadWide(string path, string account)
		{
			return Load(path, account, 2);
		}

		private static HayHarvestProgress Load(string path, string account, int version)
		{
			if (!File.Exists(path))
			{
				return new HayHarvestProgress
				{
					account = account,
					version = version
				};
			}
			try
			{
				HayHarvestProgress hayHarvestProgress = JsonUtility.FromJson<HayHarvestProgress>(File.ReadAllText(path));
				if (hayHarvestProgress == null || hayHarvestProgress.version != version || hayHarvestProgress.account != account || hayHarvestProgress.confirmed < 0 || hayHarvestProgress.pending < 0 || hayHarvestProgress.confirmed > hayHarvestProgress.Limit || hayHarvestProgress.pending > hayHarvestProgress.Limit - hayHarvestProgress.confirmed || hayHarvestProgress.inFlightCount < 0 || hayHarvestProgress.inFlightCount > hayHarvestProgress.pending || hayHarvestProgress.inFlightTotal < 0 || hayHarvestProgress.inFlightTotal > hayHarvestProgress.Limit || hayHarvestProgress.pendingBestMilliseconds < 0)
				{
					throw new InvalidDataException("Invalid or unsupported lifetime hay statistics.");
				}
				if (!string.IsNullOrEmpty(hayHarvestProgress.sig) && !string.Equals(hayHarvestProgress.sig, hayHarvestProgress.Signature(), StringComparison.Ordinal))
				{
					if (hayHarvestProgress.pending > 0 || hayHarvestProgress.pendingBestMilliseconds > 0)
					{
						Debug.LogWarning("Leaderboard queue failed its integrity check; pending scores discarded: " + path);
					}
					hayHarvestProgress.pending = (hayHarvestProgress.inFlightCount = (hayHarvestProgress.inFlightTotal = (hayHarvestProgress.pendingBestMilliseconds = 0)));
				}
				hayHarvestProgress.RepairFloorUpload();
				return hayHarvestProgress;
			}
			catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is ArgumentException || ex is UnauthorizedAccessException)
			{
				Debug.LogWarning("Lifetime hay statistics could not be read; original retained: " + path + " / " + ex.Message);
				return new HayHarvestProgress
				{
					account = account,
					version = version,
					ReadOnly = true
				};
			}
		}

		private void RepairFloorUpload()
		{
			if (inFlightTotal > Total)
			{
				long num = Math.Min(inFlightTotal - confirmed - inFlightCount, Limit - confirmed - pending);
				if (num <= 0)
				{
					inFlightTotal = Total;
					return;
				}
				pending += num;
				inFlightCount += num;
			}
		}

		internal string Signature()
		{
			using HMACSHA256 hMACSHA = new HMACSHA256(Encoding.UTF8.GetBytes("niah-lb-7c1f9e2a5d|" + account));
			return Convert.ToBase64String(hMACSHA.ComputeHash(Encoding.UTF8.GetBytes(version + "|" + account + "|" + confirmed + "|" + pending + "|" + inFlightTotal + "|" + inFlightCount + "|" + pendingBestMilliseconds)));
		}

		public bool Save(string path)
		{
			if (ReadOnly)
			{
				return false;
			}
			try
			{
				Directory.CreateDirectory(Path.GetDirectoryName(path));
				sig = Signature();
				byte[] bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(JsonUtility.ToJson(this, prettyPrint: true));
				using (FileStream fileStream = new FileStream(path + ".tmp", FileMode.Create, FileAccess.Write, FileShare.None))
				{
					fileStream.Write(bytes, 0, bytes.Length);
					fileStream.Flush(flushToDisk: true);
				}
				if (File.Exists(path))
				{
					File.Replace(path + ".tmp", path, path + ".bak");
				}
				else
				{
					File.Move(path + ".tmp", path);
				}
				return true;
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				Debug.LogWarning("Lifetime hay statistics will retry saving: " + ex.Message);
				return false;
			}
		}
	}
}
