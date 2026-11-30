using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class PaintingPreview
	{
		public static GameObject Create(HayTool tool)
		{
			return PaintingVisuals.CreateIconSubject(tool);
		}
	}
}
