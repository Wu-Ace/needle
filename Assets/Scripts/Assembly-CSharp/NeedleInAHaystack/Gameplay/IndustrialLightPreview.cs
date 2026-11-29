using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class IndustrialLightPreview
	{
		public static GameObject Create()
		{
			GameObject gameObject = IndustrialLightVisual.Create();
			gameObject.GetComponent<IndustrialLightLamp>().ShowForIcon();
			return gameObject;
		}
	}
}
