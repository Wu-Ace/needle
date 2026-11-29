using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class MachineRemakePreview
	{
		public static bool Dress(HayTool tool, GameObject visual)
		{
			return MachineRemakes.Dress(tool, visual, placed: false);
		}
	}
}
