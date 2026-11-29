using System;
using System.Collections.Generic;

namespace NeedleInAHaystack.Gameplay
{
	[Serializable]
	public sealed class FreePlayContractProgress
	{
		public int activeId;

		public int progress;

		public int completed;

		public List<string> creditedIdentities = new List<string>();

		public int reward;

		public int target;

		public long baseline;

		public int lastCompletedId;

		public int completedMask;

		public int contractCycle;

		public double boardWaitSeconds;

		public double timedSecondsLeft;

		public int completedMaskHigh;

		public long CompletedBits => (long)((uint)completedMask | ((ulong)(uint)completedMaskHigh << 32));

		public bool AnyCompleted
		{
			get
			{
				if (completedMask == 0)
				{
					return completedMaskHigh != 0;
				}
				return true;
			}
		}

		public long ExcludedMask
		{
			get
			{
				long completedBits = CompletedBits;
				int num = lastCompletedId;
				return completedBits | ((num > 0 && num <= 49) ? FreePlayContractPolicy.Bit(lastCompletedId) : 0);
			}
		}

		public FreePlayContractProgress Clone()
		{
			return new FreePlayContractProgress
			{
				activeId = activeId,
				progress = progress,
				completed = completed,
				creditedIdentities = new List<string>(creditedIdentities ?? new List<string>()),
				reward = reward,
				target = target,
				baseline = baseline,
				lastCompletedId = lastCompletedId,
				completedMask = completedMask,
				contractCycle = contractCycle,
				boardWaitSeconds = boardWaitSeconds,
				timedSecondsLeft = timedSecondsLeft,
				completedMaskHigh = completedMaskHigh
			};
		}

		public bool IsCompleted(int id)
		{
			return FreePlayContractPolicy.HasBit(CompletedBits, id);
		}

		public void MarkCompleted(int id)
		{
			switch (id)
			{
			case 1:
			case 2:
			case 3:
			case 4:
			case 5:
			case 6:
			case 7:
			case 8:
			case 9:
			case 10:
			case 11:
			case 12:
			case 13:
			case 14:
			case 15:
			case 16:
			case 17:
			case 18:
			case 19:
			case 20:
			case 21:
			case 22:
			case 23:
			case 24:
			case 25:
			case 26:
			case 27:
			case 28:
			case 29:
			case 30:
			case 31:
				completedMask |= 1 << id;
				break;
			case 32:
			case 33:
			case 34:
			case 35:
			case 36:
			case 37:
			case 38:
			case 39:
			case 40:
			case 41:
			case 42:
			case 43:
			case 44:
			case 45:
			case 46:
			case 47:
			case 48:
			case 49:
				completedMaskHigh |= 1 << id - 32;
				break;
			}
		}

		public void ClearCompleted()
		{
			completedMask = 0;
			completedMaskHigh = 0;
		}
	}
}
