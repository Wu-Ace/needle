using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	internal sealed class PaintingEaselView : MonoBehaviour
	{
		[SerializeField]
		private GameObject canvas;

		private HayInventoryWorldItem item;

		internal void Configure(GameObject canvasRoot)
		{
			canvas = canvasRoot;
		}

		private void LateUpdate()
		{
			if (!(canvas == null))
			{
				if (item == null)
				{
					item = GetComponentInParent<HayInventoryWorldItem>();
				}
				bool flag = item != null && item.ToolActive && item.CanvasIdentity != 0;
				if (canvas.activeSelf != flag)
				{
					canvas.SetActive(flag);
				}
			}
		}
	}
}
