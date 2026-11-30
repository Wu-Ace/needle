using System;

namespace NeedleInAHaystack
{
	[Serializable]
	public sealed class NeedleLootLockerItemSaveData
	{
		public uint lockerDropId;

		public int slot;

		public uint findId;

		public uint dropId;

		internal NeedleLootLockerItemSaveData CloneManaged()
		{
			return (NeedleLootLockerItemSaveData)MemberwiseClone();
		}
	}
}
