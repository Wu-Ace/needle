using System;

namespace NeedleInAHaystack.Gameplay
{
	[Serializable]
	public sealed class CompetitiveRacerSaveData
	{
		public string playerId = string.Empty;

		public string displayName = string.Empty;

		public int slot;

		public int itemsTaken;

		public int knockdowns;

		public long earnedMoney;

		public NeedleRunSaveData pile;

		public CompetitiveRacerSaveData CloneManaged()
		{
			CompetitiveRacerSaveData obj = (CompetitiveRacerSaveData)MemberwiseClone();
			obj.pile = pile?.CloneManaged();
			return obj;
		}
	}
}
