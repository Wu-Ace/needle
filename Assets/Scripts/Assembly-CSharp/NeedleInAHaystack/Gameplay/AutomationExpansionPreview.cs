using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class AutomationExpansionPreview
	{
		public static GameObject Create(HayTool tool)
		{
			return AutomationExpansionVisuals.Create(tool);
		}
	}
}
