using UnityEngine;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	[RequireComponent(typeof(CanvasRenderer))]
	public sealed class UiLockGlyph : MaskableGraphic
	{
		protected override void OnPopulateMesh(VertexHelper vh)
		{
			vh.Clear();
			Rect r = GetPixelAdjustedRect();
			Box(0.1f, 0f, 0.8f, 0.58f);
			Box(0.22f, 0.5f, 0.12f, 0.4f);
			Box(0.66f, 0.5f, 0.12f, 0.4f);
			Box(0.22f, 0.84f, 0.56f, 0.12f);
			void Box(float x, float y, float w, float h)
			{
				int currentVertCount = vh.currentVertCount;
				vh.AddVert(new Vector3(r.x + x * r.width, r.y + y * r.height), color, Vector2.zero);
				vh.AddVert(new Vector3(r.x + x * r.width, r.y + (y + h) * r.height), color, Vector2.zero);
				vh.AddVert(new Vector3(r.x + (x + w) * r.width, r.y + (y + h) * r.height), color, Vector2.zero);
				vh.AddVert(new Vector3(r.x + (x + w) * r.width, r.y + y * r.height), color, Vector2.zero);
				vh.AddTriangle(currentVertCount, currentVertCount + 1, currentVertCount + 2);
				vh.AddTriangle(currentVertCount, currentVertCount + 2, currentVertCount + 3);
			}
		}
	}
}
