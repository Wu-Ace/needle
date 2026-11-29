using System;

namespace NeedleInAHaystack
{
	public static class LeaderboardScoreEncoding
	{
		public const int Schema = 2;

		public const int DetailsLength = 4;

		public const long Limit = 1000000000000000000L;

		public static int Encode(long total)
		{
			if (total > 0)
			{
				return BitConverter.SingleToInt32Bits(Math.Min(total, 1000000000000000000L));
			}
			return 0;
		}

		public static long Decode(int score)
		{
			if (score <= 0)
			{
				return 0L;
			}
			float num = BitConverter.Int32BitsToSingle(score);
			if (!float.IsFinite(num) || num >= 1E+18f)
			{
				return 1000000000000000000L;
			}
			return (long)Math.Round(num);
		}

		public static int[] Details(long exact, int versionCode)
		{
			exact = Math.Clamp(exact, 0L, 1000000000000000000L);
			return new int[4]
			{
				2,
				versionCode,
				(int)(exact >> 32),
				(int)(exact & 0xFFFFFFFFu)
			};
		}

		public static long Exact(int score, int[] details, int detailCount)
		{
			if (details != null && detailCount >= 4 && details.Length >= 4 && details[0] == 2)
			{
				long num = ((long)details[2] << 32) | (uint)details[3];
				if (num > 0 && num <= 1000000000000000000L && Encode(num) == score)
				{
					return num;
				}
			}
			return Decode(score);
		}
	}
}
