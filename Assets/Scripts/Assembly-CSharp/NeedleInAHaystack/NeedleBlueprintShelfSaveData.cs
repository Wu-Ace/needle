using System;

namespace NeedleInAHaystack
{
	[Serializable]
	public sealed class NeedleBlueprintShelfSaveData
	{
		public uint shelfDropId;

		public int slot;

		public int tool = 255;

		public int machineState;

		public int count;

		internal NeedleBlueprintShelfSaveData CloneManaged()
		{
			return (NeedleBlueprintShelfSaveData)MemberwiseClone();
		}
	}
}
