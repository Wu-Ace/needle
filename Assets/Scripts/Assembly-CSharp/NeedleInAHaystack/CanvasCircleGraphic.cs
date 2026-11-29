using System;
using UnityEngine;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class CanvasCircleGraphic : MaskableGraphic
	{
		[SerializeField]
		[Range(12f, 64f)]
		private int segments = 32;

		[SerializeField]
		[Range(0f, 0.9f)]
		private float innerRadius = 0.56f;

		private float fill = 1f;

		public void ConfigureRing(float normalizedInnerRadius, int segmentCount = 32)
		{
			innerRadius = Mathf.Clamp(normalizedInnerRadius, 0f, 0.9f);
			segments = Mathf.Clamp(segmentCount, 12, 64);
			SetVerticesDirty();
		}

		public void SetFill(float value)
		{
			value = Mathf.Clamp01(value);
			if (!Mathf.Approximately(fill, value))
			{
				fill = value;
				SetVerticesDirty();
			}
		}

		protected override void OnPopulateMesh(VertexHelper vertexHelper)
		{
			vertexHelper.Clear();
			Rect pixelAdjustedRect = GetPixelAdjustedRect();
			Vector2 center = pixelAdjustedRect.center;
			float num = Mathf.Min(pixelAdjustedRect.width, pixelAdjustedRect.height) * 0.5f;
			float num2 = num * Mathf.Clamp01(innerRadius);
			for (int i = 0; i <= segments; i++)
			{
				float f = MathF.PI / 2f + (float)i * MathF.PI * 2f * fill / (float)segments;
				Vector2 vector = new Vector2(Mathf.Cos(f), Mathf.Sin(f));
				vertexHelper.AddVert(center + vector * num, color, vector * 0.5f + Vector2.one * 0.5f);
				vertexHelper.AddVert(center + vector * num2, color, vector * (innerRadius * 0.5f) + Vector2.one * 0.5f);
			}
			for (int j = 0; j < segments; j++)
			{
				int num3 = j * 2;
				int idx = num3 + 1;
				int idx2 = num3 + 2;
				int num4 = num3 + 3;
				vertexHelper.AddTriangle(num3, idx2, num4);
				vertexHelper.AddTriangle(num3, num4, idx);
			}
		}
	}
}
