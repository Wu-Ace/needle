using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class DeckStructurePreview
	{
		public static GameObject Create(HayTool tool)
		{
			return DeckStructureVisuals.Create(tool);
		}
	}
}
