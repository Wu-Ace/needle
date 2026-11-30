using System;

namespace NeedleInAHaystack
{
	[Serializable]
	public sealed class NeedlePaintingSaveData
	{
		public ulong canvasId;

		public int width;

		public int height;

		public string palette;

		public string pixels;

		internal NeedlePaintingSaveData CloneManaged()
		{
			return (NeedlePaintingSaveData)MemberwiseClone();
		}
	}
}
