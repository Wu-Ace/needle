using System;

namespace NeedleInAHaystack.Gameplay
{
	[Serializable]
	public sealed class DailyQuotaSaveData
	{
		public int tributeVersion;

		public int day;

		public int target;

		public bool started;

		public bool failed;

		public int missedPayments;

		public double phaseSeconds;

		public long dayEarnings;

		public long previousDayEarnings;

		public int paidStreak;

		internal DailyQuotaSaveData CloneManaged()
		{
			return (DailyQuotaSaveData)MemberwiseClone();
		}
	}
}
