using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;

namespace NeedleInAHaystack
{
	internal static class HiddenStrandPacking
	{
		internal const int PackThreshold = 50000;

		internal const int BundlePackMinimum = 16;

		private const string FormatPrefix = "v1:";

		private const string BundleFormatPrefix = "b1:";

		private static readonly object Scratch = new object();

		private static byte[] scratchBytes = Array.Empty<byte>();

		private static readonly MemoryStream ScratchStream = new MemoryStream();

		internal static bool WritesPackedBundles => true;

		internal static CampaignSaveSlotsData ForWrite(CampaignSaveSlotsData data)
		{
			if (data?.slots == null || !NeedsPacking(data))
			{
				return data;
			}
			CampaignSaveSlotsData campaignSaveSlotsData = data.ShallowCopy();
			campaignSaveSlotsData.slots = new List<CampaignSaveData>(data.slots.Count);
			foreach (CampaignSaveData slot in data.slots)
			{
				campaignSaveSlotsData.slots.Add(ForWrite(slot));
			}
			return campaignSaveSlotsData;
		}

		internal static CampaignSaveData ForWrite(CampaignSaveData slot)
		{
			NeedleRunSaveData needleRunSaveData = slot?.needleRun;
			bool flag = PacksHidden(needleRunSaveData);
			bool flag2 = PacksBundles(needleRunSaveData);
			bool flag3 = PacksReserve(needleRunSaveData);
			if (!flag && !flag2 && !flag3)
			{
				return slot;
			}
			CampaignSaveData campaignSaveData = slot.ShallowCopy();
			NeedleRunSaveData needleRunSaveData2 = needleRunSaveData.ShallowCopy();
			if (flag)
			{
				needleRunSaveData2.hiddenLogicalStrandPacked = Pack(needleRunSaveData.hiddenLogicalStrandIndices);
				needleRunSaveData2.hiddenLogicalStrandPackedCount = needleRunSaveData.hiddenLogicalStrandIndices.Count;
				needleRunSaveData2.hiddenLogicalStrandIndices = new List<int>();
			}
			if (flag3)
			{
				if (needleRunSaveData.reserveRuns?.Length > 0)
                {
                    needleRunSaveData2.endlessReservePacked = PackRuns(needleRunSaveData, out int count);
                    needleRunSaveData2.endlessReservePackedCount = count;
                    needleRunSaveData2.reserveRuns = null;
                }
                else
                {
                    needleRunSaveData2.endlessReservePacked = Pack(needleRunSaveData.endlessReserveIds);
                    needleRunSaveData2.endlessReservePackedCount = needleRunSaveData.endlessReserveIds.Count;
                }
				needleRunSaveData2.endlessReserveIds = new List<int>();
			}
			if (flag2)
			{
				needleRunSaveData2.promotedHay = new List<NeedlePromotedHaySaveData>(needleRunSaveData.promotedHay.Count);
				foreach (NeedlePromotedHaySaveData item in needleRunSaveData.promotedHay)
				{
					needleRunSaveData2.promotedHay.Add(ForWrite(item));
				}
			}
			campaignSaveData.needleRun = needleRunSaveData2;
			return campaignSaveData;
		}

		private static NeedlePromotedHaySaveData ForWrite(NeedlePromotedHaySaveData hay)
		{
			if (hay?.bundledLogicalStrandIndices == null || hay.bundledLogicalStrandIndices.Count < 16)
			{
				return hay;
			}
			NeedlePromotedHaySaveData needlePromotedHaySaveData = hay.ShallowCopy();
			needlePromotedHaySaveData.bundledLogicalStrandPacked = PackBundle(hay.bundledLogicalStrandIndices);
			needlePromotedHaySaveData.bundledLogicalStrandPackedCount = hay.bundledLogicalStrandIndices.Count;
			needlePromotedHaySaveData.bundledLogicalStrandIndices = new List<int>();
			return needlePromotedHaySaveData;
		}

		internal static void AfterRead(CampaignSaveSlotsData data)
		{
			if (data?.slots == null)
			{
				return;
			}
			foreach (CampaignSaveData slot in data.slots)
			{
				AfterRead(slot);
			}
		}

		internal static void AfterRead(CampaignSaveData slot)
		{
			NeedleRunSaveData needleRunSaveData = slot?.needleRun;
			if (needleRunSaveData == null)
			{
				return;
			}
			if (!string.IsNullOrEmpty(needleRunSaveData.hiddenLogicalStrandPacked))
			{
				List<int> list = Unpack(needleRunSaveData.hiddenLogicalStrandPacked);
				if (needleRunSaveData.hiddenLogicalStrandPackedCount > 0 && list.Count > needleRunSaveData.hiddenLogicalStrandPackedCount)
				{
					throw new InvalidDataException("Cleared-hay data in this save is damaged; the original file is retained.");
				}
				needleRunSaveData.hiddenLogicalStrandIndices = Merge(list, needleRunSaveData.hiddenLogicalStrandIndices);
				needleRunSaveData.hiddenLogicalStrandPacked = null;
				needleRunSaveData.hiddenLogicalStrandPackedCount = 0;
			}
			if (!string.IsNullOrEmpty(needleRunSaveData.endlessReservePacked))
			{
				List<int> list2 = Unpack(needleRunSaveData.endlessReservePacked);
				if (needleRunSaveData.endlessReservePackedCount > 0 && list2.Count > needleRunSaveData.endlessReservePackedCount)
				{
					throw new InvalidDataException("Endless reserve data in this save is damaged; the original file is retained.");
				}
				needleRunSaveData.endlessReserveIds = Merge(list2, needleRunSaveData.endlessReserveIds);
				needleRunSaveData.endlessReservePacked = null;
				needleRunSaveData.endlessReservePackedCount = 0;
			}
			if (needleRunSaveData.promotedHay == null)
			{
				return;
			}
			foreach (NeedlePromotedHaySaveData item in needleRunSaveData.promotedHay)
			{
				if (item != null && !string.IsNullOrEmpty(item.bundledLogicalStrandPacked))
				{
					List<int> list3 = UnpackBundle(item.bundledLogicalStrandPacked);
					if (item.bundledLogicalStrandPackedCount > 0 && list3.Count != item.bundledLogicalStrandPackedCount)
					{
						throw new InvalidDataException("Loose-hay data in this save is damaged; the original file is retained.");
					}
					item.bundledLogicalStrandIndices = Merge(list3, item.bundledLogicalStrandIndices);
					item.bundledLogicalStrandPacked = null;
					item.bundledLogicalStrandPackedCount = 0;
				}
			}
		}

		private static List<int> Merge(List<int> unpacked, List<int> written)
		{
			if (written == null || written.Count == 0)
			{
				return unpacked;
			}
			HashSet<int> hashSet = new HashSet<int>(unpacked);
			foreach (int item in written)
			{
				if (hashSet.Add(item))
				{
					unpacked.Add(item);
				}
			}
			return unpacked;
		}

		private static bool NeedsPacking(CampaignSaveSlotsData data)
		{
			foreach (CampaignSaveData slot in data.slots)
			{
				if (PacksHidden(slot?.needleRun) || PacksBundles(slot?.needleRun) || PacksReserve(slot?.needleRun))
				{
					return true;
				}
			}
			return false;
		}

		private static bool PacksReserve(NeedleRunSaveData run)
		{
			if (run?.reserveRuns?.Length > 0) return true;
            if (run?.endlessReserveIds != null)
			{
				return run.endlessReserveIds.Count > 50000;
			}
			return false;
		}

		private static bool PacksHidden(NeedleRunSaveData run)
		{
			if (run?.hiddenLogicalStrandIndices != null)
			{
				return run.hiddenLogicalStrandIndices.Count > 50000;
			}
			return false;
		}

		private static bool PacksBundles(NeedleRunSaveData run)
		{
			if (!WritesPackedBundles || run?.promotedHay == null)
			{
				return false;
			}
			long num = 0L;
			foreach (NeedlePromotedHaySaveData item in run.promotedHay)
			{
				if (item?.bundledLogicalStrandIndices != null)
				{
					num += item.bundledLogicalStrandIndices.Count;
					if (num > 50000)
					{
						return true;
					}
				}
			}
			return false;
		}

		private static string PackRuns(NeedleRunSaveData data, out int count)
        {
            var runs = data.reserveRuns;
            int stride = data.reserveRunStride;
            count = 0;
            int maximum = 0;
            for (int i = 0; i < runs.Length; i += 2)
            {
                maximum = Math.Max(maximum, checked(runs[i] + (runs[i+1]-1)*stride));
                count = checked(count + runs[i+1]);
            }
            int length = (maximum >> 3) + 1;
            lock (Scratch)
            {
                byte[] bytes = ScratchBuffer(length);
                Array.Clear(bytes, 0, length);
                for (int i = 0; i < runs.Length; i += 2)
                {
                    int id = runs[i];
                    for (int n=0; n<runs[i+1]; n++, id+=stride) bytes[id >> 3] |= (byte)(1 << (id & 7));
                }
                return "v1:" + length.ToString(CultureInfo.InvariantCulture) + ":" + Deflated(bytes, length);
            }
        }

        internal static string Pack(List<int> ids)
		{
			int num = -1;
			foreach (int id in ids)
			{
				if (id > num)
				{
					num = id;
				}
			}
			if (num < 0)
			{
				return "v1:";
			}
			lock (Scratch)
			{
				int length = (num >> 3) + 1;
				byte[] array = ScratchBuffer(length);
				Array.Clear(array, 0, length);
				foreach (int id2 in ids)
				{
					if (id2 >= 0)
					{
						array[id2 >> 3] |= (byte)(1 << (id2 & 7));
					}
				}
				return "v1:" + length.ToString(CultureInfo.InvariantCulture) + ":" + Deflated(array, length);
			}
		}

		internal static List<int> Unpack(string packed)
		{
			if (packed == null || !packed.StartsWith("v1:", StringComparison.Ordinal))
			{
				throw new InvalidDataException("Unsupported cleared-hay format; the original file is retained.");
			}
			List<int> list = new List<int>();
			if (packed.Length == "v1:".Length)
			{
				return list;
			}
			int num = packed.IndexOf(':', "v1:".Length);
			if (num < 0 || !int.TryParse(packed.Substring("v1:".Length, num - "v1:".Length), NumberStyles.None, CultureInfo.InvariantCulture, out var result) || result <= 0 || result > 268435455)
			{
				throw new InvalidDataException("Damaged cleared-hay data; the original file is retained.");
			}
			byte[] buffer = Convert.FromBase64String(packed.Substring(num + 1));
			byte[] array = new byte[result];
			using (MemoryStream stream = new MemoryStream(buffer))
			{
				using DeflateStream deflateStream = new DeflateStream(stream, CompressionMode.Decompress);
				int num2;
				for (int i = 0; i < result; i += num2)
				{
					num2 = deflateStream.Read(array, i, result - i);
					if (num2 <= 0)
					{
						throw new InvalidDataException("Truncated cleared-hay data; the original file is retained.");
					}
				}
			}
			int num3 = 0;
			for (int j = 0; j < array.Length; j++)
			{
				int num4 = array[j];
				num4 -= (num4 >> 1) & 0x55;
				num4 = (num4 & 0x33) + ((num4 >> 2) & 0x33);
				num3 += (num4 + (num4 >> 4)) & 0xF;
			}
			list.Capacity = num3;
			for (int k = 0; k < array.Length; k++)
			{
				int num5 = array[k];
				if (num5 == 0)
				{
					continue;
				}
				for (int l = 0; l < 8; l++)
				{
					if ((num5 & (1 << l)) != 0)
					{
						list.Add((k << 3) + l);
					}
				}
			}
			return list;
		}

		internal static string PackBundle(List<int> ids)
		{
			lock (Scratch)
			{
				byte[] array = ScratchBuffer(ids.Count * 5 + 16);
				int length = 0;
				long num = 0L;
				foreach (int id in ids)
				{
					long num2 = id - num;
					ulong num3;
					for (num3 = (ulong)((num2 << 1) ^ (num2 >> 63)); num3 >= 128; num3 >>= 7)
					{
						array[length++] = (byte)(num3 | 0x80);
					}
					array[length++] = (byte)num3;
					num = id;
				}
				return "b1:" + Deflated(array, length);
			}
		}

		internal static List<int> UnpackBundle(string packed)
		{
			if (packed == null || !packed.StartsWith("b1:", StringComparison.Ordinal))
			{
				throw new InvalidDataException("Unsupported loose-hay format; the original file is retained.");
			}
			byte[] buffer;
			try
			{
				buffer = Convert.FromBase64String(packed.Substring("b1:".Length));
			}
			catch (FormatException)
			{
				throw new InvalidDataException("Damaged loose-hay data; the original file is retained.");
			}
			List<int> list = new List<int>();
			using MemoryStream stream = new MemoryStream(buffer);
			using DeflateStream deflateStream = new DeflateStream(stream, CompressionMode.Decompress);
			using MemoryStream memoryStream = new MemoryStream();
			try
			{
				deflateStream.CopyTo(memoryStream);
			}
			catch (Exception ex2) when (ex2 is IOException || ex2 is InvalidDataException)
			{
				throw new InvalidDataException("Damaged loose-hay data; the original file is retained.");
			}
			byte[] buffer2 = memoryStream.GetBuffer();
			int num = (int)memoryStream.Length;
			int num2 = 0;
			long num3 = 0L;
			while (num2 < num)
			{
				ulong num4 = 0uL;
				int num5 = 0;
				while (true)
				{
					if (num2 >= num || num5 > 63)
					{
						throw new InvalidDataException("Truncated loose-hay data; the original file is retained.");
					}
					byte b = buffer2[num2++];
					num4 |= (ulong)((long)(b & 0x7F) << num5);
					if (b < 128)
					{
						break;
					}
					num5 += 7;
				}
				long num6 = num3 + (long)((num4 >> 1) ^ (0L - (num4 & 1)));
				if (num6 < int.MinValue || num6 > int.MaxValue)
				{
					throw new InvalidDataException("Damaged loose-hay data; the original file is retained.");
				}
				list.Add((int)num6);
				num3 = num6;
			}
			return list;
		}

		private static byte[] ScratchBuffer(int length)
		{
			if (scratchBytes.Length < length)
			{
				scratchBytes = new byte[Math.Max(length, scratchBytes.Length * 2)];
			}
			return scratchBytes;
		}

		private static string Deflated(byte[] bytes, int length)
		{
			ScratchStream.SetLength(0L);
			using (DeflateStream deflateStream = new DeflateStream(ScratchStream, CompressionLevel.Fastest, leaveOpen: true))
			{
				deflateStream.Write(bytes, 0, length);
			}
			return Convert.ToBase64String(ScratchStream.GetBuffer(), 0, (int)ScratchStream.Length);
		}
	}
}
