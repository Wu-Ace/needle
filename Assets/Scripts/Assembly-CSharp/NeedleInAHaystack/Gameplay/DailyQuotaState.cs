using System;
using Unity.Netcode;

namespace NeedleInAHaystack.Gameplay
{
	public struct DailyQuotaState : INetworkSerializable, IEquatable<DailyQuotaState>
	{
		public int Day;

		public int Target;

		public int MissedPayments;

		public bool Started;

		public bool Failed;

		public double PhaseSeconds;

		public double Anchor;

		public float Rate;

		public bool IsFinalStorm => false;

		public bool CanPay(long balance)
		{
			if (Target > 0)
			{
				return balance >= Target;
			}
			return false;
		}

		public bool IsPaymentWindow(double now)
		{
			if (Started && !Failed && Elapsed(now) >= 720.0)
			{
				return Elapsed(now) < 815.0;
			}
			return false;
		}

		public double Elapsed(double now)
		{
			return Math.Max(0.0, PhaseSeconds + Math.Max(0.0, now - Anchor) * (double)Rate);
		}

		public double Remaining(double now)
		{
			return Math.Max(0.0, (Failed ? 109.0 : 815.0) - Elapsed(now));
		}

		public void Reanchor(double now, float rate)
		{
			PhaseSeconds = Elapsed(now);
			Anchor = now;
			Rate = rate;
		}

		public DailyQuotaSaveData Capture(double now)
		{
			return new DailyQuotaSaveData
			{
				tributeVersion = 2,
				day = Day,
				target = Target,
				started = Started,
				failed = Failed,
				missedPayments = MissedPayments,
				phaseSeconds = Elapsed(now)
			};
		}

		public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
		{
			serializer.SerializeValue(ref Day, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Target, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref MissedPayments, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Started, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Failed, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref PhaseSeconds, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Anchor, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Rate, default(FastBufferWriter.ForPrimitives));
		}

		public bool Equals(DailyQuotaState other)
		{
			if (Day == other.Day && Target == other.Target && MissedPayments == other.MissedPayments && Started == other.Started && Failed == other.Failed && PhaseSeconds.Equals(other.PhaseSeconds) && Anchor.Equals(other.Anchor))
			{
				return Rate.Equals(other.Rate);
			}
			return false;
		}

		public override bool Equals(object obj)
		{
			if (obj is DailyQuotaState other)
			{
				return Equals(other);
			}
			return false;
		}

		public override int GetHashCode()
		{
			return HashCode.Combine(Day, Target, Started, Failed, PhaseSeconds, Anchor, Rate, MissedPayments);
		}
	}
}
