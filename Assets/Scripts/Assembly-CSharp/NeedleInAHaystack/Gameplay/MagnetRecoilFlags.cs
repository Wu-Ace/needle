using System;

namespace NeedleInAHaystack.Gameplay
{
	[Flags]
	internal enum MagnetRecoilFlags : byte
	{
		None = 0,
		Arrival = 1,
		Release = 2
	}
}
