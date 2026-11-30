using System;
using System.Collections.Generic;

namespace NeedleInAHaystack.Gameplay
{
	[Serializable]
	public sealed class CompactionPressHistory
	{
		public string pressId;

		public List<int> hayIds = new List<int>();

		public CompactionPressHistory Clone()
		{
			return new CompactionPressHistory
			{
				pressId = pressId,
				hayIds = new List<int>(hayIds ?? new List<int>())
			};
		}
	}
}
